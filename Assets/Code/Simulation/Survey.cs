using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable] public sealed class Product
    {
        public string key, name;
        public int cost, daily;
        public float size, rate;
        public bool IsLift => Route.IsSurface(key) || key == "chair" || key == "quad" || key == "gondola";
        public int MetrePrice=>key switch {"coveredCarpet"=>32,"carpet"=>21,"tbar" or "platter"=>11,_=>18};
        public bool IsTrail => key == "easy" || key == "sport" || key == "steep";
        public bool Food => key == "cafe" || key == "restaurant" || key == "bar";
        public bool Service => Food || key == "rental" || key == "school" || key == "lodge" || key == "bench";
        public bool Upgradeable => Service || IsLift;
        public int Price(int level, Tariff t) => FloorToInt(rate*(1+.32f*(level-1))*t.factor+.5f);
        public int Capacity(int level) => 3 + level*4;
    }

    [Serializable] public sealed class Place
    {
        public float x, y;
        public string name;
        public int metres;
        public Vector2 At => new(x,y);
    }
    [Serializable] public sealed class Chalet
    {
        public Vector2 at;
        public float yaw, scale, radius;
        public int style, floors, town;
        public string apres;
        public bool church;
        public string Model => !string.IsNullOrEmpty(apres) ? apres.Replace("'","")
            : church ? "Church" : $"Village{style+1}_F{Clamp(floors,1,3)}";
    }
    [Serializable] public sealed class Forecast
    {
        public string name;
        public int temperature, cm, wind;
        public int Wind => wind>0?wind:14;
        public float demand,sun,direction;
        public int[] hourly;
        public int Temperature(int hour) => hourly == null || hourly.Length == 0 ? temperature : hourly[Clamp(hour,0,hourly.Length-1)];
    }
    [Serializable] public sealed class Mission { public string name, description; public int target, prize; }
    [Serializable] public sealed class Deal { public string id, name, title, text; public int fee, prize, target; }
    [Serializable] public sealed class Offers { public string[] keys; }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class Valley
    {
        public Place[] towns, peaks;
        public Chalet[] village;
        public Product[] products;
        public Mission[] goals;
        public Deal[] deals;
        public Offers[] invitations;
        public Forecast[] climate;
        public string[] runNames, liftNames;
        public float hallYaw;
        public Product Product(string key)
        {
            if(FindProduct(key) is Product p) return p;
            throw new ArgumentException("Unknown product " + key);
        }
        public float Road(float x)
        {
            float u = Clamp((x + halfX) / 5,0,road.Length - 1.001f);
            return Lerp(road[(int)u],road[(int)u+1],u - (int)u);
        }
        public Vector2 AlongRoad(float x) => new Vector2(2,Road(x+1)-Road(x-1)).normalized;
        public Vector2 Beside(float x, float offset) => new(x,Road(x)-offset);
        public float Offset(Vector2 p) => Road(p.x)-p.y;
        public int Bank(Vector2 p) => Offset(p)<6 ? -1 : 1;
        public int District(float x)
        {
            int best=0;
            for (int i=1;i<towns.Length;i++) if (Abs(x-towns[i].x)<Abs(x-towns[best].x)) best=i;
            return best;
        }
        public static readonly int[] BaseLimits={-112,-22,32,122};
        public bool Base(Vector2 p)
        {
            float d=Offset(p);
            return d>=BaseLimits[0] && d<=BaseLimits[1] || d>=BaseLimits[2] && d<=BaseLimits[3];
        }
        public bool Inside(Vector2 p) => Abs(p.x)<=1080 && Abs(p.y)<=720;
        public bool Reserved(Vector2 p, float pad)
        {
            float d=Offset(p);
            if (d > -14-pad && d < 25+pad) return true;
            float x=p.x-towns[District(p.x)].x;
            return (Abs(x)<4+pad || Abs(x-43)<5+pad) && d > -35-pad && d < 42+pad;
        }
        public static float Yaw(Vector2 dir) => Atan2(dir.x,dir.y)*Rad2Deg;
        public static Vector2 Forward(float yaw) => new(Sin(yaw*Deg2Rad),Cos(yaw*Deg2Rad));
        public static Vector2 Local(Vector2 point, Vector2 forward, float x, float z) => point+Right(forward)*x+forward*z;
        public static int Skill(string grade) => grade == "easy" ? 0 : grade == "sport" ? 1 : 2;
        public static int RoundCash(float value) => FloorToInt(value+.5f);
    }

    public readonly struct Snap
    {
        public readonly Vector2 point;
        public readonly float metres, side, gap;
        public Snap(Vector2 point, float metres, Vector2 delta, Vector2 right)
        {
            this.point=point;
            this.metres=metres;
            side=Vector2.Dot(delta,right);
            gap=delta.magnitude;
        }
    }

    // A survey holds the sampled centreline, haul geometry or both for a paired project.
    public sealed partial class Route
    {
        public string kind, notes;
        [NonSerialized] public Vector2[] pins;
        public float climb, pitch, lowPoint, crest;
        public int peak;
        public int Peak => peak>0?peak:RoundToInt(pitch);
        [NonSerialized] public Rect bounds;
        public bool Downhill => distance>=14 && drop>=1.4f && climb<=2.65f;
        public int Lanes => seats==6 ? 3 : seats;
        public float PenWidth => (Lanes-1)*.92f+1.4f;
        // Reader1 is the positive-X end of the mirrored FBX queue.
        public int LaneNumber(int index) => Lanes-index;
        public float LaneX(int i) => QueueX+(i-(Lanes-1)*.5f)*1.84f;
        public Vector2 Station(float x, float depth) => Valley.Local(bottom,Uphill,x,-depth);
        public Vector2 Pen(Vector2 p)
        {
            var diff=p-bottom;
            return new Vector2(Vector2.Dot(diff, Valley.Right(Uphill)),-Vector2.Dot(diff,Uphill));
        }
        public float Footprint(Vector2 p)
        {
            var local=Pen(p);
            float dx=Abs(local.x-QueueX), d=local.y;
            float pen=new Vector2(Max(0,dx-PenWidth-.2f),Max(0,Max(d-16.75f,1-d))).magnitude;
            if(SurfaceLift) return Min(pen,Max(0,Vector2.Distance(p,bottom)-(Carpet?1.4f:2.2f)));
            float housing=new Vector2(Max(0,dx-4.14f),Max(0,Abs(d+1.7f)-2.25f)).magnitude;
            float hut=new Vector2(Max(0,Abs(local.x+6.75f)-2.32f),Max(0,Abs(d)-2.38f)).magnitude;
            return Min(pen,Min(housing,hut));
        }
        public float CableDistance(Vector2 pos) => Vector2.Distance(pos,bottom+Uphill*Clamp(Vector2.Dot(pos-bottom,Uphill),0,span));
        public Vector2 Mast(int i) => Vector2.Lerp(bottom,top,(float)i/(masts.Length-1));

        public void Measure(Valley map)
        {
            if(line == null || line.Length<2) return;
            Vector2 lo=line[0], hi=lo;
            float floor=map.Height(lo), trough=0;
            climb=pitch=0;
            for(int i=1;i<line.Length;i++)
            {
                var p=line[i];
                float h=map.Height(p), t=distance*i/(line.Length-1);
                if(h<floor) { floor=h; trough=t; }
                if(h-floor>climb) { climb=h-floor; lowPoint=trough; crest=t; }
                if(i>=8) pitch=Max(pitch,Atan((map.Height(line[i-8])-h)*(line.Length-1)/(8*distance))*Rad2Deg);
                lo=Vector2.Min(lo,p);
                hi=Vector2.Max(hi,p);
            }
            bounds=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }
        public bool Near(Vector2 p, float pad) => p.x>=bounds.xMin-pad && p.x<=bounds.xMax+pad
            && p.y>=bounds.yMin-pad && p.y<=bounds.yMax+pad;

        public Snap Closest(Vector2 p, float from=0, float to=float.PositiveInfinity)
        {
            float scale=(line.Length-1)/distance;
            int first=Clamp((int)(from*scale),0,line.Length-2), last=Clamp(CeilToInt(Min(distance,to)*scale),first+1,line.Length-1);
            float best=float.PositiveInfinity, index=first;
            for (int i=first;i<last;i++)
            {
                var v=line[i+1]-line[i];
                var w=p-line[i];
                float a=Clamp01(Vector2.Dot(w,v)/Max(.0000001f,v.sqrMagnitude));
                float sq=(w-v*a).sqrMagnitude;
                if(sq<best) { best=sq; index=i+a; }
            }
            float d=Clamp(index/scale,from,Min(distance,to));
            var pos=Centre(d);
            return new Snap(pos,d,p-pos,Valley.Right(Direction(d)));
        }

        public static Route Draw(Valley map, IList<Vector2> points, string grade, float width)
        {
            if(points.Count<2) return null;
            var raw=new List<Vector2>{points[0]};
            var arcs=new List<float>{0};
            float length=0;
            for(int k=1;k<points.Count;k++)
            {
                Vector2 a=points[Max(0,k-2)], b=points[k-1], c=points[k], f=points[Min(points.Count-1,k+1)];
                int n=CeilToInt(Vector2.Distance(b,c)/1.45f);
                for(int j=1;j<=n;j++)
                {
                    float t=(float)j/n, u=1-t;
                    var p=Vector2.Lerp(b,c,t*t*(3-2*t)) + (c-a)*(.45f*t*u*u) - (f-b)*(.45f*t*t*u);
                    float step=Vector2.Distance(raw[^1],p);
                    if(step<.0001f) continue;
                    length+=step;
                    raw.Add(p);
                    arcs.Add(length);
                }
            }
            if(length<.1f) return null;
            int count=CeilToInt(length), after=1;
            var nodes=new Vector2[count+1];
            for(int i=0;i<=count;i++)
            {
                float d=i*length/count;
                while(after<raw.Count-1 && arcs[after]<d) after++;
                nodes[i]=Vector2.Lerp(raw[after-1],raw[after],(d-arcs[after-1])/(arcs[after]-arcs[after-1]));
            }
            var item=map.Product(grade);
            var route = new Route {
                line=nodes, pins=new List<Vector2>(points).ToArray(), distance=length,
                grade=grade, width=width, drop=map.Height(nodes[0])-map.Height(nodes[^1]),
                cost=item.cost+Valley.RoundCash(length*width*.3f),daily=item.daily
            };
            route.Measure(map);
            return route;
        }

        public static Route Cable(Valley map, Vector2 basePoint, Vector2 summit, string kind)
        {
            var product=map.Product(kind);
            float distance=Vector2.Distance(basePoint,summit);
            if(distance < .1f) return null;
            if(IsSurface(kind)) return SurfaceLine(map,basePoint,summit,product,distance);
            int n=Max(2,CeilToInt(distance/43)), step=kind=="gondola" ? 31 : 20;
            const float size=2.53f;
            int chairs=CeilToInt(2*(distance+PI*size)/step);
            var result=new Route {
                kind=kind,type=product.name,bottom=basePoint,top=summit,span=distance,radius=size,
                liftPrice=product.cost+Valley.RoundCash(product.MetrePrice*distance),liftDaily=product.daily,
                count=chairs,spacing=step,length=step*chairs,turn=(step*chairs-2*distance)/2,
                speed=product.rate,seats=(int)product.size,masts=new float[n+1]
            };
            var poles=result.masts;
            for(int i=0;i<=n;i++) poles[i]=map.Height(result.Mast(i))+(i==0 || i==n ? 5.7f : 10.4f);
            var side=Valley.Right(result.Uphill)*size;
            for(int i=0;i<n;i++)
            {
                float raise=0;
                for(int j=1;j<24;j++)
                {
                    float t=j/24f, share=(i>0?1-t:0)+(i<n-1?t:0);
                    var p=Vector2.Lerp(result.Mast(i),result.Mast(i+1),t);
                    float floor=Max(map.Height(p-side),map.Height(p+side));
                    float clearance=4.25f+1.35f*Min(1,share*3);
                    float h=Lerp(poles[i],poles[i+1],t)-4.5f*t*(1-t);
                    raise=Max(raise,(floor+clearance-h)/share);
                }
                if(i>0) poles[i]+=raise;
                if(i<n-1) poles[i+1]+=raise;
            }
            return result;
        }
    }
}
