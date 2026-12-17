using System;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        partial void OtherPanels()
        {
            switch(Page)
            {
                case "Music": MusicMenu(); break;
                case "Menu": Menu(); break;
                case "Play": Activities(); break;
                case "Facilities": Overview(); break;
                case "Visits": VisitPanel(); break;
                case "SpaceMouse": CapPanel(); break;
                case "Help": FieldGuide(); break;
                case "Report": DailyReport(); break;
                case "Goals": Goals(); break;
                case "Career": CareerPage(); break;
                case "Stories": Stories(); break;
                case "Tours": TourPlanner(); break;
                case "Calendar": Calendar(); break;
                case "Finance": Finances(); break;
                case "Weather": Forecasts(); break;
                case "Radio": Bulletin(); break;
                case "Guests": Guests(); break;
                case "Bookings": BookingPanel(); break;
                case "Reviews": Reviews(); break;
                case "Village": Transport(); break;
                case "Transit": Departures(); break;
                case "Nightlife": ApresSki(); break;
                case "Crew": Fleet(); break;
                case "Patrol": PatrolPanel(); break;
                case "Map": Chart(); break;
                case "Camera": case "Gallery": Album(); break;
            }
        }
        partial void SoundMenu();
        partial void Album();
        partial void Chart();
        void Activities()
        {
            var s=Game.s;
            if(Game.net.trips.Count==0)
            {
                Note("Open a lift and a return piste to bring skiers to the valley.");
                Act("Choose a lift plan",()=>ChoosePlan(Selected),"primary large","first-plan");
            }
            else
            {
                if(s.people.Count>0)
                    Act("Follow a guest",()=>Follow(),"primary large","follow");
                else Note("Follow a guest once the first skiers arrive.");
                LinkPage(Game.CurrentTour==null?"Plan a ski tour":"Resume your ski tour","map","Tours");
                MenuItem("Free ski","skis",()=>Browse(()=>OpenFree()),"to-Free","Solo or two players");
                LinkPage("Race the slalom","flag","Race","G");
            }
            Section("Around the valley");
            LinkPage("Camera & postcards","cam","Camera","P");
            LinkPage("Après-ski & live music","bar","Nightlife");
            LinkPage("Ride the ski bus","transit","Transit");
            LinkPage(Visiting?"Visit & return":"Share & visit","share","Visits");
            Section("Night shift");
            MenuItem("Groom a piste","crew",()=>Browse(()=>{ Open("Crew"); crewTab=1; }),"to-Crew");
            Note("Follow a working snowcat after 17:00 to take the controls.");
            LinkPage("Field guide","guide","Help","?");
        }
        void DirectoryPanel()
        {
            var s=Game.s;
            if(Game.InCareer) MenuItem("Mountain career","cup",()=>Browse(()=>ShowCareer()),"to-Career","Winter "+Game.WinterNumber);
            LinkPage("Goals & Glemmtal Cup","cup","Goals");
            LinkPage("Winter calendar","calendar","Calendar","Day "+s.day);
            LinkPage("Resort radio","radio","Radio","I");
            LinkPage("Weather forecast","sun","Weather",status:()=>Game.Temperature+"°C");
            LinkPage("Daily report","finance","Report");
            Section("Business");
            LinkPage("Finance & day passes","money","Finance",status:()=>Money(s.cash));
            LinkPage("Guests","people","Guests",status:()=>s.people.Count+" in resort");
            LinkPage("Bookings & staff","calendar","Bookings",status:()=>s.stays.next.Count+" tomorrow");
            LinkPage("Village life","village","Village");
            MenuItem("Favourites & ski school","star",()=>Browse(()=>Journal()),"to-Stories",status:()=>s.favourites.Count+" saved");
            LinkPage("Guest book","guide","Reviews");
            Section("Mountain");
            LinkPage("Lifts, pistes & buildings","lifts","Facilities");
            LinkPage("Grooming & patrol","crew","Crew",status:()=>Game.Teams==0?"No crew":Game.Busy+" / "+Game.Teams+" busy");
            LinkPage("Buses & bridges","transit","Transit");
            LinkPage("Valley map","map","Map");
        }
        void Menu()
        {
            Tabs("settings",settingsTab,i=>settingsTab=i,"Game","Controls","Saves");
            if(settingsTab==1)
            {
                LinkPage("SpaceMouse","spacemouse","SpaceMouse",controller!=null?"Connected":fly?"Waiting":"Set up","spacemouse");
                Help();
                return;
            }
            if(settingsTab==2)
            {
                Section("Current valley");
                Label(body,Visiting?"Guest valley":Game.InCareer?"Mountain career":tour?"Saalbach":"My season","big bold");
                Stat("Day",()=>Game.s.day+"   /   "+Game.Clock);
                Stat("Balance",()=>Money(Game.s.cash));
                if(Visiting)
                {
                    Note("This visit is temporary. Your home clock is stopped.");
                    Act("Return home",ReturnHome,"primary","return-home");
                }
                else
                {
                    Note("Your career, sandbox and Saalbach each save separately every minute during play.");
                    Act("Save now",()=>Save(),"primary large","save-now");
                    Act("Save & return to title",()=>{ if(Save(false)) MainMenu(); },"","menu-title");
                    Section("Saved valleys");
                    Stat("Mountain career",()=>careerSlot.Exists?"Saved":"No save");
                    Stat("Sandbox",()=>regular.Exists?"Saved":"No save");
                    Stat("Saalbach",()=>sample.Exists?"Saved":"No save");
                    Note("Return to the title to switch valleys or start again.");
                }
                LinkPage(Visiting?"Visit & results":"Share & visit","share","Visits");
                return;
            }
            SoundMenu();
            Section("On the mountain");
            Switch("Map labels","map",showLabels,()=>{showLabels=!showLabels;StoreSettings();needsHud=true;},"labels");
            Switch("Compact view","fit",compactView,ToggleCompact,"compact","Hide map, goal and camera tools");
            Switch("Fast nights","moon",autoNight,()=>{
                autoNight=!autoNight; StoreSettings(); nightRate=0; needsHud=true;
            },"fast-night","8× from 23:00 to 07:00");
            LinkPage("Field guide","guide","Help","?");
            LinkPage(Visiting?"Visit & return":"Share & visit","share","Visits",null,"share");
        }
        void FieldGuide()
        {
            Section("Open your first slope");
            Note("Choose Plans to preview a lift and its return piste. Check the price, then build both. The first connected loop brings guests to the valley.");
            Act("Explore lift plans",()=>ChoosePlan(Selected),"primary");
            Section("Ski the mountain");
            Note("Free ski pauses the resort. Go to Play or select an open piste. Direct steering lets you slip through the trees. C changes view, R retries, Space pauses and Esc returns.");
            Note("In split screen, use WASD and left Shift for P1. Use the arrows and right Shift for P2. Hold Shift at takeoff for a spin.");
            Note("Open Play or press F to follow a guest. C takes control on a descent. Steer with A and D, tuck with W and brake with S. Press C again for autopilot.");
            Section("Keep the pistes open");
            Note("Select a piste to find thin snow. Below 16 cm it closes. Place a cannon where it can reach the gap. It runs at −2°C or colder.");
            Note("Grooming smooths worn snow. Buy a snowcat and hire an operator in Crew. Choose Pistes to send them to a run.");
            Section("Plan for closing");
            Note("Check the daily report before committing the last of your balance. Manage opens the forecast, guests, finances and weekly cup.");
            MenuItem("All controls","controls",()=>{Open("Menu");settingsTab=1;},"guide-controls");
            Section("Map credits");
            Note(Resources.Load<TextAsset>("MapCredits").text);
        }
        void Help()
        {
            Section("Explore");
            Stat("Pan","Drag  /  WASD");
            Stat("Orbit","Middle or right drag  /  Q E");
            Stat("Zoom","Scroll");
            Stat("Return to Saalbach","H");
            Stat("Trail overlay","M");
            Stat("Compact view","U");
            Stat("Follow a guest","F");
            Stat("Take a photo","P");
            Note("Click a guest, lift, vehicle, business or piste to follow or inspect it.");
            Section("Build");
            Stat("Plans","B");
            Stat("Set a pin","Click");
            Stat("Draw a piste","Drag");
            Stat("Pan while drawing","Shift drag");
            Stat("Undo","Cmd Z  /  Backspace");
            Stat("Build","Enter");
            Stat("Leave a tool","Esc");
            Section("Ski");
            Stat("Manual control","C");
            Stat("Left  /  Right","A D");
            Stat("Tuck  /  Brake","W S");
            Stat("Skate","Shift");
            Stat("Slalom  /  Retry","G  /  R");
            Note("Manual turns apply on the descent. Guests queue, ride, unload and return on their own.");
            Section("Night grooming");
            Note("Follow an assigned machine after 17:00. C takes the wheel or hands it back. The operator handles turns and traffic.");
            Stat("Steer  /  Throttle  /  Brake","A D  /  W  /  S");
            Note("Gamepad    Left stick or D-pad to steer. Right trigger to tuck, left to brake. South button to skate, north to retry, east to exit. Start pauses.");
            Section("Operations");
            Stat("Pause","Space");
            Stat("1×   2×   4×   8×","1   2   3   4");
            Stat("Crew  /  Radio","J  /  I");
            Stat("Mute  /  Unmute","V");
            Stat("Save","F5  /  Cmd S  /  Ctrl S");
            Stat("Field guide","?");
        }
        void Finances()
        {
            var g=Game; var s=g.s; var ledger=s.books;
            Section("Passes");
            Steps("Day pass",()=>Money(s.fare),()=>SetFare(s.fare-1),()=>SetFare(s.fare+1));
            void SetFare(int value) { s.fare=Clamp(value,25,104); dirty=true; }
            var slider=Add(body,new SliderInt(25,104){value=s.fare,name="fare"},"");
            slider.RegisterValueChangedCallback(e=>SetFare(e.newValue));
            reads.Add(()=>slider.SetValueWithoutNotify(s.fare));
            Note("Each guest pays once. Higher fares reduce demand and satisfaction.");
            if(g.InCareer)
            {
                Stat(g.RivalName,Money(g.RivalFare)+" this week");
                Stat("Effect on new demand",()=>g.Competition.ToString("P0"));
                Note("Match the rival pass for normal demand. Each euro below it attracts 1.5% more visitors, up to 14%. Bookings keep their quote.");
            }
            Section("Today");
            Stat("Day passes",()=>Money(ledger.passes));
            Stat("Valley pool",()=>Money(ledger.pool));
            Stat("Businesses",()=>Money(ledger.venues));
            Stat("Transit",()=>Money(ledger.buses));
            Stat("Operating costs",()=>Signed(-ledger.running));
            Stat("Events",()=>Signed(-ledger.events));
            Stat("Trading profit",()=>Signed(ledger.Profit),"teal");
            Stat("Prizes & grants",()=>Money(ledger.prizes));
            Stat("Works & sales",()=>Signed(ledger.resale-ledger.works));
            Stat("Financing",()=>Signed(ledger.drawn-ledger.principal-ledger.fees));
            Stat("Cash change",()=>Signed(ledger.Net),"teal");
            Stat("Daily costs",()=>Money(g.Daily));
            if(g.InCareer)
            {
                Stat("Includes rent",()=>Money(g.LandRent));
                Stat("Resort and lift operations",()=>Money(g.Overhead-g.LandRent));
            }
            if(g.StaffCost>0) Stat("Includes winter staff",()=>Money(g.StaffCost));
            Stat("Close without sales",()=>Money(g.AtClosing()));
            Section("Valley bank");
            Stat("Cash less debt",()=>Money(g.Available));
            if(s.principal>0)
            {
                Stat("Principal",()=>Money(s.principal));
                Stat("Payment",()=>Money(g.Payment)+"   /   Day "+s.nextPayment);
                Act("Repay in full    "+Money(s.principal),()=>Done(g.Repay(),"Not enough cash"));
            }
            else if(g.CanBorrow)
            {
                Note("One loan per week. Six payments of 18% at closing. Settle early to avoid future fees.");
                foreach(int value in new[]{6000,12000,18000})
                    Line("Borrow "+Money(value),Money(.18*value)+" / day",()=>
                        Ask("Borrow "+Money(value)+"?",$"Six payments of {Money(.18*value)}. The first is due at closing on day {g.FirstDue}.",
                            ()=>Done(g.Borrow(value),"Loan unavailable")));
            }
            else Note("New loans available next week.");
            if(!s.grant && s.cash<6000) Act("One-time grant    €10,000",()=>Done(g.TakeGrant(),"Grant unavailable"),"primary");
            Act("View daily report",()=>Open("Report"));
        }
        void DailyReport()
        {
            var s=Game.s;
            Label(body,"Day "+s.day+"    /    Week "+s.week,"big bold");
            if(Game.InCareer)
            {
                if(s.day>1) Stat("Yesterday against "+Game.RivalName,s.career.previousPoints+"  /  "+s.career.previousRival);
                Act("Plan the day",()=>ShowCareer(),"positive","plan-day");
            }
            if(Game.AfterHours)
            {
                Act("Run night shift until 08:00",Morning,"primary large","morning");
                Note("Space stops fast-forward. Patrol, guests, nightlife and snowcats continue through the night.");
                Pair("Snowcat crew",()=>Open("Crew"),"Après-ski",()=>Open("Nightlife"));
            }
            else if(s.history.Count==0) Note("Last lift at 17:00. Book a floodlit run or an après-ski venue before 15:00.");
            Stat("Arrivals",()=>s.dayGuests.ToString());
            Stat("Laps",()=>s.dayLaps.ToString());
            Stat("Meals",()=>s.dayMeals.ToString());
            Stat("Groomed",()=>s.dayGrooms.ToString());
            Stat("Trading profit",()=>Signed(s.books.Profit));
            Stat("Cash change",()=>Signed(s.books.Net));
            Pair("Finances",()=>Open("Finance"),"Goals",()=>Open("Goals"));
            CalendarLink();
            foreach(var d in s.history)
            {
                Section($"Day {d.day}     /     {d.reputation:0}% rating");
                Stat("Guests  /  Laps",$"{d.guests}  /  {d.laps}");
                Stat("Meals  /  Groomed",$"{d.meals}  /  {d.grooms}");
                Stat("Profit  /  Net",Signed(d.books.Profit)+"  /  "+Signed(d.books.Net));
                Stat("Closing cash",Money(d.cash));
            }
        }
        void Goals()
        {
            CalendarLink();
            var s=Game.s;
            int first=s.goals;
            if(first<map.goals.Length)
            {
                var job=map.goals[first];
                Section("Current goal    /    "+Money(job.prize));
                Label(body,job.name,"story bold");
                Note(job.description);
                Meter(()=>Game.Progress(first)/(float)job.target);
                Stat("Progress",()=>Min(job.target,Game.Progress(first))+" / "+job.target);
                if(first==0) Act("Choose a circuit",()=>ChoosePlan(Selected),"primary");
                if(first==2) Act("Find a café site",()=>AllSites("cafe"),"primary");
                if(first==4) Act("Hire a crew",()=>Open("Crew"),"primary");
            }
            Section("Glemmtal Cup    /    Week "+s.week);
            Trophy score=Game.Cup();
            reads.Add(()=>score=Game.Cup());
            Stat("Standing",()=>score.medal,"teal");
            Stat("Laps",()=>score.laps.ToString());
            Stat("Villages  /  Banks",()=>$"{score.villages}  /  {score.banks}");
            Stat("Rating",()=>score.rating+"%");
            Stat("Cash less debt",()=>Money(score.available));
            Note("Finish the week with non-negative cash after debt. Each village or bank needs five descents to count.");
            for(int i=1;i<=3;i++)
            {
                var target=Game.Target(i);
                Stat(target.medal,Money(target.prize));
                Note($"{target.laps} laps    {target.villages} village{(target.villages==1?"":"s")}    {target.banks} bank{(target.banks==1?"":"s")}    {target.rating}%");
            }
            if(s.trophies.Count>0) Section("Results");
            foreach(var t in s.trophies) Stat($"Week {t.week}    {t.medal}",Money(t.prize));
            Section("Season goals");
            for(int i=0;i<map.goals.Length;i++)
            {
                var job=map.goals[i];
                Label(body,(i<first?"Done   ":"")+job.name,"story bold"+(i<first?" teal":""));
                Note(Money(job.prize)+"    "+job.description);
            }
        }
    }
}
