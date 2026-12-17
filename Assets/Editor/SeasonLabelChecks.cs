using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        static void Labels()
        {
            var sight=new Sightlines(v);
            // This Glemmtal triangle has a short ridge along its interior diagonal.
            var east=v.Ground(new Vector2(-1020.1f,-357.1f),.15f);
            var west=v.Ground(new Vector2(-1022.9f,-359.9f),.15f);
            Check(!sight.ClearTerrain(east,west) && !sight.ClearTerrain(west,east),"narrow ridge between grid lines");
            Check(sight.ClearTerrain(east+Vector3.up,west+Vector3.up),"above ridge");
            float fade=Sightlines.Opacity(44,40,0,63);
            Check(fade>0 && fade<1 && Sightlines.Opacity(44,48,0,63)==0,"distant guest fades");
            Check(Sightlines.Opacity(155,205,0,85)>0 && Sightlines.Opacity(155,205,82,85)==0,"centre of overhead view");
            var wall=new object();
            var origin=new Vector3(1,270,4);
            var dir=Valley.Forward(59);
            var eye=origin+Valley.Flat(dir)*18+Vector3.up;
            var target=origin-Valley.Flat(dir)*16+Vector3.up;
            sight.Wall(wall,origin,dir,4.5f,6.1f,9.1f,5.1f);
            Check(sight.Clear(eye,target),"below the lift roof");
            Check(!sight.Clear(eye+Vector3.up*11,target),"station roof blocks passenger");
            Check(sight.Clear(eye+Vector3.up*11,target,wall),"the station still has a sign");
            var side=Valley.Flat(Valley.Right(dir))*6;
            Check(sight.Clear(eye+Vector3.up*11+side,target+side),"beside the station");
            var hut=new object();
            sight.Wall(hut,origin,dir,1.8f,1.44f,3.35f);
            Check(!sight.Clear(eye,target) && sight.Clear(eye,target,hut),"operator hut blocks other labels");
            sight=new Sightlines(v);
            sight.Tree(origin,12);
            Check(!sight.Clear(eye,target),"spruce occlusion");
            Check(sight.Clear(eye+Vector3.up*28,target) && sight.Clear(eye+side,target+side),"clear of spruce");
            var g=Resort(0);
            sight.Rebuild(g);
            Check(sight.Clear(eye,target),"no stale objects on rebuild");
            var lift=g.s.lifts[0];
            var end=v.Ground(lift.bottom);
            Check(!sight.Clear(end+Vector3.up*17,end+Vector3.up*2),"real terminal canopy");
            Check(sight.Clear(end+Vector3.up*17,end+Vector3.up*2,lift),"click owned terminal");
        }
    }
}
