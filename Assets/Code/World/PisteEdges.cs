using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    // Piste furniture is rebuilt with the facilities. A chalet roof can extend
    // beyond its circular construction plot, especially at a rotated corner.
    public sealed class PisteEdges
    {
        readonly Season g;
        readonly List<(Building building,Bounds bounds)> footprints=new();
        public PisteEdges(Season game)
        {
            g=game;
            var cache=new Dictionary<string,Bounds>();
            foreach(var b in g.s.buildings)
            {
                string id=AlpineWorld.ModelFor(b);
                if(!cache.TryGetValue(id,out var box))
                {
                    var model=Resources.Load<GameObject>("Models/"+id);
                    var parts=model.GetComponent<LODGroup>().GetLODs()[0].renderers;
                    box=parts[0].bounds;
                    for(int i=1;i<parts.Length;i++) box.Encapsulate(parts[i].bounds);
                    cache.Add(id,box);
                }
                footprints.Add((b,box));
            }
        }

        public bool Clear(Vector2 p,Piste run,bool tall=false)
        {
            if(!g.map.Inside(p) || g.map.Reserved(p,.4f)) return false;
            foreach(var other in g.s.runs)
            {
                if(other==run && !tall) continue;
                float gap=other.width*.5f+(tall?1:2);
                if(other.path.Near(p,gap) && other.path.Closest(p).gap<gap) return false;
            }
            foreach(var lift in g.s.lifts)
            {
                var q=lift.cable;
                if(q.Footprint(p)<2 || (q.top-p).sqrMagnitude<64 ||
                   (tall || q.SurfaceLift) && q.CableDistance(p)<4.4f) return false;
            }
            foreach(var c in g.map.village)
                if((c.at-p).sqrMagnitude<(c.radius+1)*(c.radius+1)) return false;
            float margin=tall?1.1f:.4f;
            foreach(var (b,box) in footprints)
            {
                var d=p-b.pos;
                if(d.sqrMagnitude<(b.spec.size+margin)*(b.spec.size+margin)) return false;
                float x=Vector2.Dot(d,Right(b.Forward)),z=Vector2.Dot(d,b.Forward);
                if(Abs(x-box.center.x)<box.extents.x+margin && Abs(z-box.center.z)<box.extents.z+margin)
                    return false;
            }
            return true;
        }

        // The imported lamps project along local +X.
        public static float LampYaw(Vector2 pole,Vector2 target) => Yaw(target-pole)-90;

        public IEnumerable<(Vector2 pole,Vector2 target)> Floodlights(Piste run)
        {
            var q=run.path;
            int n=Clamp(CeilToInt(q.distance/27),3,64);
            float step=q.distance/n;
            float stride=Min(4,step*.16f);
            float[] offsets={0,stride,-stride,2*stride,-2*stride};
            for(int i=0;i<n;i++)
            {
                // Prefer alternating banks. Try the opposite bank, then a short
                // distance either way inside this interval before skipping it.
                float middle=(i+.5f)*step;
                float side=(i%2==0?1:-1)*(run.width*.5f+1.36f);
                foreach(float offset in offsets)
                {
                    float d=middle+offset;
                    var p=q.Point(d,side);
                    if(!Clear(p,run,true))
                    {
                        p=q.Point(d,-side);
                        if(!Clear(p,run,true)) continue;
                    }
                    yield return (p,q.Centre(d));
                    break;
                }
            }
        }
    }
}
