using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        readonly List<Action> reads=new();
        Label toast;
        VisualElement holder,body;
        ScrollView scroll;
        string drawnPage;
        float scrollTop;
        string question,prompt,confirmText;
        Action accepted;
        string Money(double cash) => (cash<0?"−":"")+"€"+Math.Abs(cash).ToString("N0",CultureInfo.InvariantCulture);
        string Signed(double value) => (value>=0?"+":"")+Money(value);
        void Bind(PanelRenderer renderer,VisualElement root,int current)
        {
            if(root==null || version==current && Root==root.Q("screen")) return;
            version=current;
            Root=root.Q("screen");
            Layout();
        }
        static T Add<T>(VisualElement parent,T element,string style) where T:VisualElement
        {
            if(!string.IsNullOrEmpty(style))
                foreach(string s in style.Split(' ',StringSplitOptions.RemoveEmptyEntries)) element.AddToClassList(s);
            parent?.Add(element);
            return element;
        }
        static VisualElement Box(VisualElement parent,string style=null)
            => Add(parent,new VisualElement{pickingMode=PickingMode.Ignore},style);
        static Label Label(VisualElement parent,string text,string style=null)
            => Add(parent,new Label(text){pickingMode=PickingMode.Ignore,enableRichText=false},style);
        Label Live(VisualElement parent,Func<string> read,string style=null)
        {
            var label=Label(parent,read(),style);
            reads.Add(()=> { var value=read(); if(value!=label.text) label.text=value; });
            return label;
        }
        Button Button(VisualElement parent,string title,Action press,string style=null,string id=null)
        {
            var b=Add(parent,new Button{ text=title,name=id??title,focusable=false },style);
            b.clicked+=()=> { press(); nextText=0; };
            return b;
        }
        Button Act(string text,Action click,string style="",string name=null)
            => Button(body,text,click,"action "+style,name);
        Label Note(string text)=>Label(body,text,"note");
        Label Section(string text)=>Label(body,text.ToUpperInvariant(),"section");
        static VisualElement Row(VisualElement parent)=>Box(parent,"row spread");
        static void Gap(VisualElement parent) => Box(parent,"gap");
        void Stat(string title,Func<string> text,string style=null)
        {
            var row=Box(body,"metric row spread");
            Label(row,title);
            Live(row,text,"bold "+style);
        }
        void Stat(string title,string text,string style=null) => Stat(title,()=>text,style);
        void Pair(string a,Action first,string b,Action second,string style="")
        {
            var row=Box(body,"row smallbar");
            Button(row,a,first,"compact grow");
            Gap(row);
            Button(row,b,second,"compact grow "+style);
        }
        void Meter(Func<float> read)
        {
            var fill=Box(Box(body,"swatch"),"fill");
            reads.Add(()=>fill.style.width=Length.Percent(100*Clamp01(read())));
        }
        void Ask(string title,string details,Action yes,string confirm="Confirm")
        {
            question=title; prompt=details; accepted=yes; confirmText=confirm;
            needsHud=true;
        }
        void ConfirmBox()
        {
            var layer=Box(Root,"overlay center modal capture");
            layer.pickingMode=PickingMode.Position;
            var modal=Box(layer,"dialog");
            Label(modal,question,"drawer-title condensed");
            Label(modal,prompt,"note");
            Gap(modal);
            var row=Row(modal);
            Button(row,"Cancel",CancelConfirm,"grow");
            Gap(row);
            Button(row,confirmText,()=>{
                var yes=accepted;
                CancelConfirm();
                yes?.Invoke();
            },"primary grow","confirm");
        }
        void CancelConfirm() { accepted=null; question=null; needsHud=true; }
        void Changed()
        {
            dirty=needsHud=true;
            nextText=0;
        }
        public void Open(string page)
        {
            // A pause overlays the current tool. Leave its draft, subject and back stack intact.
            if(page=="Menu")
            {
                if(Page!="Menu")
                {
                    pauseOrigin=Page;
                    pauseScroll=scroll?.scrollOffset.y??0;
                    Page="Menu";
                    ResetInput();
                    settingsTab=0;
                }
                ShowPause(PauseView.Home);
                return;
            }
            if(Page=="Menu")
            {
                Page=pauseOrigin;
                ResetInput();
                needsHud=true;
                nextText=0;
                if(page==null) { restoreScroll=pauseScroll; return; }
            }
            snowProbe=null;
            bool keepSubject=page=="Gallery" && (Page=="Photo" || Reviewing) && watch!=Watch.Photo;
            if(Reviewing && !keepSubject)
            {
                Paused=initialPause;
                page??=photoOrigin;
            }
            if(page!="Gallery" && Page=="Gallery") CloseAlbum();
            if(page=="Build" && page!=Page)
                buildGroup=Page=="Draw" && item!=null?Category(item):Page=="Sites"?Category(map.Product(siteType)):null;
            if(page!="Draw" && page!="Sites")
            {
                CancelDraft();
                world.Preview(null,false,false,true);
            }
            if(page!="Follow" && page!="Band" && page!="Photo" && IsTracking && !keepSubject) Unfollow();
            if(page!=Page)
            {
                if(page=="Inspect") pisteTab=0;
                if(page=="Crew") crewTab=0;
                returnTo=null;
                restoreScroll=null;
            }
            Page=page;
            needsHud=true;
            nextText=0;
        }
        void Layout()
        {
            if(Root==null || Game==null) return;
            needsHud=false;
            scrollTop=restoreScroll??(drawnPage==Page && !resetScroll && scroll!=null?scroll.scrollOffset.y:0);
            restoreScroll=null;
            resetScroll=false;
            drawnPage=Page;
            panelState=StateKey();
            reads.Clear(); scroll=null; body=null;
            wheelTick=null; heldPads=0; gateTag=null; raceReadout=null;
            nameField=null;
            Root.Clear();
            if(Title) TitleScreen();
            else if(Page=="Menu") PausePanel();
            else
            {
                holder=Box(Root,"overlay");
                if(Reviewing || quickSki && Race==null) Drawer();
                else if(Race==null && Page!="Photo")
                {
                    if(Driving) MachinePanel();
                    else Top();
                    if(!IsTracking)
                    {
                        AddGuides();
                        Bottom();
                        if(Page==null || Page=="Map") MiniMap();
                        else mapView=null;
                        if(Page!=null) Drawer();
                    }
                    else if(!Driving) FollowPanel();
                }
                else if(Race!=null) RaceHud();
                else PhotoHud();
            }
            toast=Label(Box(Root,Page=="Menu"?"toast-holder paused-toast":"toast-holder"),Notice,"toast bold");
            if(question!=null) ConfirmBox();
            Refresh();
        }
        void Refresh()
        {
            if(Root==null) return;
            if(panelState!=StateKey() && question==null) needsHud=true;
            foreach(var read in reads) read();
            if(toast!=null)
            {
                bool active=!string.IsNullOrEmpty(Notice) && Time.unscaledTime<toastUntil && Race==null && Page!="Photo";
                toast.style.display=active?DisplayStyle.Flex:DisplayStyle.None;
                if(active) toast.text=Notice;
            }
        }
        static void Logo(VisualElement parent) => Art(parent,"brand","sign");

        void TitleScreen()
        {
            var actions=Box(Root,"intro-actions row dark capture");
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if(MacUpdates.Available)
                Button(actions,"Updates…",MacUpdates.Check,"plain intro-updates","title-updates").tooltip="Check for updates · "+Application.version;
#endif
            var sound=Glyph(actions,"sound",muted?"Unmute (V)":"Mute (V)",ToggleSound,"title-sound");
            if(muted) Box(sound,"mute-slash");
            var gear=Glyph(actions,"settings","Settings",()=>{
                titleSettings=!titleSettings;
                needsHud=true;
            },"title-settings");
            gear.EnableInClassList("running",titleSettings);
            Box(actions,"divider");
            Button(actions,"Quit",()=>Application.Quit(),"plain intro-quit","title-quit");
            if(titleSettings)
            {
                body=Box(Root,"intro-settings dark capture");
                Label(body,"SETTINGS","eyebrow gold");
                DisplaySwitch();
                MotionBlurSwitch();
                ChaseLeanSlider();
                NarrationSwitch();
                body=null;
            }
            var card=Box(Root,"hero dark capture");
            var peak=Box(card,"summit");
            var logo=Box(peak,"row");
            Logo(logo); Gap(logo);
            Label(logo,"GLEMMTAL   /   AUSTRIA","eyebrow gold");
            Label(peak,"ALPENGLOW","hero-name condensed");
            void Mode(string id,string icon,string label,Action play,bool saved=false,string resetId=null,Action restart=null)
            {
                var row=Box(card,"row mode-row");
                var b=Button(row,"",play,"row start-choice grow "+(id=="career"?"primary":"invert"),id);
                Art(b,"i-"+icon,"glyph");
                Label(b,label,"bold grow");
                if(saved)
                {
                    b.AddToClassList("has-save");
                    Label(b,"Resume","mini");
                    Button(row,"New",restart,"restart "+(id=="career"?"primary":"invert"),resetId);
                }
                else
                {
                    if(id=="quick-ski") Label(b,"1–2 players","mini subtle");
                    Art(b,"i-next","chevron");
                }
            }
            Mode("career","cup","Mountain career",()=>Play(false,careerSlot.Exists,true),careerSlot.Exists,
                "new-career",()=>Ask("Start a new career?","Your current career moves to the backup slot on the next save.",()=>Play(false,false,true)));
            Mode("quick-ski","skis","Free ski",OpenQuick);
            Mode(regular.Exists?"resume":"new","lifts","Sandbox",()=>Play(false,regular.Exists),regular.Exists,
                "new",()=>Ask("Start a new sandbox?","Your current season moves to the backup slot on the next save.",()=>Play()));
            Mode("visit","village","Saalbach",()=>Play(true,sample.Exists),sample.Exists,
                "new-sample",()=>Ask("Restart Saalbach?","Reopen the original five-lift resort. Your sandbox stays untouched.",()=>Play(true)));
            Mode("sunrise","sun","Sunrise Traverse",SunriseTrip);
            var info=Box(Root,"intro-caption row dark capture");
            Label(info,"SAALBACH    /    LIVE","eyebrow mint"); Gap(info); Gap(info);
            Live(info,()=>Game.Clock+"     "+Game.Temperature+"°C","bold");
        }

        void Top()
        {
            var g=Game; var s=g.s;
            var header=Box(Root,"header row");
            var profile=Box(header,"cluster dark row capture");
            var brand=Button(profile,"",()=>{ if(g.InCareer) ShowCareer(); else Open("Goals"); },"plain row identity","resort");
            Hint(brand,g.InCareer?"Mountain career":"Goals & Glemmtal Cup");
            Logo(brand);
            var identity=Box(brand);
            Label(identity,Visiting?"VISITING":g.InCareer?"CAREER":"ALPENGLOW","brand condensed light");
            var stars=Box(identity,"row");
            for(int i=1;i<=5;i++)
            {
                int n=i;
                var star=Art(stars,"i-star","star");
                reads.Add(()=>star.EnableInClassList("earned",g.Stars>=n));
            }
            void Chip(string caption,string icon,Func<string> value,string page,string css="")
            {
                Box(profile,"divider");
                var cell=Button(profile,"",()=>Open(page),"stat plain row",page.ToLowerInvariant());
                Hint(cell,page=="Finance"?"Finance & passes":page=="Reviews"?"Guest book":"Guest details");
                Art(cell,icon,"stat-symbol");
                var numbers=Box(cell);
                Label(numbers,caption,"eyebrow subtle"); Live(numbers,value,"value "+css);
            }
            Chip("BALANCE","money",()=>Money(s.cash),"Finance","gold");
            Chip("GUESTS","people",()=>s.people.Count.ToString(),"Guests","light");
            Chip("RATING","smile",()=>RoundToInt(s.reputation)+"%","Reviews","light");
            var right=Box(header,"row");
            var clock=Box(right,"cluster dark row capture");
            var weather=Button(clock,"",()=>Open("Weather"),"stat plain row","weather");
            Hint(weather,"Forecast");
            var date=Box(weather);
            Live(date,()=>$"DAY {s.day}","eyebrow subtle");
            Live(date,()=>g.Clock,"clock condensed light");
            var sun=Art(weather,"sun","weather-symbol");
            Live(weather,()=>g.Temperature+"°C","value light");
            string symbol="sun";
            reads.Add(()=>{
                string next=g.Weather.sun<.35f?"i-snow":g.AfterHours?"i-moon":"sun";
                if(symbol!=next) { symbol=next; sun.style.backgroundImage=new StyleBackground(Artwork(next)); }
                weather.tooltip="Forecast   ·   "+g.Weather.name+"   /   Week "+s.week+" · Day "+g.WeekDay;
            });
            Box(clock,"divider");
            var pause=Glyph(clock,"pause","Pause or resume (Space)",Pause,"pause");
            reads.Add(()=>pause.EnableInClassList("running",Paused));
            foreach(int n in new[]{1,2,4,8})
            {
                int speed=n;
                var b=speed==1?Glyph(clock,"play","Normal speed",()=>Speed(1),"speed1"):
                    Button(clock,n+"×",()=>Speed(speed),"dial plain","speed"+speed);
                reads.Add(()=>b.EnableInClassList("running",EffectiveSpeed==speed));
            }
            var options=Glyph(right,"settings","Game menu (Esc)",()=>Open("Menu"),"menu");
            options.AddToClassList("settings-key");
            var corner=Box(Root,"corner row capture");
            if(Visiting) { Button(corner,"Visit & return",()=>Open("Visits"),"invert","visits"); return; }
            var winter=Button(corner,"",()=>Open("Calendar"),"invert","calendar");
            reads.Add(()=>winter.text=g.Fireworks?"Fireworks":g.Entered && !g.Won?"Winter  "+g.WinterScore+"/"+g.Fixture.target:"Winter");
            var action=Button(corner,"Radio",()=>Open("Radio"),"invert","bulletin");
            reads.Add(()=> {
                bool urgent=s.incident!=null || s.status=="Offer";
                action.EnableInClassList("primary",urgent);
                action.EnableInClassList("invert",!urgent);
                action.text=s.incident!=null?$"Radio   {TimeToClear(s.incident)}":s.status=="Offer"?"Invitations":"Radio";
            });
            if(Page==null && !compactView) GoalTicket();
        }
        void Bottom()
        {
            if(Page==null)
            {
                var shortcuts=Box(Root,"shortcuts capture");
                if(mapCollapsed || compactView) shortcuts.AddToClassList("flush");
                void Shortcut(string title,string icon,Action click,string id,bool chosen=false)
                {
                    var b=Button(shortcuts,"",click,"row shortcut",id);
                    b.EnableInClassList("running",chosen);
                    Art(b,"i-"+icon,"glyph"); Label(b,title,"bold");
                }
                Shortcut("Play","skis",()=>Open("Play"),"play-menu",true);
                Shortcut("Manage","manage",()=>Open("Manage"),"manage");
                Shortcut("Trails","map",ToggleTrails,"trails",trails);
            }
            if(!compactView && Page!="Map")
            {
                var orbit=Box(Root,"orbit capture");
                Glyph(orbit,"fit","Return to Saalbach (H)",HomeView,"home-view");
                Glyph(orbit,"rotate","Rotate left (Q)",()=>yaw-=25,"rotate-left");
                var rotate=Glyph(orbit,"rotate","Rotate right (E)",()=>yaw+=25,"rotate-right");
                rotate.AddToClassList("mirror");
                Gap(orbit);
                Glyph(orbit,"tilt","Tilt camera",()=>pitch=pitch<32?55:pitch<65?78:21,"tilt");
                Glyph(orbit,"plus","Zoom in",()=>Wheel(Log(.8f)),"zoom-in");
                Glyph(orbit,"minus","Zoom out",()=>Wheel(Log(1.25f)),"zoom-out");
            }
            var rail=Box(Root,"dock-holder");
            var bar=Box(rail,"dock row capture");
            void Tool(string label,string icon,string page,string group=null)
            {
                bool on=Page==page && (page!="Build" || buildGroup==group);
                var b=Button(bar,"",()=>{
                    if(on) Open(null);
                    else if(page=="Plans") ShowPlans();
                    else { Open(page); if(page=="Build") buildGroup=group; }
                },"plain",icon);
                b.EnableInClassList("chosen",on || Page==null && page=="Plans" && !Game.s.opening);
                Art(b,icon,"tool-symbol");
                Label(b,label,"bold");
            }
            Tool("Plans","plans","Plans"); Tool("Lifts","lifts","Build","lifts");
            Tool("Pistes","runs","Build","runs"); Tool("Village","village","Build","village");
            Tool("Snow","snowmaking","Build","snow");
            Box(bar,"divider");
            Tool("Crew","crew","Crew"); Tool("Transit","transit","Transit");
            Tool("Facilities","mountain","Facilities");
        }
        void Drawer()
        {
            var drawer=Box(Root,"drawer capture");
            if(Page=="Manage") drawer.AddToClassList("directory");
            drawer.pickingMode=PickingMode.Position;
            var heading=Box(drawer,"row skyline");
            if(returnTo!=null) Glyph(heading,"back","Back",BackPanel,"back");
            else Art(heading,"i-"+PanelIcon(),"panel-symbol");
            var headingText=Page switch {
                "Plans"=>"Lift plans","Tours"=>"Ski tours","Build"=>BuildTitle,"Manage"=>"My resort","Play"=>"Play",
                "Facilities"=>"Facilities","Draw"=>item.name,
                "Crew"=>"Mountain crew","Patrol"=>"Ski patrol","Village"=>"Village life","Map"=>"Glemmtal","Inspect"=>Active?.spec.name,
                "Transit"=>"Ski buses & bridges","Guests"=>"Guests","Reviews"=>"Guest book","Nightlife"=>"Après-ski","Radio"=>"Resort radio","Sites"=>"Surveyed sites",
                "Stories"=>"Guest journal","Career"=>"Mountain career","Report"=>"Daily report","Goals"=>"Goals & cup","Calendar"=>"Winter calendar","Race"=>"Slalom","Free"=>"Free skiing","Visits"=>Visiting?"Guest valley":"Share & visit",
                "Camera"=>"Postcards","Gallery"=>"Album","Help"=>"Field guide","Music"=>"Stage music","Finance"=>"Finances","Weather"=>"Forecast", _=>Page
            };
            var title=Label(heading,headingText?.ToUpperInvariant(),"drawer-title condensed grow");
            title.tooltip=headingText;
            Glyph(heading,"close","Close (Esc)",()=>{ if(quickSki) MainMenu(); else Open(null); },"close");
            ScrollBody(drawer,Panels);
        }
        void ScrollBody(VisualElement drawer,Action content)
        {
            scroll=Add(drawer,new ScrollView(ScrollViewMode.Vertical){horizontalScrollerVisibility=ScrollerVisibility.Hidden},"");
            body=scroll.contentContainer;
            body.AddToClassList("column");
            content();
            if(scrollTop>0)
            {
                var sv=scroll;
                float y=scrollTop;
                sv.schedule.Execute(()=>sv.scrollOffset=new Vector2(0,y)).ExecuteLater(1);
            }
        }
        partial void MiniMap();
        partial void PhotoHud();
        partial void CameraKey();
    }
}
