using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    // Sign and pointer visibility use the same terrain triangles and building footprints.
    public sealed class Sightlines
    {
        readonly Valley map;
        readonly List<Solid> solids=new();
        readonly Dictionary<int,List<Spruce>> bins=new();
        struct Solid
        {
            public object owner;
            public Vector3 origin;
            public Vector2 forward;
            public float width,depth,top,bottom;
        }
        struct Spruce
        {
            public Vector3 root;
            public float height;
            public object owner;
        }
        public Sightlines(Valley valley) => map=valley;

        static int Cell(float x,float z) => FloorToInt(x/20)*4096+FloorToInt(z/20);
        public void Tree(Vector3 root,float height,object owner=null)
        {
            int bin=Cell(root.x,root.z);
            if(!bins.TryGetValue(bin,out var group)) bins[bin]=group=new List<Spruce>();
            group.Add(new Spruce {root=root,height=height,owner=owner});
        }
        public void Wall(object owner,Vector3 origin,Vector2 forward,float halfWidth,float halfDepth,float top,float bottom=-2)
        {
            solids.Add(new Solid{owner=owner,origin=origin,forward=forward,width=halfWidth,depth=halfDepth,
                top=top+origin.y,bottom=bottom+origin.y});
        }
        public void Rebuild(Season g)
        {
            solids.Clear();
            foreach(var group in bins.Values) group.Clear();
            for(int town=0;town<map.towns.Length;town++)
                for(int side=-1;side<=1;side+=2)
                {
                    var p=map.Shelter(town,side);
                    var axis=map.ShelterAxis(town,side);
                    Wall(null,map.Ground(p),axis,3.88f,1.56f,4.08f,3.34f);
                    Wall(null,map.Ground(p+axis*side*.87f),axis,3.07f,.076f,3.34f,.55f);
                }
            foreach(var h in map.village)
            {
                float k=h.scale;
                Wall(h,map.Ground(h.at),Forward(h.yaw),k*(h.church?4.7f:5.48f),k*(h.church?7.2f:4.26f),
                    k*(h.church?10:h.floors*3.1f+1.6f));
            }
            foreach(var b in g.s.buildings)
            {
                if(b.type=="pine") Tree(map.Ground(b.pos),12,b);
                if(!b.spec.Food && b.type!="school" && b.type!="rental" && b.type!="lodge" && b.type!="gate") continue;
                float r=b.spec.size;
                int floors=(b.type=="gate" || b.type=="lodge"?3:2)+(b.level>=3?1:0);
                Wall(b,Flat(b.pos)+Vector3.up*Terraces.Base(map,b),b.Forward,r*.92f,r*.72f,floors*2.83f+1);
            }
            foreach(var l in g.s.lifts)
            {
                if(l.cable.SurfaceLift) continue;
                var dir=l.cable.Uphill;
                for(int i=0;i<2;i++)
                {
                    var p=i==0?l.bottom:l.top;
                    Wall(l,map.Ground(p),dir,4.5f,6.1f,9.1f,5.1f);
                    Wall(l,map.Ground(l.cable.Hut(i==1)),dir,1.84f,1.44f,3.35f);
                }
            }
        }

        // Height and eye ray are linear inside a triangle. At every boundary of
        // Valley.Height, test both grid axes and the diagonal (north is -web Z).
        public bool ClearTerrain(Vector3 eye,Vector3 target)
        {
            var d=eye-target;
            bool Crosses(float start,float delta)
            {
                if(Abs(delta)<1e-5f) return false;
                float step=Sign(delta)*map.cell;
                float first=(Floor(start/step)+1)*step;
                for(float t=(first-start)/delta;t<1;t+=step/delta)
                    if(map.Height(new Vector2(target.x+d.x*t,target.z+d.z*t))>target.y+d.y*t+.025f) return true;
                return false;
            }
            float x=map.halfX+target.x,z=map.halfZ-target.z;
            return !Crosses(x,d.x) && !Crosses(z,-d.z) && !Crosses(x-z,d.x+d.z);
        }

        static bool Clip(float p,float d,float low,float high,ref float first,ref float last)
        {
            if(Abs(d)<1e-7f) return p>=low && p<=high;
            float a=(low-p)/d,b=(high-p)/d;
            first=Max(first,Min(a,b));
            last=Min(last,Max(a,b));
            return first<last;
        }
        public bool Clear(Vector3 eye,Vector3 target,object owner=null)
        {
            if(!ClearTerrain(eye,target)) return false;
            var d=eye-target;
            Vector2 ray=new(d.x,d.z);
            foreach(var b in solids)
            {
                if(owner!=null && b.owner==owner || Min(eye.y,target.y)>b.top || Max(eye.y,target.y)<b.bottom) continue;
                Vector2 v=new(target.x-b.origin.x,target.z-b.origin.z);
                if(Abs(v.x)>Abs(ray.x)+16 || Abs(v.y)>Abs(ray.y)+16) continue;
                var side=Right(b.forward);
                float lo=0,hi=1;
                if(Clip(target.y,d.y,b.bottom,b.top,ref lo,ref hi) &&
                    Clip(Vector2.Dot(v,b.forward),Vector2.Dot(ray,b.forward),-b.depth,b.depth,ref lo,ref hi) &&
                    Clip(Vector2.Dot(v,side),Vector2.Dot(ray,side),-b.width,b.width,ref lo,ref hi)) return false;
            }
            // Only the dense centre of a spruce hides its subject. Nodes behind
            // the eye or beyond the person are outside this segment.
            float sq=ray.sqrMagnitude;
            int samples=Max(1,CeilToInt(Sqrt(sq)/16)),previous=int.MinValue;
            for(int i=0;i<=samples;i++)
            {
                float f=(float)i/samples;
                int bin=Cell(target.x+d.x*f,target.z+d.z*f);
                if(bin==previous) continue;
                previous=bin;
                for(int x=-1;x<=1;x++)
                    for(int z=-1;z<=1;z++)
                    {
                        if(!bins.TryGetValue(bin+x*4096+z,out var group)) continue;
                        foreach(var tree in group)
                        {
                            if(owner!=null && owner==tree.owner) continue;
                            Vector2 diff=new(tree.root.x-target.x,tree.root.z-target.z);
                            float t=sq<1e-6f?0:Clamp01(Vector2.Dot(diff,ray)/sq);
                            float h=target.y+t*d.y-tree.root.y;
                            if(h<0 || h>=tree.height) continue;
                            float radius=h<tree.height*.1f?.2f:(tree.height-h)*.16f;
                            if((diff-t*ray).sqrMagnitude<radius*radius) return false;
                        }
                    }
            }
            return true;
        }

        // Find the closest approach between the view of a rider and an
        // upright passer-by. The capsule includes a pole at the lens, but
        // narrows toward the rider so the people beside them remain visible.
        public static float Foreground(Vector3 eye,Vector3 rider,Vector3 feet,float width=.68f,float height=2.38f)
        {
            var ray=rider-eye;
            float length=ray.sqrMagnitude;
            if(length<.01f) return 1;
            var offset=feet-eye;
            float ahead=Vector3.Dot(offset+Vector3.up*(height*.5f),ray);
            if(ahead>=length || ahead<0 && offset.sqrMagnitude>16) return 1;
            float horizontal=ray.x*ray.x+ray.z*ray.z;
            float u=Clamp01((offset.x*ray.x+offset.z*ray.z)/Max(.001f,horizontal));
            // Outside the upright section the closest point is on an end cap.
            float y=Clamp(ray.y*u-offset.y,0,height);
            offset.y+=y;
            float k=Clamp01(Vector3.Dot(ray,offset)/length);
            float gap=(offset-ray*k).magnitude;
            float radius=width+.44f*Clamp01(1-2*k);
            float edge=SmoothStep(0,1,(gap-radius)/.61f);
            // Abreast on a station island two passengers are 68 cm apart.
            // A slight camera angle should not make one look translucent.
            float inFront=(length-ahead)/Sqrt(length);
            float behind=SmoothStep(0,1,(1-inFront)/.6f);
            return Max(edge,behind);
        }

        public static float Opacity(float reach,float distance,float fromCentre,float pitch)
        {
            float factor=distance/reach;
            if(factor>.85f && pitch>36.67f && reach>=100)
                factor=Min(factor,Max(fromCentre/(reach*.34f),factor/1.6f));
            return SmoothStep(0,1,(1-factor)/.16f);
        }
    }

    internal sealed partial class AlpineWorld
    {
        public Sightlines Sight {get; private set;}
        void RebuildSightlines(Season g)
        {
            Sight??=new Sightlines(map);
            Sight.Rebuild(g);
            foreach(var tree in trees)
                Sight.Tree(new Vector3(tree.pose.m03,tree.pose.m13,tree.pose.m23),tree.scale*12);
        }
    }
}
