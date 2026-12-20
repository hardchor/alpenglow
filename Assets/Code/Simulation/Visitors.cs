using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public enum Activity
    {
        Approach, Crossing, Waiting, Bus, Queue, Lift, Unload, Ski, Fall, Stranded, Rescue,
        Visit, Break, Rejoin, ToParty, Party, Rest, Leave, Home
    }

    public enum RackStep { None, Stow, ToFloor, ToRack, Collect, StepAway }

    [Serializable]
    public sealed class Visitor
    {
        public int id, skill, home, jacket, limit, mood=88, passPrice, laps, lastRun, lastLift, evening;
        public string name;
        public long assistUntil,steadyUntil,reactUntil;
        public string reaction;
        public string Reaction(ResortData s) => reactUntil>s.elapsed?reaction:null;
        public int profile,group,arrived,visits,lessons,favorite,hotel,reservedDay,meet;
        public GuestKind segment;
        public bool bring,Instructor;
        public int school;
        public Activity mode;
        public bool board, onSnow, trained, rented, sore, extra, assisted, injured;
        public Vector2 pos, heading=Vector2.up, checkpoint;
        public float time, pace, speed, metres, bank, turn, tuck, push, phase, side, braking, nextMark;
        public Jump jump;
        [NonSerialized] public Technique technique;
        [NonSerialized] public float skid,plume;

        internal void CheckStop(bool brake,float speed,float dt)
        {
            skid=MoveTowards(skid,brake?1:0,dt*(brake?3.5f:4));
            plume=Max(MoveTowards(plume,0,dt*1.72f),brake?skid*Clamp01(speed/9):0);
        }

        [NonSerialized] public Jump lastJump;
        [NonSerialized] public SkiTrail trail;
        public float delay, wait, rideWait, slide, recovery, propulsion, stall, progress;
        public int step, ticket, lane, seat, seatCode, service, quote, menu, plaza, meal, mealMood;
        public int party=-1, partied, bus=-1, coachSeat, tried, denied, restDay;
        public RackStep rack;
        public float rackTime;
        public bool Dancing => mode==Activity.Party && rack==RackStep.None;
        public bool Parked => Dancing || rack is RackStep.ToFloor or RackStep.ToRack;
        public bool Handling => rack is RackStep.Stow or RackStep.Collect;
        [NonSerialized] public float walked;
        public float line, resume;
        public bool loading, nightOut, returning, homebound;
        public Vector2 platform;
        public Vector2 stroll,look;
        public float stay,nextWalk;
        public bool doorstep,indoors,hasWalk;
        public Leg[] plan=Array.Empty<Leg>();
        public Transfer trip;
        public TourRide tour;
        [NonSerialized] public List<Vector2> detour;
        [NonSerialized] public Vector2 lastPos,lastHeading;
        [NonSerialized] public float lastBank;
        public float Wedge => board || skill!=0?0:Clamp01((trained?.08f:id%4==0?.17f:.55f)
            +.41f*braking+.32f*SmoothStep(0,1,(6-speed)/3));
        [NonSerialized] public Activity lastMode;
        [NonSerialized] public bool previous;
        [NonSerialized] public int waypoint;
        [NonSerialized] public Vector2 target;
        [NonSerialized] public Vector2? landing;
        public Leg Leg => step<plan.Length?plan[step]:default;
        public bool PhysicallyHere => !indoors && mode!=Activity.Bus && mode!=Activity.Lift && mode!=Activity.Rescue && mode!=Activity.Home;
        public bool Skiing => mode==Activity.Ski || mode==Activity.Fall;
        public bool Needs(int id)
        {
            for(int i=step;i<plan.Length;i++) if(plan[i].Id==id) return true;
            return false;
        }
        public string Ability => skill==0 ? "Beginner" : skill==1 ? "Intermediate" : "Expert";
        public string Gear => board?"Snowboard":"Skis";
        public string Action => mode switch {
            Activity.Approach => "Going to the lift", Activity.Queue => loading?"Boarding":"In line",
            Activity.Lift => "On the lift", Activity.Unload => "Unloading", Activity.Ski => "Skiing",
            Activity.Fall => "Getting up", Activity.Stranded => injured?"Injured    Awaiting patrol":"Waiting for a pickup", Activity.Rescue => "On the rescue sled",
            Activity.Crossing => trip?.ski==true?"On the snow bridge":"Changing banks",
            Activity.Waiting => "At the bus stop", Activity.Bus => "On the ski bus",
            Activity.Visit => "Off for a break", Activity.Break => "Taking a break", Activity.Rest => indoors?"Warming up inside":hasWalk && stay<=0?"Village walk":"Waiting for a route",
            Activity.Rejoin => "Back to the piste",Activity.ToParty => "Going dancing",Activity.Party => "Après-ski",
            _=>"Heading home"
        };
        public void Enter(Activity state)
        {
            if(mode==Activity.Rest)
            {
                indoors=doorstep=hasWalk=false;
                stay=nextWalk=0;
            }
            rack=RackStep.None; rackTime=0;
            jump=lastJump=default;
            trail?.Clear();
            mode=state; time=stall=0; checkpoint=pos; progress=metres;
            detour=null; waypoint=0; landing=null;
            if(state!=Activity.Queue) loading=false;
        }
    }

    public readonly struct Control
    {
        public readonly int id;
        public readonly float turn;
        public readonly bool tuck,brake,skate;
        public Control(int id,float turn,bool tuck,bool brake,bool skate=false)
        {
            this.id=id; this.turn=turn; this.tuck=tuck; this.brake=brake; this.skate=skate;
        }
    }

    public sealed partial class ResortData
    {
        public int visitorId, tickets, streak, journeys, riders, services, sales, busRides;
        public List<Visitor> people=new();
    }

    public sealed partial class Season
    {
        readonly string[] names={"Mia","Jakob","Noah","Lara","Anna","Jonas","Ida","Ben","Simon","Emil","Anja","Gabi",
            "Liv","Ina","Bjørn","Paul","Josh","Finn","Leo","Clara","Theo","Emilia","Hannes","Luisa","Sepp","Sofia","Jana",
            "Lukas","Alex","Nina","Eva","Maja","Max","Ava","Lea","Oskar","Toni","Kai","Pia","Linus","Sven","Michi"};
        public int Capacity => Min(220,32+net.active.Count*11+Count("lodge")*15);
        public float Demand => Competition*DemandFactor*Weather.demand*s.reputation/90*Clamp((106-s.fare)/54f,.12f,1.55f);
        public Visitor Person(int id)
        {
            foreach(var p in s.people) if(p.id==id) return p;
            return null;
        }
        public Visitor Spawn(int skill=-1,Journey preference=null,bool invited=false)
            => Admit(skill,preference,invited,null);
        Visitor Admit(int skill,Journey preference,bool invited,bool? board,int school=0,int teacher=0)
        {
            bool player=board.HasValue;
            if(net.trips.Count==0 || s.people.Count>=(player || preference!=null || invited?220:Capacity)) return null;
            bool special=preference!=null;
            var p=new Visitor{id=++s.visitorId, skill=skill>=0?skill:Random01()<.38f?0:Random01()<.71f?1:2,
                name=names[(int)(Random01()*names.Length)]+" "+(char)('A'+(int)(Random01()*26))+".",
                pace=.83f+.31f*Random01(),jacket=(int)(Random01()*12),limit=2+(int)(Random01()*3),
                evening=special?s.day:0,passPrice=special?34:s.fare};
            p.profile=p.id; p.visits=1;
            p.board=p.id%9==4;
            p.phase=p.id*2.35f%(PI*2);
            if(Hosting("school") && skill<0 && Random01()<.45f) p.skill=0;
            bool ordinary=!invited && !special && skill<0;
            if(player)
            {
                p.name="You"; p.passPrice=0; p.board=board.Value; p.arrived=s.day;
            }
            Vector2? preferred=player?null:Welcome(p,ordinary);
            if(school!=0)
            {
                p.school=school; p.Instructor=teacher==0;
                p.evening=0; p.passPrice=p.Instructor?0:s.fare;
                p.group=p.Instructor?p.id:teacher;
                p.board=false; p.segment=GuestKind.Family;
                if(p.Instructor) { p.name="Leni"; p.jacket=0; }
            }
            if(ordinary || player) preference=JoinTour(p,player);
            if(preference!=null) preferred=Chair(preference.First).bottom;
            var start=preferred??Chair(net.trips[(int)(Random01()*net.trips.Count)].First).bottom;
            int town=map.District(start.x);
            float roll=preferred.HasValue?1:Random01();
            if(roll<(Hosting("tour")?.66f:.18f)) town+=town==0?1:town==3?-1:Random01()<.5f?-1:1;
            int side=map.Bank(start)*(roll<.42f?-1:1);
            p.pos=map.Beside(map.towns[town].x+(Random01()-.5f)*5.5f,side<0?-34:44);
            p.home=town;
            if(school!=0)
            {
                p.home=map.District(start.x);
                p.pos=map.Beside(map.towns[p.home].x+7+(p.id-p.group)*1.6f,map.Bank(start)<0?-34:44);
            }
            s.people.Add(p);
            if(!player && !p.Instructor)
            {
                s.guests++; s.dayGuests++;
                s.books.passes+=p.passPrice;
                s.cash+=p.passPrice;
            }
            PlanTrip(p,preference);
            return p;
        }

        Journey ChooseTrip(Visitor p)
        {
            Journey winner=null;
            float best=float.NegativeInfinity;
            foreach(var trip in net.trips)
            {
                var l=Chair(trip.First);
                float skill=p.skill+(p.trained?.55f:0);
                float quality=100;
                foreach(var e in trip.legs) if(e.run>0) quality=Min(quality,Trail(e.run).quality);
                float w=2.2f-Abs(trip.skill-skill)*.81f-Max(0,trip.skill-skill)*1.3f+
                    Min(trip.distance/300,.9f)+quality*.014f-Min(2.15f,Dist(p.pos,l.bottom)/312)
                    -l.waiting*.29f/l.cable.seats-(p.lastRun==trip.Last?.81f:0)+2.5f*Random01();
                w+=p.segment switch {
                    GuestKind.Enthusiast=>trip.distance/370+(trip.skill==2?.35f:0),
                    GuestKind.Family when trip.skill==0=>1.2f,
                    GuestKind.Luxury when l.type=="gondola"=>1.25f,
                    GuestKind.Day=>-l.waiting*.08f,
                    _=>0
                };
                if(p.onSnow && map.Bank(p.pos)!=map.Bank(l.bottom) && Hosting("circuit")) w+=1.75f;
                if(p.mode==Activity.Queue && p.Leg.lift==l.id) w+=25;
                if(w>best) { winner=trip; best=w; }
            }
            return winner;
        }
        void PlanTrip(Visitor p,Journey preference=null)
        {
            if(p.trip!=null) return;
            if(AfterHours)
            {
                if(p.evening!=s.day || p.laps>=p.limit || NightTrip==null) { Apres(p); return; }
                preference=NightTrip;
            }
            if(p.tour!=null && preference==null)
            {
                if(p.step==0) preference=RouteFor(p.tour.Current);
                if(preference==null)
                {
                    bool player=p.tour.player;
                    EndTour(p,"Connection closed");
                    if(player) { p.plan=Array.Empty<Leg>(); p.step=0; GoHome(p); return; }
                }
            }
            var choice=preference??Together(p)??ChooseTrip(p);
            bool retain=choice!=null && p.mode==Activity.Queue && p.Leg.lift==choice.First;
            p.plan=choice?.legs??Array.Empty<Leg>();
            p.step=0;
            if(retain) return;
            p.wait=p.delay=p.bank=p.tuck=p.speed=0;
            p.tried=0; p.plaza=0; p.returning=false;
            if(choice==null)
            {
                p.Enter(Activity.Rest);
                return;
            }
            Approach(p);
        }
        void Approach(Visitor p)
        {
            var l=Chair(p.Leg.lift);
            if(l==null || !l.Open && p.step==0) { PlanTrip(p); return; }
            p.Enter(Activity.Approach);
            p.lane=-1;
            if(p.step==0) TransferTo(p,l.bottom);
        }
        partial void Reassign()
        {
            foreach(var p in s.people)
            {
                if(p.mode==Activity.Rest) continue;
                if(p.step!=0 || p.mode!=Activity.Queue && p.mode!=Activity.Approach) continue;
                bool valid=true;
                foreach(var e in p.plan) if(!net.active.Contains(e.Id)) { valid=false; break; }
                if(!valid || p.tour!=null && RouteFor(p.tour.Current)==null) PlanTrip(p);
            }
        }
        partial void BlockRemoval(Facility f,ref string problem)
        {
            foreach(var p in s.people)
                if(p.school==f.id || p.Needs(f.id) || p.tour!=null && p.plan[0].lift==f.id || p.service==f.id || p.plaza==f.id || p.mode==Activity.Unload && p.lastLift==f.id)
                {
                    problem="Wait for guests to clear the route";
                    return;
                }
            if(f.blocked || f.id==s.incident?.facility) problem="Resolve the incident first";
        }

        public int Remaining(Piste r)
        {
            int n=0;
            foreach(var p in s.people)
                if(p.Needs(r.id) && (p.step>0 || p.mode==Activity.Lift)) n++;
            return n;
        }
        void BeginRun(Visitor p,float d,bool rejoin=false)
        {
            var r=Trail(p.Leg.run);
            p.metres=d;
            var tangent=r.path.Direction(d);
            p.side=Clamp(Vector2.Dot(p.pos-r.path.Centre(d),Valley.Right(tangent)),-r.width*.42f,r.width*.42f);
            p.heading=tangent;
            p.turn=p.bank=p.skid=p.plume=p.braking=p.push=p.tuck=p.slide=p.recovery=0;
            p.speed=Clamp(p.speed,3,14);
            p.onSnow=true;
            p.nextMark=d;
            if(!rejoin) p.tried=0;
            p.Enter(Activity.Ski);
        }
        void NextLeg(Visitor p)
        {
            var previous=p.Leg;
            p.step++;
            if(p.step==p.plan.Length)
            {
                if(previous.run>0) CompleteDescent(p,Trail(previous.run));
                else PlanTrip(p);
                return;
            }
            if(p.Leg.IsLift) { Approach(p); return; }
            if(previous.IsLift)
            {
                p.lastLift=previous.lift;
                p.Enter(Activity.Unload);
            }
            else if(p.mode==Activity.Ski)
            {
                // A fork changes the reference line under the rider. Only a
                // new start (lift, lunch, recovery) needs a fresh stance.
                p.metres=p.progress=p.nextMark=p.Leg.start;
                var path=Trail(p.Leg.run).path;
                var tangent=path.Direction(p.metres);
                p.side=Vector2.Dot(p.pos-path.Centre(p.metres),Valley.Right(tangent));
                p.turn=Angle(Heading(p.heading)-Heading(tangent));
                p.time=p.stall=0;
                p.tried=0;
                p.checkpoint=p.pos;
            }
            else BeginRun(p,p.Leg.start);
        }
        void CompleteDescent(Visitor p,Piste r)
        {
            if(p.school!=0) CompleteClass(p,r);
            if(p.Instructor) { GoHome(p); return; }
            p.laps++; p.lastRun=r.id;
            s.laps++; s.dayLaps++;
            if(p.skill==0) s.beginner++;
            PayTrip();
            if(r.park && r.minimum>=ParkDepth)
            {
                r.parkVisits++;
                s.cash+=ParkShare;
                s.books.venues+=ParkShare;
            }
            if(r.Grade>0) StyleCredit(2);
            if(Entered && RaceRun(r)) Credit(2);
            var b=Review(p,r);
            RememberRun(p,r);
            if(b!=null && Companion(p) is Visitor mate) mate.meet=b.id;
            BookReturn(p);
            s.reputation=Lerp(s.reputation,p.mood,.026f);
            if(p.mood>=88 && !p.extra) { p.limit++; p.extra=true; }
            if(p.mood>=80) s.happy++;
            p.bank=p.tuck=p.speed=0;
            Celebrate(p);
            if(p.tour!=null && AdvanceTour(p)) return;
            p.plan=Array.Empty<Leg>(); p.step=0;
            if(AfterHours) { PlanTrip(p); return; }
            if(b!=null) Reserve(p,b);
            else if(!Invite(p)) ContinueTrip(p);
        }
        void ContinueTrip(Visitor p)
        {
            p.service=p.quote=0;
            if(p.plaza!=0)
            {
                p.Enter(Activity.Rejoin);
                p.returning=false;
                return;
            }
            if(AfterHours || p.laps>=p.limit) Apres(p);
            else PlanTrip(p);
        }
        void Apres(Visitor p)
        {
            EndTour(p,"Last lift missed");
            p.plan=Array.Empty<Leg>(); p.step=0;
            p.service=p.quote=0;
            p.wait=p.speed=p.bank=p.tuck=0;
            if(!p.nightOut && s.tick<LastDance-32*Hz)
            {
                p.nightOut=true;
                if(p.partied!=s.day)
                {
                    var venue=ChooseVenue(p,"bar",out _,out _,true);
                    if(venue!=null) { Reserve(p,venue); return; }
                    if(Invite(p)) return;
                }
            }
            GoHome(p);
        }
        void GoHome(Visitor p)
        {
            EndTour(p,"Home for the day");
            p.service=p.quote=0; p.party=-1; p.trip=null;
            p.Enter(Activity.Leave);
            var town=map.towns[p.home];
            int side=map.Bank(p.pos);
            p.platform=map.Beside(town.x+(p.id%7-3)*.65f,side<0?-35:42);
            var doors=new List<Chalet>();
            foreach(var c in map.village)
                if(c.town==p.home && map.Bank(c.at)==side && !c.church && string.IsNullOrEmpty(c.apres) && Abs(map.Offset(c.at))<44)
                    doors.Add(c);
            if(doors.Count>0)
            {
                var door=doors[p.id%doors.Count];
                p.platform=door.at+Valley.Forward(door.yaw)*(door.radius+2.25f);
            }
            p.homebound=true;
            if(map.District(p.pos.x)!=p.home) TransferTo(p,p.platform);
        }
    }
}
