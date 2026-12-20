using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        // Search outwards from the current view. Validate the uphill
        // and downhill paths before offering a site, without spending or editing.
        public Route SurfaceSite(string key,Vector2 near)
        {
            if(!Route.IsSurface(key)) return null;
            int side=map.Bank(near);
            float length=Route.IsCarpet(key)?26:88;
            for(int i=0;i<120;i++)
            {
                float x=Round(near.x/30)*30+(i%2==0?1:-1)*((i+1)/2)*30;
                if(Abs(x)>1050) continue;
                for(int bank=0;bank<2;bank++)
                {
                    int sign=bank==0?side:-side;
                    var a=map.Beside(x,sign*72);
                    var b=a-Vector2.up*(sign*length);
                    var q=Route.Cable(map,a,b,key);
                    if(CheckLift(q)==null && map.Base(q.ReturnPin(false)))
                    {
                        var run=Route.Draw(map,new[]{q.ReturnPin(true),q.ReturnPin(false)},"easy",Route.ReturnWidth);
                        if(CheckPiste(run)==null && !IntersectsPen(run,q)) return q;
                    }
                }
            }
            return null;
        }

        public string Connection(Piste r)
        {
            bool partial=false;
            foreach(var trip in net.trips)
                foreach(var e in trip.legs)
                    if(e.run==r.id)
                    {
                        if(e.end>r.path.distance-.2f) return "Complete return";
                        partial=true;
                    }
            return partial?"Partial return":map.Base(r.Finish)?"Needs access":"Needs a valley return";
        }
        // Every suggested link must turn into a complete, usable trip when inserted into a
        // temporary network. A nearby station alone does not establish a connection.
        public Route ConnectionFor(Piste r)
        {
            var options=new List<(float length,Vector2 a,Vector2 b)>();
            void Add(Vector2 a,Vector2 b)
            {
                float distance=Dist(a,b);
                if(distance>=24 && map.Height(b)-map.Height(a)>=7) options.Add((distance,a,b));
            }
            if(map.Base(r.Finish)) Add(r.Finish,r.Start);
            foreach(var other in s.runs)
            {
                if(r==other || !net.active.Contains(other.id)) continue;
                for(float d=12;d<other.path.distance;d+=8)
                    for(int i=-1;i<=1;i++)
                    {
                        var p=other.path.Point(d,other.width*.4f*i);
                        Add(p,r.Start);
                        if(!map.Base(r.Finish)) Add(r.Finish,p);
                    }
            }
            options.Sort((a,b)=>a.length.CompareTo(b.length));
            int checkedRoutes=0;
            foreach(var choice in options)
            {
                var cable=Route.Cable(map,choice.a,choice.b,"chair");
                if(CheckLift(cable)!=null) continue;
                var proposed=new Lift { id=s.next, type="chair", spec=map.Product("chair"), cable=cable,
                    bottom=cable.bottom,top=cable.top };
                var lifts=new List<Lift>(s.lifts){proposed};
                var plan=new Network(map,lifts,s.runs);
                foreach(var trip in plan.trips)
                {
                    if(!trip.Includes(proposed.id)) continue;
                    foreach(var e in trip.legs)
                        if(e.run==r.id && e.end>=r.path.distance-.2f) return cable;
                }
                if(++checkedRoutes==12) break;
            }
            return null;
        }
        public List<Vector2> Revise(Route r,string choice)
        {
            if(r?.pins==null || r.pins.Length<2) return null;
            if(choice=="detour") return Adjust(r);
            if(choice=="reverse")
            {
                var swapped=new List<Vector2>(r.pins);
                swapped.Reverse();
                return swapped;
            }
            if(r.climb<=2.65f || choice!="crest" && choice!="dip") return null;
            bool upper=choice=="crest";
            float d=upper?r.crest:r.lowPoint;
            if((upper?r.distance-d:d)<14) return null;
            var result=new List<Vector2>();
            if(upper) result.Add(r.Centre(d));
            float cursor=0;
            foreach(var p in r.pins)
            {
                cursor=r.Closest(p,cursor).metres;
                if(upper?cursor>d+3.1f:cursor<d-3.1f) result.Add(p);
            }
            if(!upper) result.Add(r.Centre(d));
            return result.Count<2 || Route.Draw(map,result,r.grade,r.width)==null?null:result;
        }
        public List<Vector2> Adjust(Route r)
        {
            if(r==null || r.pins==null || r.pins.Length<2) return null;
            var proposal=new List<Vector2>(r.pins);
            if(r.drop<0)
            {
                proposal.Reverse();
                if(CheckPiste(Route.Draw(map,proposal,r.grade,r.width))==null) return proposal;
                return null;
            }
            if(r.climb<2.65f) return null;
            int first=0, last=proposal.Count-1;
            for(int i=1;i<proposal.Count-1;i++)
            {
                float d=r.Closest(proposal[i]).metres;
                if(d<r.lowPoint-7) first=i;
                if(d>r.crest+7) { last=i; break; }
            }
            var a=proposal[first]; var b=proposal[last];
            var right=Valley.Right((b-a).normalized);
            for(int radius=0;radius<=66;radius+=3)
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var route=new List<Vector2>(proposal);
                    route.RemoveRange(first+1,last-first-1);
                    if(radius!=0) route.Insert(first+1,(a+b)*.5f+right*(radius*sign));
                    if(CheckPiste(Route.Draw(map,route,r.grade,r.width))==null) return route;
                }
            return null;
        }
    }
}
