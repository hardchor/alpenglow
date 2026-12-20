using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        string GuestStatus(Visitor p)
        {
            if(p.Reaction(Game.s) is string words) return $"{p.Action}    “{words}”";
            if(p.mode==Activity.Waiting)
            {
                var t=p.trip;
                return $"{map.towns[t.from].name}  ·  {t.rank} ahead  ·  Wait {p.time:0} s  ·  Bus {ArrivalLabel(t.from,t.dir)}";
            }
            if(p.mode==Activity.Bus)
                return $"Bus {p.bus+1} to {map.towns[p.trip.to].name}    {Game.Passengers(p.bus)} / {Season.BusSeats} occupied";
            if(p.mode==Activity.Queue && Game.Chair(p.Leg.lift) is Lift lift)
                return $"{lift.name}    Lane {lift.cable.LaneNumber(p.lane)}    {p.time:0} s in line    {lift.waiting} waiting";
            return $"{p.Action}     {p.speed*3.6f:0} km/h     {p.laps} laps     {p.mood}% happy";
        }
        string CoachStatus()
        {
            foreach(var bus in Game.s.road)
                if(bus.id==watchId)
                {
                    var stop=map.towns[Game.NextStop(bus)].name;
                    var route=bus.hold>0?"At "+stop:"Next  "+stop;
                    return $"{route}    {Game.Passengers(watchId)} / {Season.BusSeats} occupied";
                }
            return "Service ended";
        }
        string PlatformStatus(Lift l)
        {
            if(l==null) return "Service ended";
            if(!l.Open) return "Closed";
            if(summit) return $"{l.cable.seats} seats    {l.Speed:0.0} m/s    {l.boardedToday} boarded today";
            string reader=!l.spinning?"Stopped":Game.Boarding(l)?"Boarding":$"Next departure   {l.NextChair:0.0} s";
            return $"{reader}    {l.waiting} waiting    Longest   {l.longest:0} s";
        }
        void FollowPanel()
        {
            var bar=Box(Box(Root,"lower"),"tray row dark capture");
            var bio=Box(bar);
            void Control(string title,System.Action action,string css="")
            {
                Gap(bar); Button(bar,title,action,"invert "+css);
            }
            if(Following is Visitor p)
            {
                Label(bio,p.name+"    /    "+(p.Instructor?"Instructor":p.school!=0?"Ski class":p.Ability)+"    /    "+p.Gear,"bold mint");
                Live(bio,()=>GuestStatus(p),"light");
                RiderCard(p);
                FollowFavourite(bar,p);
                if(Manual && (p.tour==null || p.mode==Activity.Ski)) SkiPads();
                Gap(bar);
                var take=Button(bar,"",ControlSkier,"invert"+(Manual?" chosen":""));
                reads.Add(()=>take.text=Manual?"Autopilot":p.mode==Activity.Ski?"Take control":"Ski next run");
                if(p.tour==null) Control("Next",()=>Follow());
                else Control("Tours",()=>Open("Tours"));
            }
            else if(watch==Watch.Incident && Game.s.incident is Incident e)
            {
                string kind=e.avalanche?"Avalanche":"Power supply";
                Label(bio,kind+"    /    "+Game.Get(e.facility).name,"bold mint");
                Live(bio,()=>$"{e.phase}    {TimeToClear(e)}","light");
                Control("Radio",()=>Open("Radio"),"chosen");
            }
            else if((watch==Watch.Terminal || watch==Watch.Queue) && Game.Chair(watchId) is Lift station)
            {
                string end=watch==Watch.Queue?"Loading lanes":summit?"Summit":"Base";
                Label(bio,station.name+"    /    "+end,"bold mint");
                Live(bio,()=>PlatformStatus(station),"light");
                if(watch==Watch.Queue)
                {
                    Control("Turnaround",()=>StationView(station.id));
                    Control("Guests",()=>Open("Guests"));
                }
                else
                {
                    Control(summit?"Base":"Summit",()=>StationView(station.id,!summit));
                    Control("Queue",()=>StationView(station.id,queue:true));
                }
                Control("Ride",()=>Track(Watch.Lift,station.id));
                Control("Inspect",()=>Inspect(station.id));
            }
            else
            {
                Label(bio,watch switch {
                    Watch.Band=>"Live in Saalbach",Watch.Balloon=>"Balloon flight", Watch.Bus=>"Valley shuttle "+(watchId+1),
                    Watch.Crew=>"AG 660    /    "+Game.Trail(watchId)?.name,Watch.Patrol=>"Mountain rescue",
                    Watch.Fox=>"Red fox",Watch.Lift=>Game.Chair(watchId)?.name, _=>"Glemmtal"
                },"bold mint");
                Live(bio,()=>watch switch {
                    Watch.Crew=>Game.Job(watchId) is WorkOrder j?
                        Driving?$"{j.Activity}    {j.driven:0.0} m    {j.Progress:P0}":
                        $"{j.Activity}    {j.pass+1}/{j.Count}    {j.Progress:P0}":"Shift complete",
                    Watch.Bus=>CoachStatus(),
                    Watch.Band=>Game.s.tick>=Season.LastDance?"Back at 08:00":TrackTitle+"    /    Until 23:00",
                    Watch.Lift=>Game.Chair(watchId)?.spec.name,
                    Watch.Patrol=>Game.PatrolStatus+"    "+Game.Patient?.name,
                    _=>"Drag to orbit    Scroll to zoom"
                },"light");
                if(watch==Watch.Lift) Control("Turnaround",()=>StationView(watchId));
                if(watch==Watch.Band) Control("Après-ski",()=>Open("Nightlife"));
                if(watch==Watch.Patrol) Control("Patrol",()=>Open("Patrol"));
                if(watch==Watch.Crew)
                {
                    if(Game.AfterHours) Control(Driving?"Hand back":"Drive",ControlSkier,Driving?"chosen":"");
                    if(Driving) SkiPads();
                    else Control("Crew",()=>Open("Crew"));
                }
                if(watch==Watch.Bus) Control("Transit",()=>Open("Transit"));
                if(watch==Watch.Balloon) Control("Next",()=>Track(Watch.Balloon,(watchId+1)%3));
            }
            Control("Photo",()=>CameraKey());
            Control("Exit",()=>Open(null));
        }

        bool wasPaused;
        bool raceBoard;
        int racingRun;
        void Courses()
        {
            var s=Game.s;
            var options=new System.Collections.Generic.List<Course>();
            foreach(var run in s.runs)
                if(Game.SurveyCourse(run) is Course candidate) options.Add(candidate);
            if(options.Count==0)
            {
                Note("A course needs a connected, open piste with at least 94 m of downhill skiing.");
                Act("Build a circuit",()=>ShowPlans(),"primary");
                return;
            }
            var course=options.Find(c=>c.run.id==racingRun)??options.Find(c=>c.run.id==s.show.run)??options[0];
            var r=course.run;
            racingRun=r.id;
            Label(body,r.name,"condensed drawer-title");
            Stat($"{course.leg.end-course.leg.start:0} m  /  {course.drop:0} m drop",course.gates.Count+" gates");
            Note("The resort pauses while you race. Each missed gate costs 3 seconds.");
            var kit=Box(body,"row smallbar");
            Button(kit,"Skis",()=>{raceBoard=false; needsHud=true;},"compact grow"+(raceBoard?"":" chosen"),"ski-kit");
            Gap(kit);
            Button(kit,"Snowboard",()=>{raceBoard=true; needsHud=true;},"compact grow"+(raceBoard?" chosen":""),"board-kit");
            if(Game.RivalFor(course,raceBoard) is RaceRecord rival)
                Stat("Invited ghost",$"{rival.score:0.00} s","teal");
            if(Game.RecordFor(course,raceBoard) is RaceRecord best)
                Stat("Personal best",$"{Course.Tier(best.medal)}   {best.score:0.00} s","teal");

            Act("Start in daylight",()=>StartRace(r,raceBoard),"primary large","race-"+r.id);
            if(s.show.run==r.id)
                Act("Start under lights",()=>StartRace(r,raceBoard,true),"positive large","night-"+r.id);
            else if(s.show.run>0 && Game.Trail(s.show.run) is Piste lit)
                Line("Floodlights",lit.name,()=>SelectCourse(lit));
            else if(s.tick<7*Season.Hour)
            {
                Line("Hire lights for tonight",Money(Season.LightsFee),()=>Done(Game.BookLights(r),
                    "Run must be open, before 15:00, with €310 available"),"","hire-"+r.id);
                Note("Hire by 15:00. Up to 16 evening guests pay €34 each if quality stays at 55% or better.");
            }
            else Note("Floodlight bookings reopen tomorrow.");

            Section("Medal times");
            for(int tier=3;tier>=1;tier--)
                Stat(Course.Tier(tier)+"   /   "+course.needed[tier]+" gates",$"{course.limits[tier]:0.00} s");
            if(options.Count>1)
            {
                Section("Change course");
                foreach(var option in options)
                    Line(option.run.name,option.run.id==s.show.run?"Floodlit":option.gates.Count+" gates",
                        ()=>SelectCourse(option.run),option==course?"chosen":"","course-"+option.run.id);
            }
            Section("Resort sponsorship");
            Stat("This week",Money(s.sponsorWeek==s.week?s.sponsored:0)+" / €1,650");
            Note("Bronze earns €450, silver €975 and gold €1,650. Only the improvement pays. A medal under lights earns an extra €650 once per week.");
        }
        void SelectCourse(Piste run)
        {
            if(Game.SurveyCourse(run)==null) { Notify("This course is temporarily closed"); return; }
            racingRun=run.id;
            Frame(run.path,false,true);
            if(scroll!=null) scroll.scrollOffset=Vector2.zero;
            needsHud=true;
        }

        public void StartRace(Piste run,bool board=false,bool night=false)
        {
            var race=Game.Race(run,board,night);
            if(race==null) { Notify("No clear course on this piste"); return; }
            if(Race==null) wasPaused=Paused;
            raceBoard=board; racingRun=run.id;
            Unfollow(); Open("RaceLive");
            Race=race; followYaw=0; followRange=9.6f; followPitch=17;
            Paused=false; snapView=true; replay=-1; fastDay=0; pending=0;
            needsHud=true;
        }
        public void EndRace()
        {
            if(Race==null) return;
            var run=Race.course.run;
            bool free=Race.free;
            if(free) { ResetSkiCamera(); ResetSkiSession(); }
            if(peaks!=null) { LeavePeaks(); run=Game.Trail(freeRun); }
            Race=null; replay=-1; pending=0; Paused=wasPaused;
            Frame(run.path,false,true);
            Open(free?"Free":"Race");
        }
        void RaceHud()
        {
            if(Race.free) { FreeHud(); return; }
            var race=Race;
            void Retry() => StartRace(race.course.run,race.rider.board,race.night);
            if(race.finished && replay<0)
            {
                var panel=Box(Box(Root,"overlay center"),"dialog capture");
                body=panel;
                Label(panel,race.course.run.name.ToUpperInvariant()+"     /     "+race.rider.Gear.ToUpperInvariant(),"teal eyebrow");
                Label(panel,race.timeout?"Time up":Course.Tier(race.result.medal)+"   "+race.Score.ToString("0.00")+" s","condensed huge");
                if(!race.timeout)
                {
                    Stat("Gates",$"{race.hits} / {race.Gates}");
                    Stat("Raw  /  Penalty",$"{race.Elapsed:0.00} s   /   +{race.penalty} s");
                    Stat("Top speed",$"{race.peak*3.6f:0} km/h");
                    if(race.rival!=null)
                        Stat(race.Score<race.rival.score?"Beat the ghost":"Invited ghost",$"{race.rival.score:0.00} s","teal");
                    if(race.prior!=null) Stat("Previous best",$"{race.prior.score:0.00} s");
                    if(race.improved) Note("New personal best");
                    if(race.award>0) Stat("Sponsor bonus",Signed(race.award),"teal");
                    Act("Watch replay",()=>{replay=0; Paused=false; snapView=needsHud=true;});
                }
                Pair("Return to resort",EndRace,"Race again",Retry,"primary");
                return;
            }
            var top=Box(Root,"header row");
            top.style.alignItems=Align.FlexStart;
            var clock=Box(top,"tray dark capture");
            Label(clock,race.course.run.name.ToUpperInvariant()+"    /    "+(replay>=0?"REPLAY":race.rider.Gear.ToUpperInvariant()),"eyebrow mint");
            raceReadout=Label(clock,"","clock condensed");
            raceReadout.name="race-time";
            if(replay<0) Live(clock,()=>$"{race.rider.speed*3.6f:0} km/h    +{race.penalty} s    Gold {race.course.limits[3]:0.00} s","bold");
            var tools=Box(top,"tray row dark capture");
            var pause=Button(tools,"Pause",Pause,"invert","race-pause");
            reads.Add(()=>pause.text=Paused?"Resume":"Pause");
            Gap(tools); Button(tools,"Retry",Retry,"invert","race-retry");
            Gap(tools); Button(tools,"Exit",EndRace,"invert","race-exit");
            var centreLayer=Box(Root,"overlay center");
            var flash=Live(centreLayer,()=>Paused?"Paused":replay>=0?"":race.count>0?CeilToInt(race.count/30f).ToString():
                race.Elapsed<race.flashUntil?race.flash+(race.Opponent!=null && race.next>0?$"    {race.delta:+0.00;-0.00;0.00} s":""):"","tray dark condensed");
            flash.style.fontSize=32; flash.style.marginBottom=280;
            reads.Add(()=>flash.style.display=string.IsNullOrEmpty(flash.text)?DisplayStyle.None:DisplayStyle.Flex);
            if(replay<0)
            {
                SkiPads();
                gateTag=Label(Root,"","bold race-gate");
                gateTag.name="gate-target";
            }
        }
    }
}
