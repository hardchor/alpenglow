using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Cut centre lines at intersections as well as snapped ends and stations. Enumerate only
    // simple, downhill-to-base trips. Keep independent itineraries through forks and transfers.
    public sealed class Network
    {
        public readonly List<Journey> trips=new();
        public readonly HashSet<int> active=new();
        public readonly List<Vector2> junctions=new();
        readonly List<Node> nodes=new();
        readonly List<Edge> starts=new();
        readonly Dictionary<int,List<Cut>> cuts=new();
        readonly Dictionary<int,Piste> trails=new();
        readonly HashSet<string> keys=new();
        sealed class Node
        {
            public Vector2 at;
            public bool valley, middle;
            public readonly HashSet<int> runs=new();
            public readonly List<Edge> next=new();
            public bool End => valley && !middle;
        }
        readonly struct Cut
        {
            public readonly float metres;
            public readonly Node node;
            public Cut(float d,Node n) { metres=d; node=n; }
        }
        sealed class Edge
        {
            public Node a,b;
            public Leg leg;
            public Edge(Node a,Node b,Leg leg)
            {
                this.a=a; this.b=b; this.leg=leg;
                a.next.Add(this);
            }
        }

        Node Get(Vector2 pos,float radius=2.2f)
        {
            foreach(var n in nodes) if((pos-n.at).sqrMagnitude<radius*radius) return n;
            var point=new Node{at=pos};
            nodes.Add(point);
            return point;
        }
        void Mark(Piste r,float d,Node node)
        {
            cuts[r.id].Add(new Cut(d,node));
            node.runs.Add(r.id);
            if (d>2 && d<r.path.distance-2) node.middle=true;
        }
        void Connect(Piste r,Node n)
        {
            if (!r.path.Near(n.at,r.width*.44f)) return;
            Snap q=r.path.Closest(n.at);
            if(q.gap<r.width*.44f) Mark(r,q.metres,n);
        }

        static float Cross(Vector2 a,Vector2 b) => a.x*b.y-a.y*b.x;
        void Link(Piste r,Piste s)
        {
            Connect(r,Get(s.Start)); Connect(r,Get(s.Finish));
            Connect(s,Get(r.Start)); Connect(s,Get(r.Finish));
            if(!r.path.bounds.Overlaps(s.path.bounds)) return;
            var x=r.path.line;
            var y=s.path.line;
            for(int i=1;i<x.Length;i++)
            {
                if (!s.path.Near(x[i],2)) continue;
                var a=x[i-1];
                var u=x[i]-a;
                for(int j=1;j<y.Length;j++)
                {
                    if ((x[i]-y[j]).sqrMagnitude>4.05f) continue;
                    var v=y[j]-y[j-1];
                    float div=Cross(u,v);
                    if (Abs(div)<.00001f) continue;
                    var w=y[j-1]-a;
                    float t=Cross(w,v)/div, k=Cross(w,u)/div;
                    if(t<0 || t>1 || k<0 || k>1) continue;
                    var n=Get(a+u*t);
                    Mark(r,(i-1+t)*r.path.distance/(x.Length-1),n);
                    Mark(s,(j-1+k)*s.path.distance/(y.Length-1),n);
                }
            }
        }

        public Network(Valley map, IList<Lift> lifts, IList<Piste> runs)
        {
            foreach(var r in runs)
            {
                trails.Add(r.id,r);
                cuts.Add(r.id,new List<Cut>());
                Mark(r,0,Get(r.Start));
                var end=Get(r.Finish);
                Mark(r,r.path.distance,end);
                if (map.Base(end.at)) end.valley=true;
            }
            foreach(var l in lifts)
            {
                float reach=l.cable.SurfaceLift?12:6;
                var a=Get(l.bottom,reach);
                var b=Get(l.top,reach);
                foreach(var run in runs) { Connect(run,a); Connect(run,b); }
                if (!l.Open) continue;
                var entry=new Edge(a,b,new Leg{lift=l.id});
                if(map.Base(l.bottom)) starts.Add(entry);
            }
            for (int i=0;i<runs.Count;i++)
                for(int j=0;j<i;j++) Link(runs[i],runs[j]);
            foreach (var r in runs)
            {
                if(!r.Open) continue;
                var list=cuts[r.id];
                list.Sort((a,b)=>a.metres.CompareTo(b.metres));
                var prev=list[0];
                for(int i=1;i<list.Count;i++)
                {
                    var b=list[i];
                    if (b.metres-prev.metres<.2f || prev.node==b.node) continue;
                    new Edge(prev.node,b.node,new Leg{run=r.id,start=prev.metres,end=b.metres});
                    prev=b;
                }
            }
            foreach (var n in nodes)
                if (n.runs.Count>1 || n.middle && n.next.Exists(e=>e.leg.IsLift)) junctions.Add(n.at);
            foreach (var start in starts) Search(start);
        }

        void Search(Edge start)
        {
            var queue=new Queue<List<Edge>>();
            queue.Enqueue(new List<Edge> {start});
            int quota=trips.Count+128;
            for(int n=0;n<2304 && queue.Count>0 && trips.Count<quota;n++)
            {
                var path=queue.Dequeue();
                var last=path[^1];
                if(!last.leg.IsLift && last.b.End) Finish(path);
                if(path.Count>=40) continue;
                foreach(var next in last.b.next)
                {
                    bool cycle=false;
                    foreach(var edge in path)
                        if (next==edge || edge.a==next.b && !next.b.End) { cycle=true; break; }
                    if (cycle || queue.Count+n>=2304) continue;
                    queue.Enqueue(new List<Edge>(path){next});
                }
            }
        }

        void Finish(List<Edge> path)
        {
            var legs=new List<Leg>();
            var trip=new Journey();
            foreach(var edge in path)
            {
                var leg=edge.leg;
                if(!leg.IsLift)
                {
                    trip.distance+=leg.end-leg.start;
                    trip.skill=Max(trip.skill,trails[leg.run].Grade);
                    if(legs.Count>0 && legs[^1].run==leg.run)
                    {
                        leg.start=legs[^1].start;
                        legs.RemoveAt(legs.Count-1);
                    }
                }
                legs.Add(leg);
            }
            trip.legs=legs.ToArray();
            trip.key=Journey.Signature(trip.legs);
            if(!keys.Add(trip.key)) return;
            trips.Add(trip);
            foreach(var l in trip.legs) active.Add(l.Id);
        }
    }
}
