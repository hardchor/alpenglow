using System;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        // Full play clock, including the night shift. Start with the title-screen
        // resort and use the same event, building and steering commands as a player.
        public static void CheckFullWinter() => PlayWinter(true);
        public static void CheckThaw() => PlayWinter(false);
        static void PlayWinter(bool extendSnowmaking)
        {
            count=0;
            v=Valley.Read();
            var g=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            Check(g.s.day==1 && g.s.winter.seed==44,"Saalbach, first winter");
            double opening=g.s.cash-g.s.books.Net;
            int laps=0,guests=0,jobs=0,win=0,shows=0,empty=0;
            Check(g.AdjustFleet(1) && g.Staff(1) && g.Teams==2,"staff a second groomer");
            for(int day=1;day<=28;day++)
            {
                Check(g.s.day==day && g.WinterNumber==1 && g.EventIndex==(day-1)/7,"day "+day);
                if(day>1) g.Advance(300);
                void Dispatch()
                {
                    if(g.s.incident?.phase=="Warning") Check(g.Respond("protect"),"respond to the warning");
                }
                Dispatch();
                if(day==8 && extendSnowmaking)
                {
                    foreach(int i in new[]{3,0})
                    {
                        var piste=g.s.runs[i];
                        while(piste.coverage<piste.Sections)
                        {
                            int before=piste.coverage;
                            var lot=g.SnowSites(piste).FirstOrDefault();
                            Check(g.Construct(lot)!=null && piste.coverage>before,"cover the remaining sections on "+piste.name);
                        }
                        Debug.Log($"TRACE winter snowmaking {piste.name} {piste.coverage}/{piste.Sections} sections");
                    }
                }
                if(g.EventIndex==1 && !g.Won)
                {
                    var r=g.s.runs.FirstOrDefault(o=>g.net.active.Contains(o.id) && o.quality>=55);
                    if(r!=null) g.BookLights(r);
                }
                if(g.EventIndex==3 && !g.Entered)
                {
                    // The Valley marathon needs two different departure towns and at least three buses.
                    var a=g.net.trips.Find(o=>o.Includes(g.s.runs[3].id));
                    var b=g.net.trips.Find(o=>o.Includes(g.s.runs[0].id));
                    if(a!=null && b!=null)
                    {
                        var tour=g.s.tours;
                        tour.name="Bell Run to Sun Meadow";
                        tour.stages.Clear();
                        Check(g.Shuttles(6) && g.AddStage(a) && g.AddStage(b),"two-village itinerary");
                        tour.guests=true;
                    }
                }
                if(!g.Entered && g.Qualified())
                {
                    Check(g.EnterEvent(),"enter "+g.Fixture.name);
                    if(g.EventIndex==2)
                    {
                        var race=g.Race(g.s.runs.First(g.RaceRun),false,false);
                        RaceCourse(race);
                        Check(race.finished && race.result.medal>0 && g.WinterScore==15,"downhill medal in winter");
                    }
                }
                if(g.s.status=="Offer" && g.Offers.Length>0) g.SignDeal(g.Offers[0]);
                while(g.s.tick<13*Season.Hour)
                {
                    int until=Math.Min(g.s.tick+120,13*Season.Hour);
                    // Record the clock on the actual winning tick.
                    do g.Step(); while(g.s.tick<until && g.WinterWins==win);
                    Dispatch();
                    if(g.WinterWins>win)
                    {
                        win++;
                        Check(g.Won && g.s.campaign.history[0].day==day &&
                            g.s.campaign.history[0].eventId==g.EventIndex,"completed "+g.Fixture.name);
                        Debug.Log($"TRACE winter win {day} {g.Clock} {g.Fixture.name} {g.WinterScore} €{g.Fixture.prize}");
                    }
                }
                if(g.Fireworks) shows++;
                g.Advance(Season.MidnightToMorning-g.s.tick);
                var state=g.s;
                var r0=state.history[0];
                laps+=r0.laps; guests+=r0.guests; jobs+=r0.grooms;
                if(day>21 && r0.guests==0) empty++;
                int prize=day%7==0?state.trophies[0].prize:0;
                Check(state.day==day+1 && state.tick==0 && state.people.Count==0 && state.patrol==null,"everyone home "+day);
                Check(r0.day==day && Math.Abs(opening+r0.books.Net-r0.cash)<.01,"balance day "+day);
                Check(Math.Abs(state.cash-r0.cash-prize)<.01 && state.books.prizes==prize,"one cup payment "+day);
                Check(state.laps==laps && state.guests==guests && state.groomed==jobs && state.trophies.Count==day/7,"totals "+day);
                opening=r0.cash;
                Debug.Log($"TRACE winter day {day} {r0.guests} guests {r0.laps} descents {r0.grooms} jobs €{state.cash:F2} {state.campaign.done} credits {state.tours.visitors} guest tours, {state.runs[3].minimum:F1}/{state.runs[0].minimum:F1} cm minimum");
                // Reload on every dawn, including immediately after each weekly payment.
                g=Season.Restore(v,g.Save());
                Check(Math.Abs(g.s.cash-state.cash)<.01 && g.s.trophies.Count==day/7 && g.s.day==day+1 &&
                    g.s.campaign.history.Count==state.campaign.history.Count && g.s.books.prizes==prize,"reload "+day);
            }
            Check(g.s.day==29 && g.s.week==5 && g.WinterNumber==2 && g.WinterWins==0 &&
                g.EventIndex==0 && !g.Entered && g.WinterScore==0 && g.Cup().laps==0,"next winter");
            if(!extendSnowmaking)
            {
                Check(empty>0 && g.s.runs[0].minimum<16 && g.s.runs[3].minimum<16,"late thaw closes both tour runs");
                Debug.Log($"PASS thaw {count} checks   {guests} guests {laps} descents {jobs} grooms   {g.s.tours.visitors} guest tours   {win} events   {empty} days without guests");
                return;
            }
            Check(empty==0,"snowmaking kept the valley open through the last week");
            Check(g.s.campaign.history.Select(o=>o.eventId).SequenceEqual(new[]{3,2,1,0}) &&
                g.s.campaign.history.All(o=>o.winter==1) && g.s.tours.visitors>=3,"won all four events with guests");
            Check(shows>=4 && g.s.trophies.Count==4 && g.s.trophies.Sum(t=>t.laps)==laps,"celebrations and cups");
            g.Advance(300);
            Check(g.EnterEvent() && g.s.campaign.history.Count==4 && g.s.people.Count>0,"new market with old honours");
            Debug.Log($"PASS winter {count} checks   {guests} guests {laps} descents {jobs} grooms {shows} shows   {g.s.tours.visitors} guest tours   day {g.s.day}, winter {g.WinterNumber}");
        }
    }
}
