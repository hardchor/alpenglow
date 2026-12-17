using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckSurvey()
        {
            count=0; v=Valley.Read();
            Survey();
            Debug.Log($"PASS route planner    {count} checks");
        }
        static void Survey()
        {
            var g=Resort(-1,200000);
            var refLine=v.routes[0];
            var reversed=g.Revise(Route.Draw(v,refLine.pins,refLine.grade,refLine.width),"reverse");
            var backwards=Route.Draw(v,reversed,refLine.grade,refLine.width);
            Check(backwards.drop<0 && !backwards.Downhill && g.CheckPiste(backwards)!=null,"Uphill rejected");
            var original=g.Revise(backwards,"reverse");
            Check(Route.Draw(v,original,refLine.grade,refLine.width).Downhill,"Reverse restores descent");
            var curve=new List<Vector2>{refLine.line[0],refLine.Centre(refLine.distance*.74f),
                refLine.Centre(refLine.distance*.23f),refLine.line[^1]};
            var bumpy=Route.Draw(v,curve,"easy",19);
            Check(bumpy.climb>2.65f,"Uphill warning");
            var start=g.Revise(bumpy,"crest");
            var end=g.Revise(bumpy,"dip");
            Check(start!=null && start[0]==bumpy.Centre(bumpy.crest) && start[^1]==curve[^1],"Start at crest");
            Check(end!=null && end[0]==curve[0] && end[^1]==bumpy.Centre(bumpy.lowPoint),"Trim to dip");
            var detour=g.Revise(bumpy,"detour");
            Check(detour!=null && detour[0]==curve[0] && detour[^1]==curve[^1] &&
                g.CheckPiste(Route.Draw(v,detour,"easy",19))==null,"Skiable detour between same ends");
            Check(g.s.cash==200000 && g.s.runs.Count==0,"Preview has no charge");
            var run=g.BuildTrail(refLine.grade,original,refLine.width);
            Check(run!=null && g.net.trips.Count==0,"Draw piste first");
            var cable=g.ConnectionFor(run);
            Check(cable!=null,"Propose a return chair");
            Check(g.BuildCable("chair",cable.bottom,cable.top)!=null && g.net.active.Contains(run.id),
                "Proposed chair actually connects");
            var restored=Season.Restore(v,g.Save());
            Check(restored.Trail(run.id).path.distance==run.path.distance && restored.net.active.Contains(run.id),"Drawn circuit persists");
        }
    }
}
