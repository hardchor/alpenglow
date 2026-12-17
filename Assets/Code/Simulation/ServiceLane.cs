using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class ServiceLane
    {
        public Vector2[] path;
        public float[] distance;
        public float Length => distance[^1];
        public Vector2 Point(float d)
        {
            if(d<=0) return path[0];
            if(d>=Length) return path[^1];
            int i=Array.BinarySearch(distance,d);
            if(i>=0) return path[i];
            i=~i;
            return Vector2.Lerp(path[i-1],path[i],InverseLerp(distance[i-1],distance[i],d));
        }
        public Vector2 Facing(float d) => (Point(d+2.7f)-Point(d-2.7f)).normalized;

        public Vector2 Track(float d,float offset)
        {
            var p=Point(d);
            if(offset==0) return p;
            float taper=Clamp01(Min(d,Length-d)/10);
            return p+Valley.Right(Facing(d))*(offset*taper);
        }

        internal static ServiceLane Survey(Piste r, int pass,int total,Footpaths machines)
        {
            var q=r.path;
            float pad=Min(9,q.distance*.15f);
            float a=pad,b=q.distance-pad;
            while(a<Min(52,q.distance*.45f) && machines.Blocked(q.Centre(a))) a+=.5f;
            while(b>Max(q.distance-52,q.distance*.55f) && machines.Blocked(q.Centre(b))) b-=.5f;
            if(machines.Blocked(q.Centre(a)) || machines.Blocked(q.Centre(b)) || b-a<6) return null;
            bool down=pass%2==1;
            float limit=Max(0,(r.width-Snowpack.Width)*.5f);
            float shift=Lerp(-limit,limit,pass/(float)(total-1));
            var points=new List<Vector2>{q.Centre(down?a:b)};
            int n=CeilToInt((b-a)/2.8f);
            for(int i=1;i<=n;i++)
            {
                float d=Lerp(down?a:b,down?b:a,(float)i/n);
                float side=shift*SmoothStep(0,1,Min(d-a,b-d)/14);
                var next=q.Point(d,side);
                if(machines.Blocked(next))
                {
                    bool found=false;
                    for(float gap=.6f;gap<r.width && !found;gap+=.6f)
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            float lane=side+gap*sign;
                            if(Abs(lane)>r.width*.5f-1.6f) continue;
                            var option=q.Point(d,lane);
                            if(machines.Blocked(option)) continue;
                            next=option; found=true;
                            break;
                        }
                    if(!found) continue;
                }
                var prev=points[^1];
                if((prev-next).sqrMagnitude<.04f) continue;
                if(!machines.Clear(prev,next))
                {
                    var path=machines.Path(prev,next);
                    foreach(var p in path)
                    {
                        if((points[^1]-p).sqrMagnitude<.01f) continue;
                        if(q.Closest(p).gap>r.width*.55f+8 || !machines.Clear(points[^1],p)) return null;
                        points.Add(p);
                    }
                    if(!machines.Clear(points[^1],next)) return null;
                }
                if((points[^1]-next).sqrMagnitude>.0001f) points.Add(next);
            }
            if(points.Count<2) return null;
            for(int j=0;j<7;j++)
                for(int i=1;i<points.Count-1;i++)
                {
                    var after=Vector2.Lerp(points[i],(points[i-1]+points[i+1])*.5f,.56f);
                    if(machines.Clear(points[i-1],after) && machines.Clear(after,points[i+1])) points[i]=after;
                }
            var lanePath=new ServiceLane { path=points.ToArray(),distance=new float[points.Count] };
            for(int i=1;i<points.Count;i++)
                lanePath.distance[i]=lanePath.distance[i-1]+Vector2.Distance(points[i-1],points[i]);
            return lanePath;
        }
    }
}
