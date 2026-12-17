using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        public const float GunRange=68;
        public bool Connected(Building plaza)
        {
            if(plaza.plaza>0) return Connected(Shop(plaza.plaza));
            if(plaza.run==0) return Reach(plaza.pos)>0;
            foreach(var trip in net.trips)
                foreach(var leg in trip.legs) if(plaza.OnLeg(leg)) return true;
            return false;
        }
        public int Reach(Vector2 p)
        {
            int n=0;
            foreach(var r in s.runs)
                if(net.active.Contains(r.id) && map.Base(r.Finish) && map.Bank(p)==map.Bank(r.Finish) && Dist(p,r.Finish)<93)
                    n++;
            return n;
        }
        public Building Tenant(int plaza,int plot) => s.buildings.Find(b=>b.plaza==plaza && b.plot==plot);
        partial void BusySite(Vector2 pos,float radius,ref string reason);
        public string CheckSite(Vector2 p,string type,int plaza=0,int plot=-1,bool allowIdleGun=false)
        {
            float radius=map.Product(type).size;
            if(!map.Inside(p)) return EdgeIssue;
            if(map.Reserved(p,radius)) return RoadIssue;
            foreach(var c in map.village) if((p-c.at).sqrMagnitude<(radius+c.radius+1)*(radius+c.radius+1)) return BuildingIssue;
            foreach(var site in Sites())
                if((site.owner.id!=plaza || site.plot!=plot) && Dist(site.point,p)<radius+site.radius+1.6f)
                    return BuildingIssue;
            foreach(var l in s.lifts)
                if(Obstructs(l.cable,p,radius) || Dist(l.bottom,p)<radius+7) return "Keep the station and pylons clear";
            bool snow=false;
            foreach(var r in s.runs)
            {
                if(!r.path.Near(p,type=="cannon"?GunRange:radius+.48f*r.width)) continue;
                float gap=r.path.Closest(p).gap;
                if(gap<radius+.48f*r.width) return "Choose a site beside the piste";
                if(gap<GunRange) snow=true;
            }
            if(type=="cannon" && !snow && !allowIdleGun) return "Place within 68 m of a piste";
            string reason=null;
            BusySite(p,radius,ref reason);
            return reason;
        }
        float Tilt(Vector2 p,float r)
        {
            float a=map.Height(p+Vector2.right*r), b=map.Height(p-Vector2.right*r),
                c=map.Height(p+Vector2.up*r), d=map.Height(p-Vector2.up*r);
            return Max(Max(a,b),Max(c,d))-Min(Min(a,b),Min(c,d));
        }
        bool BlocksPlan(Vector2 p,float radius)
        {
            foreach(var r in map.routes)
                if(Obstructs(r,p,radius+.2f) || TooClose(r,p,r.width*.49f+radius)) return true;
            return false;
        }

        public List<Building> Plots(string type,Vector2 focus)
        {
            var result=new List<Building>();
            float radius=map.Product(type).size;
            var ends=new HashSet<int>();
            foreach(var trip in net.trips) ends.Add(trip.Last);
            foreach(var run in s.runs)
            {
                if(!ends.Contains(run.id)) continue;
                var exit=run.Finish;
                int district=map.District(exit.x);
                float best=float.NegativeInfinity, limit=69;
                Building site=null;
                for(int d=CeilToInt(run.width*.5f+radius+2);d<=limit;d+=4)
                    for(int i=0;i<24;i++)
                    {
                        float a=(i+d*.19f)*PI/12;
                        Vector2 p=exit+new Vector2(Sin(a),-Cos(a))*d;
                        if(map.Bank(p)!=map.Bank(exit) || map.District(p.x)!=district ||
                            CheckSite(p,type)!=null || BlocksPlan(p,radius)) continue;
                        float slope=Tilt(p,radius);
                        if(slope>4.5f) continue;
                        float score=Reach(p)*10-d-slope*7-Abs(Abs(map.Offset(p))-54)*.27f;
                        if(score<=best) continue;
                        best=score;
                        limit=Min(69,d+12);
                        site=new Building {pos=p,yaw=Valley.Yaw(exit-p),type=type};
                    }
                if(site!=null) result.Add(site);
            }
            result.Sort((a,b)=>Dist(a.pos,focus).CompareTo(Dist(b.pos,focus)));
            return result;
        }

        Building InspectPlaza(Piste r,float d,int side,float inset,out float score)
        {
            score=0;
            if(r==null || d<10 || d>=r.path.distance-25 || Abs(side)!=1 ||
                !(inset==13 || inset==18 || inset==24 || inset==31)) return null;
            var p=r.path.Point(d,side*(r.width*.5f+inset));
            float h=map.Height(p);
            if(Abs(map.Offset(p))<90 || h<13) return null;
            float climb=Max(h-map.Height(r.path.Centre(d-6)),map.Height(r.path.Centre(d+17))-h);
            if(climb>4) return null;
            var b=new Building { pos=p,yaw=Valley.Yaw(r.path.Centre(d)-p),type="plaza",run=r.id,
                name=r.name+" Plaza",along=d,side=side,inset=inset };
            float tilt=0;
            for(int i=-1;i<3;i++)
            {
                Vector2 lot=i<0?p:b.Lot(i);
                tilt=Max(tilt,Tilt(lot,6.8f));
                if(tilt>6.35f) return null;
                string type=i<0?"plaza":"restaurant";
                foreach(var l in s.lifts)
                    if(l.cable.CableDistance(lot)<map.Product(type).size+2.9f) return null;
                if(CheckSite(lot,type)!=null) return null;
            }
            score=tilt*1.1f+Max(0,climb)*1.5f+d/39+inset/12+(Connected(b)?0:100);
            return b;
        }
        public List<Building> Plazas(Piste r)
        {
            var proposed=new List<(float score,Building site)>();
            var result=new List<Building>();
            var offsets=new[]{13,18,24,31};
            for(float d=10;d<r.path.distance-25;d+=4)
                for(int side=1;side>=-1;side-=2)
                    foreach(var inset in offsets)
                    {
                        var b=InspectPlaza(r,d,side,inset,out float score);
                        if(b!=null) proposed.Add((score,b));
                    }
            proposed.Sort((a,b)=>a.score.CompareTo(b.score));
            foreach(var c in proposed)
            {
                if(result.TrueForAll(b=>Dist(b.pos,c.site.pos)>42)) result.Add(c.site);
                if(result.Count==3) break;
            }
            return result;
        }
        public List<Building> SnowSites(Piste r)
        {
            var candidates=new List<(int n,Building b)>();
            var result=new List<Building>();
            int first=0;
            while(first<r.Sections && r.served!=null && r.served[first]) first++;
            if(first>=r.Sections) return result;
            for(int i=0;i<r.path.line.Length;i++)
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 p=r.path.Point(i*r.path.distance/(r.path.line.Length-1),side*(r.width*.5f+4));
                    if(CheckSite(p,"cannon")!=null) continue;
                    int score=0;
                    for(int j=first;j<r.Sections;j++)
                        if((r.served==null || !r.served[j]) && Dist(r.path.Centre((j+.5f)*r.path.distance/r.Sections),p)<GunRange)
                            score+=1+(first==j?r.Sections:0);
                    if(score>0) candidates.Add((score,new Building{type="cannon",pos=p,yaw=Valley.Yaw(r.path.line[i]-p)}));
                }
            candidates.Sort((a,b)=>b.n.CompareTo(a.n));
            foreach(var c in candidates)
            {
                if(result.TrueForAll(b=>Dist(b.pos,c.b.pos)>23)) result.Add(c.b);
                if(result.Count==5) break;
            }
            return result;
        }

        public Building RentLot(Building plaza,int plot,string type)
        {
            if(plaza==null || Get(plaza.id)!=plaza || plaza.type!="plaza" || !map.Product(type).Food ||
                plot<0 || plot>2 || Tenant(plaza.id,plot)!=null) return null;
            var p=plaza.Lot(plot);
            string issue=CheckSite(p,type,plaza.id,plot);
            if(issue!=null) { Notify(issue); return null; }
            return PayFor(new Building {pos=p,yaw=Valley.Yaw(plaza.pos-p),type=type,plaza=plaza.id,plot=plot});
        }
        public Building Construct(Building preview)
        {
            if(preview==null) return null;
            string type=preview.type;
            var spec=map.Product(type);
            if(spec.IsLift || spec.IsTrail || type=="gate") return null;
            if(type=="plaza")
            {
                var b=InspectPlaza(Trail(preview.run),preview.along,preview.side,preview.inset,out _);
                if(b==null || Dist(b.pos,preview.pos)>.01f) { Notify("Survey the plaza again"); return null; }
                return PayFor(b);
            }
            var issue=CheckSite(preview.pos,type);
            if(issue!=null) { Notify(issue); return null; }
            return PayFor(new Building {type=type,pos=preview.pos,yaw=preview.yaw});
        }
        Building PayFor(Building b)
        {
            var item=map.Product(b.type);
            if(!Spend(item.cost)) return null;
            b.cost=item.cost;
            b.name??=item.name;
            b.id=s.next++;
            s.buildings.Add(b);
            Rebuild();
            Notify(b.name+" built");
            return b;
        }
    }
}
