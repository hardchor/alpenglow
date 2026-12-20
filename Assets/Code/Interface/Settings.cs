using System;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool KeepSettings=>!Application.isEditor && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST"));
        bool fullScreen=true, narration=true, narrationAvailable, titleSettings;
        int windowWidth,windowHeight;

        enum PauseView { Home, Settings, Controller, Music, Guide }
        PauseView pauseView;
        string pauseOrigin;
        float pauseScroll;

        void ShowPause(PauseView tab)
        {
            pauseView=tab;
            resetScroll=needsHud=true;
            nextText=0;
        }
        void OpenSettings(int tab)
        {
            if(Page!="Menu") Open("Menu");
            settingsTab=tab;
            ShowPause(PauseView.Settings);
        }
        void PauseBack()
        {
            if(pauseView==PauseView.Home) Open(null);
            else ShowPause(pauseView is PauseView.Controller or PauseView.Music?PauseView.Settings:PauseView.Home);
        }

        void PausePanel()
        {
            bool home=pauseView==PauseView.Home;
            var shade=Box(Root,"overlay center modal capture");
            shade.pickingMode=PickingMode.Position;
            var panel=Box(shade,home?"pause-panel pause-home":"pause-panel pause-detail");
            panel.name="pause-panel";
            // The HUD scales with the whole display. Limit its magnification for the menu.
            void Fit()
            {
                float scale=Clamp(1024f/Max(1,Screen.height),.76f,1);
                panel.style.scale=new Scale(new Vector3(scale,scale,1));
            }
            Fit();
            shade.RegisterCallback<GeometryChangedEvent>(_=>Fit());
            var head=Box(panel,"row skyline");
            if(!home) Glyph(head,"back","Back (Esc)",PauseBack,"back");
            var copy=Box(head,"grow");
            string title=pauseView switch {
                PauseView.Home=>"Paused",PauseView.Settings=>"Settings",PauseView.Music=>"Stage music",
                PauseView.Controller=>"SpaceMouse",_=>"Field guide"
            };
            Label(copy,title,"pause-heading bold");
            if(home)
            {
                string mode=Visiting?"Guest valley":Game.InCareer?"Mountain career":tour?"Saalbach":"Sandbox";
                Label(copy,$"{mode}    ·    Day {Game.s.day}    ·    {Game.Clock}","mini subtle");
            }
            Glyph(head,"close","Close menu",()=>Open(null),"close");
            if(home)
            {
                body=Box(panel,"pause-actions");
                PauseActions();
                return;
            }
            if(pauseView==PauseView.Settings)
            {
                body=Box(panel,"pause-tabs");
                Tabs("settings",settingsTab,i=>settingsTab=i,"Game","Audio","Controls");
            }
            ScrollBody(panel,()=>{
                switch(pauseView)
                {
                    case PauseView.Guide: FieldGuide(); break;
                    case PauseView.Music: MusicMenu(); break;
                    case PauseView.Controller: CapPanel(); break;
                    case PauseView.Settings: SettingsPage(); break;
                }
            });
        }

        void PauseActions()
        {
            var resume=Act("",()=>Open(null),"primary row","resume");
            Art(resume,"i-play","glyph");
            Label(resume,"Resume","bold");
            if(Visiting) Act("Return home",ReturnHome,"","return-home");
            else Act("Save",()=>Save(),"","save-now");
            MenuItem("Settings","settings",()=>OpenSettings(0),"options");
            MenuItem("Field guide","guide",()=>ShowPause(PauseView.Guide),"pause-guide","?");
            MenuItem(Visiting?"Visit & results":"Share & visit","share",()=>Open("Visits"),"share");
            var footer=Box(body,"row pause-footer");
            if(!Visiting)
            {
                Button(footer,"Save & return to title",()=>{ if(Save(false)) MainMenu(); },"plain grow","menu-title");
                Box(footer,"divider");
            }
            Button(footer,"Quit",()=>Ask("Quit Alpenglow?",Visiting?
                "This visit will end. Your home resort will stay as you left it.":
                "Your resort will be saved before the game closes.",()=>{
                    if(Visiting || Save(false)) Application.Quit();
                },Visiting?"Quit":"Save & quit"),"plain pause-quit grow","menu-quit");
        }

        void SettingsPage()
        {
            if(settingsTab==1) { SoundMenu(); return; }
            if(settingsTab==2)
            {
                ChaseLeanSlider();
                MenuItem("SpaceMouse","spacemouse",()=>ShowPause(PauseView.Controller),"spacemouse",
                    controller!=null?"Connected":fly?"Waiting":"Set up");
                Help();
                return;
            }
            body.AddToClassList("game-settings");
            DisplaySwitch();
            MotionBlurSwitch();
            Switch("Map labels","map",showLabels,()=>{showLabels=!showLabels;StoreSettings();needsHud=true;},"labels");
            Switch("Compact view","fit",compactView,ToggleCompact,"compact","Hide map, goals and camera tools");
            Switch("Fast nights","moon",autoNight,()=>{
                autoNight=!autoNight; StoreSettings(); nightRate=0; needsHud=true;
            },"fast-night","8× from 23:00 to 07:00");
            if(!Visiting)
            {
                Section("Current resort");
                Stat("Balance",()=>Money(Game.s.cash));
                Stat("Autosave","Every minute");
                var saves=new System.Collections.Generic.List<string>();
                if(careerSlot.Exists) saves.Add("Career");
                if(regular.Exists) saves.Add("Sandbox");
                if(sample.Exists) saves.Add("Saalbach");
                Stat("Saved games",saves.Count==0?"None":string.Join("  ·  ",saves));
            }
        }

        void ApplyDisplay()
        {
            if(Application.isEditor) return;
            int width=Display.main.systemWidth, height=Display.main.systemHeight;
            if(fullScreen)
            {
                if(!Screen.fullScreen) Screen.SetResolution(width,height,FullScreenMode.FullScreenWindow);
            }
            else if(Screen.fullScreen)
            {
                int w=RoundToInt(width*.8f), h=RoundToInt(height*.8f);
                Screen.SetResolution(windowWidth>0 && windowWidth<width?windowWidth:w,
                    windowHeight>0 && windowHeight<height?windowHeight:h,FullScreenMode.Windowed);
            }
        }
        void ToggleDisplay()
        {
            if(!fullScreen && !Screen.fullScreen)
            {
                windowWidth=Screen.width;
                windowHeight=Screen.height;
            }
            fullScreen=!fullScreen;
            ApplyDisplay();
            if(KeepSettings) PlayerPrefs.SetInt("LaunchFullscreen",fullScreen?1:0);
            needsHud=true;
        }
        void DisplaySwitch() => Switch("Fullscreen","fit",fullScreen,ToggleDisplay,"fullscreen");
        void MotionBlurSwitch() => Switch("Motion blur","cam",skiBlur,ToggleSkiBlur,"ski-blur","Solo chase camera");
        void ChaseLeanSlider()
        {
            Stat("Chase camera lean",()=>skiRoll?leanStrength+"%":"Off");
            PercentSlider("ski-roll","Chase camera lean",skiRoll?leanStrength:0,value=>{
                skiRoll=value>0;
                // The pause shortcut restores the last nonzero strength.
                if(skiRoll) leanStrength=value;
            });
        }
        void PercentSlider(string id,string hint,int start,Action<int> apply)
        {
            var slider=Add(body,new SliderInt(0,100){value=start,name=id,tooltip=hint},"volume capture");
            var fill=Box(slider.Q<VisualElement>(className:"unity-base-slider__tracker"),"volume-fill");
            fill.style.width=Length.Percent(start);
            slider.RegisterValueChangedCallback(e=>{
                fill.style.width=Length.Percent(e.newValue);
                apply(e.newValue);
                StoreSettings();
                nextText=0;
            });
        }
        void NarrationSwitch()
        {
            if(!narrationAvailable) return;
            Switch("Career narration","radio",narration,()=>{
                narration=!narration;
                if(!narration) narrator.Stop();
                StoreSettings();
                needsHud=true;
            },"narration");
        }
        void ReadSettings()
        {
            if(KeepSettings)
            {
                skiRoll=PlayerPrefs.GetInt("SkiLean",1)>0;
                leanStrength=Clamp(PlayerPrefs.GetInt("SkiLeanStrength",100),1,100);
                skiBlur=PlayerPrefs.GetInt("SkiBlur",1)>0;
                narration=PlayerPrefs.GetInt("CareerNarration",1)!=0;
                fullScreen=PlayerPrefs.GetInt("LaunchFullscreen",1)!=0;
                volume=Clamp01(PlayerPrefs.GetFloat("Volume",volume));
                muted=PlayerPrefs.GetInt("Mute",0)!=0;
                music=Clamp01(PlayerPrefs.GetFloat("Band",music));
                autoNight=PlayerPrefs.GetInt("AutoNight",1)>0;
                showLabels=PlayerPrefs.GetInt("ShowLabels",1)>0;
                fly=PlayerPrefs.GetInt("SpaceMouse",0)!=0;
                cap.inverted=PlayerPrefs.GetInt("CapInvert",0)&63;
                cap.speed=Clamp(PlayerPrefs.GetInt("CapSpeed",1),0,2);
                cap.swap=PlayerPrefs.GetInt("CapSwap",0)!=0;
                compactView=PlayerPrefs.GetInt("CompactView",0)>0;
                mapCollapsed=PlayerPrefs.GetInt("CompactMap",0)>0;
            }
            // Respect explicit capture and benchmark launch flags.
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-screen-fullscreen")>=0 || !KeepSettings)
                fullScreen=Application.isEditor || Screen.fullScreen;
            else ApplyDisplay();
        }
        void StoreSettings()
        {
            if(!KeepSettings) return;
            PlayerPrefs.SetInt("SkiLean",skiRoll?1:0);
            PlayerPrefs.SetInt("SkiLeanStrength",leanStrength);
            PlayerPrefs.SetInt("SkiBlur",skiBlur?1:0);
            PlayerPrefs.SetInt("CareerNarration",narration?1:0);
            PlayerPrefs.SetInt("Mute",muted?1:0);
            PlayerPrefs.SetFloat("Volume",volume);
            PlayerPrefs.SetFloat("Band",music);
            PlayerPrefs.SetInt("AutoNight",autoNight?1:0);
            PlayerPrefs.SetInt("ShowLabels",showLabels?1:0);
            PlayerPrefs.SetInt("SpaceMouse",fly?1:0);
            PlayerPrefs.SetInt("CapInvert",cap.inverted);
            PlayerPrefs.SetInt("CapSpeed",cap.speed);
            PlayerPrefs.SetInt("CapSwap",cap.swap?1:0);
            PlayerPrefs.SetInt("CompactView",compactView?1:0);
            PlayerPrefs.SetInt("CompactMap",mapCollapsed?1:0);
        }
    }
}
