using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

namespace Alpenglow
{
    // Run from an isolated editor play session. Uses UI Toolkit actions and real rendered
    // frames, keeps the sample and new-game saves in a unique temporary directory.
    public sealed partial class PlayChecks
    {
        readonly OpeningDay g;
        readonly string dir,state;
        int checks;
        PlayChecks(OpeningDay game,string output)
        {
            g=game; dir=output; state=Path.Combine(dir,"progress.txt");
            Directory.CreateDirectory(dir);
            File.WriteAllText(state,"Testing play mode\n");
        }
        public static string Start(string output,bool motionOnly=false,bool interfaceOnly=false,bool ridersOnly=false,bool audioOnly=false,bool firstTracks=false,bool film=false)
        {
            var game=Object.FindAnyObjectByType<OpeningDay>();
            if(!Application.isEditor || !Application.isPlaying || !game || !game.Title || game.Root==null)
                throw new InvalidOperationException("Open Glemmtal in play mode and wait for the title");
            if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST")))
                throw new InvalidOperationException("Launch the editor with ALPENGLOW_PLAYTEST set to an unused test folder");
            var run=new PlayChecks(game,output);
            game.StartCoroutine(run.WithTestDevices(motionOnly,interfaceOnly,ridersOnly,audioOnly,firstTracks,film));
            return run.state;
        }
        IEnumerator WithTestDevices(bool motionOnly,bool interfaceOnly,bool ridersOnly,bool audioOnly,bool firstTracks,bool film)
        {
            // A background Game view normally routes mouse and keyboard events
            // to editor windows. Keep the synthetic inputs in this test session.
            // InputManager destroys the previous temporary object on replacement.
            // Override just the two fields on the existing settings for this run.
            var settings=InputSystem.settings;
            var background=settings.backgroundBehavior;
            var focus=settings.editorInputBehaviorInPlayMode;
            try
            {
                settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                g.ObserveModels(Observe);
                var routine=film?RecordTracks().GetEnumerator():firstTracks?FirstTracks().GetEnumerator():audioOnly?AudioChecks().GetEnumerator():ridersOnly?RiderChecks().GetEnumerator():interfaceOnly?Interface().GetEnumerator():motionOnly?Motion().GetEnumerator():Run();
                while(true)
                {
                    bool active;
                    try { active=routine.MoveNext(); }
                    catch(Exception e)
                    {
                        File.AppendAllText(state,"FAILED "+e+"\n");
                        Debug.LogException(e);
                        yield break;
                    }
                    if(!active) break;
                    yield return routine.Current;
                }
            }
            finally
            {
                g.ObserveModels(null);
                settings.backgroundBehavior=background;
                settings.editorInputBehaviorInPlayMode=focus;
            }
            File.AppendAllText(state,$"PASS {checks} checks\n");
            Debug.Log($"PASS play mode {checks} checks");
        }
        readonly Dictionary<string,int> levels=new();
        readonly Dictionary<string,int> drawn=new();
        void Observe(string id,int level)
        {
            levels[id]=levels.GetValueOrDefault(id) | (1<<level);
            drawn[id]=Time.frameCount;
        }
        bool Shown(string id) => drawn.GetValueOrDefault(id,-1)>=Time.frameCount-1;

        void CheckModels()
        {
            var files=Directory.GetFiles("Assets/Resources/Models","*.prefab");
            var ids=files.Select(Path.GetFileNameWithoutExtension).Concat(Resources.Load<MotionLibrary>("MotionLibrary").entries.Select(a=>a.id)).OrderBy(s=>s,StringComparer.Ordinal).ToList();
            var log=new List<string>{"Model\tLOD0\tLOD1\tLOD2\tLOD3"};
            int pairs=0;
            foreach(string id in ids)
            {
                string row=id;
                for(int i=0;i<4;i++)
                {
                    bool seen=(levels.GetValueOrDefault(id)&(1<<i))!=0;
                    if(seen) pairs++;
                    row+=seen?"\t1":"\t0";
                }
                log.Add(row);
            }
            File.WriteAllLines(Path.Combine(dir,"Models.tsv"),log);
            Check(levels.Keys.All(ids.Contains),"every drawn model has a prefab");
            foreach(string id in new[]{"AG660","BusPassenger","GondolaPassenger","GondolaCarrier","SkiBus",
                "PlazaBench","SkierLunch","SkierTraverse","SnowboarderSeated","PatrolSled","Balloon1","BalloonFlame"})
                Check(levels.ContainsKey(id),"missing in play: "+id);
            File.AppendAllText(state,$"Models   {levels.Count} of {ids.Count} prefabs   {pairs} model and detail pairs\n");
        }

