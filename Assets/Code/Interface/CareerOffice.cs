using System;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        int officeTab;

        void ShowCareer(int tab=0)
        {
            if(!Game.InCareer) return;
            officeTab=tab;
            resetScroll=true;
            Open("Career");
        }

        void CareerTicket()
        {
            var g=Game; var s=g.s; var c=s.career;
            var button=Button(Root,"",()=>ShowCareer(),"row ticket capture","goals");
            Art(button,"cup","ticket-icon");
            var copy=Box(button);
            Live(copy,()=>$"WINTER {g.WinterNumber}    /    DAY {Season.WinterDay(s.day)}","eyebrow");
            Live(copy,()=>c.style==0?"Choose your specialty":!s.opening?"Open the gates":g.EntriesClosed?"Winter standings":!g.Entered?"Host "+g.Fixture.name:
                g.Won?"Winter standings":g.Fixture.name,"bold");
            Live(button,()=>g.Entered && !g.Won?g.WinterScore+" / "+g.Fixture.target:"›","bold reward");
        }

        void CareerPage()
        {
            if(!Game.InCareer) return;
            var g=Game; var s=g.s; var c=s.career;
            Tabs("office",officeTab,i=>officeTab=i,"Today","Expand","Legacy");
            if(officeTab==1) { LandPage(); return; }
            if(officeTab==2) { Legacy(); return; }
            if(c.style==0)
            {
                var intro=Box(body,"block");
                Label(intro,s.day==1?"SAALBACH    /    OPENING DAY":"WINTER "+g.WinterNumber,"eyebrow gold");
                Label(intro,s.day==1?"The old double chair":"A new winter","big bold");
                Label(intro,s.day==1?"You inherited Kohlmais, Sun Meadow and €11,500. The chair runs at 76% speed. A service, a café or a ski school?":"Your lifts and land carry over. Choose a specialty for this winter.","note");
                Section("Pick your guests");
                Note("Attract more of one group this winter. Meet their daily goal for four league points.");
                string[] hints={"","lessons","red or black descents","lodge sales","drinks or late passes"};
                string[] icons={"","people","flag","village","moon"};
                for(int i=1;i<=4;i++)
                {
                    int style=i;
                    var b=Act("",()=>{ Done(g.ChooseStyle(style)); resetScroll=true; },"row menu-link","style-"+i);
                    Art(b,"i-"+icons[i],"glyph");
                    var copy=Box(b,"grow");
                    Label(copy,Season.StyleName(i),"bold");
                    Label(copy,g.StyleGoal(i)+" "+hints[i]+" per day","mini subtle");
                    Art(b,"i-next","chevron");
                }
            }
            else
            {
                var card=Box(body,"block");
                Label(card,$"WINTER {g.WinterNumber}    /    DAY {Season.WinterDay(s.day)} OF 28","eyebrow teal");
                Label(card,Season.StyleName(c.style),"big bold");
                int goal=g.StyleGoal(c.style);
                Live(card,()=>Season.StyleTask(c.style)+"    "+c.styleCount+" / "+goal+(c.styleCount>=goal?"    +4 pts":""),"note");
                Meter(()=>c.styleCount/(float)goal);
                if(!g.AfterHours)
                {
                    string caption=!s.opening?"Open the gates":Paused?"Resume the day":"Return to the mountain";
                    Act(caption,()=>{ Open(null); if(Paused) Speed(1); },"primary large","open-gates");
                }
                else Act("Review the night shift",()=>Open("Report"),"primary");
                if(!s.opening)
                    Note("Build while paused or open now. Click the career ticket to come back.");
                else if(s.people.Count>0)
                    Act("Follow a guest",()=>Follow(),"positive","career-guest");
                if(s.day==1 && !s.opening && s.runs.Find(r=>r.plan==0) is Piste meadow && g.Descent(meadow).end>0)
                    Line("Try Sun Meadow","Time stays paused",()=>Browse(()=>OpenFree(meadow)),"positive","first-run");
                Section("Today's decisions");
                string business=c.style switch { 1=>"school",2=>null,3=>"lodge",_=>"bar" };
                if(business!=null && g.Count(business)==0)
                    MenuItem("Build a "+map.Product(business).name.ToLowerInvariant(),"village",
                        ()=>Browse(()=>AllSites(business)),"career-site",Money(map.Product(business).cost));
                if(c.style==2 && !s.runs.Exists(r=>r.Grade>0))
                {
                    MenuItem("Survey Morning Star","lifts",()=>Browse(()=>ChoosePlan(7)),"career-sport",Money(map.routes[7].cost));
                    if(s.cash<map.routes[7].cost) Note("Borrow to open it now, or trade on Sun Meadow first. Loans take six daily repayments.");
                }
                if(c.style==4 && s.show.run==0 && s.tick<7*Season.Hour)
                    Line("Sell late passes","Book lights",()=>Browse(()=>Open("Race")),"positive","career-lights");
                CalendarLink();
                if(g.CanBid) Note("A broadcast bid is open in the calendar until the end of day two this week.");
                if(g.EventIndex==0 && !g.EntriesClosed && !g.Qualified() && g.net.trips.Count>0)
                    Act("Find a café site for the market",()=>Browse(()=>AllSites("cafe")),"","career-cafe");
                foreach(var lift in s.lifts)
                    if(lift.wear>=35)
                        Line(lift.name+" service",Money(g.ServicePrice(lift)),()=>Browse(()=>Inspect(lift.id)),"positive","maintain-"+lift.id);
                if(g.Count("school")>0) Act("Follow the ski school",()=>Browse(()=>Journal()),"positive","career-class");
                if(g.Teams==0 && s.day>1) LinkPage("Hire a grooming crew","crew","Crew");
                if(s.status=="Offer" || s.incident!=null) LinkPage("Answer resort radio","radio","Radio");
                LinkPage("Forecast","sun","Weather",g.Weather.name);
                LinkPage("Pass prices","money","Finance",status:()=>Money(s.fare)+" vs "+Money(g.RivalFare));
                Stat("Daily costs",()=>Money(g.Daily));
                Stat("Trading profit",()=>Signed(s.books.Profit),"teal");
                Stat("After costs, no more sales",()=>Money(g.AtClosing()));
                if(g.AtClosing()<0) Note("Without more sales you'll be in the red at closing. Check financing before you spend.");
                Act("Compare winter standings",()=>ShowCareer(2));
            }
            LinkPage("Goals & Glemmtal Cup","cup","Goals");
        }

        void LiftService(Lift l)
        {
            var g=Game;
            Stat("Mechanical wear",l.wear+"%");
            if(l.wear==0) return;
            Stat("Extra upkeep",Money(l.wear*5)+" / day");
            float full=l.cable.speed*(1+.12f*(l.level-1));
            Line($"Restore {full:F1} m/s",Money(g.ServicePrice(l)),()=>Done(g.ServiceLift(l),"Not enough cash"),"positive","service-"+l.id);
        }

        void LandPage()
        {
            var g=Game; var s=g.s;
            Stat("Descents",()=>s.laps.ToString(),"teal");
            Stat("Rent",()=>Money(g.LandRent)+" / day");
            Note("Rights cover lift bases. A line climbing more than 120 m also needs the high ridge. Leasing costs less today. Rent continues until you buy out the lease.");
            foreach(var run in s.runs)
                if(Season.SupportsPark(run))
                {
                    Line(run.name,run.park?"Terrain park":"Build a park",()=>Browse(()=>{Inspect(run.id); pisteTab=2;}),"positive","shape-"+run.id);
                }
            foreach(int id in new[]{1,3,Season.Ridge,0})
            {
                string name=g.LandName(id);
                bool owned=g.HasRight(id);
                bool lease=(s.career.leased&(1<<id))!=0;
                int need=g.RequiredLaps(id);
                int price=g.LandPrice(id),deposit=g.LeasePrice(id);
                Section(name+(owned?lease?"   /   leased":"   /   owned":""));
                int plan=id switch {1=>3,3=>4,Season.Ridge=>1,_=>6};
                Line(map.routes[plan].name,"Survey   ›",()=>Browse(()=>ChoosePlan(plan)),"positive","survey-"+id);
                if(lease)
                {
                    Stat("Rent",Money(g.Rent(id))+" / day");
                    Act("Buy out for "+Money(price-deposit),()=>Done(g.BuyOut(id),"Not enough cash"),"","buyout-"+id);
                }
                else if(!owned)
                {
                    if(s.laps<need)
                    {
                        Stat("Unlock at",need+" descents");
                        Meter(()=>s.laps/(float)need);
                    }
                    else
                    {
                        Stat("Rent if leased",Money(g.Rent(id))+" / day");
                        Pair("Lease "+Money(deposit),()=>Done(g.Acquire(id,true),"Not enough cash"),
                            "Buy "+Money(price),()=>Done(g.Acquire(id,false),"Not enough cash"),"primary");
                    }
                }
            }
            LinkPage("Finance and loans","money","Finance");
        }

        void Legacy()
        {
            var g=Game; var s=g.s; var c=s.career;
            var card=Box(body,"block");
            Label(card,"WINTER "+g.WinterNumber+"    /    "+Season.RankName(c.rank).ToUpperInvariant(),"eyebrow gold");
            Label(card,"The valley league","big bold");
            Label(card,$"Glemmtal    {c.points}     /     {g.RivalName}    {c.rivalPoints}","note");
            Stat("Today so far",()=>g.OperatingPoints+" vs "+g.RivalToday,"teal");
            Note("Each ski day earns one point. Add one per 35 descents up to six, up to three for reputation, two for breaking even and four for your specialty. Scores settle at dawn.");
            if(c.rank<4)
            {
                Section("Next    /    "+Season.RankName(c.rank));
                Stat("Completed ski days",c.openDays+" / "+g.RankDays);
                Stat("Villages linked at once",s.bestVillages+" / "+g.RankVillages);
                Stat("Events won this winter",g.WinterWins+" / "+g.RankEvents);
                Stat("Cash less debt",()=>Money(g.Available));
                if(c.rank>=2) Stat("Finish ahead of",g.RivalName);
                Note("Finish winter with these targets and nonnegative cash after debt. Each promotion cuts lift servicing by 5%.");
            }
            else Note("Top rank reached. Defend your league lead and try a new specialty next winter.");
            CalendarLink();
            Firsts();
            if(c.history.Count==0) return;
            Section("Yearbook");
            foreach(var y in c.history)
            {
                var page=Box(body,"block");
                Label(page,$"WINTER {y.winter}    /    {Season.StyleName(y.style).ToUpperInvariant()}","eyebrow teal");
                Label(page,$"{y.points} to {y.rival}    ·    {Season.RankName(y.rank)}","bold");
                Label(page,$"{y.guests:N0} guests, {y.events} wins in {y.days} ski days. Change after debt {Signed(y.net)}.","note");
            }
        }
    }
}
