using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        static void PrintState(Season g,string label)
        {
            var s=g.s;
            var count=new int[Enum.GetValues(typeof(Activity)).Length];
            foreach(var p in s.people) count[(int)p.mode]++;
            string actions="";
            for(int i=0;i<count.Length;i++) if(count[i]!=0) actions+=$" {(Activity)i}={count[i]}";
            Debug.Log($"TRACE {label} {s.day} {g.Clock} {s.guests} guests {s.laps} descents {s.riders} boarded {s.busRides} bus rides {s.meals} meals {s.tumbles} falls {s.rescues} rescues {s.cash:F0} € {s.reputation:F1}%   {actions}");
        }
        static void FullDay()
        {
            var g=Resort(-1,50000);
            g.Advance(300);
            var s=g.s;
            Check(s.tick==0 && !s.opening && s.cash==50000,"clock starts with a route");
            g.Build(0);
            var r=s.runs[0];
            var l=s.lifts[0];
            var b=g.Construct(g.Plots("cafe",r.Finish)[0]);
            Check(b!=null && g.BookLights(r) && !g.BookLights(r),"one lighting reservation");
            Check(g.Promote(1) && !g.Promote(2),"one promotion");
            g.Step();
            Check(s.people.Count==8 && s.books.passes==416 && s.tick==1,"first guests");
            g.Advance(300);
            Check(s.status=="Offer" && g.SignDeal("opening") && !g.SignDeal("opening"),"event booking");
            PrintState(g,"morning");
            g.Advance(3000);
            PrintState(g,"approach");
            Check(l.visits>5,"boarded");
            Check(s.goals>=1 && s.books.prizes>=1250,"opening goal");
            g.Advance(3500);
            PrintState(g,"lunch");
            Check(s.laps>10 && s.books.pool==Min(s.laps*25,3000),"pool payout");
            Check(b.visits>0 && s.meals==b.visits && b.sales==b.visits*14,"sales on arrival");
            g.Advance(Season.LastLift-s.tick);
            PrintState(g,"close");
            Check(s.day==1 && g.Clock=="17:00" && g.AfterHours,"last lift");
            Check(Abs((float)s.books.running-g.Daily)<.1f,"daily run rate");
            Check(s.show.tickets==16 && s.show.slots==16,"twilight arrivals");
            Check(s.books.buses>0 && s.books.buses==s.busRides*8,"shuttle revenue");
            Check(s.status=="Won" && s.won==1 && s.goals>=3,"goal sequence");
            Check(s.reviews.Count>0 && s.reviews.Count<=60 && s.reviews[0].run==r.id,"reviews");
            Check(Abs((float)(50000+s.books.Net-s.cash))<.1f,"ledger");
            g.Advance(2*Season.Hour);
            PrintState(g,"lights out");
            Check(!g.Accepting(r) && g.NightTrip==null,"lights out");
            g.Advance(4*Season.Hour);
            PrintState(g,"terraces close");
            Check(g.Quiet && g.Clock=="23:00" && !l.spinning,"night");
            g.Advance(9*Season.Hour);
            PrintState(g,"dawn");
            Check(s.day==2 && s.tick==0 && s.history.Count==1 && s.history[0].laps==s.laps && s.dayGuests==0,"next day");
            Check(s.people.Count==0,"everyone home");
            Check(s.winter.load>9 && s.winter.load<11 && g.WeatherEvent(s.day)==Season.WarningType.None,
                "overnight load alone cannot trigger a slide on Sun Meadow");
            s.winter.load=24;
            g.Advance(300);
            Check(s.incident!=null && s.incident.avalanche && g.Respond("protect") && s.prevented==1,"avalanche protection");
        }
    }
}
