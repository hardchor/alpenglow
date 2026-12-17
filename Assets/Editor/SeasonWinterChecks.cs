using System;
using System.IO;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
#pragma warning disable CS0649 // Filled from the web game's rules.json by JsonUtility.
        [Serializable] sealed class Rules
        {
            public SampleWinter fixture;
            public RulePlan[] plans;
            public RuleProduct[] products;
            public Mission[] goals;
            public Deal[] events;
            public WinterEvent[] calendar;
            public RuleDay time;
            public RuleTrade trading;
        }
        [Serializable] sealed class RuleDay { public int ticksPerSecond,ticksPerHour,hoursPerDay; public string opening,lastLift,floodlights,lastDance,sunrise; }
        [Serializable] sealed class RuleTrade { public int openingCash,pass,tripShare,poolLimit; }
        [Serializable] sealed class RulePlan { public string lift,piste,grade; public int widthM,cost,windLimitKmh; }
        [Serializable] sealed class RuleProduct { public string id,label; public int cost,daily; }
        [Serializable] sealed class SampleWinter { public uint seed; public RuleWeather[] days; }
        [Serializable] sealed class RuleWeather
        {
            public int day,cm,windKmh,nightC;
            public string chapter,name;
            public float demand;
            public int[] daylightC;
        }
