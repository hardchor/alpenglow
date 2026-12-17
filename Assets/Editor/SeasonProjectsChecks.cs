using System;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckLeague()
        {
            count=0; v=Valley.Read();
            Season Enter(uint seed)
            {
                var sim=Season.Found(v,seed);
                Check(!sim.Bid(true),"no pledge before entry");
                sim.ChooseStyle(1);
                sim.Construct(sim.Plots("cafe",sim.s.lifts[0].bottom).First());
                Check(sim.EnterEvent() && sim.CanBid,"entered event");
                return sim;
            }
            var late=Season.Found(v,44);
            late.ChooseStyle(1);
            late.Construct(late.Plots("cafe",late.s.lifts[0].bottom).First());
            late.s.day=5;
            Check(late.Qualified() && !late.EntriesClosed,"three scoring days remain");
            late.s.day++;
            double cash=late.s.cash;
            Check(late.EntriesClosed && !late.EnterEvent() && cash==late.s.cash,"too late for all three legs");
            var g=Enter(44);
            int price=g.BroadcastPrice(true);
            double balance=g.s.cash;
            Check(price>g.RivalBid && g.Bid(true) && !g.Bid(false) && g.s.cash==balance-price,"one commitment");
            int rival=g.RivalBid;
            g=Season.Restore(v,g.Save());
            Check(!g.Broadcasting && g.RivalBid==rival && g.s.career.bid==price,"sealed until morning");
            g.Advance(2*Season.MidnightToMorning);
            Check(g.VillageLevel(Season.Home)>0 && g.s.career.village[Season.Home]>=40,"village growth");
            Check(!g.CanBid && g.Broadcasting && !g.Won,"live on day three");
            g=Season.Restore(v,g.Save());
            g.Advance(Season.LastLift);
            Check(g.Won && g.s.career.sponsored && !g.Broadcasting && g.s.career.broadcasts==1 &&
                g.s.books.prizes>=g.Fixture.prize+g.BroadcastPrize,"deliver once "+g.WinterScore);
            g=Season.Restore(v,g.Save());
            g.Advance(Season.MidnightToMorning-g.s.tick);
            Check(g.s.career.broadcasts==1 && !g.Bid(true),"no duplicate bonus");
            uint n=43;
            while(g.RivalBid<g.BroadcastPrice(false) && n>32) g=Enter(n--);
            if(g.s.day!=1) g=Enter(44);
            Check(g.RivalBid>=g.BroadcastPrice(false) && g.Bid(false),"lower offer");
            g.Advance(Season.MidnightToMorning);
            int refund=g.s.career.bid;
            g.Advance(Season.MidnightToMorning);
            Check(!g.Broadcasting && g.s.history[0].books.prizes>=refund,"losing offer returned");
            g.Advance(5*Season.MidnightToMorning);
            Check(g.WeekDay==1 && g.s.career.bid==0 && !g.s.career.sponsored,"new bidding week");
            Debug.Log($"PASS broadcast {count} checks    price {price}    rival {rival}    refund {refund}");
        }

        public static void CheckMountainProjects()
        {
            count=0; v=Valley.Read();
            var g=Season.Found(v,44);
            var s=g.s;
            s.cash=120000;
            Check(!g.SetPark(s.runs[0],true),"keep nursery slopes clear");
            s.laps=110;
            Check(g.Acquire(Season.Ridge,false) && g.Build(1),"build on the ridge");
            var r=s.runs[1];
            float daily=g.Daily;
            double cash=s.cash;
            var at=r.path.Centre(64);
            float before=g.snow.Top(at);
            Check(g.SetPark(r,true) && !g.SetPark(r,true),"one park purchase "+g.ParkIssue(r));
            Check(s.cash==cash-Season.ParkCost && g.Daily==daily+Season.ParkDaily,"construction and daily charge");
            Check(!g.RaceRun(r) && g.SurveyCourse(r)==null && g.FreeLeg(r).end>0,"park leaves standard racing");
            var tile=g.snow.At(at);
            Check(g.snow.Top(at)>before+.93f,$"takeoff under the centre line {before} {g.snow.Top(at)} lane {tile?.lane} depth {tile?.depth} face {tile?.jumpFace} edge {tile?.edge} actual {tile?.jumpHeight} max {g.snow.Strip(r).Max(t=>t.cell.jumpHeight)}");
            var old=g;
            g=Season.Restore(v,g.Save());
            r=g.Trail(r.id);
            Check(r.park && Math.Abs(g.snow.Top(at)-old.snow.Top(at))<.001,"saved park surface");
            var go=g.FreeSki(r,false,true,false,false,3);
            while(!go.finished) go.Step(new Control(-1,0,true,false,true));
            Check(go.Form.jumps>0 && !go.timeout && r.parkVisits==0,"actual park jumps, no practice earnings");
            Check(g.SetPark(r,false) && !g.SetPark(r,false) && g.Daily==daily && g.RaceRun(r),"flatten and reopen");
            Check(Math.Abs(before-g.snow.Top(at))<.01,"snow restored");
            Check(g.SetPark(r,true),"rebuild");
            g.Advance(5*Season.Hour);
            Check(r.parkVisits>0 && g.s.books.venues>=r.parkVisits*Season.ParkShare,"guest visits and revenue");
            Check(g.s.career.summitDay==1 && g.s.career.summit==s.lifts[1].name && g.s.career.points==5 &&
                !string.IsNullOrEmpty(g.s.career.pioneer),"first high chair completed once");
            int arrivals=g.s.career.village[Season.Home];
            Check(arrivals>0 && arrivals<=g.s.riders,"progress counts arrivals");
            var pack=g.snow;
            g=Season.Restore(v,g.Save());
            Check(g.s.career.summitDay==1 && g.s.career.village[Season.Home]==arrivals,"milestone survives reload");
            var mid=r.path.Centre(r.path.distance*.5f);
            Check(g.snow.Prints(Snowpack.Block(mid))==null && pack.Pack()==g.snow.Pack(),"decoration leaves saved wear unchanged");
            var prints=pack.Prints(Snowpack.Block(mid));
            Check(prints!=null && prints.Count>0 && prints.Count<=96,"retained bounded marks");
            var cut=prints.marks.Take(prints.Count).First(m=>m.Visible(pack));
            var other=prints.marks.Take(prints.Count).First(m=>m.Visible(pack) && Vector2.Distance(m.to,cut.to)>5);
            var axis=r.path.Direction(r.path.distance*.5f);
            pack.Till(cut.to-axis,cut.to+axis,axis);
            Check(!cut.Visible(pack) && other.Visible(pack),"tiller erases only its own strip");
            pack.Fall(); pack.Fall(); pack.Fall();
            Check(!other.Visible(pack),"fresh snow covers old tracks");
            Debug.Log($"PASS projects {count} checks    {r.parkVisits} visits    {go.Form.jumps} jumps");
        }
    }
}
