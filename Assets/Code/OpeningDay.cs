using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Scene entry point. Simulation, camera and user interface have separate clocks.
    [RequireComponent(typeof(PanelRenderer))]
    public sealed partial class OpeningDay : MonoBehaviour
    {
        public Season Game {get; private set;}
        public VisualElement Root {get; private set;}
        public Visitor Following {get; private set;}
        public Slalom Race {get; private set;}
        public int Selected {get; private set;}
        public int Rate {get; private set;}=1;
        public bool Manual {get; private set;}
        bool stopped;
        public bool Paused {get=>stopped || Page=="Menu"; private set=>stopped=value;}
        public bool Title {get; private set;}=true;
        public string Page {get; private set;}
        public string Notice {get; private set;}
        public int Blending => world.Blending;
        public int Models => world.VisibleModels;
#if UNITY_EDITOR
        public float DrawMillis { get; private set; }
        public int AnimatedRiders => world.Animated;
        public bool RigsEnabled { get=>world.RigsEnabled; set=>world.RigsEnabled=value; }
        public string RiderId(Visitor p) => world.Rider(p)?.Id;
        public string RiderAction(Visitor p) => world.Rider(p)?.Action;
        public float RiderPhase(Visitor p) => world.Rider(p)?.Phase??-1;
        public int RiderLevel(Visitor p) => world.Rider(p)?.Level??-1;
        public float RiderGap(Visitor p) => world.Rider(p)?.Gap??float.PositiveInfinity;
        public Transform RiderRoot(Visitor p) => world.Rider(p)?.Root;
        public void ObserveModels(Action<string,int> report) => world.ReportModels(report);
#endif
        public int Draws => world.DrawCalls;
        public int Focused {get; private set;}
        public Facility Active => Game.Get(Focused);
        Valley map;
        AlpineWorld world;
        Camera view;
        PanelRenderer panel;
        int version=-1,noticeId,nightRate,fastDay;
        bool autoNight=true,dirty,needsHud,continueFailed;
        double pending;
        float nextSave,nextText,toastUntil,replay=-1,menuTime;
        SaveSlot regular,sample,careerSlot,practiceSlot,slot;
        bool tour;
        public int EffectiveSpeed => Paused?0:Driving?1:fastDay>0?64:Game.Quiet?nightRate!=0?nightRate:
            autoNight && Following==null && watch==Watch.None?8:Rate:Rate;
        public string SavePath=>slot?.path;

        void Awake()
        {
            view=Camera.main;
            map=Valley.Read();
            panel=GetComponent<PanelRenderer>();
            Application.targetFrameRate=60;
            QualitySettings.vSyncCount=1;
            var folder=Application.persistentDataPath;
            string test=Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST");
            if(!string.IsNullOrEmpty(test)) folder=Path.Combine(Path.GetTempPath(),"Alpenglow",Path.GetFileName(test));
            if(Application.isEditor) folder=Path.Combine(folder,"Editor");
            regular=new SaveSlot(Path.Combine(folder,"season.json"));
            sample=new SaveSlot(Path.Combine(folder,"saalbach.json"));
            careerSlot=new SaveSlot(Path.Combine(folder,"career.json"));
            practiceSlot=new SaveSlot(Path.Combine(folder,"tracks.json"));
            world=new AlpineWorld(map,view,transform);
            ReadSettings();
            SetupSound();
            LoadTitle();
        }
        void OnEnable()
        {
            panel.RegisterUIReloadCallback(Bind);
            EnableInput();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering+=RenderChase;
        }
        void OnDisable()
        {
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering-=RenderChase;
            DisableInput();
            panel.UnregisterUIReloadCallback(Bind);
        }
        void OnApplicationQuit()
        {
            if(!Title && !Visiting && !Application.isEditor && dirty) Save(false);
        }
        void OnDestroy()
        {
            room?.Dispose();
            if(blur!=null) Destroy(blur.material);
            if(otherView!=null) Destroy(otherView.gameObject);
            DisposeInterface();
            world?.Dispose();
            ShutdownSound();
        }
        void LoadTitle()
        {
            if(personal) ChooseTrack(null);
            slot=null;
            Game=Season.Restore(map,Resources.Load<TextAsset>("Saalbach").text);
            Title=true;
            ResetView();
            menuTime=0;
            Paused=false;
            Page="Title";
            needsHud=true;
            CameraUpdate(true);
        }
        void ResetView()
        {
            if(Page=="Menu") Page=null;
            CloseDay();
            titleSettings=false;
            narrator.Stop();
            nextLine=0;
            ambience=1;
            quickSki=false;
            ResetSkiSession();
            peaks=null;
            ReleaseCap();
            returnTo=null; buildGroup=null; settingsTab=crewTab=pisteTab=0; trails=false;
            Following=null; Manual=Paused=false;
            racingRun=heldPads=0;
            Assignment=null; Ready=found=capturing=false;
            CloseAlbum();
            watch=Watch.None; watchId=0; Race=null;
            replay=-1; fastDay=nightRate=0;
            Rate=1; pending=deferred=0; dirty=false;
            Selected=Focused=0;
            Notice=null; toastUntil=0; noticeId=Game.Notices;
            nextSave=Time.unscaledTime+60;
            CancelDraft();
            world.Preview(null,false,false,true);
        }
        public void Play(bool visit=false,bool restore=false,bool career=false)
        {
            if(Visiting) return;
            invitationTitle=invitationResult=null;
            Season game;
            var source=career?careerSlot:visit?sample:regular;
            try
            {
                game=restore?source.Read(map):career?Season.Found(map):visit?
                    Season.Restore(map,Resources.Load<TextAsset>("Saalbach").text):new Season(map);
            }
            catch(Exception e)
            {
                continueFailed=true;
                Notify("Save unreadable. The original is intact.");
                Debug.LogWarning("Cannot resume Glemmtal. "+e.Message);
                return;
            }
            slot=source;
            tour=visit;
            Game=game;
            Title=continueFailed=false;
            ResetView();
            Paused=restore || career;
            dirty=!restore && (visit || career);
            Selected=Game.s.lifts.Count>0?Max(0,Game.s.lifts[0].plan):0;
            if(Game.s.lifts.Count==0 && Game.s.runs.Count==0) ChoosePlan(0);
            else
            {
                Page=null;
                SeeTown(Game.s.lifts.Count>0?map.District(Game.s.lifts[0].bottom.x):2);
                if(career && game.InCareer)
                {
                    ShowCareer();
                    if(!restore) Narrate(VoiceLine.Inheritance);
                }
                else if(restore) Notify(source.Recovered?"Backup restored. Press Space to resume.":"Season restored. Press Space to resume.");
                else Notify("Saalbach    Select a skier or press F to follow");
            }
            needsHud=true;
            CameraUpdate(true);
        }
        public bool Save(bool announce=true)
        {
            if(Visiting)
            {
                if(announce) Notify("Temporary visit    Save an invitation to keep a reply");
                return false;
            }
            if(Title || slot==null || continueFailed) return false;
            if(quickSki && blockedRecords) { dirty=false; return true; }
            try
            {
                slot.Write(Game);
                dirty=false;
                nextSave=Time.unscaledTime+60;
                if(announce) Notify(Game.InCareer?"Career saved":tour?"Saalbach visit saved":"Season saved");
                return true;
            }
            catch(Exception e)
            {
                nextSave=Time.unscaledTime+30;
                Debug.LogWarning("Could not save. "+e.Message);
                Notify("Save failed. Keep the game open.");
                return false;
            }
        }
        void MainMenu()
        {
            if(Visiting) { ReturnHome(); return; }
            if(dirty && !Save(false)) return;
            LoadTitle();
        }
        void Notify(string message)
        {
            Notice=message;
            toastUntil=Time.unscaledTime+4.3f;
            nextText=0;
        }
        public void Speed(int speed)
        {
            if(fastDay!=0) fastDay=0;
            Paused=speed==0;
            if(speed>0)
            {
                if(Game.Quiet) nightRate=speed;
                else Rate=speed;
            }
            nextText=0;
        }
        void Pause() { fastDay=0; Paused=!Paused; nextText=0; }
        void Morning()
        {
            if(!Game.AfterHours) return;
            Paused=false; fastDay=Game.s.day;
            Unfollow();
            Open(null);
            Notify("Running the night shift    Space to stop");
        }
        void Update()
        {
            if(Game==null) return;
            Input();
            Simulate();
            float blend=Paused?1:Clamp01((float)pending);
            world.Wind.Update(Game,blend,Race?.ride,world.Day);
            if(Page!="Menu") CameraUpdate(false);
            if(!Title)
            {
                if(Game.Notices!=noticeId)
                {
                    noticeId=Game.Notices; Notify(Game.Message);
                }
                if(!Visiting && !Application.isEditor && dirty && Time.unscaledTime>nextSave && Race==null) Save(false);
            }
            AudioUpdate();
            Game.Forks(Page=="Follow"?Following:null,forks);
#if UNITY_EDITOR
            double drawStart=Time.realtimeSinceStartupAsDouble;
#endif
            world.Draw(Game,blend,Race,replay,Following,forks.Count>0?forks[0]:default);
#if UNITY_EDITOR
            DrawMillis=(float)((Time.realtimeSinceStartupAsDouble-drawStart)*1000);
#endif
            if(Root!=null)
            {
                if(needsHud) Layout();
                if(Time.unscaledTime>=nextText)
                {
                    Refresh();
                    nextText=Time.unscaledTime+.12f;
                }
                if(Page!="Menu") Overlay();
            }
        }
        const double MaxCatchUp=.135, StepBudget=.007;
        double lastFrame,deferred;
        int deferredRate;
        void Simulate()
        {
            // At 60 Hz with vSync, summing the display's delta lost more than
            // a second per minute in a busy valley. Pay for the 30 Hz physics
            // ticks with elapsed time, still limiting catch-up after a stall.
            double now=Time.realtimeSinceStartupAsDouble;
            float delta=lastFrame==0?0:Clamp((float)(now-lastFrame),0,(float)MaxCatchUp);
            lastFrame=now;
            if(room!=null) { DayUpdate(delta); return; }
#if UNITY_EDITOR
            // Recording a fixed-rate clip can take longer than one physics tick
            // per frame. Use the capture clock only for these editor recordings.
            if(Time.captureDeltaTime>0 && Race?.free==true) delta=Time.captureDeltaTime;
#endif
            double carry=deferred;
            deferred=0;
            if(Title) menuTime+=delta;
            if(Paused || capturing) return;
            if(Race!=null)
            {
                if(replay>=0)
                {
                    replay+=delta;
                    if(replay>=(Race.free?Max(Race.Elapsed,Race.partner?.Elapsed??0):Race.result.raw)) { replay=-1; needsHud=true; }
                    return;
                }
                if(Race.Complete) { TravelOn(delta); return; }
                pending+=delta*Season.Hz;
                while(pending>=1 && !Race.Complete)
                {
                    pending--;
                    if(Race.partner!=null)
                    {
                        Race.Step(DuoControl(false));
                        Race.partner.Step(DuoControl(true));
                        if(Race.finished || Race.partner.finished) dirty=true;
                    }
                    else Race.Step(ReadControl(-1));
                    if(Race.Complete)
                    {
                        peaks?.Record(Game.s,Race);
                        if(Exploring) FindConnections();
                        needsHud=dirty=true; pending=0;
                    }
                }
                return;
            }
            // Debit real seconds per step. A frame crossing 07:00 or 08:00 cannot carry
            // automatic acceleration past the boundary.
            double remaining=delta;
            if(carry>0 && EffectiveSpeed==deferredRate) remaining=Math.Min(MaxCatchUp,remaining+carry);
            Control control=Manual && Following?.mode==Activity.Ski?ReadControl(Following.id):default;
            Control machine=Driving?ReadControl(watchId):default;
            for(int i=0;i<270 && remaining>0;i++)
            {
                int speed=Title?1:EffectiveSpeed;
                if(speed<=0) break;
                double interval=1d/(speed*Season.Hz);
                double step=(1-pending)*interval;
                if(remaining<step) { pending+=remaining/interval; break; }
                // Leave time to render and poll input. Carry real seconds so
                // the next tick still pays its own rate across dawn. Never
                // interrupt a tick or build a long backlog under sustained load.
                if(i>0 && Time.realtimeSinceStartupAsDouble-now>=StepBudget)
                {
                    deferred=remaining;
                    deferredRate=speed;
                    break;
                }
                remaining-=step;
                pending=0;
                bool quiet=Game.Quiet;
                int day=Game.s.day;
                bool dark=Game.AfterHours;
                Game.Step(control,machine);
                if(!dark && Game.AfterHours && fastDay==0 && Game.InCareer && Game.s.lifts.Count>0)
                    Narrate(VoiceLine.Dusk);
                if(watch==Watch.Crew && dark!=Game.AfterHours)
                {
                    Manual=false; machine=default;
                    needsHud=true;
                }
                if(!Title && Game.s.opening) dirty=true;
                if(quiet && !Game.Quiet) nightRate=0;
                if(Game.s.day!=day)
                {
                    needsHud=true;
                    if(Game.InCareer && Season.WinterDay(Game.s.day)==1 && !IsTracking && question==null)
                    {
                        fastDay=0;
                        Paused=true;
                        ShowCareer(2);
                        break;
                    }
                    if(fastDay>0)
                    {
                        fastDay=0; Paused=true;
                        Open("Report"); break;
                    }
                }
            }
            if(Title && Game.Hours>6.36f)
            {
                Game=Season.Restore(map,Resources.Load<TextAsset>("Saalbach").text);
                noticeId=Game.Notices;
            }
        }
        partial void AudioUpdate();
        partial void ShutdownSound();
        partial void DisposeInterface();
        partial void Overlay();
    }
}
