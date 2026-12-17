using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void CalendarLink()
        {
            var label=Game.Entered?(Game.Won?"Won":$"{Game.WinterScore} / {Game.Fixture.target}"):"Calendar";
            Line(Game.Fixture.name,label,()=>Open("Calendar"),"positive","winter-calendar");
        }
        void Calendar()
        {
            var g=Game; var s=g.s;
            var c=s.campaign;
            var meet=g.Fixture;
            int chapter=g.EventIndex,winter=g.WinterNumber;
            var block=Box(body,"block");
            Label(block,$"WINTER   {winter}     /     DAY   {Season.WinterDay(s.day)} OF 28","eyebrow teal");
            Label(block,g.WinterWins==4?"Winter champion":meet.name,"big bold");
            Label(block,$"{g.WinterWins} of 4 events won    /    Ends on day {(chapter+1)*7}","mini");
            Stat(meet.goal,()=>g.WinterScore+" / "+meet.target);
            Meter(()=>g.WinterScore/(float)meet.target);
            Stat("Prize",Money(meet.prize),"teal");
            if(g.InCareer && !g.Won)
            {
                Stat("Today's leg",()=>g.EventUsed+" / "+g.EventQuota);
                Note($"Earn up to {g.EventQuota} each day. Complete at least three days before the end of the week.");
            }
            void Prepare()
            {
                switch(chapter)
                {
                    case 0:
                        if(g.net.trips.Count==0) ChoosePlan(Selected); else AllSites("cafe");
                        break;
                    case 1: Open("Race"); break;
                    case 2: ChoosePlan(Selected); break;
                    case 3: Open("Tours"); break;
                }
            }
            if(!g.Entered)
            {
                Note(meet.need);
                if(g.EntriesClosed) Note("Entries close on day five so every host has three days to finish. Try again next week.");
                else if(!g.Qualified())
                {
                    if(chapter==1 && s.tick>=7*Season.Hour) Note("Entries closed for today. Book lights tomorrow before 15:00.");
                    else Act(chapter==0 && g.net.trips.Count==0?"Plan a descent":meet.button,Prepare,"primary","winter-prepare");
                }
                else if(s.cash<meet.fee) Stat("Entry needed",Money(meet.fee));
                else Act("Host for "+Money(meet.fee),()=>{ if(g.EnterEvent()) Changed(); },"primary","winter-enter");
            }
            else if(g.Won)
            {
                Stat("Awarded",Money(meet.prize),"teal");
                if(c.celebration>=s.day) Note("Fireworks over Saalbach "+(c.celebration>s.day?"tomorrow":"tonight")+" at 21:00.");
            }
            else
            {
                Note(chapter switch {
                    0=>"Serve guests at cafés, bars and restaurants.",
                    1=>"Sell late passes on a lit piste. Book lights again tomorrow if needed.",
                    2=>"Keep two lifts open and finish sport or steep runs at 70% condition or better.",
                    _=>"Finish tours across at least two villages with three buses in service. Both your tours and guest tours count."
                });
                if(chapter==2 && !c.podium)
                {
                    Note("A medal on a qualifying course counts for 15 descents once this week.");
                    Act("Race for the podium",()=>Open("Race"),"positive");
                }
                if(chapter==3) Act("Ski the tour",()=>Open("Tours"),"positive");
            }
            if(g.InCareer && g.Entered) BroadcastCard();
            if(chapter==1 && Season.WinterDay(s.day)<=10 && !g.Fireworks)
                Note("New Year fireworks on day 10 at 21:00.");
            if(chapter==0 || g.Fireworks)
                Act(g.Fireworks?"Watch fireworks":"Visit the Christmas market",ViewFestival,"positive","market");
            if(chapter==3) Act("Manage ski buses",()=>Open("Transit"));
            Section("This winter");
            for(int i=0;i<4;i++)
            {
                bool won=c.history.Exists(w=>w.winter==winter && w.eventId==i);
                Stat(map.calendar[i].name,won?"Won":i==chapter?g.Entered?"Hosting":"Now":i<chapter?"Closed":"Day "+(i*7+1),won?"teal":"");
            }
            if(c.history.Count>0)
            {
                Section("Honours");
                for(int i=0;i<Min(c.history.Count,6);i++)
                {
                    var win=c.history[i];
                    Stat(map.calendar[win.eventId].name,"Winter "+win.winter);
                }
            }
            Act("Goals and cup",()=>Open("Goals"));
        }

        void ViewFestival()
        {
            var plaza=Game.MarketSite;
            Open(null);
            float heading=Valley.Yaw(-Valley.Right(map.AlongRoad(plaza.x)));
            bool show=Game.Fireworks;
            CentreOn(plaza,show?127:14.55f,heading+(show?-16:-14),show?7:11);
            focusHeight=show?41:2.77f;
        }
    }
}
