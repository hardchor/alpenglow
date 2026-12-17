using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckTours()
        {
            count=0;
            v=Valley.Read();
            Tours();
            Debug.Log($"PASS tours    {count} checks");
        }
        static void Tours()
        {
            var g=Resort(0,100000);
            Check(g.Build(1),"the second bank");
            var r=g.s.runs[0];
            var stop=g.Construct(g.Plazas(r)[0]);
            var restaurant=g.RentLot(stop,1,"restaurant");
            var a=g.net.trips.Find(o=>o.Includes(r.id));
            var b=g.net.trips.Find(o=>o.Includes(g.s.runs[1].id));
            var book=g.s.tours;
            Check(g.StartTour(false)==null,"no empty itinerary");
            Check(g.AddStage(a) && g.AddStage(b) && g.TourStops(a).Contains(restaurant),"restaurant on the active leg");
            book.name="Two banks";
            book.stages[0].stop=restaurant.id;
            double cash=g.s.cash;
            var p=g.StartTour(true);
            Check(p!=null && p.board && p.name=="You" && g.StartTour(false)==p && g.CurrentTour==p,"one snowboarder");
            Check(g.s.people.Count==1 && g.s.cash==cash && g.s.books.passes==0 && g.s.guests==0 &&
                g.s.dayGuests==0 && p.passPrice==0,"a tour never sells its rider a lift ticket");
            int id=p.id;
            string initial=book.stages[0].key;
            book.name="Tomorrow";
            book.stages[0].stop=0;
            book.stages.RemoveAt(1);
            Check(p.tour.name=="Two banks" && p.tour.stages.Count==2 && p.tour.Current.stop==restaurant.id,"departure has a private copy");
            void Reload()
            {
                var mode=p.mode;
                var pos=p.pos;
                g=Season.Restore(v,g.Save());
                book=g.s.tours;
                p=g.CurrentTour;
                Check(p!=null && p.mode==mode && p.id==id && p.pos==pos && p.tour.name=="Two banks" &&
                    book.name=="Tomorrow" && g.StartTour(false)==p,"same rider after reload in "+mode);
            }
            void Until(Func<bool> done,int seconds)
            {
                for(int n=0;n<seconds*Season.Hz && !done();n++) g.Step();
                Check(done(),$"waiting for connection at {g.Clock}, {p.mode} • {p.pos} • {p.metres:F2} m • {g.Message}");
            }
            Until(()=>p.mode==Activity.Lift,100);
            Reload();
            Check(p.tour.Current.key==initial && p.tour.at==0 && p.laps==0,"boarding gives no stamp");
            Until(()=>p.mode==Activity.Break,138);
            Check(p.service==restaurant.id && p.meal==restaurant.id,"reserved lunch on the hill");
            int receipts=g.Shop(restaurant.id).visits;
            Reload();
            Check(g.Shop(restaurant.id).visits==receipts && p.meal==restaurant.id,"lunch survives once");
            Until(()=>p.tour?.at==1,120);
            Check(p.laps==1 && p.trip?.ski==true && p.mode==Activity.Crossing,"second stage uses the snow bridge");
            Reload();
            string crossing=g.Save();
            Until(()=>p.mode==Activity.Lift,180);
            Until(()=>p.tour==null,151);
            Check(book.finished==1 && book.best==1 && book.stamps.Count==1 && book.stamps[0]==2 &&
                g.s.bridgeRides>0 && p.laps==2 && g.CurrentTour==null,"two descents, one village, one finish");
            Check(!g.s.stays.next.Exists(t=>t.profile==id),"no return reservation for the player");
            g=Season.Restore(v,crossing); p=g.CurrentTour;
            g.s.tick=Season.LastLift;
            Check(g.StartTour(true)==p,"the last crossing can be resumed");
            Until(()=>p.tour==null,130);
            Check(g.s.tours.finished==0 && g.s.tours.stamps.Count==1 && g.StartTour(true)==null,"missed last lift, no finish");
            g=Season.Restore(v,crossing); p=g.CurrentTour;
            g.s.runs[1].closed=true;
            g.Connect();
            Until(()=>p.tour==null,130);
            Check(g.s.tours.finished==0 && p.laps==1,"lost connection on the second bank");

            g=Resort(0,100000);
            Check(g.Build(3),"Hinterglemm connection");
            a=g.net.trips.Find(o=>o.Includes(g.s.runs[0].id));
            b=g.net.trips.Find(o=>o.Includes(g.s.runs[1].id));
            Check(g.AddStage(a) && g.AddStage(b) && g.Connection(a,b)=="Bus to Hinterglemm","bus itinerary");
            p=g.StartTour(false);
            Until(()=>p.mode==Activity.Waiting,177);
            Debug.Log($"Bus queue • {g.Clock} • next in {g.NextBus(p.trip.from,p.trip.dir).seconds} s • {p.trip.rank} ahead");
            Until(()=>p.mode==Activity.Bus,225);
            Debug.Log($"Boarded • {g.Clock} • waited {p.rideWait:0.0} s");
            int bus=p.bus;
            var oldPos=p.pos;
            g=Season.Restore(v,g.Save()); p=g.CurrentTour;
            Check(p.mode==Activity.Bus && p.bus==bus && p.pos==oldPos && p.tour.at==1,"same bus and stop");
            Until(()=>p.mode==Activity.Lift,180);
            Check(p.Leg.lift==b.First && g.s.busRides>0,"the second chair is across the valley");
            Until(()=>p.tour==null,170);
            Check(g.s.tours.best==2 && g.s.tours.stamps.Count==2 && g.s.tours.finished==1,"two distinct villages");
            g=Resort();
            r=g.s.runs[0];
            var spur=new Piste{id=g.s.next++,type="easy",width=24,name="Shortcut",
                pins=new[]{r.path.Centre(r.path.distance*.49f),r.Finish+Vector2.right*20}};
            g.s.runs.Add(spur);
            g=new Season(v,g.s);
            var direct=g.net.trips.Find(t=>t.legs.Length==2 && t.Last==r.id);
            Check(direct!=null && g.AddStage(direct),"direct stage before a fork");
            p=g.StartTour(false);
            p.step=1; p.mode=Activity.Ski; p.metres=r.path.distance*.35f; p.pos=r.path.Centre(p.metres);
            p.heading=r.path.Direction(p.metres); p.speed=10;
            var choices=new List<TourFork>();
            g.Forks(p,choices);
            var alt=choices.Find(f=>f.id==spur.id);
            Check(alt.trip!=null && alt.at-p.metres>=4 && alt.at-p.metres<=100,"live fork");
            var before=(p.pos,p.heading,p.metres,p.speed,p.step);
            Check(g.ChangeBranch(p,alt.trip) && before==(p.pos,p.heading,p.metres,p.speed,p.step),"a fork preserves momentum and position");
            Check(p.tour.Current.key==Journey.Signature(p.plan) && g.s.tours.stages[0].key==direct.key &&
                direct.key!=p.tour.Current.key,"turns affect the live route only");
            Debug.Log($"Fork • {direct.key} to {alt.trip.key}");
            g=Season.Restore(v,g.Save()); p=g.CurrentTour;
            Check(p.tour.Current.key==alt.trip.key && alt.trip.key==Journey.Signature(p.plan) && p.plan[p.step+1].run==spur.id,
                $"new turn persists • {alt.trip.key} to {Journey.Signature(p.plan)} via {spur.id}");
            p.metres=alt.at-3;
            g.Forks(p,choices);
            Check(choices.Count==0 && !g.ChangeBranch(p,g.net.trips.Find(t=>t.key==direct.key)),"too late for a turn");
            g.Trail(spur.id).closed=true;
            g.Connect();
            Check(g.RouteFor(p.tour.Current)==null && g.RouteFor(g.s.tours.stages[0])!=null,"closures resolve by signature");

            g=Resort();
            book=g.s.tours;
            book.guests=true;
            for(int i=0;i<10;i++) Check(g.AddStage(g.net.trips[0]),"slot "+i);
            Check(!g.AddStage(g.net.trips[0]) && book.stages.Count==10,"ten stages maximum");
            int signed=0;
            for(int i=0;i<26;i++)
            {
                var guest=g.Spawn();
                bool invited=guest.group==0 && guest.id%5==0;
                Check(invited==(guest.tour!=null) && guest.tour?.player!=true,"eligible fifth visitor "+guest.id);
                if(invited) signed++;
            }
            Check(signed>0 && g.CurrentTour==null && g.s.guests==26 && g.s.books.passes==26*g.s.fare,"guest tours pay the normal fare");
            var guestTour=g.s.people.Find(o=>o.tour!=null);
            guestTour.tour.at=10;
            bool rejected=false;
            try { Season.Restore(v,g.Save()); } catch(System.IO.InvalidDataException) { rejected=true; }
            Check(rejected,"reject invalid live stage");
        }
    }
}
