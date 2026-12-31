using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable] public sealed class RunRecord
    {
        public int category;
        public float seconds;
        public int points;
    }

    // Only the two live riders have this extension. It never advances the resort
    // clock or changes a guest's steering, lift slot, ticket or booking.
    public sealed class Technique
    {
        public bool guided;
        public float edge,spin,lastSpin,turnTime,turnLoad,airtime,boost,glade,gladeTotal;
        public int turns,chain,points,jumps,spins,sign;
    }

    public sealed partial class Season
    {
        public static Season Playground(Valley map)
        {
            // A separate survey built with the normal construction rules. No funds,
            // records, snow cells or guests are borrowed from the player's valley.
            var g=new Season(map,winterSeed:44);
            g.s.cash=250000;
            for(int i=0;i<map.routes.Length;i++) g.Build(i);
            g.PracticeConditions(0,0);
            return g;
        }
        public void PracticeConditions(int surface,int sky)
        {
            s.tick=RoundToInt((sky==1?8.53f:4f)*Hour);
            // The first two forecasts belong to the shared valley. Never edit them.
            practiceWeather=new Forecast{name=sky==2?"Heavy snow":sky==1?"Sunset":"Bluebird",
                cm=sky==2?22:0,wind=sky==2?46:10,temperature=-6,sun=sky==2?.09f:.96f,demand=1};
            snow.PracticeSnow(surface);
        }
        public Leg FreeLeg(Piste r)
        {
            Leg best=default;
            if(r==null || !r.Open || r.id==s.incident?.facility || Trail(r.id)!=r) return best;
            foreach(var trip in net.trips)
                foreach(var e in trip.legs)
                    if(e.run==r.id && e.end-e.start>best.end-best.start) best=e;
            return best;
        }

        public Leg Descent(Piste r)
        {
            Leg leg=FreeLeg(r);
            float length=leg.end-leg.start;
            if(length<14) return default;
            // Put both seats of a split screen far enough beyond the unload
            // station for the wide cameras. Keep very short connectors usable.
            leg.start+=Min(26,length*.22f);
            leg.end-=Min(12,length*.14f);
            float maxStart=Min(leg.start+12,leg.end-42);
            while(leg.start<maxStart && !GateSpace(r.path.Centre(leg.start-7),3.6f)) leg.start+=2;
            while(leg.end>leg.start+54 && !GateSpace(r.path.Centre(leg.end),3.7f)) leg.end-=2;
            return leg;
        }
        public Slalom FreeSki(Piste r,bool board,bool guided,bool pair=false,bool secondBoard=false,int surface=0)
        {
            var leg=Descent(r);
            if(leg.end<=leg.start) return null;
            var path=r.path;
            Gate At(float d)=>new Gate(path.Centre(d),path.Direction(d),d,Min(7,r.width*.39f));
            var course=new Course{run=r,leg=leg,start=At(leg.start),finish=At(leg.end),Line="free",drop=path.drop};
            var lead=new Slalom(this,course,board,false,true);
            lead.Ready(guided,pair?-1:0,surface);
            if(pair)
            {
                lead.partner=new Slalom(this,course,secondBoard,false,true);
                lead.partner.Ready(guided,1,surface);
            }
            return lead;
        }
    }

    // A transfer is local to the skier. Never advance the resort's rope, clock or passengers.
    public sealed class SkiLiftRide
    {
        public readonly Lift lift;
        public readonly Visitor passenger;
        public float seconds;
        public float Progress=>Clamp01(seconds/Duration);
        public const float TerminalMargin=12;
        float Duration=>Clamp(lift.cable.span/24,8,16);

        public SkiLiftRide(Lift lift,Visitor skier,int seat=0)
        {
            this.lift=lift;
            passenger=new Visitor{mode=Activity.Lift,id=skier.id,profile=skier.profile,jacket=skier.jacket,
                board=skier.board,seat=seat,plan=new[]{new Leg{lift=lift.id}},heading=lift.cable.Uphill};
            Advance(0);
        }

        public void Advance(float dt)
        {
            seconds+=dt;
            // Cut the walk between stations. Follow an actual carrier on the open span.
            var cable=lift.cable;
            if(cable.SurfaceLift)
            {
                passenger.metres=cable.RideLength*Progress;
                var foot=cable.SurfaceFoot(passenger.seat,passenger.metres);
                passenger.pos=new Vector2(foot.x,foot.z);
                return;
            }
            float margin=Min(TerminalMargin,cable.span*.18f);
            passenger.metres=Lerp(margin,cable.span-margin,Progress);
            var grip=cable.Carrier(passenger.metres,out _);
            passenger.pos=new Vector2(grip.x,grip.z);
        }
    }

    public sealed partial class Slalom
    {
        public SkiLiftRide ride;
        public float runOut { get; private set; }

        // Stop beyond the timing line, inside the terminal clearance reserved by
        // Descent. The race time, recorded samples and score are already final.
        public void Coast(float dt)
        {
            if(runOut>=1.4f) return;
            var p=rider;
            p.previous=false;
            runOut+=dt;
            float brake=SmoothStep(0,1,runOut/.45f);
            float room=Min(8,(course.run.path.distance-course.leg.end)*.75f);
            float remaining=Max(0,room-course.finish.Along(p.pos));
            float speed=p.speed;
            p.speed=Max(0,speed-dt*Max(8,speed*speed/(2*Max(.05f,remaining))));
            float step=Min(remaining,(p.speed+speed)*.5f*dt);
            p.pos+=course.finish.dir*step;
            if(remaining<=step || runOut>=1.4f) p.speed=0;
            p.bank*=Exp(-7*dt);
            p.tuck=p.push=0;
            p.braking=brake;
            p.CheckStop(!p.jump.flying,speed,dt);
            p.heading=Vector2.Lerp(p.heading,course.finish.dir,1-Exp(-6*dt)).normalized;
            if(p.jump.flying)
            {
                p.jump.vertical-=Jump.Gravity*dt;
                p.jump.height+=p.jump.vertical*dt;
                if(p.jump.height<=game.snow.Top(p.pos)) p.jump=new Jump{landing=1};
            }
            else p.jump.landing=Max(0,p.jump.landing-dt/Jump.Recovery);
        }

        public readonly bool free;
        public Slalom partner;
        public bool Complete=>finished && (partner==null || partner.finished);
        public Technique Form=>rider.technique;
        public float Progress=>Mathf.InverseLerp(course.leg.start,course.leg.end,rider.metres);
        public float BestTime {get; private set;}
        public bool BestPoints {get; private set;}
        public int Category {get; private set;}
        // Playback only needs this run. Keep samples in memory; persist results only.
        struct Sample
        {
            public Vector2 pos,heading;
            public float speed,tuck,bank,brake,spin,metres,push,phase,skid,plume;
            public Jump jump;
            public Activity mode;
            public float time,recovery;
        }
        List<Sample> samples;
        void RecordFrame()
        {
            samples.Add(new Sample{mode=rider.mode,time=rider.time,recovery=rider.recovery,pos=rider.pos,heading=rider.heading,bank=rider.bank,speed=rider.speed,
                push=rider.push,phase=rider.phase,skid=rider.skid,plume=rider.plume,
                tuck=rider.tuck,brake=rider.braking,spin=Form.spin,jump=rider.jump,metres=rider.metres});
        }
        internal void Ready(bool guided,int lane,int surface)
        {
            rider.id=lane==1?-3:-1;
            rider.profile=lane==1?3:1;
            rider.name=lane==1?"P2":"P1";
            if(lane!=0) rider.jacket=lane==1?7:1;
            ghost.jacket=rider.jacket;
            ghost.id=lane==1?-4:-2;
            rider.pos+=Valley.Right(course.start.dir)*(lane*Min(1.2f,course.run.width*.19f));
            rider.technique=new Technique{guided=guided};
            ghost.profile=rider.profile;
            ghost.plan=rider.plan;
            ghost.technique=new Technique{guided=guided};
            Category=(rider.board?1:0)+(guided?0:2)+4*surface;
            BestTime=course.run.records?.Find(a=>a.category==Category)?.seconds??0;
            count=lane==0?44:90;
            samples=new List<Sample>(1200);
            RecordFrame();
        }
        bool ReplayAt(float time)
        {
            int k=Clamp(FloorToInt(time*Season.Hz),0,samples.Count-1);
            var a=samples[k]; var b=samples[Min(k+1,samples.Count-1)];
            float t=Clamp01(time*Season.Hz-k);
            ghost.pos=Vector2.Lerp(a.pos,b.pos,t);
            ghost.heading=Vector2.Lerp(a.heading,b.heading,t).normalized;
            ghost.speed=Lerp(a.speed,b.speed,t);
            ghost.bank=Lerp(a.bank,b.bank,t);
            ghost.braking=Lerp(a.brake,b.brake,t);
            ghost.push=Lerp(a.push,b.push,t);
            ghost.phase=Lerp(a.phase,b.phase,t);
            ghost.skid=Lerp(a.skid,b.skid,t);
            ghost.plume=Lerp(a.plume,b.plume,t);
            ghost.tuck=Lerp(a.tuck,b.tuck,t);
            ghost.metres=Lerp(a.metres,b.metres,t);
            ghost.technique.lastSpin=ghost.technique.spin=LerpAngle(a.spin,b.spin,t);
            ghost.mode=a.mode; ghost.time=a.time; ghost.recovery=a.recovery;
            ghost.jump=a.jump;
            if(a.jump.flying && b.jump.flying) ghost.jump.height=Lerp(a.jump.height,b.jump.height,t);
            return true;
        }

        void Flash(string words)
        {
            flash=words;
            flashUntil=Elapsed+.9f;
        }
        void Style(Control input)
        {
            var f=Form;
            f.lastSpin=f.spin;
            if(rider.jump.flying)
            {
                if(!rider.lastJump.flying)
                {
                    f.boost=input.skate?Sign(Abs(input.turn)>.1f?input.turn:rider.board?-1:1):0;
                    f.turnTime=f.turnLoad=0;
                }
                if(f.boost!=0) f.spin=f.boost*360*SmoothStep(0,1,rider.jump.seconds/.6f);
                return;
            }
            if(rider.lastJump.flying)
            {
                float t=rider.lastJump.seconds+Season.Dt;
                f.airtime+=t;
                f.jumps++;
                int bonus=RoundToInt(100*t);
                if(f.boost!=0)
                {
                    if(t>=.53f)
                    {
                        bonus+=250; f.spins++;
                        Flash("360 landed    +"+bonus);
                    }
                    else
                    {
                        bonus=0; f.chain=0;
                        rider.speed*=.65f;
                        Flash("Short landing    lost speed");
                    }
                }
                else Flash($"Air  {t:F2} s    +{bonus}");
                f.points+=bonus;
                f.spin=f.boost=0;
                return;
            }
            if(input.brake || rider.speed<3)
            {
                f.turnTime=f.turnLoad=0;
                f.chain=0;
                return;
            }
            int side=rider.bank>0?1:-1;
            if(Abs(rider.bank)<.25f || Abs(input.turn)<.2f) return;
            if(side!=f.sign)
            {
                f.sign=side; f.turnTime=f.turnLoad=0;
            }
            if(f.turnTime<0) return;
            f.turnTime+=Season.Dt;
            f.turnLoad+=Abs(rider.bank)*rider.speed*Season.Dt;
            if(f.turnTime<.23f || f.turnLoad<1.6f) return;
            f.turnTime=-1;
            f.turns++; f.chain++;
            int score=10*Min(5,f.chain);
            f.points+=score;
            Flash(f.chain>1?$"Carve ×{Min(5,f.chain)}    +{score}":"Carve    +10");
        }
        void FreeStep(Control input)
        {
            ticks++;
            rider.previous=true; rider.lastPos=rider.pos; rider.lastMode=Activity.Ski;
            rider.lastHeading=rider.heading; rider.lastBank=rider.bank;
            if(rider.mode==Activity.Fall)
            {
                rider.time+=Season.Dt;
                if(rider.time>=rider.recovery)
                {
                    rider.Enter(Activity.Ski);
                    rider.heading=course.run.path.Direction(rider.metres);
                    progress=ticks; mark=rider.metres;
                }
                RecordFrame();
                return;
            }
            game.Ski(rider,new Control(rider.id,input.turn,input.tuck,input.brake,input.skate),true);
            peak=Max(peak,rider.speed);
            var near=course.run.path.Closest(rider.pos,Max(course.leg.start,rider.metres-7),Min(course.leg.end,rider.metres+7));
            rider.metres=near.metres;
            if(!Balance(input)) { RecordFrame(); return; }
            Style(input);
            float outside=near.gap-course.run.width*.5f;
            bool crash=!Form.guided && (outside>1?game.GladeBlocked(rider.pos):!game.GateSpace(rider.pos,1));
            if(!Form.guided && outside>3 && !crash)
            {
                Form.glade+=Vector2.Distance(rider.lastPos,rider.pos);
            }
            else if(outside<-.4f && Form.glade>0)
            {
                if(Form.glade>9)
                {
                    int bonus=RoundToInt(2*Form.glade);
                    Form.gladeTotal+=Form.glade; Form.points+=bonus;
                    Flash($"Glade   {Form.glade:0} m    +{bonus}");
                }
                Form.glade=0;
            }
            if(rider.metres>mark+.65f || input.brake || !Form.guided && rider.speed>.35f) { progress=ticks; mark=rider.metres; }
            if(ticks-progress>85 || crash || outside>(Form.guided?8:24))
            {
                rider.pos=near.point;
                rider.jump=rider.lastJump=default; rider.previous=false;
                rider.trail?.Clear();
                rider.heading=course.run.path.Direction(near.metres); rider.speed=0; rider.bank=rider.push=rider.tuck=rider.skid=rider.plume=0;
                Form.chain=0; Form.spin=Form.edge=Form.glade=Form.boost=0;
                progress=ticks;
                if(crash) LoseEdge("Obstacle");
                CleanMetres=0;
                penalty+=2; Flash(crash?"Obstacle    +2 s":"Reset to piste    +2 s");
            }
            else
            {
                CleanMetres+=Vector2.Distance(rider.pos,rider.lastPos);
                Longest=Max(Longest,CleanMetres);
            }
            RecordFrame();
            if((Form.guided || outside<=0) && (rider.metres>=course.leg.end-.3f || course.finish.Along(rider.pos)>=0 && rider.metres>course.leg.end-3))
            {
                result.score=Score; result.raw=Elapsed;
                finished=true;
                var records=course.run.records??=new();
                var record=records.Find(a=>a.category==Category);
                if(record==null) records.Add(record=new RunRecord{category=Category});
                improved=record.seconds==0 || Score<record.seconds;
                BestPoints=Form.points>record.points;
                if(improved) record.seconds=Score;
                if(BestPoints) record.points=Form.points;
                BestTime=record.seconds;
            }
            else if(Elapsed>=180) finished=timeout=true;
        }
    }
}
