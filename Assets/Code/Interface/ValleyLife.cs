using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void Transport()
        {
            Act("Ski buses & bridges",()=>Open("Transit"),"primary","transit");
            Act("Après-ski & night skiing",()=>Open("Nightlife"),"positive");
            Section("Build near a piste exit");
            Pair("Café",()=>AllSites("cafe"),"Restaurant",()=>AllSites("restaurant"));
            Pair("Ski school",()=>AllSites("school"),"Ski rental",()=>AllSites("rental"));
            Pair("Hotel",()=>AllSites("lodge"),"Après-ski bar",()=>AllSites("bar"));
            Act("Manage my businesses",()=>Open("Facilities"));
        }
        string ArrivalLabel(int town,int dir)
        {
            var next=Game.NextBus(town,dir);
            if(next.bus==null) return "No service";
            return next.full?"Full":next.here?"Boarding":$"~{next.seconds} s";
        }
        void Departures()
        {
            var s=Game.s;
            Steps("Buses",()=>s.shuttles.ToString(),()=>Done(Game.Shuttles(s.shuttles-1),"Two buses minimum"),
                ()=>Done(Game.Shuttles(s.shuttles+1),"Eight buses maximum"));
            Stat("Daily cost",()=>Money(Season.BusUpkeep*(s.shuttles-2)));
            Stat("Journeys  /  Revenue",()=>$"{s.busRides}    {Money(s.busRides*8)}");
            Stat("Average wait",()=>
            {
                int boardings=s.busRides;
                foreach(var p in s.people) if(p.mode==Activity.Bus) boardings++;
                return boardings==0?"—":$"{s.busWait/boardings:0} s";
            });
            var queue=Act("",()=>
            {
                var guest=Game.LongestWait();
                if(guest!=null) Follow(guest.id);
            },"row spread positive","watch-platform");
            Label(queue,"Watch the queue","bold");
            Live(queue,()=>Game.LongestWait() is Visitor p?$"{map.towns[p.trip.from].name}    {p.time:0} s":"No wait","mini");
            reads.Add(()=>queue.SetEnabled(Game.LongestWait()!=null));
            Section("Next buses");
            Note("Select a departure to follow its bus. Traffic and crossing lights affect arrival times.");
            void Departure(int town,int dir)
            {
                var button=Act("",()=>
                {
                    if(Game.NextBus(town,dir).bus is Coach bus) Track(Watch.Bus,bus.id);
                },"row spread","bus-"+town+"-"+(dir>0?"east":"west"));
                Label(button,map.towns[town].name+(dir>0?"  →":"  ←"),"bold");
                Live(button,()=>$"{Game.Waiting(town,dir)} waiting     {ArrivalLabel(town,dir)}","mini teal");
            }
            for(int i=0;i<map.towns.Length;i++)
            {
                if(i>0) Departure(i,-1);
                if(i<map.towns.Length-1) Departure(i,1);
            }
            Section("Fleet");
            Note("Each coach has 12 seats. Two are included. Additional buses cost €295 a day. Each passenger pays €8 on arrival.");
            foreach(var bus in s.road)
            {
                if(!bus.Bus) continue;
                var b=Act("",()=>Track(Watch.Bus,bus.id),"row spread");
                Label(b,"Bus "+(bus.id+1),"bold");
                Live(b,()=>(bus.id>=s.shuttles?"Last trip":map.towns[Game.NextStop(bus)].name)
                    +"    "+Game.Passengers(bus.id)+" / "+Season.BusSeats,"mini teal");
            }
            Section("Crossings");
            Stat("Snow bridge trips",()=>s.bridgeRides.ToString());
            var crossing=Act("Follow a crossing",()=>
            {
                var p=s.people.Find(x=>x.mode==Activity.Crossing);
                if(p!=null) Follow(p.id);
            });
            reads.Add(()=>crossing.SetEnabled(s.people.Exists(x=>x.mode==Activity.Crossing)));
            for(int i=0;i<map.towns.Length;i++)
            {
                int town=i;
                Act("Go to "+map.towns[i].name,()=>SeeTown(town));
                if(s.bridges[town]==0)
                    Act("Build snow bridge    "+Money(Season.BridgeCost),()=>Done(Game.DevelopBridge(town)),"","bridge-"+i);
                else Note("Snow bridge open");
            }
            Act("Back to village",()=>Open("Village"));
        }
        void ApresSki()
        {
            var g=Game; var s=g.s; var show=s.show;
            Act("Watch the band",()=>Track(Watch.Band),"primary large","band");
            Pair("Stage music",()=>Open("Music"),"Group photo",()=>Finder("apres"));
            Section("Saalbach terraces");
            Note("Book one venue before 15:00 to collect cover charges until 23:00.");
            for(int i=0;i<3;i++)
            {
                int club=i;
                var b=g.clubs[i];
                var portal=Act("",()=>CentreOn(b.at,36,b.yaw-166,27),"row spread");
                Label(portal,b.apres,"bold");
                Live(portal,()=>show.admissions[club]+" visits","mini");
                if(show.host==i)
                    Stat("Cover",()=>show.paid+" paid     "+Money(show.cover));
                if(show.host==-1 && s.tick<7*Season.Hour)
                    Line("Book "+Money(g.PromoFees[i]),Money(g.PromoCover[i])+" / guest",()=>Done(g.Promote(club)),"positive");
            }
            Section("Floodlights");
            Note("Book by 15:00. Up to 16 evening tickets at €34. Keep the route open with at least 55% quality until last lift. Skiing ends at 19:00.");
            if(show.run!=0)
            {
                if(g.Trail(show.run) is Piste run) Act(run.name,()=>Inspect(run.id));
                Stat("Evening passes",()=>show.tickets+" / 16");
                Stat("Net proceeds",()=>Signed(34*show.tickets-Season.LightsFee));
            }
            else if(s.tick<7*Season.Hour)
            {
                foreach(var r in s.runs) if(g.net.active.Contains(r.id))
                    Line(r.name,Money(Season.LightsFee),()=>Done(g.BookLights(r),"No longer available"));
            }
            else Note("Bookings reopen tomorrow.");
            Act("Valley shuttle",()=>Open("Transit"));
        }

        // Redraw the open drawer only when its available actions or list membership change.
        int panelState;
        int StateKey()
        {
            if(IsTracking) return TourKey();
            if(Title || Race!=null || Page==null) return 0;
            var s=Game.s;
            int common=s.day*20+(Game.AfterHours?4:0)+(s.tick>=7*Season.Hour?1:0);
            return common+1000*(Page switch {
                "Transit"=>s.road.Count+100*Game.Revision,
                "Patrol"=>PatrolKey(),
                "Crew"=>s.groomed*12+s.jobs.Count,
                "Weather"=>System.HashCode.Combine(Game.NetworkRevision,s.bulletin,s.incident!=null),
                "Radio"=>System.HashCode.Combine(s.status,s.incident?.phase,s.journal.Count,s.incident?.CanRush),
                "Guests"=>System.HashCode.Combine(s.people.Count,s.people.Count==0?0:s.people[0].id,s.patrol!=null,s.people.Exists(p=>p.board && p.mode==Activity.Ski)),
                "Reviews"=>System.HashCode.Combine(s.laps,s.stays.regulars,s.people.Count),
                "Bookings"=>System.HashCode.Combine(s.visitorId,s.people.Count,s.lessons,Game.Revision),
                "Stories"=>System.HashCode.Combine(s.visitorId,s.people.Count,s.lessons,s.laps,s.tumbles,Game.Revision,s.tick>=6*Season.Hour,s.classFinishes),
                "Career"=>System.HashCode.Combine(Game.Revision,s.career?.style,s.opening,Paused,s.people.Count>0,
                    System.HashCode.Combine(s.laps>=20,s.laps>=80,s.laps>=100,s.laps>=250,Game.Entered,Game.Won),
                    System.HashCode.Combine(s.status,s.incident!=null,Game.Qualified(),Game.CanBid,Game.EntriesClosed)),
                "Calendar"=>System.HashCode.Combine(Game.Entered,Game.Won,Game.s.career?.bid,Game.Qualified(),s.campaign.podium,Game.Fireworks,s.cash>=Game.Fixture.fee,Game.EntriesClosed),
                "Report" or "Goals"=>System.HashCode.Combine(s.goals,Game.Entered,Game.WinterScore),
                "Finance"=>System.HashCode.Combine(s.principal,s.cash<6000),
                "Inspect"=>System.HashCode.Combine(Game.NetworkRevision,s.jobs.Count,Game.Job(Focused)!=null),
                "Play"=>System.HashCode.Combine(Game.NetworkRevision,s.people.Count>0,Game.CurrentTour?.id),
                "Race" or "Free" or "Nightlife"=>Game.NetworkRevision,
                "Tours"=>System.HashCode.Combine(Game.NetworkRevision,Game.CurrentTour?.id,Game.TourReady,
                    s.people.Find(p=>p.tour!=null && !p.tour.player)?.id),
                _=>0
            });
        }
    }
}
