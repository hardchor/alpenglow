using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void Forecasts()
        {
            var g=Game; var s=g.s;
            Section($"{Season.Chapter(g.ForecastDay)}    /    Day {g.ForecastDay}");
            Live(body,()=>g.Weather.name+"    "+g.Temperature+"°C","big bold");
            Stat("Valley snow",()=>$"{s.naturalSnow:0.0} cm");
            Stat("Snowfall / thaw",()=>$"{g.NaturalRate:+0.0;-0.0;0.0} cm/h");
            Stat("Valley cannons",()=>g.GunRate>0?$"{g.GunRate} cm/h":"Too warm");
            Stat("Ridge wind",()=>$"{g.Wind} km/h");
            Stat("Grid load  /  Limit",()=>$"{g.Strain}   /   {g.GridLimit}");
            foreach(var l in s.lifts)
                if(l.windHold && !l.closed && !l.blocked)
                    Act(l.name+"    Wind hold",()=>Inspect(l.id),"danger","hold-"+l.id);
            if(s.incident!=null) Act("Respond on the radio",()=>Open("Radio"),"primary");
            Section("Five days    /    Valley highs");
            for(int i=0;i<5;i++)
            {
                int day=g.ForecastDay+i;
                var w=g.Outlook(i);
                Stat("Day "+day+"    "+w.name,w.peak,"teal");
                Label(body,w.detail,"mini");
                if(i==0 && s.bulletin==day) continue;
                Live(body,()=>g.WeatherEvent(day) switch {
                    Season.WarningType.Avalanche=>"Avalanche risk",
                    Season.WarningType.Outage=>"Power cut possible",
                    _=>""
                },"mini red");
            }
            Note("Sunny slopes thaw faster. Check a lift for its wind limit. Cannons can still work higher up when the valley is too warm.");
            if(s.runs.Count>0) Section("Surface   /   Minimum depth");
            foreach(var r in s.runs)
            {
                var b=Act("",()=>Inspect(r.id),"row spread");
                Label(b,r.name);
                Live(b,()=>$"{r.quality:0}%     {Depth(r.minimum)} cm","bold");
            }
            Pair("Cannons",()=>AllSites("cannon"),"Grooming",()=>Open("Crew"));
        }
        string TimeToClear(Incident e) => e.phase=="Clearing"
            ? Game.Remaining(Game.Trail(e.facility))+" left" : e.Seconds+"s";
        void Bulletin()
        {
            var g=Game; var s=g.s;
            if(s.incident is Incident e)
            {
                var f=g.Get(e.facility);
                Label(body,e.avalanche?"Avalanche":"Power supply","bold big red");
                Stat(e.phase,()=>TimeToClear(e));
                Act(e.avalanche?"Watch the slope":"Watch the station",()=>WatchIncident(e),"positive","watch-incident");
                Act("Find "+f.name,()=>Inspect(f.id));
                if(e.phase=="Warning")
                {
                    Note(e.avalanche?"Patrol can secure the piste. A planned closure avoids a slide but delays reopening.":
                        "A generator keeps the line running. A planned shutdown avoids an outage.");
                    Act((e.avalanche?"Send patrol":"Buy backup power")+"    €880",()=>Done(g.Respond("protect")),"primary");
                    Act("Plan a shutdown",()=>Done(g.Respond("close")));
                }
                else if(e.CanRush)
                    Act("Call emergency crew   €1,450",()=>Done(g.Respond("rush")),"primary","rush-repair");
            }
            else if(s.status=="Offer")
            {
                Live(body,()=>"Accept one invitation    "+CeilToInt((Season.SignBy-s.tick)*Season.Dt)+" s","bold teal");
                foreach(var id in g.Offers)
                {
                    var job=g.Event(id);
                    Section(job.name);
                    Note(job.text);
                    Stat($"{job.target} {job.title}",Money(job.prize));
                    Act("Accept    "+Money(job.fee),()=>Done(g.SignDeal(id),"Invitation unavailable"),"primary","invite-"+id);
                }
            }
            else if(g.Event(s.contract) is Deal current)
            {
                Label(body,current.name,"big bold");
                Stat("Status",()=>s.status);
                Stat(current.title,()=>$"{g.EventScore} / {current.target}");
                Meter(()=>g.EventScore/(float)current.target);
                Note(current.text);
                Stat("Prize",Money(current.prize));
            }
            else Note(s.status=="Expired"?"The invitation window has closed.":"Watch for invitations and warnings after the lifts open.");
            Section("Season");
            Stat("Contracts won",()=>s.won.ToString());
            Stat("Missed",()=>s.lost.ToString());
            Stat("Incidents prevented",()=>s.prevented.ToString());
            Stat("Slides",()=>s.slides.ToString());
            if(s.journal.Count>0) Section("Latest calls");
            foreach(string message in s.journal) Label(body,message,"block mini");
        }
        void Guests()
        {
            var g=Game; var s=g.s;
            Stat("Guests on site",()=>$"{s.people.Count} / {g.Capacity}");
            Stat("Demand",()=>$"{g.Demand:P0}");
            Stat("In line",()=>g.LiftQueueCount.ToString());
            Stat("Day passes",()=>s.dayGuests.ToString());
            Stat("Celebrations",()=>s.smiles.ToString());
            Stat("Lessons to date",()=>s.lessons.ToString());
            Stat("Falls  /  Rescues",()=>$"{s.tumbles} / {s.rescues}");
            Act("Bookings & winter staff",()=>Open("Bookings"),"positive","bookings");
            Act("Ski patrol",()=>Open("Patrol"),"","patrol");
            Pair("Day passes",()=>Open("Finance"),"Guest book",()=>Open("Reviews"));
            Act("Favourites & ski school",()=>Browse(()=>Journal()),"","to-Stories");
            Act("Follow a skier",()=>Follow(),"positive");
            if(s.people.Exists(p=>p.board && p.mode==Activity.Ski))
                Act("Follow a snowboarder",()=>{
                    var board=s.people.Find(p=>p.board && p.mode==Activity.Ski);
                    if(board!=null) Follow(board.id); else Notify("Waiting for the next snowboarder");
                },"","follow-board");
            if(s.lifts.Count>0) Section("Lift queues");
            foreach(var lift in s.lifts)
            {
                var button=Act("",()=>StationView(lift.id,queue:true),"spread row","queue-"+lift.id);
                Label(button,lift.name,"bold");
                Live(button,()=>!lift.Open?"Closed":lift.waiting==0?"Watch queue":$"{lift.waiting} in line   {lift.longest:0} s","mini teal");
            }
            Section("People");
            if(s.people.Count==0) { Note("Open a circuit to bring guests to the valley."); return; }
            int perPage=12;
            peoplePage=Clamp(peoplePage,0,(s.people.Count-1)/perPage);
            if(s.people.Count>perPage)
            {
                int pages=CeilToInt(s.people.Count/(float)perPage);
                Pair("Previous",()=>{ peoplePage=(peoplePage+pages-1)%pages; needsHud=true; },
                    $"More   {peoplePage+1} / {pages}",()=>{ peoplePage=(peoplePage+1)%pages; needsHud=true; });
            }
            for(int i=peoplePage*perPage;i<Min(s.people.Count,(peoplePage+1)*perPage);i++)
            {
                var p=s.people[i];
                var b=Act("",()=>Follow(p.id),"spread row");
                Label(b,p.name);
                Live(b,()=>p.Action,"mini");
            }
        }
        int peoplePage;
        void Reviews()
        {
            var s=Game.s;
            Stat("Reputation",()=>$"{s.reputation:0}%","teal");
            Stat("Meals today",()=>s.dayMeals.ToString());
            Act("Bookings & winter staff",()=>Open("Bookings"),"","bookings");
            if(s.reviews.Count==0) { Note("Guests leave feedback after a descent."); return; }
            var complaints=new System.Collections.Generic.Dictionary<string,int>();
            foreach(var r in s.reviews)
                complaints[r.cause]=complaints.GetValueOrDefault(r.cause)+1;
            Section("Last "+s.reviews.Count+" reviews");
            foreach(var item in complaints) Stat(item.Key,item.Value.ToString());
            Section("Guest notes");
            for(int i=0;i<Min(16,s.reviews.Count);i++)
            {
                var r=s.reviews[i];
                var card=Box(body,"block");
                var row=Row(card);
                Label(row,r.name,"bold");
                Label(row,r.mood+"%","bold "+(r.mood<65?"red":"teal"));
                Label(card,r.cause+"    /    "+r.piste,"story");
                Label(card,$"Day {r.day}    {r.clock}    Queue {r.queue}s    Bus {r.wait}s","mini");
                if(r.invited) Label(card,"I’m bringing a friend tomorrow.","mini teal");
                if(ReviewedBy(r) is Visitor visitor)
                    Button(card,"Follow "+visitor.name,()=>Follow(visitor.id),"compact chosen");
                else if(Game.Trail(r.run)!=null)
                    Button(card,"Show piste",()=>Inspect(r.run),"compact chosen");
            }
        }
        void RecallButton(WorkOrder job)
        {
            var recall=Act("Recall crew",()=>Done(Game.Recall(job),"The crew is moving again"));
            reads.Add(()=>recall.style.display=Game.CanRecall(job)?DisplayStyle.Flex:DisplayStyle.None);
        }
        void PatrolPanel()
        {
            var g=Game; var s=g.s;
            Stat("Slope ambulance",()=>g.PatrolStatus,"teal");
            int waiting=0;
            foreach(var p in s.people) if(p.mode==Activity.Stranded) waiting++;
            Stat("Awaiting help",waiting.ToString());
            if(s.patrol!=null) Act("Follow patrol",()=>Track(Watch.Patrol),"primary","watch-patrol");
            foreach(var p in s.people)
            {
                if(p.mode!=Activity.Stranded && p.mode!=Activity.Rescue) continue;
                var b=Act("",()=>Follow(p.id),"spread row","patient-"+p.id);
                Label(b,p.name,"bold");
                Live(b,()=>p.mode==Activity.Rescue?"On board":p.injured?"Injured":"Pickup","mini teal");
            }
            Note("Patrol takes injuries first. Guests who can’t find a way home can also call for a pickup.");
            Section("Since opening");
            Stat("Collisions",()=>(s.tumbles-s.slips).ToString());
            Stat("Lost an edge",()=>s.slips.ToString());
            Stat("Injured riders brought home",()=>s.evacuations.ToString());
            Stat("Other pickups",()=>s.pickups.ToString());
            if(s.crashDay>0)
            {
                Section("Last collision");
                Stat("Day "+s.crashDay,s.crashSite);
                Stat("Closing speed",s.crashSpeed+" km/h");
                Stat("Response",s.severeCrash?"Patrol called":"Self-recovery");
            }
            Act("Back to crew",()=>Open("Crew"));
        }
        int PatrolKey()
        {
            var s=Game.s;
            int state=System.HashCode.Combine(s.tumbles,s.patrol?.person,s.patrol?.phase);
            foreach(var p in s.people)
                if(p.mode==Activity.Stranded || p.mode==Activity.Rescue)
                    state=System.HashCode.Combine(state,p.id,p.mode);
            return state;
        }
        void Fleet()
        {
            var s=Game.s;
            Tabs("crew",crewTab,i=>crewTab=i,"Fleet","Pistes");
            if(crewTab==0)
            {
                var patrol=Act("",()=>Open("Patrol"),"spread row","patrol");
                Label(patrol,"Ski patrol","bold");
                Live(patrol,()=>Game.PatrolStatus,"mini teal");
                Stat("Crews at work",()=>$"{Game.Busy}  /  {Game.Teams}","teal");
                Steps("AG 660 fleet",()=>s.fleet.ToString(),()=>{
                    if(s.fleet>Game.Busy) Ask("Sell a snowcat?","Receive €4,620. The operator stays on staff.",()=>Done(Game.AdjustFleet(-1)));
                    else Notify("No idle machines");
                },()=>Done(Game.AdjustFleet(1),s.fleet>=8?"Fleet is full":null));
                Steps("Operators",()=>s.crew.ToString(),()=>Done(Game.Staff(-1),"No idle staff"),()=>Done(Game.Staff(1),"Fully staffed"));
                Note("One AG 660 costs €8,400. Daily costs are €395 per machine plus €365 per operator.");
                Section("Dispatch");
                void Policy(DispatchMode policy,string title,string hint)
                {
                    bool on=policy==s.policy;
                    Act(title,()=>{s.policy=policy; Changed();},on?"chosen":"");
                    if(on) Note(hint);
                }
                Policy(DispatchMode.Night,"Night shift","Groom after last lift. Priority pistes go first.");
                Policy(DispatchMode.Automatic,"Automatic","Send crews during the day below 72% quality, or 86% on priority runs.");
                Policy(DispatchMode.KeepOpen,"Keep a circuit open","Day crews wait if the job would close the last route.");
                Policy(DispatchMode.Manual,"Manual","Choose assignments in Pistes.");
            }
            else
            {
                if(s.runs.Count==0) Act("Choose a lift plan",()=>ChoosePlan(Selected),"primary");
                else Note("Select a piste for its grooming controls.");
                foreach(var r in s.runs)
                {
                    var entry=Act("",()=>Browse(()=>{ Inspect(r.id); pisteTab=1; }),
                        "row menu-link","groom-"+r.id);
                    Label(entry,r.name,"bold grow");
                    Live(entry,()=>$"{r.quality:0}%    {r.minimum:0} cm","mini mint");
                    Art(entry,"i-next","chevron");
                    if(Game.Job(r.id)!=null) AssignmentControls(r);
                }
            }
            if(Game.AfterHours) Act("Run until morning",Morning,"primary");
        }
        void AssignmentControls(Piste r)
        {
            var job=Game.Job(r.id);
            if(job!=null)
            {
                Live(body,()=>$"{job.Activity}    {Min(job.Count,job.pass+1)} / {job.Count}","mini teal");
                Meter(()=>job.pass<job.Count?job.Progress:1);
                Act("Watch snowcat",()=>Track(Watch.Crew,r.id),"positive","watch-"+r.id);
                if(Game.AfterHours)
                    Act("Drive the AG 660",()=>{ Track(Watch.Crew,r.id); ControlSkier(); },"","drive-"+r.id);
                else Note("Take the controls after 17:00.");
                RecallButton(job);
            }
            else
            {
                float seconds=Season.ShiftSeconds(r);
                Note($"{Season.Passes(r)} passes    About {CeilToInt(seconds/60)} min");
                Pair(r.priority?"Priority on":"Set priority",()=>{r.priority=!r.priority; Changed();},
                    "Dispatch",()=>Done(Game.Request(r)),"positive");
            }
        }
    }
}