        void Check(bool success,string what)
        {
            if(!success) throw new InvalidOperationException(what+" at "+g.Page+"  "+g.Notice);
            checks++;
        }
        readonly WaitForSecondsRealtime wait=new(.24f);
        void Click(string name)
        {
            var b=g.Root.Q<Button>(name);
            Check(b!=null && b.enabledInHierarchy && b.panel!=null,"Missing button "+name);
            using var e=NavigationSubmitEvent.GetPooled();
            e.target=b;
            b.SendEvent(e);
        }
        void Picture(string name)
        {
            Check(g.Models>0 && g.Draws>0,"Empty view "+name);
            File.AppendAllText(state,$"{name}   {g.Game.Clock}   {g.Models} instances   {g.Draws} batches\n");
            ScreenCapture.CaptureScreenshot(Path.Combine(dir,name+".png"));
        }
        IEnumerator Run()
        {
            yield return wait;
            Picture("title");
            yield return null;
            // Start with a hand-drawn piste, reverse it, undo the edit, and complete
            // the circuit with the proposed chair. No construction until confirmation.
            g.Play();
            g.Speed(0);
            var custom=g.Game;
            var route=custom.map.routes[0];
            g.BeginDraft(route.grade);
            yield return wait;
            // Deliver the entire gesture in one frame, as on a quick trackpad drag.
            var mouse=InputSystem.AddDevice<Mouse>();
            var secondary=InputSystem.AddDevice<Mouse>();
            var keyboard=InputSystem.AddDevice<Keyboard>();
            try
            {
                Vector2 start=new(Screen.width*.64f,Screen.height*.68f);
                Vector2 end=new(Screen.width*.51f,Screen.height*.44f);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=start}.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
                InputSystem.QueueStateEvent(mouse,new MouseState{position=end});
                InputSystem.QueueStateEvent(secondary,new MouseState{position=new Vector2(-1050,-210)});
                yield return wait;
                Check(g.Root.Q<Button>("Reverse run")!=null,"Quick stroke pins both ends even if another pointer moves");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftMeta,Key.Z));
                yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return wait;
                Check(g.Root.Q<Button>("Reverse run")==null,"One undo removes the entire stroke");
                Check(g.SavePath.StartsWith(Path.GetTempPath(),StringComparison.Ordinal) && !File.Exists(g.SavePath),"Fresh temporary slot");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftMeta,Key.S));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return wait;
                Check(File.Exists(g.SavePath) && g.Notice=="Season saved","Short Command-S");
                var before=Season.Restore(custom.map,File.ReadAllText(g.SavePath));
                Check(before.s.runs.Count==0 && before.s.cash==32500,"No unbuilt draft in save");
            }
            finally
            {
                InputSystem.RemoveDevice(secondary);
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
            }
            foreach(var point in route.pins) g.DraftAt(point,true);
            yield return wait;
            Picture("sketch");
            yield return null;
            Click("Reverse run");
            yield return wait;
            Check(!g.Root.Q<Button>("confirm-drawing").enabledSelf,"Block uphill route");
            g.DraftAt(route.pins[1],false);
            yield return wait;
            Check(!g.Root.Q<Button>("confirm-drawing").enabledSelf,"Survey cannot enable an invalid purchase");
            Click("undo");
            yield return wait;
            Check(custom.s.runs.Count==0 && custom.s.cash==32500,"No preview purchases");
            Click("confirm-drawing");
            yield return wait;
            Check(g.Page=="Inspect" && custom.s.runs.Count==1,"Drawn piste");
            Click("Plan a connecting lift");
            yield return wait;
            Click("confirm-drawing");
            yield return wait;
            Check(custom.net.active.Count==2 && custom.s.lifts.Count==1,"Connect a drawn route");
            var trial=custom.s.runs[0];
            g.Open("Race");
            yield return wait;
            Click("board-kit");
            yield return wait;
            double initial=custom.s.cash;
            Click("hire-"+trial.id);
            yield return wait;
            Check(custom.s.show.run==trial.id && custom.s.cash==initial-Season.LightsFee,"Hire lights once");
            Picture("racepanel");
            yield return null;
            Click("night-"+trial.id);
            g.Speed(0);
            yield return wait;
            Check(g.Race!=null && g.Race.night && g.Race.rider.board && g.Root.Q("ski-left")!=null,"Board under lights");
            var ink=GameObject.Find("Slalom markings").GetComponent<MeshFilter>().sharedMesh;
            var target=g.Race.Target;
            var line=ink.vertices;
            Check(line.Length>96 && line.All(p=>Mathf.Abs(p.y-custom.snow.Top(new Vector2(p.x,p.z))-.027f)<.002f),
                "Paint follows the snow including both sides of each gate");
            var edge=new Vector2(line[0].x,line[0].z);
            Check(Mathf.Abs(target.Side(edge)+target.half)<.002f && Mathf.Abs(target.Along(edge))<.002f,
                "The highlighted stripe starts on the timing line");
            int frozen=custom.s.tick;
            var pad=InputSystem.AddDevice<Gamepad>();
            try
            {
                g.Race.count=0;
                InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=new Vector2(.76f,0),rightTrigger=.9f});
                g.Speed(1);
                yield return wait;
                Check(g.Race.rider.turn>0 && g.Race.rider.tuck>0 && custom.s.tick==frozen,"Analog turn and tuck with a frozen resort clock");
                Check(g.Root.Q<Label>("gate-target").text.StartsWith("Gate 1"),"Projected gate guidance");
                Picture("night");
                yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState{leftTrigger=.95f});
                yield return wait;
                Check(g.Race.rider.braking>.95f,"Controller braking");
            }
            finally { InputSystem.RemoveDevice(pad); }
            Click("race-retry");
            yield return wait;
            Check(g.Race.count>0 && g.Race.night && g.Race.rider.board,"Restart with the same kit");
            Click("race-exit");
            yield return wait;
            Click("ski-kit");
            yield return wait;
            Click("race-"+trial.id);
            g.Speed(0);
            yield return wait;
            Check(g.Race!=null && !g.Race.night && !g.Race.rider.board,"Ski the same course in daylight");
            Check(!ink,"Retry releases the previous course");
            Click("race-exit");
            yield return wait;
            Check(custom.s.cash==initial-Season.LightsFee && g.Paused,"Preserve clock and avoid duplicate charges");
            g.Inspect(custom.s.runs[0].id);
            yield return wait;
            Check(g.Root.Q("snow-strip")!=null,"Snow inspector");
            Picture("surface");
            yield return null;
            Click("Snow cannon");
            yield return wait;
            Check(g.Page=="Sites","Cannon survey");
            Picture("coverage");
            yield return null;
            Click("buy-site");
            yield return wait;
            Check(custom.s.runs[0].coverage>0,"Snowmaking applies");
            g.Play();
            g.Speed(0);
            yield return wait;
            Check(g.Page=="Plans","First plan");
            Picture("plan");
            yield return null;
            Click("buy");
            yield return wait;
            Check(g.Page=="Inspect" && g.Game.s.lifts.Count==1 && g.Game.s.runs.Count==1,"Plan construction");
            Click("Suggest a café site");
            yield return wait;
            Check(g.Page=="Sites","Site suggestion");
            Picture("plot");
            yield return null;
            int count=g.Game.s.buildings.Count;
            Click("buy-site");
            yield return wait;
            Check(g.Page=="Inspect" && g.Game.s.buildings.Count==count+1,"Café construction");
            Picture("terrace");
            yield return null;
            var slot=new SaveSlot(g.SavePath);
            Check(!File.Exists(slot.Backup) && slot.Read(custom.map).s.runs.Count==0,"Only the shortcut wrote the paused season");
            Check(g.Save(),"Season save");
            Check(Season.Restore(custom.map,File.ReadAllText(slot.Backup)).s.runs.Count==0,"Shortcut save preserved as backup");
            g.Play(false,true);
            yield return wait;
            Check(g.Paused && g.Game.s.buildings.Count==count+1,"Restore café");
            var sim=g.Game;
            var run=sim.s.runs[0];
            sim.s.cash=30000;
            sim.Advance(16);
            run.quality=40;
            Check(sim.AdjustFleet(1) && sim.Staff(1) && sim.Request(run),"Dispatch "+sim.Message);
            sim.Advance(380);
            g.Open("Crew");
            yield return wait;
            var job=sim.Job(run.id);
            Check(job!=null && job.Working,"AG 660 at work");
            Click("crew-1");
            yield return wait;
            Click("watch-"+run.id);
            yield return wait;
            Check(g.Page=="Follow","AG 660 camera");
            Picture("groomer");
            yield return null;
            float travel=job.travel;
            sim.Advance(120);
            yield return wait;
            Check(job.travel>travel,"Moving track shoes");
            Picture("groomer2");
            yield return null;
            Check(g.Root.Q<Button>("Drive")==null,"No daytime handover");
            sim.s.tick=Season.LastLift+26;
            g.Open("Crew");
            yield return wait;
            Click("crew-1");
            yield return wait;
            Click("drive-"+run.id);
            yield return wait;
            Check(g.InCab && g.Page=="Follow" && g.EffectiveSpeed==1 &&
                g.Root.Q("ski-throttle")!=null && g.Root.Q("ski-skate")==null,"Drive with the groomer controls");
            var driver=InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(driver,new KeyboardState(Key.W,Key.D));
                yield return wait;
                Check(job.controlled && job.driven>0 && job.driveSpeed==7.2f,"Driver throttle");
                Picture("driver");
                InputSystem.QueueStateEvent(driver,new KeyboardState(Key.S));
                yield return wait;
                float halted=job.metres;
                yield return wait;
                Check(job.braking && job.metres==halted,"Hold the brake");
                var lens=Camera.main;
                var seat=lens.transform.position;
                Check(lens.fieldOfView>=64 && Vector3.Distance(seat,sim.Terrain.Ground(job.pos))<4,
                    "driver sits inside the cab");
                InputSystem.QueueStateEvent(driver,new KeyboardState(Key.C,Key.S));
                yield return wait;
                InputSystem.QueueStateEvent(driver,new KeyboardState(Key.S));
                yield return wait;
                Check(g.Driving && !g.InCab && job.metres==halted && Vector3.Distance(lens.transform.position,seat)>8,
                    "C shows the chase camera without handing back or releasing the brake");
                Picture("driver-chase");
                Click("cab-camera");
                yield return wait;
                Check(g.InCab && Vector3.Distance(seat,lens.transform.position)<.01f,"same cab on return");
                Click("Hand back");
                InputSystem.QueueStateEvent(driver,new KeyboardState());
                yield return wait;
                Check(!g.Driving && job.metres>halted && g.Root.Q<Button>("Drive")!=null,"Operator takes over");
            }
            finally { InputSystem.RemoveDevice(driver); }
            g.Play(true);
            g.Speed(0);
            yield return wait;
            Check(g.Game.s.people.Count>60 && g.Game.s.lifts.Count==5,"Sample");
            foreach(var step in FlyCamera()) yield return step;
            Click("weather");
            yield return wait;
            Check(g.Page=="Weather" && g.Root.Query<Label>().ToList().Any(e=>e.text.Contains("± 3")),
                "Five days and increasing uncertainty");
            Picture("weather");
            yield return null;
            Click("guests");
            yield return wait;
            Click("bookings");
            yield return wait;
            var stays=g.Game.s.stays;
            Check(g.Page=="Bookings" && stays.next.Count>0 && stays.due.Count==0 &&
                g.Root.Query<Label>().ToList().Any(e=>e.text==stays.next.Count+" booked tomorrow"),"Tomorrow’s reservations");
            Picture("bookings");
            yield return null;
            int booked=stays.next.Count;
            Click("hire-hosts");
            yield return wait;
            Check(g.Game.StaffCost==135 && g.Game.BookingLimit==32 && stays.next.Count==booked,"New capacity never charges a guest");
            Click("hire-grid");
            yield return wait;
            Check(g.Game.StaffCost==315 && g.Game.GridLimit==69,"Both winter contracts");
            var lodge=g.Game.s.buildings.First(x=>x.type=="lodge");
            Click("hotel-"+lodge.id);
            yield return wait;
            Check(g.Page=="Inspect" && g.Root.Q<Button>("bookings")!=null &&
                g.Root.Query<Label>().ToList().Any(e=>e.text=="Beds occupied"),"Beds and walk-ins");
            Picture("rooms");
            yield return null;
            Click("bookings");
            yield return wait;
            var profile=g.Root.Query<Button>().ToList().First(b=>b.name?.StartsWith("profile-",StringComparison.Ordinal)==true).name;
            Click(profile);
            yield return wait;
            Check(g.Page=="Follow" && g.Following!=null && profile=="profile-"+g.Following.id,
                "Follow the guest selected from the booking list");
            g.Open(null);
            yield return wait;
            g.SeeTown(2);
            yield return wait;
            Picture("town");
            yield return null;
            var skiers=g.Game.s.people.Where(p=>p.mode==Activity.Ski).ToList();
            g.Follow();
            var firstGuest=g.Following;
            while(skiers.Count>0)
            {
                yield return wait;
                Check(g.Following!=null && skiers.Remove(g.Following),"Next reaches a different skier before repeating");
                if(g.Following==firstGuest) Picture("first-skier");
                Click("Next");
            }
            yield return wait;
            Check(g.Following==firstGuest && g.Paused,"Next wraps around without resuming time");
            g.Open(null);
            g.SeeTown(2);
            g.Open("Village");
            yield return wait;
            Click("transit");
            yield return wait;
            Picture("departures");
            yield return null;
            var passenger=g.Game.LongestWait();
            Click("watch-platform");
            yield return wait;
            Check(passenger!=null && g.Following==passenger && passenger.trip.rank==0,"Follow the first passenger");
            Picture("platform");
            yield return null;
            g.Open("Transit");
            yield return wait;
            Click("bus-1-east");
            yield return wait;
            var next=g.Game.NextBus(1,1);
            Check(g.Page=="Follow" && g.Root.Query<Label>().ToList().Any(e=>e.text=="Valley shuttle "+(next.bus.id+1)),
                "Follow the indicated departure");
            Picture("coach");
            yield return null;
            g.Open("Menu"); yield return wait;
            Click("options"); yield return wait;
            Click("settings-1"); yield return wait;
            Click("toggle-sound");
            yield return wait;
            Check(g.Notice=="Muted","Mute");
            Click("toggle-sound");
            yield return wait;
            Check(g.Notice=="Sound on","Unmute");
            g.Open("Map");
            yield return wait;
            Picture("map");
            yield return null;
            g.Inspect(g.Game.s.lifts[0].id);
            yield return wait;
            Picture("station");
            yield return null;
            int instant=g.Game.s.tick;
            g.Inspect(g.Game.s.lifts[0].id,true);
            yield return null;
            Check(g.Blending>0,"Zooming out blends the same station and its surroundings");
            Picture("detail");
            for(int i=0;i<80 && g.Blending>0;i++) yield return null;
            Check(g.Blending==0 && instant==g.Game.s.tick,"Finish transitions on a paused mountain");
            Picture("line");
            yield return null;
            var lift=g.Game.s.lifts[0];
            Click("terminal-"+lift.id);
            yield return wait;
            Check(g.Page=="Follow" && g.Root.Q<Button>("Summit")!=null,"Watch the base turnaround");
            Picture("drive");
            yield return null;
            Click("Summit");
            yield return wait;
            Check(g.Root.Q<Button>("Base")!=null,"Watch the summit turnaround");
            Picture("summit");
            yield return null;
            Click("Queue");
            yield return wait;
            Picture("load");
            yield return null;
            Click("Guests");
            yield return wait;
            Check(g.Page=="Guests" && g.Game.s.lifts.All(l=>g.Root.Q<Button>("queue-"+l.id)!=null),"All queues in guest list");
            Picture("queues");
            yield return null;
            var busy=g.Game.s.lifts.OrderByDescending(l=>l.waiting).First();
            Click("queue-"+busy.id);
            yield return wait;
            Check(g.Root.Query<Label>().ToList().Any(e=>e.text==busy.name+"    /    Loading lanes"),"Follow exact queue");
            Picture("lane");
            yield return null;
            Click("Ride");
            yield return wait;
            Check(g.Root.Q<Button>("Turnaround")!=null,"Ride from the queue");
            var rider=g.Game.s.people.First(p=>p.mode==Activity.Lift);
            g.Inspect(g.Game.s.buildings.First(x=>x.type=="plaza").id);
            yield return wait;
            Picture("plaza");
            yield return null;
            g.Follow(rider.id);
            yield return wait;
            Picture("rider");
            yield return null;
            g.Follow(g.Game.s.people.First(p=>p.mode==Activity.Ski).id);
            yield return wait;
            Picture("descent");
            yield return null;
            g.StartRace(g.Game.s.runs[0],true);
            yield return wait;
            Check(g.Race!=null && g.Page=="RaceLive","Slalom");
            Picture("race");
            yield return null;
            g.EndRace();
            for(int i=0;i<35 && !g.Game.s.people.Any(p=>g.Game.Candidate("cafe",p));i++) g.Game.Advance(46);
            g.Finder("cafe");
            g.Speed(0);
            yield return wait;
            Check(g.Game.s.people.Any(p=>g.Game.Candidate("cafe",p)),"Café guests");
            Picture("cocoa");
            yield return null;
            Click("exit-finder");
            yield return wait;
            g.Open("Camera");
            yield return wait;
            Click("find-fox");
            yield return wait;
            g.Speed(0);
            for(int i=0;i<130 && !g.Ready;i++) { g.Game.Advance(4); yield return null; }
            yield return wait;
            Check(g.Page=="Photo" && g.Ready,"Fox in frame");
            Picture("fox");
            yield return null;
            Click("shutter");
            yield return wait;
            yield return wait;
            Check(g.Page=="Gallery" && g.Game.FindPrint("fox")!=null,"Developed print");
            Picture("gallery");
            yield return null;
            Check(g.SavePath.StartsWith(Path.GetTempPath(),StringComparison.Ordinal) && !File.Exists(g.SavePath),"Separate sample slot");
            Click("export");
            yield return wait;
            string folder=Path.Combine(Path.GetDirectoryName(g.SavePath),"Postcards");
            Check(Directory.GetFiles(folder,"*.jpg").Length==1,"Postcard JPEG");
            Check(g.Save(),"Save sample");
            g.Play(true,true);
            yield return wait;
            Check(g.Game.FindPrint("fox")!=null && g.Game.s.lifts.Count==5,"Photo persisted");
            g.Game.Advance(Season.LastLift+570-g.Game.s.tick);
            g.Open("Nightlife");
            yield return wait;
            Picture("dusk");
            yield return null;
            Click("band");
            yield return wait;
            Picture("band");
            yield return null;
            g.Finder("apres");
            g.Speed(0);
            yield return wait;
            Check(g.Page=="Photo","Terrace camera");
            Picture("apres");
            yield return null;
            foreach(var frame in SkiTour()) yield return frame;
            foreach(var frame in Visits()) yield return frame;
            foreach(var frame in Passengers()) yield return frame;
            foreach(var frame in TouchCamera()) yield return frame;
            foreach(var frame in Festival()) yield return frame;
            // Put a real two-call dispatch into the isolated season slot.
            slot.Write(SeasonChecks.CallPatrol(sim.map));
            g.Play(false,true);
            g.Open("Crew");
            yield return wait;
            Click("patrol");
            yield return wait;
            Check(g.Page=="Patrol" && g.Game.Patient.injured && g.Root.Q<Button>("patient-1")!=null &&
                g.Root.Q<Button>("patient-2")!=null,"Two waiting guests on patrol board");
            Picture("patrol-board");
            yield return null;
            Click("watch-patrol");
            for(int i=0;i<2000 && g.Game.s.patrol?.phase==0;i++) g.Game.Step();
            yield return wait;
            Check(g.Page=="Follow" && g.Game.s.patrol?.phase==1 && g.Game.PatrolStatus=="Treating rider","On scene with patrol");
            Picture("patrol");
            yield return null;
            g.Game.Advance(170);
            yield return wait;
            Check(g.Game.Patient?.mode==Activity.Rescue && g.Game.PatrolStatus=="Returning to base","On the sled");
            Picture("sled");
            yield return null;
            g.Play(true);
            g.Speed(0);
            g.Finder("balloon");
            g.Speed(0);
            yield return wait;
            for(int i=0;i<60 && !g.Ready;i++) { g.Game.Advance(4); yield return null; }
            yield return wait;
            Check(g.Ready && g.Assignment=="balloon","balloon burner in frame");
            Picture("sky-lantern");
            yield return null;
            Click("exit-finder");
            foreach(var frame in Hillside()) yield return frame;
            foreach(var frame in Warnings()) yield return frame;
            foreach(var frame in Overtaking()) yield return frame;
            foreach(var frame in CloseDetails()) yield return frame;
            foreach(var frame in Motion()) yield return frame;
            CheckModels();
        }
    }
}
