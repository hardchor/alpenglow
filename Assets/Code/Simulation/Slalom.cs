using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class RaceRecord
    {
        public string key,line;
        public float score, raw;
        public int hits,medal;
        public List<int> trace=new();
        public List<float> splits=new();
    }
    public sealed partial class ResortData
    {
        public List<RaceRecord> best=new();
        public int starts,sponsorWeek,sponsored;
    }

    public readonly struct Gate
    {
        public readonly Vector2 pos,dir;
        public readonly float metres,half;
        public Gate(Vector2 p,Vector2 heading,float d,float width)
        { pos=p; dir=heading; metres=d; half=width; }
        public float Along(Vector2 p) => Vector2.Dot(p-pos,dir);
        public float Side(Vector2 p) => Vector2.Dot(p-pos,Valley.Right(dir));
        public bool Crossed(Vector2 before,Vector2 after,float d,out bool hit,out float t)
        {
            float a=Along(before),b=Along(after);
            if(a<=0 && b>=0 && b>a && Abs(d-metres)<12)
            {
                t=-a/(b-a);
                hit=Abs(Side(Vector2.Lerp(before,after,t)))<=half;
                return true;
            }
            t=1; hit=false;
            return d>metres+2;
        }
    }

    public sealed class Course
    {
        public Piste run;
        public Leg leg;
        public Gate start,finish;
        public readonly List<Gate> gates=new();
        public float[] limits;
        public int[] needed;
        public float drop;
        public string Line;
        public string Id(bool board) => $"{run.id}.{RoundToInt(leg.start*10)}.{RoundToInt(leg.end*10)}."+(board?"b":"s");
        public int Medal(float seconds,int hits)
        {
            for(int i=3;i>0;i--) if(hits>=needed[i] && seconds<=limits[i]) return i;
            return 0;
        }
        public static string Tier(int medal) => medal switch {3=>"Gold",2=>"Silver",1=>"Bronze",_=>"Finish"};
    }

    public sealed partial class Season
    {
        internal bool GateSpace(Vector2 p,float radius)
        {
            foreach(var l in s.lifts)
            {
                if(l.cable.SurfaceLift && l.cable.CableDistance(p)<radius+2.6f) return false;
                if(l.cable.Footprint(p)<radius || Dist(l.top,p)<radius+4.5f) return false;
                for(int i=1;i<l.cable.masts.Length-1;i++)
                    if(Dist(l.cable.Mast(i),p)<radius+1) return false;
            }
            foreach(var b in s.buildings) if(Dist(b.pos,p)<b.spec.size+radius) return false;
            return true;
        }

        public Course SurveyCourse(Piste r)
        {
            if(r==null || r.park || !r.Open || r.id==s.incident?.facility || !net.active.Contains(r.id)) return null;
            Leg best=default;
            foreach(var trip in net.trips)
                foreach(var e in trip.legs)
                    if(e.run==r.id && e.end-e.start>best.end-best.start) best=e;
            if(best.end-best.start<94) return null;
            var q=r.path.Racing;
            double end=Abs(r.path.distance-best.end)<.001f?q.Metres:best.end;
            double a=System.Math.Min(best.start+23,end-81),b=end-13;
            while(b-a>=68 && !GateSpace(q.At(a).Position,2.6f)) a+=3;
            while(b-a>=68 && !GateSpace(q.At(b).Position,3.7f)) b-=3;
            if(b-a<68) return null;
            float length=(float)(b-a);
            float arch=Min(r.width*.425f,9);
            var c=new Course{run=r,leg=new Leg{run=r.id,start=(float)a,end=(float)b},
                start=q.At(a).Gate(arch),finish=q.At(b).Gate(arch)};
            int n=Clamp((int)((b-a)/24),3,25);
            double step=(b-a)/(n+1);
            double half=System.Math.Max(2.95,System.Math.Min(4.35,r.width*.166));
            double amp=System.Math.Min(half+1.04,r.width*.47-half);
            double[] deltas={0,-.17,.17,-.28,.28}, offsets={1,.75,.48,0,-.75};
            var line=new List<string>(n);
            for(int i=1;i<=n;i++)
            {
                double cost=double.PositiveInfinity;
                RaceLine.Sample gate=default;
                foreach(double delta in deltas)
                {
                    var p=q.At(a+i*step+delta*step);
                    double curve=System.Math.Abs(RaceLine.Wrap(q.At(p.d+6).h-q.At(p.d-6).h));
                    foreach(double factor in offsets)
                    {
                        double score=curve*1.5+System.Math.Abs(delta)+System.Math.Abs(1-factor)*.42;
                        if(score>=cost) continue;
                        var candidate=p.Offset(amp*factor*(c.gates.Count%2==0?1:-1));
                        if(!GateSpace(candidate.Position,(float)half+1.34f)) continue;
                        gate=candidate;
                        cost=score;
                    }
                }
                if(double.IsInfinity(cost)) continue;
                line.Add(gate.Signature(map.originX,half));
                c.gates.Add(gate.Gate(half));
            }
            if(c.gates.Count<3) return null;
            c.Line=string.Join(",",line);
            c.drop=map.Height(c.start.pos)-map.Height(c.finish.pos);
            float par=length/Clamp(7.7f+c.drop/length*8.15f,7.7f,11.4f)+2.5f;
            c.limits=new[]{float.PositiveInfinity,par*1.9f+5,par*1.4f+2,par*1.14f};
            c.needed=new[]{0,CeilToInt(c.gates.Count*.55f),CeilToInt(c.gates.Count*.72f),c.gates.Count};
            return c;
        }
        public RaceRecord RecordFor(Course course,bool board)
        {
            string key=course.Id(board);
            return s.best.Find(x=>x.key==key && (string.IsNullOrEmpty(x.line) || x.line==course.Line));
        }
        public Slalom Race(Piste run,bool board,bool night)
        {
            var c=SurveyCourse(run);
            return c==null?null:new Slalom(this,c,board,night && run.id==s.show.run);
        }
        internal int Award(Piste piste,RaceRecord record,bool better,bool night)
        {
            s.starts++;
            if(s.sponsorWeek!=s.week) { s.sponsorWeek=s.week; s.sponsored=0; }
            int target=record.medal switch {3=>1650,2=>975,1=>450,_=>0};
            int total=Max(0,target-s.sponsored);
            s.sponsored+=total;
            if(night && record.medal>0 && s.litWeek!=s.week) { total+=650; s.litWeek=s.week; }
            Prize(total);
            Podium(piste,record.medal);
            if(better)
            {
                s.best.RemoveAll(x=>x.key==record.key);
                s.best.Insert(0,record);
                for(int i=10;i<s.best.Count;i++) s.best[i].trace?.Clear();
            }
            return total;
        }
    }

    // A race owns its clock and one skier. No visitor, snow or resort timer advances until exit.
    public sealed partial class Slalom
    {
        readonly Season game;
        public readonly Course course;
        public readonly Visitor rider,ghost;
        public readonly RaceRecord prior,rival,result;
        public RaceRecord Opponent=>rival??prior;
        public readonly bool night;
        public int count=81,ticks,next,hits,penalty,award;
        public float peak,flashUntil,delta;
        public string flash;
        public bool finished,timeout,improved;
        int progress;
        float mark;
        public float Elapsed=>ticks*Season.Dt;
        public float Score=>Elapsed+penalty;
        public int Gates=>course.gates.Count;
        public Gate Target=>next<Gates?course.gates[next]:course.finish;

        internal Slalom(Season game,Course c,bool board,bool night,bool free=false)
        {
            this.game=game; course=c; this.night=night;
            this.free=free;
            prior=free?null:game.RecordFor(c,board);
            rival=free?null:game.RivalFor(c,board);
            result=new RaceRecord{key=course.Id(board),line=course.Line};
            rider=new Visitor{mode=Activity.Ski,onSnow=true,skill=2,board=board,id=-1,pace=1,speed=0,
                pos=c.start.pos,heading=c.start.dir,metres=c.leg.start,plan=new[]{c.leg},jacket=board?7:1};
            ghost=new Visitor{mode=Activity.Ski,onSnow=true,skill=2,board=board,id=-2,jacket=8};
            mark=rider.metres;
            Trace();
        }
        void Trace()
        {
            var list=result.trace;
            var offset=rider.pos-course.start.pos;
            list.Add(RoundToInt(offset.x*32)); list.Add(RoundToInt(offset.y*32));
            list.Add(RoundToInt(Valley.Yaw(rider.heading)*Deg2Rad*256)); list.Add(RoundToInt(rider.bank*256));
            list.Add(RoundToInt(rider.tuck*100));
        }
        public bool GhostAt(float t,bool replay=false)
        {
            if(free) return replay && ReplayAt(t);
            var record=replay?result:Opponent;
            if(!string.IsNullOrEmpty(record?.line) && record.line!=course.Line) return false;
            if(record==null || t<0 || t>record.raw || record.trace.Count<10) return false;
            var data=record.trace;
            float index=t*10;
            int k=Min((int)index*5,data.Count-10);
            float part=Clamp01(index-k/5);
            float Sample(int offset) => Lerp(data[k+offset],data[k+5+offset],part);
            ghost.pos=course.start.pos+new Vector2(Sample(0),Sample(1))/32;
            if(!replay && (t<.35f || (rider.pos-ghost.pos).sqrMagnitude<1.9f*1.9f)) return false;
            ghost.heading=Valley.Forward(LerpAngle(data[k+2]*Rad2Deg/256,data[k+7]*Rad2Deg/256,part));
            ghost.bank=Sample(3)/256; ghost.tuck=Sample(4)/100;
            return true;
        }

        public void Step(Control input)
        {
            if(finished) return;
            if(count>0) { count--; return; }
            if(free) { FreeStep(input); return; }
            ticks++;
            Vector2 previous=rider.pos;
            rider.previous=true; rider.lastPos=previous; rider.lastMode=Activity.Ski;
            rider.lastHeading=rider.heading; rider.lastBank=rider.bank;
            game.Ski(rider,new Control(-1,input.turn,input.tuck,input.brake,input.skate),true);
            peak=Max(peak,rider.speed);
            var near=course.run.path.Closest(rider.pos,Max(course.leg.start,rider.metres-1),Min(course.leg.end,rider.metres+7));
            rider.metres=near.metres;
            if(ticks%3==0) Trace();
            if(rider.metres>mark+.65f || input.brake) { progress=ticks; mark=rider.metres; }
            if(ticks-progress>79 || near.gap>course.run.width*.69f)
            {
                rider.pos=near.point;
                rider.jump=rider.lastJump=default; rider.previous=false;
                rider.trail?.Clear();
                rider.heading=course.run.path.Direction(near.metres); rider.speed=3.8f; rider.bank=0;
                progress=ticks;
                penalty+=2; flash="Back on course   +2 s"; flashUntil=Elapsed+1;
            }
            if(next<Gates && Target.Crossed(previous,rider.pos,rider.metres,out bool hit,out float t))
            {
                if(hit) hits++; else penalty+=3;
                float split=Score-(1-t)*Season.Dt;
                result.splits.Add(split);
                delta=Opponent!=null && Opponent.splits.Count>next?split-Opponent.splits[next]:0;
                next++;
                flash=hit?$"Gate {next}":"Missed   +3 s"; flashUntil=Elapsed+.86f;
            }
            if(rider.metres>=course.leg.end-.2f || course.finish.Along(rider.pos)>=0 && rider.metres>course.leg.end-5)
            {
                if(Abs(course.finish.Side(rider.pos))>course.finish.half-.64f) penalty+=3;
                penalty+=(Gates-next)*3;
                result.score=Score; result.raw=Elapsed; result.hits=hits;
                result.medal=course.Medal(Score,hits);
                improved=prior==null || Score<prior.score;
                award=game.Award(course.run,result,improved,night);
                finished=true;
            }
            else if(Elapsed>=180) finished=timeout=true;
        }
    }
}
