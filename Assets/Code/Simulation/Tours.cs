using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class TourStage
    {
        public string key,name;
        public int stop;
        public TourStage Copy()=>new() {key=key,name=name,stop=stop};
    }

    [Serializable]
    public sealed class TourBook
    {
        public const int Limit=10;
        public string name="The Saalbach Loop";
        public List<TourStage> stages=new();
        public List<int> stamps=new();
        public int finished,visitors,best;
        public bool guests;
    }

    [Serializable]
    public sealed class TourRide
    {
        public string name;
        public List<TourStage> stages;
        public List<int> visited=new();
        public int at,day;
        public bool player;
        public TourStage Current=>stages[at];
    }

    public readonly struct TourFork
    {
        public readonly int id;
        public readonly float at;
        public readonly Journey trip;
        public TourFork(int id,float at,Journey trip) { this.id=id; this.at=at; this.trip=trip; }
    }

    public sealed partial class ResortData
    {
        public TourBook tours=new();
    }

    public sealed partial class Season
    {
        public Visitor CurrentTour=>s.people.Find(p=>p.tour?.player==true);
        public Journey RouteFor(TourStage stage)=>stage==null?null:net.trips.Find(o=>o.key==stage.key);
        public string RouteName(Journey route)=>string.Join(" · ",Array.ConvertAll(route.legs,e=>Get(e.Id).name));
        public bool AddStage(Journey trip)
        {
            if(s.tours.stages.Count>=TourBook.Limit || !net.trips.Contains(trip)) return false;
            s.tours.stages.Add(new TourStage{key=trip.key,name=RouteName(trip)});
            return true;
        }

        public List<Building> TourStops(Journey route)
        {
            var list=new List<Building>();
            if(route!=null)
                foreach(var b in s.buildings)
                    if(b.plaza>0 && b.Open && Shop(b.plaza) is Building q && q.Open && Array.Exists(route.legs,q.OnLeg))
                        list.Add(b);
            return list;
        }
        public string Connection(Journey from,Journey to)
        {
            if(from==null || to==null) return "";
            var dest=Chair(to.First).bottom;
            var end=Trail(from.Last).path.Centre(from.legs[^1].end);
            int i=map.District(dest.x);
            if(i!=map.District(end.x)) return "Bus to "+map.towns[i].name;
            if(map.Bank(dest)==map.Bank(end)) return "Walk to the lift";
            return s.bridges[i]>0?"Ski bridge":"Foot crossing";
        }

        public bool TourReady
        {
            get {
                if(AfterHours || s.tours.stages.Count==0 || s.people.Count>=220) return false;
                foreach(var stage in s.tours.stages) if(RouteFor(stage)==null) return false;
                return true;
            }
        }
        public Visitor StartTour(bool board)=>CurrentTour??(TourReady?Admit(1,null,false,board):null);

        Journey JoinTour(Visitor p,bool player)
        {
            var b=s.tours;
            if(AfterHours || b.stages.Count==0 || !player && (!b.guests || p.group!=0 || p.id%5!=0)) return null;
            Journey first=null;
            foreach(var stage in b.stages)
            {
                var j=RouteFor(stage);
                if(j==null || !player && j.skill>p.skill+1) return null;
                first??=j;
            }
            p.tour=new TourRide {name=b.name,player=player,day=s.day,stages=b.stages.ConvertAll(o=>o.Copy())};
            p.limit=Max(p.limit,b.stages.Count);
            return first;
        }
        void EndTour(Visitor p,string reason)
        {
            if(p.tour?.player==true) Notify(p.tour.name+"    "+reason);
            p.tour=null;
        }
        bool AdvanceTour(Visitor p)
        {
            var ride=p.tour;
            if(ride.Current.key!=Journey.Signature(p.plan))
            {
                EndTour(p,"Route changed");
                return false;
            }
            int town=map.District(Chair(p.plan[0].lift).bottom.x);
            var b=s.tours;
            if(!ride.visited.Contains(town)) ride.visited.Add(town);
            if(ride.player && !b.stamps.Contains(town))
            {
                b.stamps.Add(town);
                if(b.stamps.Count==map.towns.Length) Notify("Four villages    Passport complete");
            }
            p.quote=0;
            ride.at++;
            if(ride.at==ride.stages.Count)
            {
                if(ride.visited.Count>=2 && s.shuttles>=3) Credit(3);
                if(ride.player)
                {
                    b.finished++;
                    b.best=Max(b.best,ride.visited.Count);
                }
                else b.visitors++;
                EndTour(p,ride.at==1?"Tour complete    1 stage":$"Tour complete    {ride.at} stages");
            }
            else
            {
                if(!AfterHours && RouteFor(ride.Current) is Journey next)
                {
                    PlanTrip(p,next);
                    return true;
                }
                EndTour(p,AfterHours?"Last lift missed":"Connection closed");
            }
            p.plan=Array.Empty<Leg>(); p.step=0;
            if(AfterHours) Apres(p);
            else GoHome(p);
            return true;
        }

        // Match the exact approach to the junction, even if a different branch shares its first lift.
        public void Forks(Visitor p,List<TourFork> result)
        {
            result.Clear();
            if(p?.tour==null || p.mode!=Activity.Ski) return;
            int i=p.step;
            var e=p.Leg;
            int Exit(Leg[] a,float cutoff)=>a[i].end>cutoff+.1f || i+1==a.Length?e.run:a[i+1].Id;
            foreach(var trip in net.trips)
            {
                var a=trip.legs;
                if(i>=a.Length || a[i].run!=e.run || Abs(a[i].start-e.start)>.1f) continue;
                float at=Min(e.end,a[i].end);
                if(at-p.metres<4 || at-p.metres>100) continue;
                int id=Exit(a,at);
                if(id==Exit(p.plan,at)) continue;
                bool same=true;
                for(int j=0;j<i;j++)
                    if(a[j].Id!=p.plan[j].Id || a[j].end!=p.plan[j].end) { same=false; break; }
                foreach(var f in result) if(f.id==id) { same=false; break; }
                if(same) result.Add(new TourFork(id,at,trip));
            }
            if(result.Count>1) result.Sort((a,b)=>a.at.CompareTo(b.at));
        }
        public bool ChangeBranch(Visitor p,Journey choice)
        {
            var choices=new List<TourFork>();
            Forks(p,choices);
            if(!choices.Exists(f=>f.trip==choice)) return false;
            p.plan=choice.legs;
            var stage=p.tour.Current;
            stage.key=choice.key;
            stage.name=RouteName(choice);
            if(stage.stop!=0 && !TourStops(choice).Exists(b=>b.id==stage.stop)) stage.stop=0;
            return true;
        }

        void RestoreTours()
        {
            s.tours??=new TourBook();
            var b=s.tours;
            static bool Itinerary(string name,List<TourStage> stages)
            {
                if(string.IsNullOrWhiteSpace(name) || name.Length>32 || stages==null || stages.Count>TourBook.Limit) return false;
                foreach(var stage in stages)
                    if(string.IsNullOrEmpty(stage?.key) || string.IsNullOrEmpty(stage.name) || stage.stop<0) return false;
                return true;
            }
            bool Unique(List<int> towns)
            {
                int bits=0;
                if(towns==null) return false;
                foreach(int i in towns)
                {
                    if(i<0 || i>=map.towns.Length || (bits&(1<<i))!=0) return false;
                    bits|=1<<i;
                }
                return true;
            }
            if(b.stages?.Count==0 && string.IsNullOrEmpty(b.name)) b.name="The Saalbach Loop";
            if(!Itinerary(b.name,b.stages) || !Unique(b.stamps) || b.best<0 || b.best>b.stamps.Count || b.finished<0 || b.visitors<0)
                throw new InvalidDataException("Tour book");
            bool player=false;
            foreach(var p in s.people)
            {
                var t=p.tour;
                // JsonUtility materialises a default object for a null nested reference.
                if(t==null || t.day==0 && !t.player && (t.stages==null || t.stages.Count==0)) { p.tour=null; continue; }
                if(!Itinerary(t.name,t.stages) || t.at<0 || t.at>=t.stages.Count || t.day<1 || t.day>s.day ||
                    !Unique(t.visited) || t.visited.Count>t.at || t.player && (player || p.passPrice!=0) ||
                    p.plan==null || p.plan.Length<2 || t.Current.key!=Journey.Signature(p.plan))
                    throw new InvalidDataException("Tour in progress");
                player|=t.player;
            }
        }
    }
}