#pragma warning restore CS0649
        public static void CheckWinter()
        {
            count=0;
            v=Valley.Read();
            WinterChecks();
            Debug.Log($"PASS winter {count} checks");
        }
        static void WinterChecks()
        {
            var rules=JsonUtility.FromJson<Rules>(File.ReadAllText("Assets/Editor/Rules.json"));
            var fixture=rules.fixture;
            Check(rules.calendar.Length==4 && v.calendar.Length==4,"winter events");
            for(int i=0;i<4;i++)
            {
                var a0=rules.calendar[i]; var b0=v.calendar[i];
                Check(a0.name==b0.name && a0.goal==b0.goal && a0.target==b0.target && a0.prize==b0.prize && a0.fee==b0.fee,
                    "event contract "+i);
            }
            var g=Resort(0,200000);
            Check(g.Build(1) && g.net.trips.Count==2,"two open banks for forecast");
            Check(fixture.seed==44 && fixture.days.Length==28,"four weeks of forecasts");
            Check(g.s.winter.seed==fixture.seed,"fixture seed");
            foreach(var d in fixture.days)
            {
                g.s.day=d.day;
                var w=g.Weather;
                Check(Season.Chapter(d.day)==d.chapter && w.Wind==d.windKmh,"chapter and wind "+d.day);
                Check(w.name==d.name && w.cm==d.cm && Abs(w.demand-d.demand)<.00001f,
                    $"day {d.day} expected {d.name} {d.cm} cm, observed {w.name} {w.cm} cm");
                Check(d.daylightC.SequenceEqual(Enumerable.Range(0,9).Select(w.Temperature)) &&
                      w.Temperature(9)==d.nightC,"hourly curve "+d.day);
            }
            Check(g.Outlook(4).peak.Contains("± 3"),"forecast uncertainty at day five");
            g.s.day=3;
            g.s.tick=5*Season.Hour;
            var a=g.s.runs[0];
            var b=g.s.runs[1];
            Check(g.Temperature==7 && g.TemperatureAt(a.Start)==5 && g.TemperatureAt(b.Start)==1 &&
                g.Aspect(a.Point)>g.Aspect(b.Point),"sun and shade on opposite banks");
            g.Advance(Season.Hour);
            Debug.Log($"TRACE melt  {a.snow:F5} [{a.minimum:F5}, {a.maximum:F5}]  {b.snow:F5} [{b.minimum:F5}, {b.maximum:F5}]");
            Check(a.snow<b.snow && b.snow<88 && a.minimum<a.maximum && b.minimum<b.maximum,"sunny piste loses more");
            var warm=Season.Restore(v,g.Save());
            Check(warm.s.runs[1].bands.SequenceEqual(b.bands) && warm.Weather.name==g.Weather.name &&
                warm.s.winter.seed==fixture.seed && warm.s.seed==g.s.seed,"every depth and both random streams restored");
            // Reference readings from web v45, seed 44. Sample the outgoing minute
            // at each of 1,400 physics steps, not sixty identical sun angles.
            Check(Math.Abs(a.snow-85.48622)<.0002 && Math.Abs(a.minimum-85.07867)<.0002 &&
                Math.Abs(a.maximum-85.85235)<.0002 && Math.Abs(b.snow-87.14701)<.0002 &&
                Math.Abs(b.minimum-86.39098)<.0002 && Math.Abs(b.maximum-87.77014)<.0002,"measured thaw on both banks");
            g.s.schema=2;
            g.s.winter=null;
            string old=g.Save();
            var migrated=Season.Restore(v,old);
            Check(migrated.Weather.name=="Bluebird" && migrated.s.winter.legacy==3 && migrated.s.schema==ResortData.CurrentSchema &&
                migrated.s.winter.seed==Season.Restore(v,old).s.winter.seed,"finish existing legacy day");
            g.s.tick=Season.LastLift;
            var night=Season.Restore(v,g.Save());
            Check(night.s.winter.legacy==4 && night.Weather.name==v.climate[3].name &&
                night.TemperatureAt(night.s.runs[1].Start)==night.Temperature,"legacy night belongs to tomorrow");
            Check(Season.Restore(v,night.Save()).s.winter.seed==night.s.winter.seed,"no second migration");
            Check(new Season(v,winterSeed:0xffffffff).s.seed==new Season(v,winterSeed:0).s.seed,
                "winter selection leaves guest stream alone");
            var rulesTime=rules.time;
            Check(rulesTime.ticksPerSecond==Season.Hz && rulesTime.ticksPerHour==Season.Hour &&
                rulesTime.hoursPerDay*Season.Hour==Season.MidnightToMorning && Season.ClockAt(0)==rulesTime.opening &&
                Season.ClockAt(Season.LastLift)==rulesTime.lastLift && Season.ClockAt(Season.NightSki)==rulesTime.floodlights &&
                Season.ClockAt(Season.LastDance)==rulesTime.lastDance && Season.ClockAt(Season.Dawn)==rulesTime.sunrise,"clock boundaries");
            var prices=rules.trading;
            Check(v.pass==prices.pass && v.budget==prices.openingCash && v.poolLimit==prices.poolLimit && v.tripShare==prices.tripShare,
                "opening budget, passes and pool");
            Check(rules.plans.Length==v.routes.Length && rules.products.Length==v.products.Length &&
                rules.events.Length==v.deals.Length && rules.goals.Length==v.goals.Length,"full survey");
            for(int i=0;i<rules.plans.Length;i++)
            {
                var p=rules.plans[i];
                var r=v.routes[i];
                Check(p.lift==r.name && p.piste==r.piste && p.grade==r.grade && p.widthM==r.width && p.cost==r.cost &&
                    p.windLimitKmh==Season.WindLimit(r.kind),"offer "+p.lift);
            }
            foreach(var p in rules.products)
            {
                var item=v.Product(p.id);
                Check(item.cost==p.cost && item.daily==p.daily && item.name==p.label,"item "+p.id);
            }
            foreach(var p in rules.events)
            {
                var offer=g.Event(p.id);
                Check(offer.prize==p.prize && offer.fee==p.fee && offer.target==p.target,"event "+p.id);
            }
            for(int i=0;i<rules.goals.Length;i++)
                Check(v.goals[i].prize==rules.goals[i].prize && v.goals[i].target==rules.goals[i].target,"goal "+i);
            WindChecks();
            CannonChecks();
        }

        static void WindChecks()
        {
            var g=Resort(1,150000);
            g.s.day=15;
            g.s.tick=2*Season.Hour;
            g.s.bulletin=g.s.day;
            var cable=g.s.lifts[0];
            for(int i=0;i<Season.Hour && !g.s.people.Any(x=>x.mode==Activity.Lift);i++) g.Step();
            var rider=g.s.people.FirstOrDefault(x=>x.mode==Activity.Lift);
            Check(rider!=null && !cable.windHold && cable.spinning,"board before winds rise");
            int seats=cable.visits;
            g.s.tick=3*Season.Hour-1;
            g.Step();
            Check(cable.windHold && !g.net.active.Contains(cable.id) && cable.spinning && !cable.admitting &&
                rider.mode==Activity.Lift && g.WindAt(cable)==62,"hourly wind closes boarding, keeps rope turning");
            g=Season.Restore(v,g.Save());
            cable=g.s.lifts[0];
            Check(!cable.Open && cable.spinning && !cable.admitting,"reload on a held chair");
            g.Advance(Season.Hour);
            Check(g.Build(0) && !cable.Open && g.WindAt(cable)==68 && g.net.active.Contains(g.s.lifts[1].id),
                "noon holds only the exposed bank");
            g.Advance(3*Season.Hour-1);
            Check(!cable.Open && cable.visits==seats && !g.s.people.Any(x=>x.mode==Activity.Lift && x.Leg.lift==cable.id),
                "all passengers finish without a new departure");
            g.Advance(Season.Hour+1);
            Check(cable.Open && g.net.trips.Count==2 && g.WindAt(cable)==37,"winds ease by 16:00");
            g.s.tick=4*Season.Hour;
            cable.blocked=true;
            g.Connect();
            g.s.tick=8*Season.Hour-1;
            g.Step();
            Check(!cable.windHold && cable.blocked && !cable.Open,"easing wind preserves independent outage");
            var h=Resort(0,200000);
            Check(h.Build(1) && h.WeatherEvent(1)==Season.WarningType.None,"clear day");
            h.s.day=15;
            Check(h.Strain==64 && h.WeatherEvent(15)==Season.WarningType.Outage,"grid overload");
            float daily=h.Daily;
            h.Advance(300);
            Check(h.s.incident?.avalanche==false && h.Respond("close"),"planned grid closure");
            h.Advance(126*Season.Hz);
            Check(h.s.incident==null && h.s.lifts.All(l=>!l.blocked),"planned closure ends");
            Check(h.Hire(false) && !h.Hire(false) && h.Daily==daily+180 &&
                h.WeatherEvent(15)==Season.WarningType.None,"grid crew reduces risk");
            h.s.winter.load=12;
            h.s.day=3;
            h.s.tick=9*Season.Hz-1;
            h.Step();
            Check(h.s.incident?.avalanche==true && h.s.incident.facility==h.s.runs[1].id &&
                h.s.status!="Offer","snow load takes precedence over invitations");
            Check(h.Respond("close"),"precautionary shutdown");
            h.Advance(126*Season.Hz);
            Check(h.s.incident==null && h.s.winter.load<5.1 && h.s.slides==0,"load decreases after a precautionary closure");
        }

        static void CannonChecks()
        {
            var g=Resort(0,200000);
            var r=g.s.runs[0];
            var a=g.Construct(g.SnowSites(r)[0]);
            var b=g.Construct(g.SnowSites(r)[0]);
            Check(a!=null && b!=null && r.coverage>0,"two snow cannons");
            int overlap=Enumerable.Range(0,r.Sections).FirstOrDefault(i=>Season.InRange(r,i,a.pos) && Season.InRange(r,i,b.pos));
            Check(Season.InRange(r,overlap,a.pos) && Season.InRange(r,overlap,b.pos),"sites overlap");
            r.bands=Enumerable.Repeat(88.0,r.Sections).ToArray();
            r.bands[overlap]=11;
            r.ReadDepth();
            g.Connect();
            g.s.opening=true;
            Check(!r.Open && g.net.trips.Count==0 && g.Spraying(a) && g.Spraying(b),"one thin section closes the run");
            g.Advance(Season.Hour-1);
            Check(!r.Open && r.minimum<16 && r.minimum>15.9,"overlap does not double production");
            g.Step();
            Check(r.minimum==16 && r.Open && g.net.trips.Count==1,"reopens at exactly 16 cm");
            Check(g.Toggle(a) && g.Toggle(b) && !g.Spraying(a) && r.minimum==16,"existing cover survives shutdown");
            g.Advance(Season.Hour);
            Check(r.minimum==16 && g.Build(1) && g.s.runs[1].minimum==88,"construction starts on natural snow");
            var high=g.s.runs[1];
            var top=g.Construct(g.SnowSites(high).OrderByDescending(site=>v.Height(site.pos)).First());
            g.s.day=15;
            g.s.tick=5*Season.Hour;
            Check(top!=null && g.Temperature==0 && g.TemperatureAt(top.pos)<=-2 && g.Spraying(top),"high site runs above warm valley");
            g.s.day=3;
            Check(!g.Spraying(top),"warm air stops snowmaking");
            g.s.tick=Season.LastLift;
            Check(g.Solar==0,"no sunshine at night");
        }
    }
}
