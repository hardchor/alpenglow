using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        // Use the same budget, queues and weather as a player. Every dawn is a new load.
        public static void CheckCareerWinter()
        {
            count=0;
            v=Valley.Read();
            var g=Season.Found(v,44);
            g.ChooseStyle(1);
            int wins=0,last=0;
            for(int day=1;day<=28;day++)
            {
                var s=g.s;
                var c=s.career;
                var chair=s.lifts[0];
                double opening=s.cash-s.books.Net;
                void Site(string type)
                {
                    if(g.Count(type)==0 && s.cash>=v.Product(type).cost)
                        g.Construct(g.Plots(type,chair.bottom).FirstOrDefault());
                }
                Site("cafe");
                Site("school");
                if(s.cash>11500 && s.fleet==0 && g.AdjustFleet(1)) g.Staff(1);
                if(chair.wear>=68 && s.cash>=g.ServicePrice(chair)+2600) g.ServiceLift(chair);
                if(day>2 && s.cash>15500 && g.Plan(3).lift)
                {
                    if(!g.HasRight(1)) g.Acquire(1,true);
                    g.Build(3);
                }
                if(s.cash>26500 && g.Plan(1).lift && g.HasRight(1))
                {
                    if(!g.HasRight(Season.Ridge)) g.Acquire(Season.Ridge,true);
                    g.Build(1);
                }
                if(s.cash>16500) Site("lodge");
                if(day>7 && s.cash>8000)
                    foreach(var r in s.runs)
                        if(r.coverage<r.Sections && s.cash>5600) g.Construct(g.SnowSites(r).FirstOrDefault());
                if(g.EventIndex==1 && !g.Won)
                {
                    var r=s.runs.FirstOrDefault(o=>g.net.active.Contains(o.id) && o.quality>=55);
                    if(r!=null) g.BookLights(r);
                }
                if(g.EventIndex==3 && !g.Entered)
                {
                    var a=g.net.trips.Find(o=>g.Chair(o.First).plan==0);
                    var b=g.net.trips.Find(o=>g.Chair(o.First).plan==3);
                    if(a!=null && b!=null && s.tours.stages.Count==0)
                    {
                        g.Shuttles(6); g.AddStage(a); g.AddStage(b);
                        s.tours.guests=true;
                    }
                }
                if(!g.Entered && g.Qualified()) g.EnterEvent();
                for(int i=0;i<14;i++)
                {
                    g.Advance(Season.Hour);
                    if(s.incident?.phase=="Warning") g.Respond("protect");
                    if(s.status=="Offer" && g.Offers.Length>0) g.SignDeal(g.Offers[0]);
                }
                int done=g.WinterScore;
                if(g.WinterWins>wins)
                {
                    Check(g.WeekDay>=3,"no opener sweep");
                    wins++;
                }
                Check(done-(g.WeekDay==1?0:last)<=g.EventQuota,"daily event quota");
                last=done;
                g.Advance(Season.MidnightToMorning-s.tick);
                var r0=s.history[0];
                Check(Math.Abs(opening+r0.books.Net-r0.cash)<.02 && Math.Abs(s.cash-s.books.Net-r0.cash)<.02,"career ledger");
                Debug.Log($"TRACE career {day} {r0.guests} guests {r0.laps} descents {s.lifts.Count} lifts €{s.cash:F0} cash €{r0.books.Profit:F0} profit {done} credits {c.previousPoints}/{c.previousRival} points {c.previousStyle} lessons");
                g=Season.Restore(v,g.Save());
            }
            var year=g.s.career.history.Single();
            Check(year.events==wins && year.days>14 && g.s.lifts.Count>=2 && year.rank>=1,"expand and earn promotion");
            Debug.Log($"PASS career winter {count} checks  {year.days} days  {wins} events  {year.guests} guests  {year.points}/{year.rival} points  €{year.net:F0} change less debt");
        }

        public static void CheckSpecialties()
        {
            count=0; v=Valley.Read();
            for(int style=1;style<=4;style++)
            {
                var g=Season.Found(v,44);
                Check(g.ChooseStyle(style),"select "+style);
                if(style==2)
                {
                    Check(g.Borrow(18000) && g.Build(7),"fund Morning Star "+g.Message);
                }
                else
                {
                    string type=style==1?"school":style==3?"lodge":"bar";
                    if(g.s.cash<v.Product(type).cost+1600) g.Borrow(12000);
                    Check(g.Construct(g.Plots(type,g.s.lifts[0].bottom).FirstOrDefault())!=null,"open "+type+" "+g.Message);
                }
                int peak=0;
                for(int day=1;day<=4;day++)
                {
                    if(style==4) g.BookLights(g.s.runs[0]);
                    g.Advance(Season.MidnightToMorning);
                    peak=Math.Max(peak,g.s.career.previousStyle);
                    Debug.Log($"TRACE specialty {style} day {day} {g.s.career.previousStyle}/{g.StyleGoal(style)} guests {g.s.history[0].guests} operating {g.s.history[0].books.Profit:F0} cash {g.s.cash:F0} points {g.s.career.points}/{g.s.career.rivalPoints}");
                    g=Season.Restore(v,g.Save());
                }
                Check(peak>=g.StyleGoal(style) && g.s.career.styleDays>0 && g.s.cash>=0,"specialty "+style+" attainable "+peak);
            }
            Debug.Log($"PASS specialties {count} checks    four separate starts    four days each");
        }

        public static void CheckCareer()
        {
            count=0;
            v=Valley.Read();
            var old=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            Check(!old.InCareer && old.s.lifts.All(l=>l.wear==0),"legacy resort stays a sandbox");
            Check(new Season(v).Plan(5).Valid,"blank sandbox has open plans");
            var g=Season.Found(v,44);
            var s=g.s;
            var c=s.career;
            var chair=s.lifts.Single();
            Check(g.InCareer && s.cash==11500 && s.fare==52 && g.net.trips.Count>0,"inherit one complete circuit");
            Check(chair.wear>0 && chair.Speed<chair.cable.speed && chair.type=="chair","old chair runs slowly");
            Check(!g.Plan(3).Valid && !g.Build(3) && !g.Build(1) && s.cash==11500,"no spending on locked land or ridge");
            var route=v.routes[3];
            Check(g.BuildCable(route.kind,route.bottom,route.top)==null && s.cash==11500,"custom lines respect rights");
            Check(!g.Acquire(1,false) && !g.Acquire(Season.Ridge,false),"rights require real traffic");
            Check(g.ChooseStyle(1) && !g.ChooseStyle(2) && !g.ChooseStyle(5),"one specialty per winter");
            float before=g.Daily;
            int fee=g.ServicePrice(chair);
            Check(g.ServiceLift(chair) && chair.wear==0 && chair.Speed==chair.cable.speed && g.Daily<before,"service restores lift");
            Check(s.cash==11500-fee && !g.ServiceLift(chair),"charge service once");
            var cafe=g.Plots("cafe",chair.bottom).First();
            Check(g.Construct(cafe)!=null && g.EnterEvent(),"enter Christmas week");
            g.Advance(Season.MidnightToMorning);
            Check(s.day==2 && s.laps>=20 && chair.wear>0 && c.openDays==1,"first day advances career");
            Check(g.WinterScore<=8 && !g.Won,"one day cannot decide Christmas week");
            Check(c.rivalPoints>0 && c.points>0,"winter standings move");
            Check(s.history[0].books.running>1000,"trade on a real cost base");
            double balance=s.cash;
            before=g.Daily;
            Check(g.Acquire(1,true) && s.cash<balance && g.Daily>before && g.Plan(3).Valid,"lease opens Bell Run");
            balance=s.cash;
            Check(!g.Acquire(1,true) && s.cash==balance,"no duplicate lease");
            s.cash+=40000;
            Check(g.BuyOut(1) && !g.BuyOut(1) && g.Daily==before,"buy out ongoing lease");
            Check(g.Build(3),"extend beyond Saalbach");
            g=Season.Restore(v,g.Save());
            Check(g.InCareer && g.s.career.style==1 && g.s.career.points==c.points && g.HasRight(1) &&
                g.s.lifts[0].wear==chair.wear,"rights, standing and lift condition survive");
            // Focused end-of-winter fixture. Exercise the normal dawn path.
            g.s.day=28; g.s.week=4; g.s.tick=Season.MidnightToMorning-1;
            var season=g.s.career;
            season.openDays=22; season.points=400; season.rivalPoints=240;
            g.Step();
            Check(g.WinterNumber==2 && season.history.Count==1 && season.history[0].points>=400 &&
                season.openDays==0 && season.points==0 && season.style==0 && g.HasRight(1),"yearbook and winter reset");
            Check(g.ChooseStyle(3) && g.s.lifts.Count==2,"return to a different winter");
            g=Season.Restore(v,g.Save());
            Check(g.s.career.history.Count==1 && g.s.career.history[0].winter==1,"yearbook restored once");
            g.s.career.leased=32;
            try { Season.Restore(v,g.Save()); throw new Exception("accepted invalid lease"); }
            catch(InvalidDataException) { count++; }
            Debug.Log($"PASS career {count} checks");
        }
    }
}
