using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckSurfaceLifts()
        {
            count=0; v=Valley.Read();
            SurfaceLiftChecks();
            Debug.Log($"PASS surface lifts {count} checks");
        }

        public static void SurfaceDemo()
        {
            count=0; v=Valley.Read();
            var game=Resort(-1,32500);
            foreach(var key in new[]{"tbar","platter","carpet","coveredCarpet"})
            {
                var hint=game.SurfaceSite(key,v.routes[0].bottom);
                Check(hint!=null,"find site for "+key);
                var l=game.BuildCable(key,hint.bottom,hint.top);
                var r=game.BuildTrail("easy",new[]{hint.ReturnPin(true),hint.ReturnPin(false)},Route.ReturnWidth);
                Check(l!=null && r!=null && game.net.active.Contains(l.id),"build "+key+" "+game.Message);
                Debug.Log($"DEMO {key} {l.name} at {l.bottom} to {l.top}");
            }
            for(int i=0;i<7200;i++)
            {
                game.Step();
                if(game.s.lifts.All(l=>game.s.people.Any(p=>p.mode==Activity.Lift && p.Leg.lift==l.id)) && game.s.laps>0) break;
            }
            foreach(var l in game.s.lifts) Debug.Log($"DEMO {l.name} {l.boardedToday} boarded");
            Check(game.s.lifts.All(l=>l.boardedToday>0) && game.s.laps>0,"natural boarding and descents");
            var snapshot=game.Save();
            var restored=Season.Restore(v,snapshot);
            Check(restored.s.lifts.Count==4 && restored.net.trips.Count>=4,"playable demo");
            System.IO.File.WriteAllText("Library/SurfaceDemo.json",snapshot);
            Debug.Log($"PASS natural guest traffic: {game.s.laps} descents and {game.s.riders} rides");
        }

        static void SurfaceLiftChecks()
        {
            foreach(var key in new[]{"tbar","platter","carpet","coveredCarpet"})
            {
                var g=Resort(-1);
                var hint=g.SurfaceSite(key,v.routes[0].bottom);
                Check(hint!=null && g.s.cash==50000 && g.s.lifts.Count==0,key+" free suggestion");
                var preview=Resort(-1);
                var suggested=preview.BuildCable(key,hint.bottom,hint.top);
                var returnRun=preview.BuildTrail("easy",new[]{hint.ReturnPin(true),hint.ReturnPin(false)},Route.ReturnWidth);
                Check(suggested!=null && returnRun!=null && preview.net.active.Contains(suggested.id),key+" suggested loop");
                var a=Route.IsCarpet(key)?new Vector2(150,198):v.routes[0].bottom;
                bool belt=Route.IsCarpet(key);
                float span=belt?26:88;
                var b=a+Vector2.up*span;
                Check(g.BuildCable(key,a,a+Vector2.up*10)==null && g.s.cash==50000,key+" short lift");
                Check(g.BuildCable(key,b,a)==null && g.s.cash==50000,key+" backwards");
                var blocked=Resort(-1);
                Check(blocked.BuildTrail("easy",new[]{b,a},14)!=null && blocked.BuildCable(key,a,b)==null,key+" existing piste");
                var l=g.BuildCable(key,a,b);
                Check(l!=null,key+" build "+g.Message);
                var c=l.cable;
                l.closed=true;
                g.Step();
                Check(l.surfaceTravel==0 && l.rope==0,key+" stopped drive");
                l.closed=false;
                Check(c.seats==(key=="tbar"?2:1) && g.s.cash==50000-l.cost,key+" capacity and charge");
                Check(g.BuildTrail("easy",new[]{b,a},14)==null,key+" crossing");
                var run=g.BuildTrail("easy",new[]{c.ReturnPin(true),c.ReturnPin(false)},14);
                Check(run!=null && g.net.trips.Count>0,key+" return "+g.Message);
                var visit=Season.OpenVisit(v,g.Share("Surface"),44);
                Check(visit.s.lifts.Single().type==key && visit.net.trips.Count>0,key+" visit");
                g.s.opening=true;
                for(int i=0;i<c.seats;i++)
                    g.s.people.Add(new Visitor{id=++g.s.visitorId,mode=Activity.Queue,pace=1,
                        plan=g.net.trips[0].legs,ticket=++g.s.tickets,lane=i,onSnow=true,line=5.75f,
                        pos=c.Station(c.LaneX(i),5.75f),heading=c.Uphill,board=i==1 || key=="platter"});
                for(int i=0;i<320 && l.boardedToday==0;i++) g.Step();
                var riders=g.s.people.Where(x=>x.mode==Activity.Lift).ToArray();
                Check(riders.Length==c.seats && riders.All(p=>p.seatCode==riders[0].seatCode) &&
                    riders.Select(p=>p.seat).Distinct().Count()==c.seats,key+" board together "+riders.Length);
                var ride=new SkiLiftRide(l,riders[0]);
                double phase=l.rope;
                ride.Advance(4);
                Check(ride.passenger.metres>0 && ride.passenger.metres<c.RideLength && l.rope==phase,key+" private ride");
                for(int i=0;i<97;i++) g.Step();
                var saved=Season.Restore(v,g.Save());
                Check(System.Math.Abs(saved.s.lifts[0].surfaceTravel-l.surfaceTravel)<.00001,key+" machinery phase");
                var guest=saved.s.people.Single(p=>p.id==riders[0].id);
                Check(guest.mode==Activity.Lift && guest.board==riders[0].board &&
                    (guest.pos-riders[0].pos).magnitude<.001f,key+" restore");
                for(int i=0;i<3000 && guest.mode==Activity.Lift;i++) saved.Step();
                Check(guest.mode==Activity.Unload && (guest.pos-b).magnitude<4,key+" unload "+guest.mode);
                for(int i=0;i<300 && guest.mode==Activity.Unload;i++) saved.Step();
                Check(guest.mode==Activity.Ski,key+" downhill "+guest.mode);
                for(int i=0;i<1800 && saved.s.laps==0;i++) saved.Step();
                Check(saved.s.laps>0,key+" completed descent");
            }
        }
    }
}
