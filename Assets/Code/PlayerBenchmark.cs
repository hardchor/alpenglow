#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Alpenglow
{
    // Local Mac acceptance check. Explicit command-line switch AND a fresh
    // isolated test slot are required. No measurement or reporting in normal play.
    public sealed partial class OpeningDay
    {
        struct FrameSample
        {
            public double ms;
            public long tick;
            public int people,queue,subject,models,draws,boardings,descents;
            public Activity activity;
            public bool focused;
        }

        IEnumerator PanTest(string folder,WaitForEndOfFrame end)
        {
            SunriseTrip();
            if(!Visiting) { Application.Quit(1); yield break; }
            while(Game.s.people.Count<220 && Game.Spawn(invited:true)!=null) { }
            var lift=Game.Chair(Game.net.trips[0].First);
            Open(null);
            CentreOn(lift.bottom,240,0,49);
            Speed(1);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var keys=InputSystem.AddDevice<Keyboard>();
            var csv=new StringBuilder("phase,ms,stepX,stepZ,ticks,guests,focused\n");
            void Record(string phase,double before,Vector2 delta,long ticks)
            {
                csv.AppendLine(FormattableString.Invariant($"{phase},{(Now()-before)*1000:F3},{delta.x:F3},{delta.y:F3},{Game.s.elapsed-ticks},{Game.s.people.Count},{Application.isFocused}"));
            }
            double Now()=>Time.realtimeSinceStartupAsDouble;
            double start=Now();
            while(Now()-start<5) yield return end;
            Speed(8);
            // Queue both edges of a tap before Unity polls again. A new
            // press at this range should move at most 240 * .72 / 60 m.
            bool passed=true;
            var probes=new[]{Key.W,Key.None,Key.D,Key.A,Key.None,Key.RightArrow,Key.None,Key.None};
            for(int i=0;i<probes.Length;i++)
            {
                var old=centre;
                long ticks=Game.s.elapsed;
                double before=Now();
                if(i==0 || i==2) System.Threading.Thread.Sleep(125);
                var key=probes[i];
                if(key!=Key.None) InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                if(key!=Key.D && key!=Key.A) InputSystem.QueueStateEvent(keys,new KeyboardState());
                yield return end;
                var delta=centre-old;
                Record("probe"+i,before,delta,ticks);
                passed&=delta.magnitude<=2.89f && (key switch {
                    Key.W => delta.y>0, Key.A => delta.x<0,
                    Key.D or Key.RightArrow => delta.x>0, _ => delta==Vector2.zero
                });
            }
            Debug.Log($"Pan probes {Screen.width} x {Screen.height} at {Screen.currentResolution.refreshRateRatio.value} Hz, {Game.s.people.Count} guests, passed={passed}");
            foreach(int speed in new[]{1,8})
            {
                Speed(speed);
                CentreOn(lift.bottom,240,0,49);
                start=Now();
                int direction=-1;
                while(Now()-start<12)
                {
                    var old=centre;
                    long ticks=Game.s.elapsed;
                    double before=Now();
                    int next=(int)((before-start)*2+.5)%2;
                    if(next!=direction) InputSystem.QueueStateEvent(keys,new KeyboardState(next==0?Key.D:Key.A));
                    direction=next;
                    yield return end;
                    Record(speed==1?"1":"8",before,centre-old,ticks);
                }
            }
            InputSystem.RemoveDevice(keys);
            File.WriteAllText(Path.Combine(folder,"Pan.csv"),csv.ToString());
            Application.Quit(passed?0:1);
        }

        IEnumerator SurfaceTest(string folder,WaitForEndOfFrame end)
        {
            int frame=0;
            bool film=Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowFilm")>=0;
            if(film) Time.captureDeltaTime=Season.Dt;
            foreach(var key in new[]{"tbar","platter","carpet","coveredCarpet"})
            {
                Play();
                Speed(0);
                bool belt=Route.IsCarpet(key);
                var a=belt?new Vector2(150,198):map.routes[0].bottom;
                CentreOn(a,85,0,45);
                Open("Build");
                buildGroup="lifts";
                if(key=="tbar")
                {
                    while(Time.realtimeSinceStartup<3) yield return end;
                    for(int i=0;i<20;i++) yield return end;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder,"catalogue.png"));
                    yield return end;
                }
                BeginDraft(key);
                if(key=="tbar") SuggestSurface();
                else
                {
                    DraftAt(a,true);
                    DraftAt(a+Vector2.up*(belt?26:88),true);
                }
                ConfirmDraft();
                if(Game.s.lifts.Count!=1) throw new InvalidOperationException(key+" "+draftIssue);
                var lift=Game.s.lifts[0];
                var q=lift.cable;
                DrawReturn(lift);
                ConfirmDraft();
                if(Game.net.trips.Count==0) throw new InvalidOperationException(key+" return "+draftIssue);
                Open(null);
                compactView=true;
                Game.s.opening=true;
                for(int i=0;i<8;i++)
                {
                    int lane=i%q.seats;
                    float depth=5.75f+(i/q.seats)*2;
                    Game.s.people.Add(new Visitor{id=++Game.s.visitorId,mode=Activity.Queue,pace=1,
                        plan=Game.net.trips[0].legs,ticket=++Game.s.tickets,lane=lane,onSnow=true,line=depth,
                        pos=q.Station(q.LaneX(lane),depth),heading=q.Uphill,board=i%2==1 || key=="platter"});
                }
                var first=Game.s.people[0];
                for(int i=0;i<320 && first.mode==Activity.Queue;i++) Game.Step();
                if(first.mode!=Activity.Lift) throw new InvalidOperationException(key+" failed to board");
                int step=0;
                foreach(float d in new[]{2f,belt?11f:18f,q.RideLength+.01f})
                {
                    for(int i=0;i<2400 && first.mode==Activity.Lift && first.metres<d;i++) Game.Step();
                    CentreOn(first.pos,step==0?13:step==1?(key=="coveredCarpet"?23:7):15,step==0?-55:step==1?119:75,step==1?16:27);
                    focusHeight=1.2f;
                    if(step==2)
                    {
                        for(int i=0;i<34;i++) Game.Step();
                    }
                    toastUntil=0;
                    for(int i=0;i<10;i++) yield return end;
                    Debug.Log($"SURFACE {key} {first.mode} {first.metres} m, {lift.boardedToday} riders");
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder,$"{key}-{step++}.png"));
                    for(int i=0;i<3;i++) yield return end;
                    if(!film || !(step==2 || step==1 && key=="tbar" || step==3 && key=="coveredCarpet")) continue;
                    for(int i=0;i<84;i++)
                    {
                        if(step==2 && key!="coveredCarpet") centre=first.pos;
                        ScreenCapture.CaptureScreenshot(Path.Combine(folder,$"frame-{frame++:D4}.png"));
                        Game.Step();
                        yield return end;
                    }
                }
            }
            for(int i=0;i<3;i++) yield return end;
            Application.Quit();
        }

        // Three independent Mac processes share only an ephemeral loopback invitation.
        IEnumerator DayTest(string folder,WaitForEndOfFrame end)
        {
            string role=Environment.GetEnvironmentVariable("ALPENGLOW_RIDER");
            if(!int.TryParse(role,out identity) || identity<0 || identity>2) { Application.Quit(1); yield break; }
            string file=Path.Combine(folder,"invite");
            bool online=Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowOnline")>=0;
            double deadline=Time.realtimeSinceStartupAsDouble+(online?200:130);
            OpenQuick();
            dayMenu=true;
            yield return end;
            if(!online) Debug.Log("Ski day LAN interfaces "+(DayRoom.Addresses().Count-1));
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            var keys=InputSystem.AddDevice<Keyboard>();
            if(identity==2)
            {
                if(online) JoinDay(null,online:true,host:true);
                else JoinDay(System.Net.IPAddress.Loopback);
                while(room!=null && !room.Ready && Time.realtimeSinceStartupAsDouble<deadline) yield return end;
                if(room==null || !room.Ready || string.IsNullOrEmpty(room.Code))
                { Debug.LogError("Host failed "+Notice); Application.Quit(1); yield break; }
                Debug.Log("Day host ready online="+room.Online);
                File.WriteAllText(file,room.Code);
            }
            else
            {
                while(!File.Exists(file) && Time.realtimeSinceStartupAsDouble<deadline) yield return end;
                yield return end;
                if(!File.Exists(file)) { Debug.LogError("No invitation"); Application.Quit(1); yield break; }
                invite=File.ReadAllText(file);
                if(online && identity==0)
                {
                    identity=2;
                    JoinDay(null,online:true);
                    while(room!=null && !room.Ready && Time.realtimeSinceStartupAsDouble<deadline) yield return end;
                    if(room!=null || Notice==null || !Notice.Contains("rider is taken"))
                    { Debug.LogError("Seat conflict failed "+Notice); Application.Quit(1); yield break; }
                    Debug.Log("Duplicate seat rejected");
                    identity=0;
                    yield return new WaitForSecondsRealtime(1);
                }
                JoinDay(null,online:online);
            }
            int full=0,ride=0,finish=0,rest=0;
            bool hutShot=false,partyShot=false,tucking=false,chairShot=false,sawTuck=false,correctWinner=false;
            bool ski=false,queue=false,shared=false,race=false,verified=false;
            void Shot(string name)
            {
                if(identity!=2) return;
                string path=Path.Combine(folder,name+".png");
                if(!Application.isBatchMode) { ScreenCapture.CaptureScreenshot(path); return; }
                // A locked display has no back buffer. Render just the game camera
                // for portrait checks, without the overlay or invitation text.
                if(name!="Chair" && name!="Hut" && name!="Party" ||
                    Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowPortraits")<0) return;
                StartCoroutine(Portrait(path));
            }
            IEnumerator Portrait(string path)
            {
                // Capture after Update submits the chair, table and seated riders,
                // before Unity discards the frame's instanced geometry.
                yield return null;
                var previous=view.targetTexture;
                var active=RenderTexture.active;
                var target=RenderTexture.GetTemporary(1920,1200,24);
                var shot=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                try
                {
                    view.targetTexture=target;
                    view.Render();
                    RenderTexture.active=target;
                    shot.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                    File.WriteAllBytes(path,shot.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active=active;
                    view.targetTexture=previous;
                    RenderTexture.ReleaseTemporary(target);
                    Destroy(shot);
                }
            }
            while(room!=null && Time.realtimeSinceStartupAsDouble<deadline)
            {
                yield return end;
                if(room==null || Race==null || !room.Ready) continue;
                if(Day.Lobby)
                {
                    if(room.Host && Day.Active==7 && ++full==30)
                    {
                        Shot("Lobby");
                        room.Waiting=false;
                    }
                    continue;
                }
                bool tuck=race && identity==0 && !Race.finished;
                if(tucking!=tuck)
                {
                    tucking=tuck;
                    InputSystem.QueueStateEvent(keys,tuck?new KeyboardState(Key.W):new KeyboardState());
                }
                if(!ski && Race.Elapsed>3)
                {
                    ski=world.Helmet;
                    if(ski) Shot("Helmet");
                }
                if(!queue && Local.queue!=null) { queue=true; Shot("Queue"); }
                if(!shared && Race.ride!=null && Race.ride.Progress>.3f &&
                    Array.TrueForAll(Day.team,p=>p.run.ride?.lift==Race.ride.lift))
                {
                    shared=true; ride=Day.Tick; Shot("Lift");
                    standings=needsHud=true;
                }
                if(shared && standings && Day.Tick>ride+20)
                {
                    if(identity==2) Shot("Board");
                    standings=false; needsHud=true;
                    CycleCamera(); CycleCamera();
                }
                if(shared && !chairShot && Day.Tick>ride+38)
                {
                    Shot("Chair"); chairShot=true;
                }
                if(shared && Day.Tick>ride+60 && !race)
                {
                    if(freeView!=1) CycleCamera();
                    if(identity==2 || Day.Invite>=0) commands|=DayKey.Race;
                    race=Day.Racing==7;
                    if(race) { finish=Day.Tick+100; Debug.Log("Race joined "+identity+" at "+Day.Tick); }
                }
                if(!race || Day.Tick<finish) continue;
                if(Day.Racing!=0)
                {
                    sawTuck|=Day.team[0].Body.tuck>.65f && Day.team[1].Body.tuck<.05f;
                    if(identity==2 && !verified && Race.Elapsed>7) { Shot("Race"); verified=true; }
                    continue;
                }
                if(rest==0 && Local.AtBase && Local.completed==2 && Day.Active==7)
                {
                    var a=Day.team[0]; var b=Day.team[1]; var c=Day.team[2];
                    bool Wins(DayRider p,DayRider q,DayRider r)=>p.run.Score<q.run.Score && p.run.Score<r.run.Score;
                    correctWinner=Array.TrueForAll(Day.team,p=>p.run.finished && !p.run.timeout) &&
                        a.wins==(Wins(a,b,c)?1:0) && b.wins==(Wins(b,a,c)?1:0) && c.wins==(Wins(c,b,a)?1:0);
                    Debug.Log($"Results {a.run.Score}/{b.run.Score}/{c.run.Score} wins={a.wins}/{b.wins}/{c.wins} falls={a.falls}/{b.falls}/{c.falls} tuck={sawTuck} correct={correctWinner}");
                    rest=Day.Tick;
                    commands|=DayKey.Hut;
                }
                if(rest==0) continue;
                if(Day.Tick-rest>24 && Local.stop?.mode==Activity.Break)
                {
                    if(!hutShot) { Shot("Hut"); hutShot=true; }
                    if(Day.Tick-rest>45) commands|=DayKey.Party;
                }
                if(Day.Tick-rest>90 && Local.stop?.Dancing==true && (Day.Finds&SkiDay.Friends)!=0)
                {
                    if(!partyShot)
                    {
                        if(!Array.TrueForAll(Day.team,p=>p.stop?.Dancing==true)) continue;
                        var outfits=Resources.Load<MotionLibrary>("DayRiders");
                        foreach(var p in Day.team)
                        {
                            var actor=world.Rider(p.Body);
                            var skin=actor?.Root.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers[0] as SkinnedMeshRenderer;
                            if(!skin || actor.Id!=p.Name || actor.Level!=0 || skin.sharedMesh!=outfits.Find(p.Name).party)
                            {
                                Debug.LogError("Day failed at dance floor for "+p.Name);
                                Application.Quit(1);
                                yield break;
                            }
                        }
                        Shot("Party"); partyShot=true;
                    }
                    if(Day.Tick-rest<125 || room.Host && Day.Active!=4) continue;
                    bool ok=ski && queue && shared && SavePath==null && sawTuck && correctWinner;
                    if(online)
                    {
                        Debug.Log($"Online checked through tick {room.Checked} linked={SkiRelay.Linked}");
                        ok&=room.Online && room.Checked>0 && Day.Tick-room.Checked<3*Season.Hz;
                    }

                    Debug.Log($"DAY role={identity} helmet={ski} queue={queue} shared={shared} race={race} tick={Day.Tick} ok={ok}");
                    if(room.Host) File.Delete(file);
                    InputSystem.RemoveDevice(keys);
                    yield return end;
                    LeaveDay();
                    yield return end;
                    Application.Quit(ok?0:1);
                    yield break;
                }
            }
            Debug.LogError($"Day failed {identity} {Notice} {room?.day.Tick} {room?.day.Active} ski={ski} queue={queue} ride={ride}");
            Application.Quit(1);
        }

        IEnumerator Start()
        {
            if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ALPENGLOW_PLAYTEST")) ||
                Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowBenchmark")<0) yield break;
            string folder=Path.GetDirectoryName(regular.path);
            Directory.CreateDirectory(folder);
            Application.runInBackground=true;
            bool crowd=Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowCrowd")>=0;
            var samples=new FrameSample[15000];
            var end=new WaitForEndOfFrame();
            yield return end;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowDay")>=0)
            {
                yield return DayTest(folder,end);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowSurface")>=0)
            {
                yield return SurfaceTest(folder,end);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-alpenglowPan")>=0)
            {
                yield return PanTest(folder,end);
                yield break;
            }
            string file=Path.Combine(folder,"Benchmark.txt");
            File.WriteAllText(file,$"Alpenglow {Application.version} · {SystemInfo.graphicsDeviceName} · {SystemInfo.graphicsDeviceType} · "+
                $"{Screen.width} x {Screen.height} at {Screen.currentResolution.refreshRateRatio.value:0.##} Hz · {QualitySettings.names[QualitySettings.GetQualityLevel()]} · vSync {QualitySettings.vSyncCount} · target {Application.targetFrameRate}\n"+
                "Sunrise Traverse · seed 44 · 08:00 · 1x · first base then first skier · 30 s warm-up · two 60 s samples\n"+
                (crowd?"220 additional arrivals at opening, then ordinary demand and departures.\n":"Ordinary arrivals.\n"));
            double Now()=>Time.realtimeSinceStartupAsDouble;
            for(int trial=1;trial<=3;trial++)
            {
                SunriseTrip();
                if(!Visiting) { Debug.LogError("Cannot load benchmark invitation"); Application.Quit(1); yield break; }
                var sim=Game;
                var lift=Game.Chair(sim.net.trips[0].First);
                if(crowd)
                    while(sim.s.people.Count<220 && sim.Spawn(invited:true)!=null) { }
                StationView(lift.id,queue:true);
                Speed(1);
                yield return end;
                double start=Now();
                while(Now()-start<30) yield return end;
                for(int phase=0;phase<2;phase++)
                {
                    if(phase==1)
                    {
                        var skier=sim.s.people.Find(p=>p.mode==Activity.Ski);
                        Follow(skier?.id??0);
                        yield return end;
                    }
                    long ticks=sim.s.elapsed;
                    int count=0;
                    start=Now();
                    double last=start;
                    do
                    {
                        yield return end;
                        double now=Now();
                        samples[count++]=new FrameSample {
                            ms=(now-last)*1000,tick=sim.s.elapsed,people=sim.s.people.Count,queue=lift.waiting,
                            subject=Following?.id??0,activity=Following?.mode??Activity.Home,
                            models=Models,draws=Draws,focused=Application.isFocused,
                            boardings=sim.s.riders,descents=sim.s.laps
                        };
                        last=now;
                    }
                    while(last-start<60 && count<samples.Length);
                    var name=trial+"-"+(phase==0?"base":"rider");
                    var line=FormattableString.Invariant($"{name} · {lift.name} · {count} frames · {last-start:F3} real s · {(sim.s.elapsed-ticks)/30d:F3} game s");
                    File.AppendAllText(file,line+"\n");
                    var csv=new StringBuilder("ms,tick,people,queue,subject,activity,instances,batches,boardings,descents,focused\n");
                    for(int i=0;i<count;i++)
                    {
                        var a=samples[i];
                        csv.Append(a.ms.ToString("F4",CultureInfo.InvariantCulture)).Append(',').Append(a.tick).Append(',')
                            .Append(a.people).Append(',').Append(a.queue).Append(',').Append(a.subject).Append(',')
                            .Append(a.subject==0?"Base":a.activity.ToString()).Append(',').Append(a.models)
                            .Append(',').Append(a.draws).Append(',').Append(a.boardings).Append(',').Append(a.descents).Append(',').AppendLine(a.focused?"1":"0");
                    }
                    File.WriteAllText(Path.Combine(folder,name+".csv"),csv.ToString());
                }
                ReturnHome();
                yield return end;
            }
            File.AppendAllText(file,"Completed all three visits.\n");
            Application.Quit();
        }
    }
}
#endif
