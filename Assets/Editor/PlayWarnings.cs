using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        IEnumerable Warnings()
        {
            // The same seed and plan pair as SeasonWinterChecks. The warning
            // precedes the closure, so a beacon drawn only on outage is late.
            g.Play();
            g.Speed(0);
            var game=g.Game;
            game.s.cash=200000;
            game.s.winter.seed=44;
            Check(game.Build(0) && game.Build(1),"weather test circuits");
            game.s.day=15;
            game.s.week=3;
            game.Advance(300);
            var e=game.s.incident;
            Check(e?.avalanche==false && e.phase=="Warning","power warning before service stops");
            var station=game.Chair(e.facility);
            g.Inspect(station.id);
            g.Open("Radio");
            yield return wait; yield return wait;
            Picture("power-warning");
            yield return null;
            Check(Shown("FaultBeacon") && station.Open,"warn at the moving lift");
            Click("watch-incident");
            yield return wait;
            Picture("power-supply");
            yield return null;
            Check(g.Page=="Follow" && g.Paused && Shown("FaultBeacon"),"follow the warning without starting the clock");
            game.Advance(e.ticks+1);
            yield return wait; yield return wait;
            Check(e.phase=="Offline" && station.blocked && Shown("Closure") && Shown("FaultBeacon"),"power cut closes the queue");
            Picture("power-cut");
            yield return null;
            g.Open("Radio");
            yield return wait;
            Click("rush-repair");
            Check(e.rush && e.Seconds==24,"dispatch an emergency crew");
            Click("watch-incident");
            yield return wait;
            game.Advance(e.ticks);
            yield return wait;
            yield return null;
            Check(!station.blocked && game.s.incident==null && g.Page==null && !Shown("FaultBeacon"),"resolve the power cut and clear the light");

            g.Play();
            g.Speed(0);
            game=g.Game;
            game.s.winter.seed=44;
            Check(game.Build(1),"open a steep piste");
            game.s.winter.load=45;
            game.Advance(300);
            e=game.s.incident;
            Check(e?.avalanche==true && e.phase=="Warning","high snow load above a working lift");
            var piste=game.Trail(e.facility);
            g.Open("Radio");
            yield return wait;
            Click("watch-incident");
            yield return wait;
            Check(g.Page=="Follow" && Shown("AvalancheWarning"),"see the sign at the predicted release");
            Picture("ridge-warning");
            yield return null;
            game.Advance(e.ticks);
            yield return wait; yield return wait;
            int count=game.Remaining(piste);
            Check(e.phase=="Clearing" && e.Front==e.start && count>0 && g.Root.Q<Button>("bulletin").text=="Radio   "+count+" left",
                "count people still descending instead of showing zero seconds");
            Picture("clearing");
            yield return null;
            while(game.s.tick<Season.LastLift && e.phase=="Clearing") game.Step();
            Check(e.phase=="Sliding" && piste.blocked,"wait for guests to leave before the slide");
            game.Advance(Season.Hz*6);
            yield return wait; yield return wait;
            var camera=Camera.main;
            var point=piste.path.Centre(e.Front);
            var screen=camera.WorldToViewportPoint(game.Terrain.Ground(point,4.6f));
            Check(screen.z>0 && Mathf.Abs(screen.x-.5f)<.06f && Mathf.Abs(screen.y-.5f)<.06f,"the camera follows the powder front");
            Check(!Shown("AvalancheWarning"),"closed barriers replace warnings");
            var debris=g.GetComponentsInChildren<MeshFilter>().Select(f=>f.sharedMesh)
                .FirstOrDefault(m=>m && m.name=="Avalanche debris");
            Check(debris && debris.vertexCount>1000,"lit moving powder, slabs and fragments");
            var frozen=debris.vertices;
            float stopped=e.Front;
            Picture("sliding");
            yield return wait;
            Check(g.Paused && stopped==e.Front && frozen.SequenceEqual(debris.vertices),"pause freezes the front and every clod");
            game.Advance(e.ticks);
            yield return wait; yield return wait;
            Check(e.phase=="Buried" && e.Front==e.end && Shown("Closure"),"see the end closure during debris removal");
            Check(debris.vertexCount>500,"deposits remain after the powder cloud settles");
            Picture("debris");
            yield return null;
            g.Open("Radio");
            yield return wait;
            game.Advance(e.ticks-Incident.CrewTicks-1);
            yield return wait;
            Check(g.Root.Q<Button>("rush-repair")!=null,"emergency crew can still save time");
            game.Step();
            yield return wait; yield return wait;
            var cash=game.s.cash;
            Check(g.Root.Q<Button>("rush-repair")==null && !game.Respond("rush") && game.s.cash==cash,
                "no emergency crew charge once routine work is as fast");
            game.Advance(e.ticks);
            yield return wait; yield return null;
            Check(debris.vertexCount==0,"clear snow deposits with the barriers");
            Check(!piste.blocked && game.s.incident==null && !Shown("AvalancheWarning"),"clear the piste when patrol finishes");
        }
    }
}
