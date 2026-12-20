using System;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckFirstTracks()
        {
            CheckCareer();
            CheckStories();
            CheckFreeSki();
            CheckGlades();
            CheckMountainProjects();
            CheckLeague();
        }
        public static void CheckGlades()
        {
            count=0; v=Valley.Read();
            var g=Season.Playground(v);
            float maxGap=0,clean=0;
            int obstacles=0;
            foreach(var r in g.s.runs)
            {
                foreach(float d in new[]{-1f,1f})
                {
                    var q=g.FreeSki(r,false,false);
                    for(int i=0;i<620 && !q.finished;i++)
                    {
                        float steer=q.ticks<62?0:q.ticks<120?d:q.ticks<190?-d*.88f:Mathf.Clamp(-q.rider.side*.09f,-1,1);
                        q.Step(new Control(-1,steer,true,false));
                        maxGap=Max(maxGap,Abs(q.rider.side)-r.width*.5f);
                        clean=Max(clean,q.Form.gladeTotal);
                        if(q.flash=="Obstacle    +2 s") {obstacles++; break;}
                    }
                }
            }
            Check(maxGap>11 && clean>=10 && obstacles>0,$"glades {maxGap} clean {clean} obstacles {obstacles}");
            foreach(bool split in new[]{false,true})
            {
                var cup=new ThreePeaks();
                for(int heat=0;heat<3;heat++)
                {
                    g.PracticeConditions(cup.Surface,cup.Sky);
                    var r=g.s.runs.First(p=>p.plan==cup.Plan);
                    var first=g.FreeSki(r,false,true,split,true,cup.Surface);
                    Check(!cup.Advance(first),"finish before advancing");
                    while(!first.Complete)
                    {
                        float turn=heat==0?(first.ticks%60<30?.72f:-.72f):0;
                        first.Step(new Control(-1,turn,heat!=0,false,heat==1));
                        first.partner?.Step(new Control(-3,-turn,heat!=0,false,heat==1));
                    }
                    cup.Record(g.s,first);
                    int stars=cup.Combined(first);
                    Debug.Log($"TRACE cup {r.name} {split} {first.Score:F2}s  {first.Form.turns} turns  {first.Form.spins} spins    {stars} stars");
                    Check(stars==(heat+1)*(split?6:3),"gold at "+r.name);
                    if(heat<2) Check(cup.Advance(first) && !cup.Advance(first),"bank once");
                    else Check(!cup.Advance(first) && (split?g.s.teamStars==18:g.s.soloStars==9),"finish and record");
                }
            }
            var restored=Season.Restore(v,g.Save());
            Check(restored.s.soloStars==9 && restored.s.teamStars==18,"tour records");
            Debug.Log($"PASS glades {count} checks    outside {maxGap:0} m    clean {clean:0} m    {obstacles} obstacles");
        }
        public static void CheckFreeSki()
        {
            count=0; v=Valley.Read();
            var g=Season.Playground(v);
            var s=g.s;
            Check(s.runs.Count==8 && s.lifts.Count==8,"eight quick pistes "+s.runs.Count+" "+g.Message);
            var funds=s.cash;
            int startTick=s.tick;
            Check(startTick==4*Season.Hour && g.Weather.sun>.9f,"sunny midday start");
            var snow=g.Save();
            int jumps=0,spins=0;
            foreach(var r in s.runs)
                foreach(bool board in new[]{false,true})
                {
                    var q=g.FreeSki(r,board,true);
                    Check(q!=null && q.Gates==0 && q.count>0,"no gates "+r.name);
                    int n=0;
                    while(!q.finished && n++<5402) q.Step(new Control(-1,0,true,false));
                    Check(q.finished && !q.timeout && q.improved && q.Score>5 && q.peak>5,"free ski "+r.name+" "+q.Score);
                    Check(q.GhostAt(q.Elapsed*.5f,true) && q.ghost.metres>q.course.leg.start,"free replay");
                    Check(r.records.Count==(board?2:1),"records split by sport");
                }
            Check(s.cash==funds && s.people.Count==0 && s.tick==startTick && s.starts==0 && s.laps==0 &&
                s.best.Count==0 && s.sponsorWeek==0,"no resort or competition credit");
            var reload=Season.Restore(v,g.Save());
            Check(reload.s.runs.All(p=>p.records.Count==2),"personal bests loaded");
            var slope=s.runs.First(p=>p.plan==5);
            foreach(bool board in new[]{false,true})
            {
                var trial=g.FreeSki(slope,board,false);
                var p=trial.rider;
                Check(p.speed==0,"stationary countdown");
                trial.count=0;
                for(int i=0;i<10;i++) trial.Step(new Control(-1,0,false,false));
                Check(p.push>.75f && p.speed>0 && p.speed<4,"push from rest");
                Check(trial.GhostAt(trial.Elapsed,true) && Abs(p.push-trial.ghost.push)<.01f,"replay launch");
                p.speed=10;
                p.heading=Valley.Forward(Valley.Yaw(p.heading)+24);
                var heading=p.heading;
                for(int i=0;i<28;i++) trial.Step(new Control(-1,0,false,false));
                Check(Vector2.Angle(heading,p.heading)<.1f && trial.penalty==0,"neutral Direct holds world bearing");
                for(int i=0;i<10;i++) trial.Step(new Control(-1,0,false,true));
                Check(p.skid>.9f && p.plume>.3f,"loaded skid");
                for(int i=0;i<60;i++) trial.Step(new Control(-1,0,false,true));
                Check(p.speed==0 && p.plume==0 && p.push<.01f,"snow settles at rest");
                for(int i=0;i<10;i++) trial.Step(new Control(-1,0,false,false));
                Check(p.push>.75f && p.speed>0,"push after braking");
            }
            var duel=g.FreeSki(slope,false,false,true,true);
            var other=duel.partner;
            Check(other.rider.board && !duel.rider.board && other.count==duel.count,"pair start");
            for(int i=0;i<120;i++)
            {
                duel.Step(new Control(-1,i<108?0:-.8f,true,false));
                other.Step(new Control(-3,.6f,false,true));
            }
            Check(duel.rider.speed>other.rider.speed && duel.rider.side<other.rider.side && duel.rider.tuck>other.rider.tuck && duel.rider.bank<other.rider.bank,$"independent controls {duel.rider.speed} {other.rider.speed} {duel.rider.bank} {other.rider.bank}");
            for(int i=0;i<5300 && !duel.Complete;i++)
            {
                float side=i%60<30?.58f:-.58f;
                duel.Step(new Control(-1,side,false,false));
                other.Step(new Control(-3,0,false,false));
            }
            Check(duel.Complete && !other.timeout && !duel.timeout && duel.Form.turns>=2 && duel.Form.points>0,"carve and finish together");
            Check(!g.snow.Cells.Any(c=>c.churn>0),"no practice wear");
            g.snow.PracticeSnow(3);
            foreach(var r in s.runs)
            {
                var q=g.FreeSki(r,true,true,false,false,3);
                while(!q.finished) q.Step(new Control(-1,0,true,false,true));
                jumps+=q.Form.jumps; spins+=q.Form.spins;
                Debug.Log($"TRACE park {r.name} {q.Score:F2}s  air {q.Form.airtime:F2}  {q.Form.jumps} jumps  {q.Form.spins} spins");
            }
            Check(jumps>=4 && spins>0,"park jumps on real snow");
            g.PracticeConditions(1,1);
            Check(g.Dusk>.4f && g.snow.Cells.All(c=>c.jumpHeight==0),"sunset and park ramps removed");
            float Time(int surface)
            {
                g.PracticeConditions(surface,2);
                var run=g.FreeSki(slope,false,true,false,false,surface);
                while(!run.finished) run.Step(new Control(-1,0,true,false));
                return run.Score;
            }
            float groomed=Time(0),powder=Time(4),ice=Time(2);
            Check(ice<groomed && groomed<powder && g.Weather.cm>=20,$"surface drag {ice} {groomed} {powder}");
            Check(!ReferenceEquals(g.Weather,v.climate[0]) && new Season(v).Weather==v.climate[0],"practice leaves valley weather intact");
            var old=Season.Restore(v,snow);
            Check(old.s.runs.All(p=>p.records==null || p.records.Count==0),"original still separate");
            var run=old.s.runs[0];
            run.closed=true;
            Check(old.FreeSki(run,false,true)==null,"no drops onto a closed run");
            Debug.Log($"PASS free ski {count} checks    {jumps} jumps    {spins} spins");
        }
    }
}
