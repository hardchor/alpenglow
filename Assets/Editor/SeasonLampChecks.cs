using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckLamps()
        {
            v=Valley.Read(); count=0;
            Lighting();
            Debug.Log($"PASS lighting    {count} checks");
        }
        static void CheckEdges(Season g,Piste run)
        {
            int posts=0,collisions=0;
            float last=0,longest=0;
            foreach(var (pole,target) in new PisteEdges(g).Floodlights(run))
            {
                float d=run.path.Closest(target).metres;
                longest=Max(longest,d-last);
                last=d;
                posts++;
                void Conflict(string description)
                {
                    Debug.Log($"TRACE {run.name} light at {d:0} m {pole} overlaps {description}");
                    collisions++;
                }
                foreach(var b in g.s.buildings)
                {
                    if(Vector2.Distance(b.pos,pole)<b.spec.size+1) Conflict(b.type);
                    if(b.type!="bar") continue;
                    var diff=pole-b.pos;
                    float x=Vector2.Dot(diff,Valley.Right(b.Forward)),z=Vector2.Dot(diff,b.Forward);
                    var prefab=Resources.Load<GameObject>("Models/ApresBar_V"+b.level);
                    foreach(var render in prefab.GetComponent<LODGroup>().GetLODs()[0].renderers)
                    {
                        var bounds=render.bounds;
                        if(x>bounds.min.x && z>bounds.min.z && x<bounds.max.x && z<bounds.max.z) Conflict(render.name);
                    }
                }
                foreach(var c in v.village)
                    if(Vector2.Distance(c.at,pole)<c.radius+1) Conflict("village");
                foreach(var l in g.s.lifts)
                    if(l.cable.Footprint(pole)<2 || l.cable.CableDistance(pole)<3.8f ||
                       Vector2.Distance(l.top,pole)<7) Conflict(l.name);
                foreach(var r in g.s.runs)
                    if(r.path.Closest(pole).gap<r.width*.5f+.75f) Conflict(r.name);
            }
            longest=Max(longest,run.path.distance-last);
            Debug.Log($"TRACE {run.name}   {posts} floodlights   longest interval {longest:F1} m");
            Check(collisions==0,"Clear floodlight posts on "+run.name);
            Check(posts>=2 && longest<54,"Floodlight overlap on "+run.name);
        }
        static void Lighting()
        {
            var visit=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            var sun=visit.Trail(visit.s.show.run);
            var original=sun.path.Point(sun.path.distance*7.5f/8,-(sun.width/2+1));
            Check(!new PisteEdges(visit).Clear(original,sun,true),"Sun Meadow avoids the corner of the après-ski roof");
            CheckEdges(visit,sun);
            var fixture=Resources.Load<GameObject>("Models/Floodlight");
            int lenses=0;
            foreach(var part in fixture.GetComponentsInChildren<Transform>(true))
            {
                if(!part.name.Contains("Lens_")) continue;
                var lamp=Quaternion.Euler(0,PisteEdges.LampYaw(Vector2.zero,Vector2.up),0)*part.position;
                Check(lamp.z>1.8f && Abs(lamp.x)<1,"Lenses point onto the piste");
                lenses++;
            }
            Check(lenses==2*fixture.GetComponent<LODGroup>().lodCount,"Two lenses per detail level");
            for(int i=0;i<8;i++)
            {
                var g=Resort(i);
                CheckEdges(g,g.s.runs[0]);
            }
            int lamps=0;
            bool clear=true;
            for(int i=0;i<Valley.LampSlots;i++)
            {
                if(!v.RoadLamp(i,out var pole,out var light)) continue;
                float x=i*24-1200;
                foreach(var t in v.towns)
                    clear&=Abs(t.x-x)>19 && Abs(t.x+43-x)>7;
                clear&=pole==v.Beside(x,-5.7f) && light==v.Ground(v.Beside(x,-3.3f),1.55f);
                lamps++;
            }
            Check(clear && lamps==92,"Streetlights avoid platforms, crossings and ski bridges");
            Check(!v.RoadLamp(-1,out _,out _) && !v.RoadLamp(100,out _,out _),"Lamp coverage ends with the road");
            Check(Season.DuskAt(0)==0 && Season.DuskAt(8)>.1f && Season.DuskAt(11)==1 &&
                Season.DuskAt(22)>.5f && Season.DuskAt(24)==0,"Dusk, night and dawn");
        }
    }
}
