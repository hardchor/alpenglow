using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckDriver()
        {
            count=0; v=Valley.Read();
            DriveChecks();
            Debug.Log($"PASS driving {count} checks");
        }
        static void DriveChecks()
        {
            var g=Resort(0,100000);
            var s=g.s;
            s.opening=true;
            s.tick=Season.LastLift+1;
            var r=s.runs[0];
            r.quality=40;
            Check(g.AdjustFleet(1) && g.Staff(1) && g.Request(r),"paired operator on the night shift");
            var job=g.Job(r.id);
            g.Advance(2);
            var throttle=new Control(r.id,0,true,false);
            var brake=new Control(r.id,0,false,true);
            var start=job.metres;
            g.Advance(90,machine:throttle);
            float travelled=job.metres-start;
            Check(Abs(travelled-21.6f)<.0001f,$"three seconds at full throttle, got {travelled:F3} m");
            Check(Abs(job.groundSpeed-7.2f)<.05f && Vector2.Distance(job.previousPos,job.pos)>.23f,
                "cab speed follows actual travel");
            var printed=g.snow.Pack();
            float stop=job.metres;
            g.Advance(30,machine:brake);
            Check(job.metres==stop && g.snow.Pack()==printed,"braking moves neither tiller nor tracks");
            Check(job.groundSpeed==0 && job.previousPos==job.pos,"stationary cab with brake held");
            Check(job.braking && !job.Tilling && Abs(job.driven-travelled)<.0001f,"brake stops the snow plume and counter");
            var centred=Season.Restore(v,g.Save());
            var straight=centred.Job(r.id);
            Check(!straight.controlled && straight.previousHeading==Vector2.zero && straight.groundSpeed==0,
                "reloading hands back the machine and discards the old interpolation frame");
            var crawl=new Control(r.id,0,false,false);
            var left=new Control(r.id,-1,false,false);
            var right=new Control(r.id,1,false,false);
            g.Advance(21,machine:left);
            centred.Advance(21,machine:crawl);
            var side=Valley.Right(job.heading);
            var displaced=g.snow.At(job.Comb-side*2.85f);
            var untouched=centred.snow.At(job.Comb-side*2.85f);
            Check(displaced!=null && untouched!=null && Vector2.Dot(straight.Comb-displaced.p,side)>3.54f,"test strip outside a centred pass");
            g.snow.Carve(displaced.p,88,.8f,.3f,false,1,-6);
            centred.snow.Carve(untouched.p,88,.8f,.3f,false,1,-6);
            Check(displaced.churn>0 && untouched.churn>0,"same wear before comparing tillers");
            g.Step(machine:left);
            centred.Step(machine:crawl);
            Check(displaced.churn==0 && untouched.churn>0,"only the displaced comb reaches this worn strip");
            Check(job.offset<-.9f && Abs(job.metres-stop-22*2.6f/30)<.0001f,"left and cruise speed");
            Check(Vector2.Distance(job.Lane.Track(job.metres,job.offset),job.pos)<.001f &&
                Vector2.Dot(job.pos-job.Lane.Point(job.metres),Valley.Right(job.heading))<-.9f,"follow the displaced path");
            var loaded=Season.Restore(v,g.Save());
            var live=loaded.Job(r.id);
            Check(Vector2.Distance(job.pos,live.pos)<.001f && live.offset==job.offset && !live.controlled && live.driven==0,
                "reload exact pose with operator in charge");
            loaded.Step();
            Check(live.offset>job.offset && live.offset<0,"operator eases back to centre");
            g.Advance(51,machine:right);
            Check(job.offset>1 && job.offset<=WorkOrder.SteeringLimit,"steer both ways");
            Check(g.MachineClear(job.pos,job.pos),"clear steering position");
            printed=g.snow.Pack();
            stop=job.metres;
            var guest=new Visitor{id=++s.visitorId,mode=Activity.Break,recovery=30,pos=job.pos+job.heading*2};
            s.people.Add(guest);
            g.Advance(2,machine:throttle);
            Check(job.metres==stop && job.phase==WorkPhase.Yield,"driver cannot override a pedestrian hold");
            g.Advance(150,machine:throttle);
            Check(job.metres==stop && job.backup>0 && job.phase==WorkPhase.Backing && g.snow.Pack()==printed,
                "automatic reverse leaves the snow alone");
            s.people.Clear();
            for(int i=0;i<320 && !job.Working;i++) g.Step(machine:brake);
            Check(job.Working && job.metres==stop && g.snow.Pack()==printed && Abs(job.offset)<=WorkOrder.SteeringLimit,
                "resume the displaced strip without tilling backwards");
            s.tick=0;
            g.Advance(45,machine:brake);
            Check(job.metres>stop && job.offset==0 && !job.controlled && !job.braking,"daylight hand-back");
            s.tick=Season.LastLift+1;
            for(int i=0;i<1400 && job.Working;i++)
            {
                var old=job.pos;
                g.Step(machine:new Control(r.id,(i/86)%2==0?1:-1,true,false));
                if(job.Visible && !g.MachineClear(old,job.pos))
                    throw new Exception($"Unsafe steer at {job.metres:0.00} m");
            }
            Check(job.phase==WorkPhase.Turning && job.offset==0,"centre for the operator’s turn");
            printed=g.snow.Pack();
            float before=job.driven;
            g.Advance(60,machine:brake);
            Check(job.turn>0 && job.turn<1 && job.driven==before && g.snow.Pack()==printed,
                "automatic end turn ignores throttle and brake");
            Check(!g.Staff(-1) && !g.AdjustFleet(-1) && g.Teams==1,"one staffed machine throughout");
            Debug.Log($"TRACE night driver {travelled:F3} m, brake, reverse, recovery, daylight and turn");
        }
    }
}