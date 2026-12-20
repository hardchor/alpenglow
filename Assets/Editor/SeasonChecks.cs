using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Run in a fresh editor. Never open a player slot or depend on editor time or camera position.
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class SeasonChecks
    {
        static int count;
        static Valley v;
        static void Check(bool condition,string detail)
        {
            if(!condition) throw new Exception($"Season check {count+1} failed • {detail}");
            count++;
        }
        static Season Resort(int plan=0,int funds=50000)
        {
            var g=new Season(v,winterSeed:44);
            g.s.cash=funds;
            if(plan>=0) Check(g.Build(plan),"starter "+plan+" "+g.Message);
            return g;
        }
        public static void Run()
        {
            count=0;
            v=Valley.Read();
            WinterChecks();
            Bookings();
            Construction();
            Survey();
            Labels();
            Lighting();
            Detail();
            CheckController();
            PlotsAndSnow();
            TerraceHeights();
            CrowdSizes();
            ChaletEntries();
            PlazaGeometry();
            Contact();
            SkiEdges();
            Jumps();
            FullDay();
            Fleet();
            DriveChecks();
            Tours();
            CalendarChecks();
            ClosedPiste();
            SeatChecks();
            LoadedExits();
            ShuttleChecks();
            StationChecks();
            SurfaceLiftChecks();
            Platforms();
            LiftClearance();
            MotionChecks();
            Falls();
            PatrolChecks();
            WebGates();
            VisitChecks();
            Sunrise();
            Connections();
            CourseMarkers();
            Races();
            Pictures();
            Debug.Log($"PASS season    {count} checks");
        }
        static void Construction()
        {
            var g=new Season(v,winterSeed:44);
            Check(v.version>=32 && v.routes.Length==8 && v.towns.Length==4,"map v"+v.version);
            Check(g.s.cash==32500 && g.net.trips.Count==0 && g.s.fare==52,"initial budget");
            Check(g.Plan(0).total==11293 && g.Plan(0).daily==219,"Kohlmais quote");
            for(int i=0;i<8;i++)
            {
                var a=Resort(i,32500);
                var p=v.routes[i];
                Check(a.s.cash==32500-p.cost && a.Daily==p.daily+120,"account "+p.name+" "+a.Daily);
                Check(a.net.trips.Count==1 && a.net.active.Count==2,p.name+" connected");
                Check(a.net.trips[0].skill==Valley.Skill(p.grade),"difficulty");
                Check(!a.Build(i) && a.s.cash==32500-p.cost,"no duplicate");
                var owned=a.s.lifts[0];
                Check(a.SellFacility(a.s.runs[0]) && a.net.trips.Count==0,"sell trail");
                Check(!a.Plan(i).lift && a.Plan(i).run && a.Plan(i).total==p.cost-p.liftPrice,"partial run");
                a.s.cash+=90000;
                Check(a.Build(i) && a.s.lifts[0]==owned,"restore trail only");
                Check(a.SellFacility(owned) && a.Plan(i).lift && !a.Plan(i).run && a.Plan(i).total==p.liftPrice,"partial lift");
                Check(a.Build(i) && a.net.trips.Count==1,"restore lift only");
                Check(a.Upgrade(a.s.lifts[0]) && a.s.lifts[0].Speed>p.speed,"upgrade");
            }
            g.s.cash=500000;
            for(int i=0;i<8;i++) Check(g.Build(i),v.routes[i].name+" jointly "+g.Message);
            Check(g.net.active.Count==16 && g.s.bestBanks==2 && g.s.bestVillages==4,"all connected");
            g=new Season(v,JsonUtility.FromJson<ResortData>(JsonUtility.ToJson(g.s)));
            Check(g.net.active.Count==16 && g.s.bestLifts==8,"restore");
            g=Resort(-1,11292);
            Check(!g.Build(0) && g.s.next==2 && g.s.cash==11292,"atomic purchase");
            Check(g.Borrow(12000) && !g.Borrow(12000) && g.Available==11292 && g.Payment==2160,"loan");
            Check(g.Repay() && g.Available==11292 && !g.CanBorrow,"repayment");
            var q=v.routes[0];
            g=Resort(-1);
            Check(g.BuildCable("chair",q.top,q.bottom)==null && g.s.cash==50000,"wrong direction");
            var lift=g.BuildCable("chair",q.bottom,q.top);
            Check(lift!=null && g.s.cash==50000-q.liftPrice,"build lift only "+g.Message);
            Check(g.net.trips.Count==0,"no return");
            var run=g.BuildTrail(q.grade,q.pins,q.width);
            Check(run!=null && g.net.trips.Count==1,"custom return "+g.Message);
            Check(Abs(run.path.distance-q.distance)<1.5f,"survey distance");
            g.Toggle(lift);
            Check(g.net.trips.Count==0 && g.s.bestLifts==1,"closure");
            g.Toggle(lift);
            Check(g.net.trips.Count==1,"reopen");
        }
    }
}
