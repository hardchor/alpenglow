using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckRace()
        {
            v=Valley.Read(); count=0;
            Races();
            Debug.Log($"PASS slalom    {count} checks");
        }
        // Only normal controls. No moving the rider, skipping gates or moving the finish.
        internal static void RaceCourse(Slalom race)
        {
            for(int i=0;i<5800 && !race.finished;i++)
            {
                var p=race.rider;
                var q=race.course.run.path;
                float d=p.metres;
                var target=race.Target;
                var tangent=q.Direction(d);
                float wanted=Vector2.Dot(target.pos-q.Centre(target.metres),Valley.Right(q.Direction(target.metres)));
                float ratio=p.side/q.width;
                float angle=Atan2(wanted-p.side,Max(3,target.metres-d-2));
                float heading=DeltaAngle(Valley.Yaw(tangent),Valley.Yaw(p.heading))*Deg2Rad;
                float steer=(angle*1.35f-.35f*heading+ratio*Abs(ratio)*3)/.76f;
                race.Step(new Control(-1,Clamp(steer,-1,1),Abs(steer)<.15f,false));
            }
        }
        static void Races()
        {
            for(int i=0;i<8;i++)
            {
                var g=Resort(i,50000);
                var run=g.s.runs[0];
                g.BookLights(run);
                var race=g.Race(run,i%2==1,true);
                Check(race!=null && race.night && race.Gates>=3,"course "+i);
                int start=g.s.tick;
                double before=g.s.cash;
                RaceCourse(race);
                Debug.Log($"TRACE race {i} {run.name} {race.hits}/{race.Gates} in {race.Elapsed:F2} +{race.penalty} • {Course.Tier(race.result.medal)} €{race.award}");
                Check(race.finished && !race.timeout && race.Elapsed<100,"complete "+i);
                Check(race.next==race.Gates && race.hits>0,"crossings "+i);
                Check(g.s.tick==start && g.s.people.Count==0 && g.s.cash==before+race.award,"private clock and payment");
                Check(g.s.best.Count==1 && g.s.best[0].score==race.Score && race.GhostAt(1,true),"record");
                var again=Season.Restore(v,g.Save());
                var replay=again.Race(again.s.runs[0],i%2==1,true);
                // From rest the ghost can still be within the 1.9 m exclusion
                // radius at one second. Test the saved sample and visibility separately.
                Check(replay.Opponent!=null,"personal best restored");
                bool shown=replay.GhostAt(1);
                Check(replay.ghost.pos==race.ghost.pos &&
                    shown==(Vector2.Distance(replay.rider.pos,race.ghost.pos)>=1.9f),"replay restore");
                var startPos=replay.rider.pos;
                replay.rider.pos=replay.ghost.pos;
                Check(!replay.GhostAt(1),"personal best does not obscure rider");
                replay.rider.pos+=Vector2.right*1.95f;
                Check(replay.GhostAt(1) && !replay.GhostAt(.3f),"separated ghost visible after launch");
                replay.rider.pos=startPos;
                Check(race.GhostAt(0,true),"standalone replay begins on starting line");
                RaceCourse(replay);
                Check(!replay.improved && replay.award==0,"no repeat prize");
                var original=again.s.best[0];
                original.line="old course";
                var moved=again.Race(again.s.runs[0],i%2==1,true);
                Check(moved.prior==null && moved.Opponent==null && !moved.GhostAt(1),"changed gates cannot set the race target");
                original.line=null;
                Check(again.Race(again.s.runs[0],i%2==1,true).prior==original,"legacy local times survive");
                Check(again.Race(again.s.runs[0],i%2!=1,false).prior==null,"separate boards");
                var gate=race.course.gates[0];
                Check(gate.Crossed(gate.pos-gate.dir,gate.pos+gate.dir,gate.metres,out var hit,out var t) && hit && Abs(t-.5f)<.001f,"gate time");
                var outside=gate.pos+Valley.Right(gate.dir)*(gate.half+.01f);
                Check(gate.Crossed(outside-gate.dir,outside+gate.dir,gate.metres,out hit,out t) && !hit,"miss");
            }
        }
    }
}
