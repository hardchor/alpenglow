using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool pressed,dragged;
        Vector2 pressPoint;
        Vector2? downEvent;
        Mouse gesture;
        InputAction pressAction,saveAction;
        bool saveRequested,saveHeld,undoRequested,panHeld;
        static bool Shortcut(Keyboard k) => k.ctrlKey.isPressed || k.leftMetaKey.isPressed || k.rightMetaKey.isPressed;
        static bool InFrame(Vector2 point) => point.x>=0 && point.y>=0 && point.x<Screen.width && point.y<Screen.height;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        // macOS may coalesce a press, drag and release before the Input System
        // samples the mouse. The original window events retain the press position
        // and any modifier that was released in the same frame.
        void OnGUI()
        {
            var e=Event.current;
            if(e.type==EventType.MouseDown && e.button==0)
            {
                downEvent=new Vector2(e.mousePosition.x,Screen.height-e.mousePosition.y);
                panHeld=e.shift;
            }
            if(e.type==EventType.KeyDown && (e.command || e.control))
            {
                if(e.keyCode==KeyCode.S) saveRequested=true;
                if(e.keyCode==KeyCode.Z) undoRequested=true;
            }
        }
#endif
        void EnableInput()
        {
            EnhancedTouchSupport.Enable();
            Listen(fly);
            // A whole click-and-drag can arrive between rendered frames. Sample the
            // starting point on the down event, not at the later camera update.
            pressAction=new InputAction("Press",InputActionType.Button,"<Mouse>/leftButton");
            pressAction.performed+=context=>{
                if(gesture!=null && gesture.added && (pressed || downEvent.HasValue)) return;
                gesture=(Mouse)context.control.device;
                downEvent??=gesture.position.ReadValue();
            };
            pressAction.Enable();
            saveAction=new InputAction("Save",InputActionType.Button,"<Keyboard>/s");
            saveAction.performed+=context=>saveRequested|=Shortcut((Keyboard)context.control.device);
            saveAction.Enable();
        }
        void DisableInput()
        {
            EnhancedTouchSupport.Disable();
            Listen(false);
            pressAction?.Dispose();
            saveAction?.Dispose();
            ResetInput();
        }
        void ResetInput()
        {
            EndTouch();
            ReleaseCap();
            pressed=dragged=saveRequested=saveHeld=undoRequested=panHeld=false;
            zoomRemaining=zoomSpeed=0;
            downEvent=null;
            gesture=null;
        }
        void Input()
        {
            Vector2 move=CapFrame();
            var down=downEvent;
            downEvent=null;
            bool save=saveRequested && !saveHeld,undo=undoRequested;
            saveRequested=undoRequested=false;
            var k=Keyboard.current;
            saveHeld=(saveHeld || save) && k?.sKey.isPressed==true;
            if(capturing) return;
            if(EditingName())
            {
                if(k!=null && (k.escapeKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) nameField.Blur();
                return;
            }
            if(question!=null)
            {
                if(k?.escapeKey.wasPressedThisFrame==true) CancelConfirm();
                return;
            }
            var pad=Gamepad.current;
            if(Page=="Menu")
            {
                if(k?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true) PauseBack();
                else if(save || k?.f5Key.wasPressedThisFrame==true) Save();
                else if(k?.vKey.wasPressedThisFrame==true) ToggleSound();
                return;
            }
            if(room!=null || dayMenu) { DayInput(k,pad); return; }
            if(Race?.free==true || quickSki) { FreeInput(k,pad); return; }
            if(Reviewing)
            {
                if(k?.escapeKey.wasPressedThisFrame==true || k?.pKey.wasPressedThisFrame==true ||
                    k?.enterKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true)
                    Open(null);
                else if(save || k?.f5Key.wasPressedThisFrame==true || k!=null && Shortcut(k) && k.sKey.wasPressedThisFrame)
                    Save();
                return;
            }
            if(pad!=null && (Race!=null || Manual))
            {
                if(pad.startButton.wasPressedThisFrame) Pause();
                if(Driving && Page=="Follow" && pad.rightShoulder.wasPressedThisFrame) SwitchMachineCamera();
                if(pad.buttonEast.wasPressedThisFrame) { Escape(); return; }
                if(Race!=null && pad.buttonNorth.wasPressedThisFrame)
                    { StartRace(Race.course.run,Race.rider.board,Race.night); return; }
            }
            if(k!=null)
            {
                if(k.escapeKey.wasPressedThisFrame) { Escape(); return; }
                if(Title)
                {
                    if(k.vKey.wasPressedThisFrame) ToggleSound();
                    if(!titleSettings && k.enterKey.wasPressedThisFrame) Play(false,careerSlot.Exists,true);
                    return;
                }
                if(k.spaceKey.wasPressedThisFrame) Pause();
                if(save || k.f5Key.wasPressedThisFrame || Shortcut(k) && k.sKey.wasPressedThisFrame)
                    { Save(); return; }
                if(k.vKey.wasPressedThisFrame) ToggleSound();
                if(Race!=null)
                {
                    if(k.rKey.wasPressedThisFrame) StartRace(Race.course.run,Race.rider.board,Race.night);
                    return;
                }
                if(k.pKey.wasPressedThisFrame) { CameraKey(); return; }
                if(Page=="Photo" && k.enterKey.wasPressedThisFrame) { CameraKey(); return; }
                if(Page!="Photo")
                {
                    if(k.digit1Key.wasPressedThisFrame && !ChooseBranch(0)) Speed(1);
                    if(k.digit2Key.wasPressedThisFrame && !ChooseBranch(1)) Speed(2);
                    if(k.digit3Key.wasPressedThisFrame) Speed(4);
                    if(k.digit4Key.wasPressedThisFrame) Speed(8);
                    if(k.fKey.wasPressedThisFrame) { if(IsTracking) Open(null); else Follow(); }
                    if(k.cKey.wasPressedThisFrame)
                    {
                        if(Driving) SwitchMachineCamera();
                        else ControlSkier();
                    }
                    if(k.slashKey.wasPressedThisFrame || k.shiftKey.isPressed && (k.digit7Key.wasPressedThisFrame || k.minusKey.wasPressedThisFrame))
                    {
                        Open("Help");
                        return;
                    }
                    if(k.hKey.wasPressedThisFrame) HomeView();
                    if(k.uKey.wasPressedThisFrame) ToggleCompact();
                    if(k.mKey.wasPressedThisFrame) ToggleTrails();
                    if(k.bKey.wasPressedThisFrame) ShowPlans();
                    if(k.gKey.wasPressedThisFrame || k.rKey.wasPressedThisFrame) Open("Race");
                    if(k.jKey.wasPressedThisFrame) Open("Crew");
                    if(k.iKey.wasPressedThisFrame) Open("Radio");
                    if(k.tabKey.wasPressedThisFrame) { if(Page==null) ShowPlans(); else Open(null); }
                    if((undo || k.backspaceKey.wasPressedThisFrame || Shortcut(k) && k.zKey.wasPressedThisFrame) && drawing!=null) UndoPin();
                    if(k.equalsKey.wasPressedThisFrame || k.numpadPlusKey.wasPressedThisFrame) Wheel(Log(.8f));
                    if(k.minusKey.wasPressedThisFrame || k.numpadMinusKey.wasPressedThisFrame) Wheel(Log(1.25f));
                    if(k.enterKey.wasPressedThisFrame)
                    {
                        if(drawing!=null) ConfirmDraft();
                        else if(Page=="Plans") Purchase();
                    }
                }
            }
            if(Title || Race!=null || InCab) { zoomRemaining=zoomSpeed=0; return; }
            if(k!=null && !Manual && !saveHeld && !Shortcut(k))
            {
                // A tap can begin and end between frames. Give a new press at
                // most one 60 Hz step, never the entire stall preceding it.
                float dt=Min(Time.unscaledDeltaTime,.05f);
                float Duration(KeyControl key) => key.wasPressedThisFrame?Min(dt,1f/60):key.isPressed?dt:0;
                float Axis(float positive,float negative) => positive>0 && negative>0?0:positive-negative;
                float dx=Axis(Max(Duration(k.dKey),Duration(k.rightArrowKey)),Max(Duration(k.aKey),Duration(k.leftArrowKey)));
                float dz=Axis(Max(Duration(k.wKey),Duration(k.upArrowKey)),Max(Duration(k.sKey),Duration(k.downArrowKey)));
                float turn=Axis(Duration(k.eKey),Duration(k.qKey));
                if(Following!=null || watch!=Watch.None) followYaw+=71*(turn+dx);
                else
                {
                    move+=new Vector2(dx,dz)*range*.72f;
                    yaw+=turn*65;
                }
            }
            // Mouse.current can change between press and release, even in one frame.
            if(gesture!=null && !gesture.added)
            {
                gesture=null;
                pressed=dragged=panHeld=false;
                down=null;
            }
            var m=gesture??Mouse.current;
            if(!NavigateByTouch(ref move) && m!=null)
            {
                var mouse=m.position.ReadValue();
                bool inside=InFrame(mouse);
                bool over=!inside || OverInterface(mouse);
                // A newly connected mouse starts tracking per-frame button edges
                // only after its first poll. Actions already saw the first click.
                bool started=m.leftButton.wasPressedThisFrame || down.HasValue && pressAction.WasPerformedThisFrame();
                bool released=m.leftButton.wasReleasedThisFrame || started && !m.leftButton.isPressed;
                if(started)
                {
                    pressPoint=down??mouse;
                    pressed=InFrame(pressPoint) && !OverInterface(pressPoint);
                    dragged=false;
                }
                var d=m.delta.ReadValue();
                if(pressed && !dragged && (pressPoint-mouse).sqrMagnitude>16)
                {
                    d=mouse-pressPoint;
                    dragged=true;
                }
                bool drag=pressed && dragged && (m.leftButton.isPressed || released);
                bool orbit=inside && (m.rightButton.isPressed || m.middleButton.isPressed);
                float scroll=over?0:m.scroll.ReadValue().y;
                if(scroll!=0) Wheel(-Clamp(scroll,-3,3)*.085f);
                // Give the dedicated orbit buttons a quicker sweep. Keep fine
                // left-drag adjustments and touch gestures at their own scale.
                if(orbit) d*=1.6f;
                if(Following!=null || watch!=Watch.None)
                {
                    if(orbit || drag) Orbit(d);
                }
                else
                {
                    if(orbit)
                    {
                        yaw+=d.x*.27f;
                        pitch=Clamp(pitch-d.y*.19f,9,87);
                    }
                    else if(drag && item?.IsTrail==true && !panHeld && k?.shiftKey.isPressed!=true && !over)
                        Trace(mouse,released);
                    else if(drag) PanDrag(d,ref move);
                    if(stroke && !m.leftButton.isPressed) FinishTrace();
                    if(!over && !dragged && !orbit && drawing!=null)
                    {
                        // A recentered camera must not extend a route under a stationary cursor.
                        if((d.sqrMagnitude>.0001f || move.sqrMagnitude>.0001f || zoomRemaining!=0) && Raycast(mouse,out var hover))
                            DraftAt(hover,false);
                    }
                    else if(!stroke) StopSurvey();
                }
                if(Page!="Photo" && released && pressed && !dragged && !over && !orbit) Tap(mouse);
                if(!m.leftButton.isPressed)
                {
                    gesture=null;
                    pressed=dragged=panHeld=false;
                }
            }
            if(Following!=null || watch!=Watch.None) return;
            var step=Quaternion.Euler(0,yaw,0)*Valley.Flat(move);
            centre.x=Clamp(centre.x+step.x,-1100,1100);
            centre.y=Clamp(centre.y+step.z,-735,735);
            if(step.sqrMagnitude>.00001f) focusHeight=Lerp(focusHeight,3,.08f);
        }

        // Wheel ticks add distance in log space. A fast reversal starts
        // from the visible frame, without having to unwind queued ticks.
        float zoomRemaining,zoomSpeed;
        bool zoomTracking;
        void Wheel(float amount)
        {
            if(zoomTracking!=IsTracking || amount*zoomRemaining<0) zoomRemaining=zoomSpeed=0;
            zoomTracking=IsTracking;
            zoomRemaining=Clamp(zoomRemaining+amount,-1.3f,1.3f);
        }
        void EaseWheel(float dt,bool snap)
        {
            if(snap || zoomTracking!=IsTracking) zoomRemaining=zoomSpeed=0;
            if(zoomRemaining==0 || dt<=0 || capturing) return;
            float next=SmoothDamp(zoomRemaining,0,ref zoomSpeed,.145f,3.6f,Min(dt,.05f));
            if(Abs(next)<.00015f) next=zoomSpeed=0;
            float factor=Exp(zoomRemaining-next);
            if(watch==Watch.Photo) ZoomFinder(factor);
            else Zoom(factor);
            zoomRemaining=next;
        }

        void Zoom(float factor)
        {
            if(IsTracking) followRange=Clamp(followRange*factor,3.8f,180);
            else range=Clamp(range*factor,8,1940);
        }

        bool OverInterface(Vector2 at)
        {
            if(Root?.panel==null) return false;
            var element=Root.panel.Pick(RuntimePanelUtils.ScreenToPanel(Root.panel,new Vector2(at.x,Screen.height-at.y)));
            for(var e=element;e!=null && e!=Root;e=e.parent)
                if(e is Button || e.ClassListContains("capture") || e is ScrollView || e is SliderInt) return true;
            return false;
        }
        void Pick(Vector2 at)
        {
            if(Page=="Sites" && siteType!="plaza" && Raycast(at,out var plot))
            {
                float heading=site.yaw;
                BeginDraft(siteType);
                rotation=heading;
                DraftAt(plot,true);
                return;
            }
            if(PickSign(at)) return;
            float near=Max(14,Screen.height*.021f);
            int kind=0,id=0;
            void Try(Vector3 point,int tag,int key,float pad=1)
            {
                var pixel=view.WorldToScreenPoint(point);
                if(pixel.z<=0) return;
                float delta=Vector2.Distance(at,new Vector2(pixel.x,pixel.y))/pad;
                if(delta>=near) return;
                object owner=tag==2?Game.Get(key):tag==5?Game.clubs[key]:null;
                if(!world.Sight.Clear(view.transform.position,point,owner)) return;
                kind=tag; id=key; near=delta;
            }
            foreach(var p in Game.s.people)
            {
                if(!world.Rendered(Game,p)) continue;
                float rise=p.mode==Activity.Break || p.mode==Activity.Lift?.72f:p.mode==Activity.Fall?.55f:1.25f;
                Try(world.Position(Game,p,Paused?1:(float)pending)+Vector3.up*rise,1,p.id);
            }
            foreach(var l in Game.s.lifts)
            {
                if(l.cable.SurfaceLift)
                {
                    for(float d=0;d<=l.cable.span;d+=2)
                        Try(Game.Terrain.Ground(l.bottom+l.cable.Uphill*d,l.cable.Carpet?.72f:2),2,l.id,1.55f);
                    if(l.cable.Carpet) continue;
                }
                else { Try(Game.Terrain.Ground(l.bottom,5),2,l.id,1.35f); Try(Game.Terrain.Ground(l.top,5),2,l.id,1.35f); }
                for(int i=0;i<l.cable.count;i++)
                    Try(l.cable.Carrier(Season.ChairMetres(l,i),out _)-Vector3.up*2,2,l.id,.71f);
            }
            foreach(var b in Game.s.buildings) Try(Game.Terrain.Ground(b.pos,b.spec.size*.69f),2,b.id,1.4f);
            foreach(var job in Game.s.jobs) if(job.Visible) Try(Game.Terrain.Ground(job.pos,1.6f),3,job.run,1.7f);
            foreach(var bus in Game.s.road) if(bus.Bus) Try(Game.Terrain.Ground(bus.Position(map,Paused?1:(float)pending),1.9f),4,bus.id,1.2f);
            Try(Game.Terrain.Ground(Game.StageCentre,2),5,0,1.75f);
            for(int i=0;i<3;i++)
            {
                Try(Game.Terrain.Ground(Game.clubs[i].at,5),5,i,1.4f);
                if(Game.Weather.cm==0) Try(world.Balloon(Game,i,out _)+Vector3.up*(16*CrowdFit.Balloon),6,i,2);
            }
            Try(world.Fox(Game,0,out _,out _),7,0);
            if(Game.s.patrol!=null) Try(Game.Terrain.Ground(Game.s.patrol.pos,1),8,0);
            switch(kind)
            {
                case 1: Follow(id); return;
                case 2: Inspect(id); return;
                case 3: Track(Watch.Crew,id); return;
                case 4: Track(Watch.Bus,id); return;
                case 5: Open("Nightlife"); return;
                case 6: Track(Watch.Balloon,id); return;
                case 7: Track(Watch.Fox); return;
                case 8: Track(Watch.Patrol); return;
            }
            if(Raycast(at,out var pnt))
            {
                foreach(var r in Game.s.runs)
                    if(r.path.Near(pnt,r.width*.5f) && r.path.Closest(pnt).gap<r.width*.5f) { Inspect(r.id); return; }
                foreach(var b in Game.s.buildings)
                    if(Vector2.Distance(b.pos,pnt)<b.spec.size+1.5f &&
                       world.Sight.Clear(view.transform.position,Game.Terrain.Ground(b.pos,b.spec.size*.69f),b))
                    { Inspect(b.id); return; }
            }
            if(Page!=null && !IsTracking) Open(null);
        }
        bool IsTracking=>watch!=Watch.None || Following!=null;
        void Escape()
        {
            if(Title) { titleSettings=false; needsHud=true; return; }
            if(Page=="Photo") { LeaveFinder(); return; }
            if(Race!=null) { EndRace(); return; }
            if(drawing!=null) { Open("Build"); return; }
            if(IsTracking) { Unfollow(); Open(null); return; }
            if(Page!=null) { BackPanel(); return; }
            Open("Menu");
        }
    }
}
