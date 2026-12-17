using System;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        // Longer scenario kept separate from Run so the ordinary edit/test cycle stays short.
        // Begin at the same saved instant offered by Visit Saalbach.
        public static void CheckWeek()
        {
            count=0;
            v=Valley.Read();
            var g=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            Check(g.s.day==1 && g.s.lifts.Count==5 && g.s.people.Count>60,"sample in progress");
            // Seed 180 brings a 51 km/h front on day four. The five lifts and a cannon overload the grid.
            g.s.winter.seed=180;
            double balance=g.s.cash-g.s.books.Net;
            int first=g.FirstDue;
            Check(g.Borrow(12000) && !g.CanBorrow && first==1,"finance second fleet");
            Check(g.AdjustFleet(1) && g.Staff(1) && g.Teams==2,"staff both machines");
            int prior=0,total=0;
            for(int day=1;day<=7;day++)
            {
                if(day>1)
                {
                    Check(g.s.day==day && g.s.tick==0 && g.s.dayLaps==0,"dawn "+day);
                    // Set a known snow load for the evacuation and mid-slide restore test.
                    if(day==5) g.s.winter.load=14;
                    g.Advance(300);
                    if(day==2) Check(g.Respond("protect"),"protect for snow");
                    if(day==4) Check(g.s.incident?.avalanche==false && g.Respond("close"),"planned grid closure");
                    if(day==5) Check(g.s.incident?.avalanche==true,"avalanche forecast");
                    if(g.s.status=="Offer" && g.Offers.Length>0) Check(g.SignDeal(g.Offers[0]),"book event");
                }
                bool recovered=false,cleared=false;
                while(g.s.tick<Season.LastLift)
                {
                    g.Advance(Math.Min(79,Season.LastLift-g.s.tick));
                    var e=g.s.incident;
                    if(day==5 && !recovered && e?.phase=="Sliding")
                    {
                        var before=g.s;
                        g=Season.Restore(v,g.Save());
                        recovered=true;
                        Check(g.s.incident?.phase=="Sliding" && e.ticks==g.s.incident.ticks &&
                            g.Trail(e.facility).blocked && !g.net.active.Contains(e.facility) && g.s.seed==before.seed &&
                            g.s.people.Count==before.people.Count,"save and reopen mid-slide");
                    }
                    if(day==5 && !cleared && e?.phase=="Buried")
                    {
                        Check(g.Respond("rush"),"call emergency crew");
                        cleared=true;
                    }
                    if(g.s.people.Any(p=>!float.IsFinite(p.pos.sqrMagnitude) || !float.IsFinite(p.speed) ||
                            !float.IsFinite(p.heading.sqrMagnitude))) throw new Exception($"Invalid guest at day {day} {g.Clock}");
                }
                PrintState(g,"last lift");
                if(day==5) Check(recovered && cleared && g.s.incident==null && g.s.slides==1,"restore service after debris removal");
                Check(g.s.principal==Math.Max(0,12000-day*2000),"loan principal "+day);
                Check(g.s.books.fees==(day<=6?160:0),"loan fees "+day);
                Check(g.s.dayLaps>0 && g.s.laps==prior+g.s.dayLaps && g.s.dayGuests>0,"daily totals "+day);
                g.Advance(Season.LastDance-g.s.tick);
                if(day==3)
                {
                    int busy=g.Busy;
                    var saved=g.Save();
                    g=Season.Restore(v,saved);
                    Check(g.Busy==busy && g.Teams==2 && g.s.history.Count==2,"crew handover and statements");
                }
                g.Advance(Season.MidnightToMorning-g.s.tick);
                PrintState(g,"opening");
                var s=g.s;
                var report=s.history[0];
                double expected=balance+report.books.Net;
                Check(report.day==day && Math.Abs(expected-report.cash)<.01,$"day {day} ledger {expected:F2} vs {report.cash:F2}");
                Check(s.people.Count==0 && s.patrol==null,"everyone home by dawn "+day);
                Check(s.laps==prior+report.laps && s.groomed==total+report.grooms,"record daily totals "+day);
                Check(s.trophies.Count==(day==7?1:0) && s.week==(day==7?2:1),"cup timing "+day);
                Check(s.incident==null && s.runs.All(r=>!r.blocked) && s.lifts.All(l=>!l.blocked),"clear incidents "+day);
                prior=s.laps; total=s.groomed;
                balance=report.cash;
            }
            var restored=Season.Restore(v,g.Save());
            var cup=restored.s.trophies.Single();
            Check(cup.laps==prior && cup.week==1 && cup.prize>0 && restored.s.weekStart==prior &&
                restored.s.service.Sum()==0 && restored.Cup().laps==0,"cup rollover");
            Check(restored.s.books.prizes==cup.prize && Math.Abs(restored.s.cash-balance-cup.prize)<.01,"award credited once");
            Check(restored.CanBorrow && restored.s.principal==0 && restored.s.history.Sum(r=>r.books.fees)==960 &&
                restored.s.history.Sum(r=>r.books.principal)==12000,"repayment");
            Check(restored.s.history.Sum(r=>r.guests)==restored.s.guests,"daily visitors reconciled");
            Check(total>=7 && restored.s.prevented==2,$"operations {total} grooms, {restored.s.prevented} precautions");
            restored.Advance(1000);
            Check(restored.s.people.Count>0 && restored.s.history.Count==7 && restored.s.trophies.Count==1,"next week running");
            Debug.Log($"PASS week {count} checks  {cup.medal} {cup.laps} descents  €{cup.prize} prize  {total} grooms  {cup.villages} villages  {cup.banks} banks");
        }
    }
}
