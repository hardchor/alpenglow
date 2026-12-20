using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        string Status(Facility f)
        {
            if(f.blocked) return "Incident";
            if(f.closed) return "Closed";
            if(f is Lift {windHold:true}) return "Wind hold";
            if(f is Piste run)
            {
                if(run.grooming) return "Grooming";
                if(run.minimum<16) return "Thin snow";
            }
            if(f is Lift || f is Piste)
            {
                if(!Game.net.active.Contains(f.id)) return "No connection";
                if(Game.AfterHours && Game.NightTrip?.Includes(f.id)!=true) return "After hours";
            }
            if(f is Building b && b.type=="cannon") return Game.Spraying(b)?"Making snow":"Standby";
            return "Open";
        }
        void Overview()
        {
            var s=Game.s;
            Stat("Day pass",()=>Money(s.fare));
            Stat("Active routes",()=>Game.net.trips.Count.ToString());
            Stat("Daily costs",()=>Money(Game.Daily));
            Note("Select a facility to inspect it. Selling a piste is under Route.");
            if(s.lifts.Count==0 && s.runs.Count==0)
                Act("Build the first circuit",()=>ShowPlans(),"primary");
            void List(Facility f)
            {
                var b=Act("",()=>Browse(()=>Inspect(f.id)),"row spread","facility-"+f.id);
                Label(b,f.name,"bold");
                Live(b,()=>Status(f),"mini teal");
            }
            if(s.lifts.Count>0) Section("Lifts");
            foreach(var l in s.lifts) List(l);
            if(s.runs.Count>0) Section("Pistes");
            foreach(var r in s.runs) List(r);
            Section("Buildings");
            foreach(var b in s.buildings) List(b);
        }
        void InspectTools()
        {
            var f=Active;
            if(f==null) { Note("Select a facility."); return; }
            if(f is Piste) Tabs("piste",pisteTab,i=>{pisteTab=i; snowProbe=null;},"Snow","Grooming","Route");
            if(f.name!=f.spec.name) Label(body,f.name,"big bold");
            Stat("Status",()=>Status(f),"teal");
            Stat("Upkeep",()=>Money(f.Daily+(f is Piste {park:true}?Season.ParkDaily:0))+" / day");
            if(f is Lift lift) LiftTools(lift);
            if(f is Piste run)
            {
                RunTools(run);
                if(pisteTab!=2) return;
            }
            if(f is Building building) BuildingTools(building);
            if(f.type!="gate")
            {
                Section("Management");
                if(f.spec.Upgradeable)
                {
                    Stat("Level",f.level+"  /  3");
                    if(f.level<3) Act("Upgrade    "+Money(f.UpgradeFee),()=>Done(Game.Upgrade(f)),"","upgrade");
                }
                Pair(f.closed?"Reopen":"Close",()=>Done(Game.Toggle(f)),"Sell   "+Money(f.Refund),()=>{
                    string issue=Game.RemovalIssue(f);
                    if(issue!=null) { Notify(issue); return; }
                    Ask("Sell "+f.name+"?","Receive "+Money(f.Refund)+". Connected routes may have to close.",()=>{
                        if(!Game.SellFacility(f)) { Notify(Game.Message); return; }
                        Changed(); Open("Facilities");
                    });
                },"danger");
            }
            Act("All facilities",()=>Open("Facilities"));
        }
        void LiftTools(Lift l)
        {
            Stat("Waiting   /   Longest",()=>$"{l.waiting}   /   {l.longest:0} s");
            Stat("Boarded today",()=>l.boardedToday.ToString());
            if(Game.InCareer) LiftService(l);
            Stat("Wind  /  Limit",()=>$"{Game.WindAt(l)}   /   {Season.WindLimit(l.type)} km/h");
            if(l.windHold) Note("High winds have stopped boarding. Anyone already riding continues to the top.");
            Stat(l.cable.SurfaceLift?"Riders  /  Speed":"Seats  /  Speed",$"{l.cable.seats}  /  {l.Speed:0.0} m/s");
            if(!Game.net.active.Contains(l.id) && l.Open)
            {
                Note("Guests need a route up and a downhill return to a village.");
                Act("Draw a return piste",()=>DrawReturn(l),"primary");
            }
            Pair("Base",()=>Inspect(l.id),"Summit",()=>CentreOn(l.top,52,Valley.Yaw(l.cable.Uphill)+166,27));
            Pair("Whole line",()=>Inspect(l.id,true),"Ride along",()=>Track(Watch.Lift,l.id));
            Act(l.cable.SurfaceLift?"Watch boarding":"Watch the turnaround",()=>StationView(l.id),"primary","terminal-"+l.id);
            foreach(var run in Game.s.runs)
                if(Game.net.trips.Exists(t=>t.Includes(l.id) && t.Includes(run.id)))
                    Line(run.name,Grade(run.type)+" run",()=>Inspect(run.id),"positive");
            Act("Suggest a café site",()=>AllSites("cafe"));
            Act("Follow a guest",()=>Follow());
        }
        static string Depth(double cm)
            => (cm<16?System.Math.Floor(cm*10)/10:System.Math.Round(cm,1,System.MidpointRounding.AwayFromZero)).ToString("0.#");
        void ParkDetails(Piste r)
        {
            Section("Terrain park");
            Stat("Jumps   /   Daily cost",Season.ParkJumps(r)+"   /   "+Money(Season.ParkDaily));
            if(r.park)
            {
                Stat("Park visits",()=>r.parkVisits.ToString(),"teal");
                Stat("Snow",()=>r.minimum>=Season.ParkDepth?"Full height":"Low cover");
            }
            Note("Kickers run down the centre. Earn "+Money(Season.ParkShare)+" per guest descent with "+Season.ParkDepth+" cm cover. This piste leaves slalom and downhill qualifying while the park is here.");
            var hint=Note("");
            var button=Act(r.park?"Remove jumps":"Build for "+Money(Season.ParkCost),()=>{
                bool build=!r.park;
                void Change()=>Done(Game.SetPark(r,build),Game.ParkIssue(r)??"Piste in use");
                if(build) Change();
                else Ask("Remove the park?","The original piste returns. Rebuilding costs "+Money(Season.ParkCost)+".",Change);
            },r.park?"":"positive","park-build");
            reads.Add(()=>{
                string issue=Game.ParkIssue(r);
                hint.text=issue??"";
                hint.style.display=issue==null?DisplayStyle.None:DisplayStyle.Flex;
                button.SetEnabled(issue==null);
            });
        }

        void RunTools(Piste r)
        {
            var s=Game.s;
            if(pisteTab==0)
            {
                Stat("Quality",()=>r.minimum<16?$"{r.quality:0}%":$"{r.quality:0}%    {r.Condition}","teal");
                Meter(()=>r.quality*.01f);
                Stat("Depth",()=>Depth(r.minimum)==Depth(r.maximum)?Depth(r.minimum)+" cm":$"{Depth(r.minimum)}–{Depth(r.maximum)} cm");
                Stat("Cannon coverage",()=>r.coverage==r.Sections?"100%":r.coverage==0?"0%":$"{Clamp(RoundToInt(100f*r.coverage/r.Sections),1,99)}%");
                if(Game.FreeLeg(r).end>0) Act("Ski this piste",()=>Browse(()=>OpenFree(r)),"positive","ski-this");
                if(r.park) ParkDetails(r);
                SnowProfile(r);
                Stat("Top  /  Bottom",()=>$"{Game.TemperatureAt(r.Start)}°C   /   {Game.TemperatureAt(r.Finish)}°C");
                float face=Game.Aspect(r.Point);
                Stat("Exposure",face>.2f?"Sunny":face<-.2f?"Shaded":"Mixed");
                Stat("Avalanche risk",()=>Game.LoadRisk(r)>=9?"High":Game.LoadRisk(r)>=5?"Watch":"Low");
                Act("Snow cannon",()=>AllSites("cannon",r),"positive");
                if(!Game.net.active.Contains(r.id) && r.Open)
                    Act("Plan a connecting lift",()=>SuggestCable(r),"primary");
                return;
            }
            if(pisteTab==1)
            {
                Stat("Quality",()=>$"{r.quality:0}%","teal");
                Meter(()=>r.quality*.01f);
                Stat("Skiers remaining",()=>Game.Remaining(r).ToString());
                Stat("Crews at work",()=>$"{Game.Busy}  /  {Game.Teams}");
                Section("Assignment");
                AssignmentControls(r);
                Act("Manage the fleet",()=>Open("Crew"));
                return;
            }
            Stat("Connection",()=>Game.Connection(r));
            if(Season.SupportsPark(r)) ParkDetails(r);
            Stat("Length  /  Width",$"{r.path.distance:0} m  /  {r.width:0} m");
            Stat("Skiers remaining",()=>Game.Remaining(r).ToString());
            if(!Game.net.active.Contains(r.id) && r.Open)
                Act("Plan a connecting lift",()=>SuggestCable(r),"primary");
            if(!map.Base(r.Finish)) Act("Extend downhill",()=>Extend(r),"positive","extend");
            Act("Suggest a plaza",()=>AllSites("plaza",r));
            if(s.show.run==0 && s.tick<7*Season.Hour && Game.net.active.Contains(r.id))
                Act("Book floodlights   "+Money(Season.LightsFee),()=>Done(Game.BookLights(r),"Book an open run before 15:00"));
            if(s.show.run==r.id) Stat("Night skiing",()=>s.show.tickets+" tickets");
            if(Game.SurveyCourse(r)!=null)
                Act("Race on skis",()=>StartRace(r,false,s.show.run==r.id),"positive");
            if(map.Base(r.Finish)) Act("Suggest a café site",()=>AllSites("cafe"));
        }
        void BuildingTools(Building b)
        {
            if(b.type=="gate")
            {
                Act("Adjust pass price",()=>Open("Finance"),"primary");
                return;
            }
            if(b.type=="cannon")
            {
                Stat("Range",$"{Season.GunRange} m");
                Stat("Site temperature",()=>Game.TemperatureAt(b.pos)+"°C");
                Stat("Production",()=>Game.Spraying(b)?$"{Season.GunProduction} cm/h":!b.Open?"Off":
                    Game.TemperatureAt(b.pos)>Season.GunLimit?"Too warm":"Idle");
                Note("Makes snow at −2°C and below. Pistes close if a section drops below 16 cm.");
                Act("View forecast",()=>Open("Weather"));
            }
            if(b.spec.Service || b.type=="plaza")
            {
                Stat("Connected",()=>Game.Connected(b)?"Yes":"No");
                Stat("Visits today",()=>b.visitsToday.ToString());
                Stat("Sales today",()=>Money(b.soldToday));
            }
            if(b.type=="plaza")
            {
                Act("Show piste",()=>Inspect(b.run));
                for(int i=0;i<3;i++)
                {
                    int plot=i;
                    var shop=Game.Tenant(b.id,i);
                    Section("Lot "+(i+1));
                    if(shop!=null) { Act(shop.name,()=>Inspect(shop.id)); continue; }
                    foreach(var p in map.products)
                        if(p.Food) Line(p.name,Money(p.cost),()=>{
                            var tenant=Game.RentLot(b,plot,p.key);
                            if(tenant==null) Notify(Game.Message);
                            else { Changed(); Inspect(tenant.id); }
                        });
                }
            }
            if(!b.spec.Service) return;
            if(b.type=="school") Act("Take a class onto the mountain",()=>Browse(()=>Journal()),"positive","class");
            Stat(b.type=="lodge"?"Walk-ins":"Occupancy",()=>$"{Game.Booked(b.id)}  /  {b.Seats}");
            if(b.type=="lodge")
            {
                Stat("Beds occupied",()=>$"{b.occupied}  /  {b.Beds}");
                Stat("Booked tomorrow",()=>$"{Game.ReservedBeds(b)}  /  {b.Beds}");
                Act("Bookings & winter staff",()=>Open("Bookings"),"","bookings");
            }
            if(b.plaza>0) Act("Visit the plaza",()=>Inspect(b.plaza));
            Section("Tariff");
            for(int i=0;i<map.tariffs.Length;i++)
            {
                int n=i;
                var t=map.tariffs[i];
                Line(t.name,Money(b.spec.Price(b.level,t)),()=>Done(Game.SetPrice(b,n)),b.tariff==i?"chosen":"");
            }
            Note("Prices apply to new orders. Higher prices reduce demand and guest satisfaction.");
        }
    }
}
