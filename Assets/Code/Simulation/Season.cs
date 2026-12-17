using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One deterministic simulation. Rendering can run at any frame rate and never owns a clock.
    public sealed partial class Season
    {
        public const int Hz=30, Hour=1400, LastLift=9*Hour, NightSki=11*Hour, LastDance=15*Hour,
                         Dawn=23*Hour, MidnightToMorning=24*Hour;
        public const float Dt=1f/Hz;
        public readonly Valley map;
        public readonly ResortData s;
        public Network net { get; private set; }
        readonly Dictionary<int,Facility> index=new();
        public int Revision {get; private set;}
        public int NetworkRevision { get; private set; }
        public string Message {get; private set;}
        public int Notices {get; private set;}
        public int WeekDay => (s.day-1)%7 +1;
        public bool AfterHours => s.tick>=LastLift;
        public float Seconds => s.elapsed*(1f/Hz);
        public float Hours => s.tick/(float)Hour;
        public bool Quiet => s.tick>=LastDance && s.tick<Dawn;
        public float Dusk => DuskAt(Hours);
        public static float DuskAt(float hour) => SmoothStep(0,1,(hour-6.57f)/3.48f)*(1-SmoothStep(0,1,(hour-21.63f)/2.37f));
        public string Clock => ClockAt(s.tick);
        public static string ClockAt(int tick)
        {
            int m=(480 + tick*60/Hour)%1440;
            return $"{m/60:00}:{m%60:00}";
        }

        public Season(Valley valley,ResortData state=null,uint? winterSeed=null)
        {
            map=valley;
            s=state??new ResortData { cash=map.budget,fare=map.pass };
            if(state==null) s.winter=new Winter {seed=winterSeed??unchecked((uint)Guid.NewGuid().GetHashCode())};
            if(s.schema==2)
            {
                s.winter=new Winter {
                    seed=unchecked((uint)(s.next+1)*1195259u^(uint)s.day*0x735a2d97u^(uint)s.guests),
                    legacy=ForecastDay
                };
                s.schema=ResortData.CurrentSchema;
            }
            if(s.schema!=ResortData.CurrentSchema || s.winter==null || s.winter.legacy<0 || s.winter.legacy>ForecastDay ||
               !double.IsFinite(s.winter.load) || s.winter.load<0 || !(s.winter.cap>=0 && s.winter.cap<=20) ||
               s.tick<0 || s.tick>=MidnightToMorning || s.day<1 || s.fare<25 || s.fare>104 ||
               s.goals<0 || s.goals>map.goals.Length || double.IsNaN(s.cash) || double.IsInfinity(s.cash))
                throw new InvalidDataException("This resort is not a valid season save.");
            if(state==null)
                s.buildings.Add(new Building {id=s.next++, type="gate",name="Saalbach · Skipass",pos=map.hall,yaw=map.hallYaw});
            s.stays??=new Reservations();
            RestoreStories();
            RestoreTours();
            RestoreChampionship();
            CheckCareerData();
            foreach(var p in s.people)
                if(p.profile==0)
                {
                    p.profile=p.id; p.visits=1; p.arrived=s.day;
                    p.segment=GuestKind.Day;
                }
            int club=0;
            foreach(var h in map.village) if(!string.IsNullOrEmpty(h.apres)) clubs[club++]=h;
            InitTraffic();
            Rebuild();
        }
        public float Random01()
        {
            s.seed=unchecked(1664525u*s.seed+1013904223u);
            return (s.seed>>8)*(1f/16777216);
        }
        public void Notify(string text) { Message=text; Notices++; }
        public Facility Get(int id) => index.TryGetValue(id,out var f) ? f : null;
        public Lift Chair(int id) => Get(id) as Lift;
        public Piste Trail(int id) => Get(id) as Piste;
        public Building Shop(int id) => Get(id) as Building;
        public IEnumerable<Facility> Facilities => index.Values;
        public int Count(string type)
        {
            int count=0;
            foreach(var b in s.buildings) if(b.type==type && b.Open) count++;
            return count;
        }

        void Rebuild()
        {
            index.Clear();
            void Register(Facility f)
            {
                if(f==null || f.id<=0 || f.id>=s.next || f.level<1 || f.level>3 || f.plan>=map.routes.Length ||
                    index.ContainsKey(f.id)) throw new InvalidDataException("Invalid facility in save");
                f.spec=map.Product(f.type);
                index.Add(f.id,f);
            }
            foreach(var lift in s.lifts)
            {
                Register(lift);
                lift.cable??=lift.plan>=0?map.routes[lift.plan]:Route.Cable(map,lift.bottom,lift.top,lift.type);
                if((uint)lift.wear>100 || !InCareer && lift.wear!=0 || lift.cable==null || !lift.spec.IsLift) throw new InvalidDataException("Invalid lift");
            }
            foreach(var r in s.runs)
            {
                Register(r);
                r.path??=r.plan>=0?map.routes[r.plan]:Route.Draw(map,r.pins,r.type,r.width);
                if(r.path==null || !r.spec.IsTrail || r.width<1 || r.parkVisits<0 || r.park && !SupportsPark(r)) throw new InvalidDataException("Invalid piste");
                r.grooming=Job(r.id)!=null;
                r.ReadDepth();
            }
            foreach(var b in s.buildings)
            {
                Register(b);
                if(b.tariff<0 || b.tariff>=map.tariffs.Length || (b.plaza!=0 && Shop(b.plaza)==null)
                    || b.run!=0 && Trail(b.run)==null) throw new InvalidDataException("Invalid venue");
            }
            PrepareSurface();
            Connect();
            Revision++;
        }

        partial void PrepareSurface();
        partial void Reassign();
        partial void BlockRemoval(Facility f, ref string problem);
        partial void RebuildRoutes();

        public void Connect()
        {
            CheckWind(false);
            net=new Network(map,s.lifts,s.runs);
            var villages=0;
            int banks=0, lifts=0;
            foreach(var l in s.lifts)
            {
                if(net.active.Contains(l.id) || l.visits>0) l.hasOpened=true;
                if(l.hasOpened) lifts++;
                if(!net.active.Contains(l.id) || !map.Base(l.bottom)) continue;
                villages|=1<<map.District(l.bottom.x);
                banks|=map.Bank(l.bottom)<0?1:2;
            }
            int Pop(int n) { int c=0; for(;n>0;n>>=1) c+=n&1; return c; }
            s.bestLifts=Max(s.bestLifts,lifts);
            s.bestBanks=Max(s.bestBanks,Pop(banks));
            s.bestVillages=Max(s.bestVillages,Pop(villages));
            RebuildRoutes();
            Reassign();
            ArrangeStations(false);
            NetworkRevision++;
        }
    }
}
