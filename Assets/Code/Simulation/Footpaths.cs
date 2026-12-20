using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Geometry common to approaches, return trips and patrol. The station lanes themselves are
    // controlled by the station once a guest reaches the entrance.
    internal sealed class Footpaths
    {
        const int Stride=4096;
        readonly HashSet<int> occupied=new();
        // Passengers often leave a bus in the same metre square. A* uses
        // that square and the exact destination. Recheck the direct line
        // from the actual feet before reusing a detour.
        readonly Dictionary<(int origin,Vector2 to),Vector2[]> routes=new();
        const int Side=8, Across=Stride/Side;
        readonly bool[] nearObstacle=new bool[Across*Across];
        static int Block(int key) => key/(Stride*Side)*Across+key%Stride/Side;
        void Reset()
        {
            occupied.Clear();
            routes.Clear();
            Array.Clear(nearObstacle,0,nearObstacle.Length);
        }
        readonly List<(int key,float cost)> frontier=new();
        readonly Dictionary<int,(float g,int prev)> best=new();
        static int Encode(int x,int y) => x+2048+(y+2048)*Stride;
        static int Tile(Vector2 p) => Encode(RoundToInt(p.x),RoundToInt(p.y));
        static Vector2 Pos(int k) => new(k%Stride-2048,k/Stride-2048);
        public bool Blocked(Vector2 p) => occupied.Contains(Tile(p));
        void Add(Vector2 p,float radius,Func<Vector2,bool> test=null)
        {
            for(int y=FloorToInt(p.y-radius);y<=p.y+radius;y++)
                for(int x=FloorToInt(p.x-radius);x<=p.x+radius;x++)
                {
                    var q=new Vector2(x,y);
                    if(test!=null ? !test(q) : (q-p).sqrMagnitude>=radius*radius) continue;
                    int key=Encode(x,y);
                    if(!occupied.Add(key)) continue;
                    int block=Block(key);
                    for(int j=-1;j<=1;j++)
                        for(int i=-1;i<=1;i++)
                        {
                            int index=block+j*Across+i;
                            if((uint)index<nearObstacle.Length) nearObstacle[index]=true;
                        }
                }
        }
        public void Set(Valley map,ResortData s)
        {
            Reset();
            foreach(var c in map.village) Add(c.at,c.radius*.93f+.6f);
            foreach(var b in s.buildings) if(b.type!="plaza") Add(b.pos,b.spec.size*.82f+.56f);
            foreach(var l in s.lifts)
            {
                Add(l.bottom,19,p=>l.cable.Footprint(p)<.77f && l.cable.Pen(p).y<15.43f);
                Add(l.top,3.8f);
                if(l.cable.SurfaceLift)
                    for(float d=0;d<l.cable.span;d+=2) Add(l.bottom+l.cable.Uphill*d,2.9f);
                if(!l.cable.SurfaceLift) Add(l.cable.Hut(true),3.12f);
                for(int i=1;i<l.cable.masts.Length-1;i++) Add(l.cable.Mast(i),1.39f);
            }
        }
        public void ForMachines(Valley map,ResortData s)
        {
            Reset();
            const float swept=7.15f;
            foreach(var c in map.village) Add(c.at,c.radius+swept);
            foreach(var b in s.buildings) Add(b.pos,b.spec.size+swept);
            foreach(var l in s.lifts)
            {
                Add(l.bottom,28,p=>l.cable.Footprint(p)<swept+1.1f);
                Add(l.top,4.5f+swept);
                if(l.cable.SurfaceLift)
                    for(float d=0;d<l.cable.span;d+=3) Add(l.bottom+l.cable.Uphill*d,3+swept);
                if(!l.cable.SurfaceLift) Add(l.cable.Hut(true),3.4f+swept);
                for(int i=1;i<l.cable.masts.Length-1;i++) Add(l.cable.Mast(i),1+swept);
            }
        }
        public bool Clear(Vector2 a,Vector2 b)
        {
            int steps=CeilToInt(Vector2.Distance(a,b)*2);
            var d=b-a;
            for(int i=1;i<=steps;i++)
            {
                float t=(float)i/steps;
                int key=Encode(RoundToInt(a.x+d.x*t),RoundToInt(a.y+d.y*t));
                // No obstacle in this block or its eight neighbours. The
                // next seven metres cannot reach one, even after rounding.
                if((uint)key<Stride*Stride && !nearObstacle[Block(key)]) i+=2*(Side-1);
                else if(occupied.Contains(key)) return false;
            }
            return true;
        }

        void Push(int k,float cost)
        {
            int i=frontier.Count;
            frontier.Add((k,cost));
            while(i>0)
            {
                int parent=(i-1)/2;
                if(frontier[parent].cost<=cost) break;
                frontier[i]=frontier[parent];
                i=parent;
            }
            frontier[i]=(k,cost);
        }
        int Next()
        {
            int key=frontier[0].key;
            var tail=frontier[^1];
            frontier.RemoveAt(frontier.Count-1);
            if(frontier.Count==0) return key;
            int n=0;
            while(n*2+1<frontier.Count)
            {
                int child=n*2+1;
                if(child+1<frontier.Count && frontier[child+1].cost<frontier[child].cost) child++;
                if(tail.cost<=frontier[child].cost) break;
                frontier[n]=frontier[child];
                n=child;
            }
            frontier[n]=tail;
            return key;
        }

        // A* only on a blocked sight line. Reduce its staircase to visible waypoints for
        // continuous acceleration and steering. Guests may walk out of a newly built footprint.
        public List<Vector2> Path(Vector2 from,Vector2 to)
        {
            var path=new List<Vector2>();
            if(Clear(from,to)) return path;
            int origin=Tile(from), closest=origin;
            float distance=Vector2.Distance(from,to);
            if(routes.TryGetValue((origin,to),out var cached))
            {
                // An incomplete search only advances a guest if its closest
                // point is closer than their precise starting position.
                if(Vector2.Distance(cached[^1],to)<distance) path.AddRange(cached);
                return path;
            }
            frontier.Clear(); best.Clear();
            bool startInside=Blocked(from);
            Push(origin,0);
            best[origin]=(0,origin);
            for(int n=0;n<4600 && frontier.Count>0;n++)
            {
                int current=Next();
                var pos=Pos(current);
                float left=Vector2.Distance(pos,to);
                if(left<distance) { closest=current; distance=left; }
                if(left<.78f) break;
                float g=best[current].g;
                bool leave=startInside && occupied.Contains(current);
                for(int y=-1;y<2;y++)
                    for(int x=-1;x<2;x++)
                    {
                        if(x==0 && y==0) continue;
                        int k=current+x+y*Stride;
                        bool blocked=occupied.Contains(k);
                        if(blocked && !leave) continue;
                        float step=x==0 || y==0?1:1.414214f;
                        float cost=g+step+(blocked?2:0);
                        if(best.TryGetValue(k,out var v) && v.g<=cost) continue;
                        best[k]=(cost,current);
                        Push(k,cost+1.09f*Vector2.Distance(Pos(k),to));
                    }
            }
            if(closest==origin) return path;
            var mark=Pos(closest);
            path.Add(mark);
            for(int at=closest;at!=origin;)
            {
                int prev=best[at].prev;
                if(!Clear(mark,Pos(prev)) && at!=closest) { mark=Pos(at); path.Add(mark); }
                at=prev;
            }
            path.Reverse();
            if(routes.Count>=256) routes.Clear();
            routes[(origin,to)]=path.ToArray();
            return path;
        }
    }

    public sealed partial class Season
    {
        readonly Footpaths paths=new();

        static float WalkingSpeed(float current,float target) => MoveTowards(current,target,Dt*5.45f);
        bool Walk(Visitor p,Vector2 destination,float speed,float arrive=.32f,bool free=false)
        {
            var delta=destination-p.pos;
            if(delta.sqrMagnitude<=arrive*arrive)
            {
                p.speed=0;
                return true;
            }
            var aim=destination;
            if(!free)
            {
                if(p.detour==null || (p.target-destination).sqrMagnitude>4)
                {
                    p.target=destination;
                    p.detour=paths.Path(p.pos,destination);
                    p.waypoint=0;
                }
                while(p.waypoint<p.detour.Count && Dist(p.pos,p.detour[p.waypoint])<.52f) p.waypoint++;
                if(p.waypoint<p.detour.Count) aim=p.detour[p.waypoint];
            }
            var forward=(aim-p.pos).normalized;
            float pace=speed;
            if(!free && delta.sqrMagnitude>1.3f)
            {
                var shift=Vector2.zero;
                foreach(var other in s.people)
                {
                    if(other==p || !other.PhysicallyHere) continue;
                    var separation=p.pos-other.pos;
                    float gap=separation.sqrMagnitude;
                    if(gap>4.5f || gap<.00001f || Vector2.Dot(separation,forward)>.65f) continue;
                    gap=Sqrt(gap);
                    float space=p.onSnow?1.38f:1.12f;
                    if(gap<space) shift+=separation/gap*(space-gap);
                    if(Vector2.Dot(separation,forward)<-.1f && gap<space+.4f)
                    {
                        shift+=Valley.Right(forward)*.46f;
                        pace=Min(pace,speed*Clamp(.36f+gap*.38f,.37f,1));
                    }
                }
                if(shift!=Vector2.zero && !paths.Blocked(p.pos+(forward+shift).normalized*.85f))
                    forward=(forward+Vector2.ClampMagnitude(shift,1.18f)).normalized;
            }
            if(!free && p.stall>9 && p.stall<9.85f)
            {
                var retreat=Valley.Right(forward)*(p.id%2==0?1:-1)-forward*.58f;
                if(!paths.Blocked(p.pos+retreat)) forward=retreat.normalized;
                p.detour=null;
            }
            p.speed=WalkingSpeed(p.speed,pace);
            p.heading=Vector2.Lerp(p.heading,forward,.34f).normalized;
            float length=Min(Dt*p.speed,Dist(p.pos,aim));
            // Render-only odometer for walking, shuffling in lift lines and skating.
            p.walked+=length;
            p.pos+=forward*length;
            return (p.pos-destination).sqrMagnitude<=arrive*arrive;
        }

        void Progress(Visitor p,Control input)
        {
            bool ski=p.mode==Activity.Ski;
            bool queue=p.mode==Activity.Queue && p.loading && p.line<=2.1f && Chair(p.Leg.lift).cable.Pen(p.pos).y>2.75f;
            if(p.id==input.id || !ski && !queue && p.mode!=Activity.Visit && p.mode!=Activity.Approach
                && p.mode!=Activity.Rejoin && p.mode!=Activity.ToParty && p.mode!=Activity.Leave && p.mode!=Activity.Unload)
            { p.stall=0; return; }
            float value=ski?p.metres:queue?-Chair(p.Leg.lift).cable.Pen(p.pos).y:0;
            if(ski || queue ? value>p.progress+1.25f : (p.checkpoint-p.pos).sqrMagnitude>16)
            {
                p.checkpoint=p.pos;
                p.progress=value;
                p.stall=0;
            }
            p.stall+=Dt;
            if(p.stall>9 && p.stall<9+Dt) p.detour=null;
            if(p.stall<28) return;
            if(p.mode==Activity.Visit || p.mode==Activity.ToParty)
            {
                p.party=-1; ContinueTrip(p); return;
            }
            Strand(p);
        }
    }
}
