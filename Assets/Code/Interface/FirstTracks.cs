using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool quickSki,paired,secondBoard=true,direct;
        int freeRun,practiceSurface,practiceSky,freeView;
        Camera otherView;

        void OpenQuick()
        {
            if(personal) ChooseTrack(null);
            var practice=Season.Playground(map);
            bool unreadable=false;
            if(practiceSlot.Exists)
            {
                try
                {
                    var prior=practiceSlot.Read(map);
                    practice.s.soloStars=prior.s.soloStars;
                    practice.s.teamStars=prior.s.teamStars;
                    foreach(var run in practice.s.runs)
                        run.records=prior.s.runs.Find(a=>a.plan==run.plan)?.records;
                }
                catch(Exception e)
                {
                    unreadable=true;
                    Debug.LogWarning("Cannot read practice records. "+e.Message);
                }
            }
            slot=practiceSlot;
            Game=practice;
            Title=continueFailed=false;
            ResetView();
            quickSki=Paused=true;
            blockedRecords=unreadable;
            Game.PracticeConditions(practiceSurface,practiceSky);
            OpenFree();
            CameraUpdate(true);
        }

        bool blockedRecords;
        void OpenFree(Piste preferred=null)
        {
            var run=preferred??Game.s.runs.Find(r=>Game.FreeLeg(r).end>0);
            freeRun=run?.id??0;
            if(run!=null) Frame(run.path,false,true);
            Open("Free");
        }
        void FreeMenu()
        {
            if(quickSki)
            {
                if(dayMenu) { FriendsMenu(); return; }
                Line("Ski day with friends","Up to 3",()=>{ dayMenu=resetScroll=needsHud=true; },"positive","ski-day");
            }
            var runs=Game.s.runs.FindAll(r=>{ var l=Game.FreeLeg(r); return l.end-l.start>=14; });
            if(runs.Count==0)
            {
                Note("Open a connected piste before skiing here.");
                Act("Back to resort",BackPanel);
                return;
            }
            var run=runs.Find(r=>r.id==freeRun)??runs[0];
            freeRun=run.id;
            Tabs("players",paired?1:0,i=>paired=i==1,"Solo","Two players");
            var leg=Game.Descent(run);
            var head=Box(body,"block");
            void Select(Piste r)
            {
                freeRun=r.id;
                Frame(r.path,false,true);
                resetScroll=needsHud=true;
            }
            var browse=Row(head);
            Label(browse,run.name,"condensed drawer-title grow");
            if(runs.Count>1)
            {
                int index=runs.IndexOf(run);
                Button(browse,"‹",()=>Select(runs[(index+runs.Count-1)%runs.Count]),"piste-step","previous-piste");
                Gap(browse);
                Button(browse,"›",()=>Select(runs[(index+1)%runs.Count]),"piste-step","next-piste");
            }
            float drop=map.Height(run.path.Centre(leg.start))-map.Height(run.path.Centre(leg.end));
            Label(head,$"{leg.end-leg.start:0} m     /     {drop:0} m drop     /     {run.width:0} m wide","mini");
            int category=(raceBoard?1:0)+(direct?2:0)+(quickSki?4*practiceSurface:run.park?12:0);
            var best=run.records?.Find(a=>a.category==category);
            if(best!=null) Label(head,$"Best   {best.seconds:0.00} s     /     {best.points} pts","mint bold");
            Act(paired?"Start together":"Explore resort",StartFree,"primary large","free-start");
            if(!paired) Note("Keep skiing after each run. A / D picks the next lift.");
            if(quickSki)
            {
                int bestStars=paired?Game.s.teamStars:Game.s.soloStars;
                Line("Three Peaks challenge",bestStars>0?bestStars+" / "+(paired?18:9)+" stars":"Turns · Air · Speed",BeginPeaks,"positive","peaks");
            }
            Section(paired?"Player 1   /   WASD":"Equipment");
            Tabs("free-kit",raceBoard?1:0,i=>raceBoard=i==1,"Skis","Snowboard");
            if(paired)
            {
                Section("Player 2   /   Arrow keys");
                Tabs("free-kit2",secondBoard?1:0,i=>secondBoard=i==1,"Skis","Snowboard");
            }
            Tabs("assist",direct?1:0,i=>direct=i==1,"Guided turns","Direct steering");
            if(direct) Note("Release to hold your line. Turn back to rejoin the piste. Glades extend 24 m. Ride 10 m and return for points. A collision costs 2 s.");
            if(quickSki)
            {
                Section("Conditions");
                void Conditions() => Game.PracticeConditions(practiceSurface,practiceSky);
                Tabs("surface",practiceSurface,i=>{ practiceSurface=i; Conditions(); },"Groomed","Bumps","Ice","Park","Powder");
                Tabs("sky",practiceSky,i=>{ practiceSky=i; Conditions(); },"Sun","Sunset","Snowfall");
                if(blockedRecords) Note("Could not read the record book. This session will leave it untouched.");
            }
            else Note("Resort paused. Snow and finances stay unchanged.");
            Section("Chase camera");
            ChaseLeanSlider();
            MotionBlurSwitch();
            Section("Pistes   /   "+runs.Count);
            foreach(var r in runs)
            {
                var l=Game.Descent(r);
                Line(r.name,$"{l.end-l.start:0} m",()=>Select(r),
                    r==run?"chosen":"","free-"+r.id);
            }
            Section("Controls");
            Note(paired?"P1   WASD + left Shift     P2   Arrows + right Shift\nOr use two controllers.":
                "A / D   Turn      W   Tuck      S   Brake\nOr use arrows, or a stick and triggers.");
            Note("Release tuck for tighter turns. Link turns for up to 5×. Hold Shift or the bottom face button at takeoff to spin.");
            Note("C   Camera     Space   Pause     R   Retry     Esc   Back");
            Act(quickSki?"Main menu":"Back to resort",()=>{if(quickSki) MainMenu(); else BackPanel();},"","free-back");
        }
        public void StartFree()
        {
            var run=Game.Trail(freeRun);
            var session=Game.FreeSki(run,raceBoard,!direct,paired,secondBoard,quickSki?practiceSurface:run?.park==true?3:0);
            if(session==null) { Notify("Choose an open piste"); return; }
            if(Race==null) { wasPaused=Paused; ResetSkiSession(); }
            connections.Clear();
            Unfollow();
            Open("RaceLive");
            Race=session;
            if(paired && freeView==1) freeView=0;
            Paused=false; snapView=true; replay=-1; fastDay=0; pending=0;
            needsHud=true;
        }
        void CycleCamera()
        {
            freeView=(freeView+1)%3;
            if(paired && freeView==1) freeView=2;
            snapView=needsHud=true;
        }
        void FreeInput(Keyboard k,Gamepad pad)
        {
            if(k?.vKey.wasPressedThisFrame==true) ToggleSound();
            if(k?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
            {
                if(Race!=null) EndRace();
                else MainMenu();
                return;
            }
            bool enter=k?.enterKey.wasPressedThisFrame==true;
            if(Race==null)
            {
                if(enter || pad?.buttonSouth.wasPressedThisFrame==true) StartFree();
                return;
            }
            if(AtBase && k?.rKey.wasPressedThisFrame!=true && pad?.buttonNorth.wasPressedThisFrame!=true)
            {
                TransferInput(k,pad);
                return;
            }
            if(k?.rKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true || enter && Race.Complete)
                StartFree();
            else if(k?.cKey.wasPressedThisFrame==true || pad?.rightShoulder.wasPressedThisFrame==true) CycleCamera();
            else if((!Race.Complete || replay>=0) && (k?.spaceKey.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true)) Pause();
        }

        static Control DuoControl(bool two)
        {
            var k=Keyboard.current;
            bool left=k!=null && (two?k.leftArrowKey:k.aKey).isPressed;
            bool right=k!=null && (two?k.rightArrowKey:k.dKey).isPressed;
            float steer=(right?1:0)-(left?1:0);
            int i=two?1:0;
            var pad=Gamepad.all.Count>i?Gamepad.all[i]:null;
            if(pad!=null && !left && !right)
                steer=pad.dpad.x.ReadValue()!=0?pad.dpad.x.ReadValue():pad.leftStick.ReadValue().x;
            return new Control(two?-3:-1,steer,
                k!=null && (two?k.upArrowKey:k.wKey).isPressed || pad?.rightTrigger.isPressed==true,
                k!=null && (two?k.downArrowKey:k.sKey).isPressed || pad?.leftTrigger.isPressed==true,
                k!=null && (two?k.rightShiftKey:k.leftShiftKey).isPressed || pad?.buttonSouth.isPressed==true);
        }

        void FreeHud()
        {
            if(room!=null) { DayHud(); return; }
            var first=Race; var second=first.partner;
            bool split=second!=null;
            if(first.Complete && replay<0)
            {
                if(peaks!=null) { PeaksResult(first); return; }
                if(AtBase) { TransferHud(); return; }
                var panel=Box(Box(Root,"overlay center"),"dialog capture");
                body=panel;
                Label(panel,first.course.run.name.ToUpperInvariant()+"     /     FREE SKI","eyebrow mint");
                string result=first.timeout?"Time up":first.improved?"Personal best":"Finish";
                if(split)
                {
                    float a=first.timeout?float.PositiveInfinity:first.Score,b=second.timeout?float.PositiveInfinity:second.Score;
                    result=a==b?first.timeout?"Time up":"Dead heat":a<b?"P1 wins":"P2 wins";
                }
                Label(panel,result,"condensed huge");
                void Summary(Slalom s,string name)
                {
                    string time=s.timeout?"Time up":$"{s.Score:0.00} s"+(s.penalty>0?$"  (+{s.penalty})":"");
                    Section(name+s.rider.Gear+"    /    "+time);
                    Stat($"{s.Form.turns} turns   {s.Form.jumps} jumps   {s.Form.spins} spins",$"{s.Form.points} pts","mint");
                    Stat($"Peak  {s.peak*3.6f:0} km/h",$"Air   {s.Form.airtime:0.00} s");
                }
                Summary(first,split?"P1   ":"");
                if(split)
                {
                    Summary(second,"P2   ");
                    Stat("Team score",$"{first.Form.points+second.Form.points} pts","gold");
                }
                else if(first.BestTime>0) Stat("Fastest descent",$"{first.BestTime:0.00} s","gold");
                Act("Watch replay",()=>{replay=0; Paused=false; snapView=needsHud=true;},"","free-replay");
                Pair("Choose piste",EndRace,"Go again",StartFree,"primary");
                return;
            }
            if(split) Box(Root,"split-seam");
            void Instruments(Slalom run,bool two)
            {
                var half=Box(Root,"overlay");
                if(split)
                {
                    half.style.width=Length.Percent(50);
                    half.style.left=Length.Percent(two?50:0);
                }
                var head=Box(half,"ski-time dark tray");
                bool playback=replay>=0;
                var top=Row(head);
                string name=split?(two?"P2":"P1"):first.course.run.name.ToUpperInvariant();
                Label(top,name,"eyebrow "+(two?"gold":"mint"));
                Live(top,()=>playback?$"REPLAY   {Min(run.Elapsed,replay):0.0} s":$"{run.Score:0.0} s","mini bold");
                var counters=Box(head,"row ski-counters");
                string suffix=two?"-2":"";
                Live(counters,()=>(!playback && (run.count>0 || run.finished)?0:RoundToInt((playback?run.ghost:run.rider).speed*3.6f)).ToString(),"condensed ski-reading").name="ski-speed"+suffix;
                Label(counters,"km/h","bold mini grow");
                if(!playback)
                {
                    Live(counters,()=>(bankedPoints+run.Form.points).ToString(),"gold condensed ski-reading").name="ski-points"+suffix;
                    Label(counters,"pts","gold bold mini");
                    if(peaks!=null) Label(head,peaks.Goal,"mini gold");
                    string prefix=Exploring?$"Run {completedRuns+1}    ·    ":run.rider.Gear+"    ·    ";
                    Live(head,()=>prefix+$"Turns {run.Form.turns}   ·   Clean {run.Longest:0} m   ·   Falls {run.Falls}","mini subtle");
                    var fill=Box(Box(head,"swatch"),"fill");
                    reads.Add(()=>fill.style.width=Length.Percent(run.Progress*100));
                }
                var overlay=Box(half,"overlay center");
                var cue=Live(overlay,()=>Paused?"Paused":replay>=0?"":run.finished?run.timeout?"Time up":"Finish":
                    run.count>0?CeilToInt(run.count/30f).ToString():run.Elapsed<.58f?"Go!":
                    run.BalanceHint!=""?run.BalanceHint:run.flashUntil>run.Elapsed?run.flash:run.Form.glade>1?$"Glade   {run.Form.glade:0} m":"","ski-flash dark bold");
                reads.Add(()=>cue.style.opacity=cue.text==""?0:1);
                if(replay<0)
                {
                    var helper=Box(half,"ski-help dark");
                    void Key(string key,string action,string other=null)
                    {
                        var group=Box(helper,"row ski-command");
                        Label(group,key,"ski-keycap bold");
                        if(other!=null) Label(group,other,"ski-keycap bold");
                        Label(group,action,"ski-verb");
                    }
                    if(peaks!=null)
                    {
                        var tip=Label(half,peaks.Heat switch {
                            1=>two?"Hold right Shift at takeoff":"Hold Shift at takeoff",
                            2=>"Tuck for speed",_=>"Alternate left and right"},"ski-goal dark bold");
                        reads.Add(()=>tip.style.display=run.count>0?DisplayStyle.Flex:DisplayStyle.None);
                    }
                    if(split)
                    {
                        Key(two?"Arrows":"WASD","Ride");
                        Key(two?"R Shift":"L Shift","Spin");
                    }
                    else
                    {
                        Key("A","Turn","D");
                        Key("W","Tuck");
                        Key("S","Brake");
                        Key("Shift","Spin");
                    }
                    reads.Add(()=>helper.style.opacity=Paused?1:freeView==1?0:1-SmoothStep(0,1,(run.Elapsed-3.5f)/.65f));
                }
            }
            Instruments(first,false);
            if(split) Instruments(second,true);
            var tools=Box(Box(Root,freeView==1?"ski-tools helmet-tools":"ski-tools center"),"tray row dark capture");
            Button(tools,freeView==0?"Chase   C":freeView==1?"Helmet   C":"Wide   C",CycleCamera,"invert","free-camera");
            Gap(tools);
            var pause=Button(tools,"Pause",Pause,"invert","free-pause");
            reads.Add(()=>pause.text=Paused?"Resume":"Pause");
            Gap(tools); Button(tools,"Retry",StartFree,"invert","free-retry");
            Gap(tools); Button(tools,"Exit",EndRace,"invert","free-exit");
            if(freeView==0)
            {
                var comfort=Box(Root,"ski-comfort row");
                reads.Add(()=>comfort.style.display=Paused?DisplayStyle.Flex:DisplayStyle.None);
                Button(comfort,skiRoll?$"Lean {leanStrength}%":"Lean off",ToggleSkiRoll,"invert","toggle-lean");
                if(!split) Button(comfort,skiBlur?"Blur on":"Blur off",ToggleSkiBlur,"invert","toggle-blur");
            }
        }
    }
}
