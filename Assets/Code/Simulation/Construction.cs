using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public readonly struct Quote
    {
        public readonly int total,daily;
        public readonly bool lift,run;
        public readonly string issue;
        public bool Valid => string.IsNullOrEmpty(issue);
        public Quote(bool lift,bool run,int total,int daily,string issue)
        {
            this.lift=lift; this.run=run; this.total=total; this.daily=daily; this.issue=issue;
        }
    }

    public sealed partial class Season
    {
        static float Dist(Vector2 a,Vector2 b) => Vector2.Distance(a,b);
        const string RoadIssue="Keep the road, bridges and footpaths clear";
        const string QueueIssue="Keep the boarding lanes clear";
        const string EdgeIssue="Stay inside the valley boundary";
        const string BuildingIssue="Leave more space around the buildings";

        // Empty plots at the plaza stay reserved for the largest restaurant.
        IEnumerable<(Vector2 point,float radius,Building owner,int plot)> Sites()
        {
            foreach(var b in s.buildings)
            {
                if(b.plaza!=0) continue;
                yield return (b.pos,b.spec.size,b,-1);
                if(b.type=="plaza")
                    for(int i=0;i<3;i++) yield return (b.Lot(i),map.Product("restaurant").size,b,i);
            }
        }
        static bool Obstructs(Route cable,Vector2 p,float radius,bool plaza=false)
        {
            if(cable.SurfaceLift) return cable.Footprint(p)<radius+1.8f || cable.CableDistance(p)<radius+3.4f;
            if(cable.Footprint(p)<radius+1.8f || Dist(cable.top,p)<radius+7 || Dist(cable.Hut(true),p)<radius+3.45f ||
               plaza && cable.CableDistance(p)<radius+2.9f) return true;
            for(int i=1;i<cable.masts.Length-1;i++)
                if(Dist(p,cable.Mast(i))<radius+1.6f) return true;
            return false;
        }
        static bool IntersectsPen(Route run,Route lift)
        {
            if(lift.SurfaceLift)
            {
                foreach(var point in run.line)
                    if(lift.CableDistance(point)<Max(4.2f,run.width*.5f+(lift.Carpet?1.5f:2.6f))) return true;
            }
            var p=lift.Station(lift.QueueX,9);
            if(!run.Near(p,run.width*.35f)) return false;
            Snap q=run.Closest(p);
            return q.gap<run.width*.35f && q.metres>15 && q.metres<run.distance-15;
        }
        public string CheckLift(Route l)
        {
            if(l==null) return "Choose two stations";
            int minimum=l.Carpet?14:24;
            if(l.span<minimum) return $"Space stations at least {minimum} m apart";
            float rise=l.Carpet?1.5f:l.SurfaceLift?3:7;
            if(map.Height(l.top)-map.Height(l.bottom)<rise) return $"Find at least {rise} m of rise";
            if(l.SurfaceLift)
            {
                int limit=l.Carpet?120:420;
                if(l.span>limit) return $"Shorten this lift to {limit} m or less";
                for(int i=1;i<l.masts.Length;i++)
                {
                    float slope=(l.masts[i]-l.masts[i-1])/l.Bay;
                    if(slope<-.03f || slope>(l.Carpet?.24f:.58f)) return "Choose a gentler, continuous climb";
                }
                for(float d=0;d<l.span;d+=2)
                {
                    var p=l.bottom+l.Uphill*d;
                    if(map.Reserved(p,4)) return RoadIssue;
                    if(Abs(map.Height(p)-l.BedHeight(d))>(l.Carpet?1.2f:1.9f)) return "Avoid humps and hollows";
                    foreach(var other in s.lifts)
                        if(Obstructs(other.cable,p,3)) return "Keep the uphill track clear";
                }
            }
            if(!map.Inside(l.bottom) || !map.Inside(l.top)) return EdgeIssue;
            int right=MissingRight(l);
            if(right>=0) return LandName(right)+" rights needed";
            if(map.Reserved(l.bottom,9)||map.Reserved(l.top,7)||map.Reserved(l.Station(l.QueueX,16.75f),l.PenWidth+2))
                return RoadIssue;
            if(map.Bank(l.bottom)!=map.Bank(l.top)) return "Keep both stations on one bank";
            for(int i=1;i<l.masts.Length-1;i++) if(map.Reserved(l.Mast(i),2)) return RoadIssue;
            foreach(var c in map.village) if(Obstructs(l,c.at,c.radius)) return BuildingIssue;
            foreach(var site in Sites())
                if(Obstructs(l,site.point,site.radius,site.owner.type=="plaza")) return BuildingIssue;
            foreach(var o in s.lifts)
                if(l.Footprint(o.bottom)<6 || l.Footprint(o.top)<6 ||
                   o.cable.Footprint(l.top)<6 || o.cable.Footprint(l.bottom)<6 ||
                   Dist(o.bottom,l.top)<11 || Dist(o.top,l.top)<11 || Dist(o.bottom,l.bottom)<11 || Dist(o.top,l.bottom)<11)
                    return "Leave 11 m between stations";
            foreach(var other in s.lifts)
                if(other.cable.SurfaceLift)
                    for(float d=0;d<other.cable.span;d+=2)
                        if(Obstructs(l,other.bottom+other.cable.Uphill*d,3)) return "Keep the uphill track clear";
            foreach(var r in s.runs) if(IntersectsPen(r.path,l)) return l.SurfaceLift?"Keep the lift beside the piste":QueueIssue;
            foreach(var work in s.jobs)
                foreach(var lane in work.lanes)
                    foreach(var pos in lane.path) if(Obstructs(l,pos,7.2f)) return "Wait for the snowcat to return";
            return null;
        }
        static bool TooClose(Route path,Vector2 point,float min)
            => path.Near(point,min) && path.Closest(point).gap<min;
        public string CheckPiste(Route path)
        {
            if(path==null || path.distance<14) return "Draw at least 14 m of piste";
            if(path.drop<1.4f) return "Start higher up the mountain";
            if(path.climb>2.65f) return $"Uphill by {path.climb:F1} m near {path.crest:F0} m";
            if(path.width<10 || path.width>42) return "Choose a width from 10 to 42 m";
            foreach(var p in path.line)
            {
                if(!map.Inside(p)) return EdgeIssue;
                if(map.Reserved(p,path.width*.5f)) return RoadIssue;
            }
            foreach(var c in map.village) if(TooClose(path,c.at,c.radius+path.width*.44f)) return BuildingIssue;
            foreach(var site in Sites()) if(TooClose(path,site.point,site.radius+path.width*.44f)) return BuildingIssue;
            foreach(var lift in s.lifts) if(IntersectsPen(path,lift.cable)) return lift.cable.SurfaceLift?"Route the piste beside the lift":QueueIssue;
            return null;
        }
        public Quote Plan(int i)
        {
            var route=map.routes[i];
            bool lift=!s.lifts.Exists(l=>l.plan==i), run=!s.runs.Exists(r=>r.plan==i);
            string issue=lift?CheckLift(route):null;
            if(run) issue??=CheckPiste(route);
            if(!lift && !run) issue="Already built";
            return new Quote(lift,run,(lift?route.liftPrice:0)+(run?route.cost-route.liftPrice:0),
                (lift?route.liftDaily:0)+(run?route.daily-route.liftDaily:0),issue);
        }
        public bool Build(int i)
        {
            var quote=Plan(i);
            if(!quote.Valid) { Notify(quote.issue); return false; }
            if(!Spend(quote.total)) return false;
            var route=map.routes[i];
            if(quote.lift) PlaceLift(route,i);
            if(quote.run) PlacePiste(route,i);
            Rebuild();
            Notify(route.name+" built");
            return true;
        }

        Lift PlaceLift(Route route,int plan=-1)
        {
            var l=new Lift { id=s.next++,plan=plan,name=plan>=0?route.name:NextName(map.liftNames),
                bottom=route.bottom,top=route.top,type=route.kind,cable=route,cost=route.liftPrice };
            s.lifts.Add(l);
            return l;
        }
        Piste PlacePiste(Route route,int plan=-1)
        {
            var r=new Piste {id=s.next++,plan=plan,name=plan>=0?route.piste:NextName(map.runNames),
                type=route.grade,path=route,pins=plan>=0?null:route.pins,width=route.width,
                cost=route.cost-route.liftPrice,snow=s.naturalSnow };
            s.runs.Add(r);
            return r;
        }
        string NextName(string[] names)
        {
            foreach(var n in names)
            {
                bool duplicate=false;
                foreach(var f in index.Values) if(f.name==n) { duplicate=true; break; }
                if(!duplicate) return n;
            }
            return $"Glemmtal {s.next-1}";
        }
        public Lift BuildCable(string type,Vector2 start,Vector2 end)
        {
            if(!map.Product(type).IsLift || !map.Inside(start) || !map.Inside(end)) return null;
            var route=Route.Cable(map,start,end,type);
            string issue=CheckLift(route);
            if(issue!=null) { Notify(issue); return null; }
            if(!Spend(route.liftPrice)) return null;
            var l=PlaceLift(route);
            Rebuild();
            Notify(net.active.Contains(l.id)?l.name+" open":"Connect a return piste to the valley");
            return l;
        }
        public Piste BuildTrail(string type,IList<Vector2> points,float width)
        {
            if(!map.Product(type).IsTrail || points.Count<2) return null;
            foreach(var p in points) if(!map.Inside(p)) return null;
            var route=Route.Draw(map,points,type,width);
            string issue=CheckPiste(route);
            if(issue!=null) { Notify(issue); return null; }
            if(!Spend(route.cost)) return null;
            var r=PlacePiste(route);
            Rebuild();
            Notify(net.active.Contains(r.id)?r.name+" open":"Connect a lift to this piste");
            return r;
        }

        public string RemovalIssue(Facility f)
        {
            if(f==null || Get(f.id)!=f || f.type=="gate") return "The ticket hall stays";
            if(f.id==s.incident?.facility) return "Resolve the radio incident first";
            if(f is Piste run && (run.grooming || s.buildings.Exists(b=>b.run==run.id)))
                return run.grooming?"Wait for the snowcat":"Remove the mountain plaza first";
            if(f is Building plaza && s.buildings.Exists(b=>b.plaza==plaza.id)) return "Sell the businesses first";
            string message=null;
            BlockRemoval(f,ref message);
            return message;
        }
        public bool SellFacility(Facility f)
        {
            string issue=RemovalIssue(f);
            if(issue!=null) { Notify(issue); return false; }
            if(f is Lift l) s.lifts.Remove(l);
            else if(f is Piste r) s.runs.Remove(r);
            else s.buildings.Remove((Building)f);
            Sell(f.Refund);
            Rebuild();
            Notify($"Sold {f.name}    +€{f.Refund:N0}");
            return true;
        }
        public bool Toggle(Facility f)
        {
            if(f==null || f.type=="gate" || Get(f.id)!=f) return false;
            if(f.id==s.incident?.facility)
            {
                Notify("Respond to the incident on the radio");
                return false;
            }
            f.closed=!f.closed;
            PrepareSurface();
            Connect();
            Revision++;
            return true;
        }
        public bool Upgrade(Facility f)
        {
            if(f==null || Get(f.id)!=f || !f.spec.Upgradeable || f.level>=3 || !Spend(f.UpgradeFee)) return false;
            f.level++;
            Revision++;
            Notify($"{f.name}    Level {f.level}");
            return true;
        }
    }
}
