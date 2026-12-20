using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public enum WorkPhase { Waiting, Grooming, Turning, Yield, Backing, Hold, Resume, Depot }

    [Serializable]
    public sealed class WorkOrder
    {
        public const float SteeringLimit=2.35f;
        public float offset;
        [NonSerialized] public bool braking,controlled;
        [NonSerialized] public float driven,driveSpeed,groundSpeed;
        [NonSerialized] public Vector2 previousPos,previousHeading;
        public int run, pass;
        public float before, metres, turn, backup, pause, stopped, turnFrom, travel, steer;
        public Vector2 pos,heading;
        public string reason;
        public WorkPhase phase;
        public ServiceLane[] lanes;
        public ServiceLane Lane => lanes[pass];
        public int Count => lanes.Length;
        public float Progress => (pass+metres/Lane.Length)/Count;
        public float Speed => pass%2==0?4.7f:5.4f;
        public Vector2 Comb => pos-heading*Snowpack.CombOffset;
        public bool Visible => phase!=WorkPhase.Waiting && phase!=WorkPhase.Depot;
        public bool Working => phase==WorkPhase.Grooming;
        public bool Tilling => Working && !braking;
        public float Lift => .62f*Clamp01(backup*2+Sin(turn*PI/2.5f));
        public string Activity => Working && braking?"Stopped":phase switch {
            WorkPhase.Waiting=>"Clearing guests",
            WorkPhase.Grooming=>pass%2==0?"Grooming uphill":"Grooming downhill",
            WorkPhase.Turning=>"Turning", WorkPhase.Yield=>"Waiting for "+reason,
            WorkPhase.Backing=>"Reversing", WorkPhase.Hold=>"Giving way", WorkPhase.Resume=>"Returning to pass",
            _=>"Waiting at depot"
        };
    }
    public sealed partial class ResortData
    {
        public List<WorkOrder> jobs=new();
        public DispatchMode policy=DispatchMode.Night;
        public int groomed;
    }
    public sealed partial class Season
    {
        readonly Footpaths machines=new();
        bool machineryReady;
        public WorkOrder Job(int id)
        {
            foreach(var job in s.jobs) if(job.run==id) return job;
            return null;
        }
        public static int Passes(Piste r) => Max(2,2*CeilToInt((r.width-1)/(2*(Snowpack.Width-.45f))));
        public static float ShiftSeconds(Piste r)
            => Passes(r)*((r.path.distance-2*Min(9,r.path.distance*.15f))*.5f*(1/4.7f+1/5.4f)+2.5f)+5;

        partial void CheckMachines(Vector2 pos,float radius,ref string reason)
        {
            foreach(var job in s.jobs)
                foreach(var lane in job.lanes)
                    foreach(var point in lane.path)
                        if((point-pos).sqrMagnitude<(radius+7.6f)*(radius+7.6f))
                        { reason="Wait for the snowcat to return"; return; }
        }
        bool Shared(Piste a,Piste b)
        {
            if(Dist(a.Finish,b.Finish)<14) return true;
            float limit=(a.width+b.width)*.5f;
            for(float d=0;d<a.path.distance;d+=3)
                if(TooClose(b.path,a.path.Centre(d),limit)) return true;
            return false;
        }
        public string WorkIssue(Piste r)
        {
            if(!s.opening) return "Wait for opening day";
            if(r==null || r.grooming) return "Already assigned";
            if(Busy>=Teams) return s.crew<s.fleet?"Hire another operator":s.fleet==0?"Buy a snowcat":"No free crew";
            if(r.minimum<16) return "Restore snow depth first";
            if(r.blocked || r.id==s.incident?.facility) return "Resolve the incident first";
            if(AfterHours && Accepting(r)) return "Wait for the night session to end";
            foreach(var j in s.jobs) if(Shared(r,Trail(j.run))) return "Snowcat on a connected piste";
            return null;
        }
        public bool Request(Piste r)
        {
            string issue=WorkIssue(r);
            if(issue!=null) { Notify(issue); return false; }
            if(!machineryReady) { machines.ForMachines(map,s); machineryReady=true; }
            var job=new WorkOrder{run=r.id,before=r.quality,lanes=new ServiceLane[Passes(r)]};
            for(int i=0;i<job.Count;i++)
            {
                job.lanes[i]=ServiceLane.Survey(r,i,job.Count,machines);
                if(job.lanes[i]==null)
                {
                    r.retryAt=s.elapsed+Hz*60;
                    Notify($"No clear snowcat path on {r.name}");
                    return false;
                }
            }
            job.pos=job.Lane.Point(0); job.heading=job.Lane.Facing(0);
            s.jobs.Add(job);
            r.grooming=true;
            Connect();
            Revision++;
            Notify(r.name+"    Crew assigned");
            return true;
        }

        partial void Dispatch()
        {
            if(s.policy==DispatchMode.Manual || !AfterHours && s.policy==DispatchMode.Night || Busy>=Teams) return;
            var runs=new List<Piste>();
            foreach(var r in s.runs)
            {
                if(!r.Open || r.retryAt>s.elapsed || r.id==s.incident?.facility) continue;
                if(AfterHours ? r.groomedOn!=s.day && (r.visits>r.packed || r.quality<94 || r.priority)
                    : r.quality<(r.priority?86:72)) runs.Add(r);
            }
            runs.Sort((a,b)=>AfterHours && a.priority!=b.priority?a.priority?-1:1:
                (a.quality-(a.priority?12:0)).CompareTo(b.quality-(b.priority?12:0)));
            foreach(var r in runs)
            {
                if(Busy>=Teams) break;
                if(WorkIssue(r)!=null) continue;
                if(AfterHours)
                {
                    if(Remaining(r)>0) continue;
                    float ticks=ShiftSeconds(r)*Hz;
                    if(ticks>MidnightToMorning-s.tick && ticks<=MidnightToMorning-LastLift) continue;
                }
                else if((Busy>0 || s.policy==DispatchMode.KeepOpen) && !net.trips.Exists(t=>!t.Includes(r.id))) continue;
                Request(r);
            }
        }

        string Obstruction(WorkOrder job,Vector2 point,bool backing=false)
        {
            foreach(var p in s.people)
            {
                if(!p.PhysicallyHere || (p.pos-point).sqrMagnitude>7.16f*7.16f) continue;
                if(backing && Dist(p.pos,job.pos)<Dist(p.pos,point)) continue;
                return "guests";
            }
            if(s.patrol!=null && Dist(s.patrol.pos,point)<10 &&
                (!backing || Dist(s.patrol.pos,job.pos)>=Dist(s.patrol.pos,point))) return "patrol";
            foreach(var other in s.jobs)
            {
                if(other==job || !other.Visible || Dist(point,other.pos)>13.3f) continue;
                if(backing && Dist(other.pos,job.pos)<Dist(point,other.pos)) continue;
                return "crew";
            }
            return null;
        }
        void Release(WorkOrder job,bool done)
        {
            var r=Trail(job.run);
            if(done)
            {
                r.quality=100;
                r.packed=r.visits;
                if(AfterHours) r.groomedOn=s.day;
                s.dayGrooms++; s.groomed++;
            }
            else r.retryAt=s.elapsed+60*Hz;
            s.jobs.Remove(job);
            r.grooming=false;
            Connect(); Revision++;
            Notify(r.name+(done?"    Groomed":"    Crew recalled"));
        }
        public bool CanRecall(WorkOrder job) => job!=null && s.jobs.Contains(job) &&
            (job.phase==WorkPhase.Waiting || job.phase==WorkPhase.Yield || job.phase==WorkPhase.Depot || job.phase==WorkPhase.Hold);
        public bool Recall(WorkOrder job)
        {
            if(!CanRecall(job)) return false;
            Release(job,false);
            return true;
        }

        // The lane already reserves space for the whole chassis. Check the lateral
        // detour, a return to the line and ten metres of reverse travel before moving.
        bool Steering(WorkOrder job,float next,float turn,out float offset)
        {
            offset=0;
            if(job.offset==0 && turn==0) return true;
            if(!machineryReady) { machines.ForMachines(map,s); machineryReady=true; }
            var lane=job.Lane;
            bool Clear(float proposal)
            {
                var point=lane.Track(next,proposal);
                if(machines.Blocked(point) || !machines.Clear(job.pos,point) || !machines.Clear(point,lane.Point(next)))
                    return false;
                for(int i=1;i<=10 && proposal!=0;i++)
                {
                    var q=lane.Track(Max(0,next-i),proposal);
                    if(!machines.Clear(point,q)) return false;
                    point=q;
                }
                return true;
            }
            offset=MoveTowards(job.offset,Clamp(turn,-1,1)*WorkOrder.SteeringLimit,1.9f*Dt);
            if(Clear(offset)) return true;
            offset=job.offset*.8f;
            if(Clear(offset)) return true;
            offset=job.offset*.4f;
            if(Clear(offset)) return true;
            offset=0;
            return Clear(0);
        }
        bool Yield(WorkOrder job,float next,float offset)
        {
            var lane=job.Lane;
            string reason=Obstruction(job,lane.Track(next,offset));
            if(reason==null && (job.Working || job.phase==WorkPhase.Turning || job.phase==WorkPhase.Yield))
            {
                job.phase=job.turn>0?WorkPhase.Turning:WorkPhase.Grooming;
                job.stopped=0;
                return false;
            }
            job.stopped+=Dt;
            if(reason!=null) job.reason=reason;
            if(job.Working || job.phase==WorkPhase.Turning) job.phase=WorkPhase.Yield;
            if(job.phase==WorkPhase.Yield)
            {
                if(job.stopped<(reason=="crew"?2:4)) return true;
                job.phase=job.turn>0 || job.metres<1.6f?WorkPhase.Depot:WorkPhase.Backing;
            }
            if(job.phase==WorkPhase.Backing)
            {
                float distance=Min(Min(10,job.metres),job.backup+Dt*2.7f);
                var pos=lane.Track(job.metres-distance,job.offset);
                if(job.offset!=0 && !MachineClear(job.pos,pos) || Obstruction(job,pos,true)!=null) job.phase=WorkPhase.Depot;
                else
                {
                    job.backup=distance;
                    job.pos=pos;
                    job.heading=lane.Facing(job.metres-distance);
                    if(distance>=Min(10,job.metres)) { job.phase=WorkPhase.Hold; job.pause=1.2f; }
                }
                return true;
            }
            if(job.phase==WorkPhase.Hold || job.phase==WorkPhase.Depot)
            {
                if(job.stopped>45) { Release(job,false); return true; }
                job.pause-=Dt;
                if(job.pause>0) return true;
                if(reason!=null)
                {
                    job.pause=.45f;
                    if(job.stopped>13) job.phase=WorkPhase.Depot;
                    return true;
                }
                if(job.phase==WorkPhase.Depot)
                {
                    job.offset=job.backup=job.stopped=0;
                    job.pos=lane.Point(job.metres);
                    job.heading=lane.Facing(job.metres);
                    job.phase=job.turn>0?WorkPhase.Turning:WorkPhase.Grooming;
                }
                else job.phase=WorkPhase.Resume;
                return true;
            }
            float back=Max(0,job.backup-Dt*3.2f);
            var at=lane.Track(job.metres-back,job.offset);
            if(job.offset!=0 && !MachineClear(job.pos,at) || Obstruction(job,at)!=null) job.phase=WorkPhase.Depot;
            else
            {
                job.backup=back; job.pos=at; job.heading=lane.Facing(job.metres-back);
                if(back==0) { job.phase=WorkPhase.Grooming; job.stopped=0; }
            }
            return true;
        }
        public bool MachineClear(Vector2 from,Vector2 point)
        {
            if(!machineryReady) { machines.ForMachines(map,s); machineryReady=true; }
            return !machines.Blocked(point) && machines.Clear(from,point);
        }

        partial void Groom(Control machine)
        {
            for(int i=s.jobs.Count-1;i>=0;i--)
            {
                var job=s.jobs[i];
                var pos=job.pos;
                var dir=job.heading;
                bool visible=job.Visible;
                bool held=AfterHours && machine.id==job.run;
                if(!held) job.driven=0;
                job.controlled=held;
                job.braking=held && machine.brake;
                job.driveSpeed=held?(machine.brake?0:machine.tuck?7.2f:2.6f):job.Speed;
                AdvanceMachine(job,held?machine.turn:0);
                if(job.phase==WorkPhase.Depot) job.offset=0;
                // Interpolate the cab and the blade from the same two simulation ticks.
                job.previousPos=visible?pos:job.pos;
                job.previousHeading=visible?dir:job.heading;
                job.groundSpeed=visible && job.Visible?Vector2.Dot(job.pos-pos,job.heading)*Hz:0;
                if(!visible || !job.Visible) continue;
                job.travel+=Vector2.Dot(job.pos-pos,job.heading);
                job.steer+=Vector2.SignedAngle(dir,job.heading)*Deg2Rad;
            }
        }
        void AdvanceMachine(WorkOrder job,float turn)
        {
            var r=Trail(job.run);
            if(job.phase==WorkPhase.Waiting)
            {
                if(Remaining(r)>0) return;
                job.phase=WorkPhase.Depot;
            }
            if(job.braking && job.Working) return;
            float next=Min(job.Lane.Length,job.metres+Dt*job.driveSpeed);
            float offset=job.offset;
            if(job.Working && !Steering(job,next,turn,out offset))
            {
                job.phase=WorkPhase.Depot;
                job.reason="access";
                return;
            }
            if(Yield(job,next,offset) || job.braking && job.turn==0) return;
            if(job.turn>0)
            {
                job.turn=Max(0,job.turn-Dt);
                float to=Heading(job.Lane.Facing(0));
                float delta=PI+Angle(to-job.turnFrom-PI);
                if(job.pass%2==0) delta-=2*PI;
                job.heading=Unit(job.turnFrom+delta*SmoothStep(0,1,1-job.turn/2.5f));
                if(job.turn==0) job.phase=WorkPhase.Grooming;
                return;
            }
            var comb=job.Comb;
            if(job.controlled) job.driven+=next-job.metres;
            job.offset=offset;
            job.metres=next;
            job.pos=job.Lane.Track(next,offset);
            job.heading=job.Lane.Facing(next);
            snow.Till(comb,job.Comb,job.heading);
            r.quality=Lerp(job.before,100,job.Progress);
            if(next<job.Lane.Length) return;
            if(job.pass==job.Count-1) { Release(job,true); return; }
            job.offset=0;
            job.pass++; job.turn=2.5f; job.phase=WorkPhase.Turning;
            job.metres=0; job.turnFrom=Heading(job.heading);
        }
    }
}
