using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckCalendar()
        {
            v=Valley.Read(); count=0;
            CalendarChecks();
            Debug.Log($"PASS winter calendar    {count} checks");
        }

        static void CalendarChecks()
        {
            var g=Resort(0,100000);
            g.s.opening=true;
            g.s.goals=v.goals.Length;
            Check(v.calendar.Length==4 && !g.EnterEvent(),"no restaurant for the market");
            Check(g.Build(2),"a sport piste in Hinterglemm");
            var plaza=g.Construct(g.Plazas(g.s.runs[0])[0]);
            var restaurant=g.RentLot(plaza,1,"restaurant");
            var till=restaurant.id;
            double cash=g.s.cash;
            g.s.cash=219;
            Check(!g.EnterEvent() && g.s.cash==219 && g.Qualified(),"host fee must be available");
            g.s.cash=cash;
            Check(g.EnterEvent() && !g.EnterEvent() && g.s.cash==cash-220 && g.s.books.events==220,"charge market once");
            var customer=g.Spawn(1);
            for(int i=0;i<23;i++) AtDoor(g,customer,restaurant);
            Check(g.WinterScore==23 && g.s.books.prizes==0 && !g.Won,"23 paid covers");
            string pending=g.Save();
            g=Season.Restore(v,pending);
            for(int i=0;i<3;i++) AtDoor(g,g.Person(customer.id),g.Shop(till));
            Check(g.Won && g.WinterScore==24 && g.s.books.prizes==1600 && g.s.campaign.history.Count==1 &&
                g.s.campaign.celebration==1,"prize once even after extra sales");
            g=Season.Restore(v,g.Save());
            Check(g.Won && !g.EnterEvent() && g.WinterWins==1,"won across reload");
            g.s.tick=13*Season.Hour;
            Check(g.Fireworks,"21:00 show");
            g.s.tick=14*Season.Hour;
            Check(!g.Fireworks,"show ends at 22:00");
            var late=Season.Restore(v,pending);
            late.s.day=7; late.s.tick=14*Season.Hour;
            AtDoor(late,late.Person(customer.id),late.Shop(till));
            Check(late.Won && late.s.campaign.celebration==8,"late win schedules tomorrow");
            late=Tomorrow(late);
            late.s.tick=13*Season.Hour;
            Check(!late.Entered && late.Fireworks && late.WinterWins==1 && late.s.history[0].books.prizes==1600,"next day pays no second prize");
            var expired=Season.Restore(v,pending);
            expired.s.day=8;
            Check(!expired.Entered && expired.WinterScore==0 && expired.s.books.events==220 && expired.WinterWins==0,
                "missed market expires without a refund");

            void Day(int day)
            {
                g.s.day=day; g.s.tick=0;
                g.s.people.Clear();
                g.s.show=new Evening{day=day};
                // Hold wind constant while testing event entry. Weather has a separate seeded suite.
                g.s.winter.legacy=day;
                g.Connect();
            }
            Day(8);
            Check(!g.EnterEvent() && g.BookLights(g.s.runs[0]),"book night skiing first");
            g.s.tick=7*Season.Hour;
            Check(!g.EnterEvent(),"entries close at 15:00");
            g.s.tick--;
            Check(g.EnterEvent() && g.s.books.events==220+310+420,"entry and hire are separate costs");
            for(int i=0;i<16;i++)
            {
                g.s.tick=7*Season.Hour+4*Season.Hz*i-1;
                g.Step();
                if(i==9) g=Season.Restore(v,g.Save());
            }
            Check(g.s.show.tickets==16 && g.WinterScore==12 && g.Won && g.s.books.prizes==4400,"16 twilight passes, one reward");
            Day(10);
            g.s.tick=13*Season.Hour;
            Check(g.Fireworks && g.WinterWins==2,"New Year over Saalbach");
            Day(15);
            var red=g.s.runs[1];
            red.quality=69;
            Check(!g.Qualified() && !g.EnterEvent(),"downhill condition matters");
            red.quality=70;
            Check(g.RaceRun(red) && g.EnterEvent(),"70 percent is eligible");
            var blueRace=g.Race(g.s.runs[0],false,false);
            RaceCourse(blueRace);
            Check(blueRace.result.medal>0 && g.WinterScore==0,"no downhill credit on easy snow");
            var race=g.Race(red,false,false);
            RaceCourse(race);
            Check(race.result.medal>0 && g.WinterScore==15 && g.s.campaign.podium,"actual medal gives 15 credits");
            g=Season.Restore(v,g.Save()); red=g.s.runs[1];
            RaceCourse(g.Race(red,true,false));
            Check(g.WinterScore==15,"no second podium credit on a snowboard");
            void Finish(Piste run,Visitor guest=null)
            {
                var j=g.net.trips.Find(o=>o.Last==run.id);
                var p=guest??g.Spawn(1);
                p.trip=null; p.step=j.legs.Length-1; p.plan=j.legs;
                p.pos=run.path.Centre(p.Leg.end-.3f);
                p.heading=run.path.Direction(p.Leg.end);
                p.metres=p.Leg.end-.3f; p.speed=6;
                p.Enter(Activity.Ski);
                var laps=g.s.laps;
                g.Step();
                Check(g.s.laps==laps+1,"crossed the real finish");
                g.s.people.Clear();
            }
            g.s.lifts[0].closed=true;
            g.Connect();
            Finish(red);
            Check(g.WinterScore==15,"two active lifts required at the finish");
            g.s.lifts[0].closed=false; g.Connect();
            red.quality=69;
            Finish(red);
            Check(g.WinterScore==15,"no points below 70 percent");
            red.quality=100;
            var prizes=g.s.books.prizes;
            for(int i=0;i<31;i++) Finish(red);
            Check(g.Won && g.WinterScore==45 && g.s.books.prizes==prizes+4200,"30 finishes and a podium");

            Day(22);
            Check(g.Build(1) && g.Shuttles(3),"second bank and extra bus");
            g.s.tours.guests=true;
            Journey ByPlan(int i)=>g.net.trips.Find(q=>g.Chair(q.First).plan==i);
            Check(g.AddStage(ByPlan(0)) && g.AddStage(ByPlan(1)) && !g.Qualified(),"two banks are still one village");
            Check(g.AddStage(ByPlan(2)) && g.Shuttles(2) && !g.Qualified(),"schedule three shuttles");
            g.Shuttles(3);
            g.s.tours.guests=false;
            Check(!g.EnterEvent(),"invite guests first");
            g.s.tours.guests=true;
            Check(g.EnterEvent(),"a published two-village itinerary");
            prizes=g.s.books.prizes;
            void LastStage(bool player)
            {
                var p=player?g.StartTour(true):g.Spawn(1);
                if(!player)
                    p.tour=new TourRide {name="Visitors",day=22,stages=g.s.tours.stages.ConvertAll(o=>o.Copy())};
                p.tour.at=2;
                p.tour.visited.Add(2);
                if(player && !g.s.tours.stamps.Contains(2)) g.s.tours.stamps.Add(2);
                Finish(red,p);
            }
            g.Shuttles(2);
            LastStage(true);
            Check(g.WinterScore==0,"service frequency checked again at finish");
            g.Shuttles(3);
            LastStage(false); LastStage(true); LastStage(false); LastStage(false);
            Check(g.Won && g.WinterWins==4 && g.WinterScore==3 && g.s.books.prizes==prizes+6500,
                "guest and player tours earn a single marathon win");
            g=Season.Restore(v,g.Save());
            Check(g.WinterWins==4 && g.s.campaign.history.Count==4 && g.s.campaign.history[0].eventId==3,"champion and honours survive");
            Check(g.s.campaign.history[3].eventId==0 && g.s.campaign.history[3].day==1 && !g.EnterEvent(),
                "the newest award is distinct from the first market");
            g.s.day=28;
            g=Tomorrow(g);
            Check(g.WinterNumber==2 && !g.Entered && g.WinterWins==0 && g.WinterScore==0 && g.EnterEvent() &&
                g.s.campaign.history.Count==4 && g.s.runs.Count==3,"winter two in the same resort");
            g.s.campaign.done=25;
            bool rejected=false;
            try { Season.Restore(v,g.Save()); } catch(System.IO.InvalidDataException) { rejected=true; }
            Check(rejected,"reject impossible market total");
        }
    }
}
