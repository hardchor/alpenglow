using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        // Deterministic controller exercise filmed from the running game. Leave
        // physical devices alone. This is separate from the real-time benchmark.
        IEnumerable RecordTracks()
        {
            yield return wait;
            Check(Gamepad.all.Count==0,"use a test session without a physical controller");
            Click("quick-ski"); yield return wait;
            var run=g.Game.s.runs.First(r=>r.plan==5);
            Click("free-"+run.id); yield return wait;
            var frames=Directory.CreateDirectory(Path.Combine(dir,"frames")).FullName;
            float old=Time.captureDeltaTime;
            var first=InputSystem.AddDevice<Gamepad>();
            var second=InputSystem.AddDevice<Gamepad>();
            int frame=0;
            try
            {
                Time.captureDeltaTime=Season.Dt;
                for(int scene=0;scene<3;scene++)
                {
                    bool pair=scene==2;
                    Click("surface-"+(scene==0?1:scene==1?4:3)); yield return wait;
                    Click("sky-"+(scene==0?0:scene==1?2:1)); yield return wait;
                    Click("free-kit-"+(scene==1?1:0)); yield return wait;
                    if(pair) { Click("players-1"); yield return wait; }
                    Click("free-start"); yield return wait;
                    var q=g.Race;
                    Check(q!=null && (q.partner!=null)==pair && q.rider.board==(scene==1),"selected equipment");
                    for(int i=0;i<240 && q.count>0;i++) yield return null;
                    Check(q.count==0,"start gate");
                    int ticks=q.ticks;
                    for(int i=0;i<240;i++)
                    {
                        float steer=pair?i<13?-.52f:0:.87f*Mathf.Sin(i*.081f);
                        var pad=new GamepadState{leftStick=new Vector2(steer,0),rightTrigger=1};
                        InputSystem.QueueStateEvent(first,pad.WithButton(GamepadButton.South,pair));
                        if(pair)
                        {
                            var other=new GamepadState{leftStick=new Vector2(-steer,0),
                                rightTrigger=i>=13?1:0,leftTrigger=i<13?1:0};
                            InputSystem.QueueStateEvent(second,other.WithButton(GamepadButton.South));
                            if(i==12) Check(q.rider.bank<q.partner.rider.bank && q.rider.speed>q.partner.rider.speed,"independent sticks and triggers");
                        }
                        if(scene==1 && i==108) Click("free-camera");
                        ScreenCapture.CaptureScreenshot(Path.Combine(frames,$"frame-{frame++:D4}.png"));
                        yield return null;
                    }
                    File.AppendAllText(state,$"Scene {scene+1}   {q.ticks-ticks} ticks   {q.Form.turns} turns   {q.Form.spins} / {q.partner?.Form.spins??0} spins\n");
                    Check(q.ticks-ticks==240,"film clock");
                    Check(pair?q.Form.spins>0 && q.partner.Form.spins>0:q.Form.turns>0,"controller technique");
                    if(scene==1)
                    {
                        Click("free-camera"); yield return wait;
                        Click("free-camera"); yield return wait;
                    }
                    InputSystem.QueueStateEvent(first,new GamepadState());
                    InputSystem.QueueStateEvent(second,new GamepadState());
                    Click("free-exit"); yield return wait;
                }
            }
            finally
            {
                Time.captureDeltaTime=old;
                InputSystem.RemoveDevice(first);
                InputSystem.RemoveDevice(second);
            }
        }

        IEnumerable FirstTracks()
        {
            yield return wait;
            Picture("00-title"); yield return null;
            Click("title-settings"); yield return wait;
            Check(g.Root.Q("ski-blur")?.Q(className:"enabled")!=null,"motion blur defaults on in title settings");
            Check(g.Root.Q<SliderInt>("ski-roll").value==100,"full chase lean by default");
            Picture("title-blur"); yield return null;
            g.Root.Q<SliderInt>("ski-roll").value=45;
            Click("ski-blur"); yield return wait;
            Click("title-settings"); yield return wait;
            Click("quick-ski"); yield return wait;
            Check(g.Page=="Free" && g.Paused && g.Game.s.runs.Count==8 && g.SavePath.EndsWith("tracks.json"),"quick play isolated");
            Check(g.Root.Q("ski-blur").Q(className:"enabled")==null,"Free ski respects title opt-out");
            Check(g.Root.Q<SliderInt>("ski-roll").value==45,"Free ski respects title lean strength");
            g.Root.Q<SliderInt>("ski-roll").value=100;
            Click("ski-blur"); yield return wait;
            Picture("01-free"); yield return null;
            Click("next-piste"); yield return wait;
            Click("free-start"); yield return wait;
            Check(g.ChaseBlur==0,"no blur at the start gate");
            Check(g.Race.course.run==g.Game.s.runs[1],"quick next piste");
            Click("free-exit"); yield return wait;
            Click("previous-piste"); yield return wait;
            Click("free-start"); yield return wait;
            Check(g.Race.course.run==g.Game.s.runs[0],"quick previous piste");
            Click("free-exit"); yield return wait;
            foreach(var trial in g.Game.s.runs)
            {
                Click("free-"+trial.id); yield return wait;
                Click("free-start"); yield return wait;
                var p=g.Race.rider;
                var at=Camera.main.WorldToViewportPoint(g.Game.Terrain.Ground(p.pos,1));
                Check(at.z>0 && at.x>.28f && at.x<.72f && at.y>.25f && at.y<.75f,"start in frame "+trial.name);
                Picture("start-"+trial.plan); yield return null;
                Click("free-exit"); yield return wait;
            }
            // Accelerate the middle only. Update must cross the actual timing line.
            Click("free-"+g.Game.s.runs[0].id); yield return wait;
            Click("free-start"); yield return wait;
            var first=g.Race;
            var ropes=g.Game.s.lifts.Select(l=>l.rope).ToArray();
            int clock=g.Game.s.tick;
            // Sample a loaded edge with real steering, then check the accessible camera options.
            for(int i=0;i<180 && first.Progress<.3f;i++) first.Step(new Control(-1,0,true,false));
            var pad=InputSystem.AddDevice<Gamepad>();
            try
            {
                InputSystem.QueueStateEvent(pad,new GamepadState{leftStick=Vector2.right});
                yield return new WaitForSecondsRealtime(.32f);
                float roll=Mathf.DeltaAngle(0,Camera.main.transform.eulerAngles.z);
                File.AppendAllText(state,$"Right edge {first.rider.bank:F2}, roll {roll:F2}, FOV {Camera.main.fieldOfView:F2}\n");
                Check(roll<=-3.5f && roll>=-10.01f,"loaded right turn should visibly bank the chase camera "+roll);
                Check(g.RiderGap(first.rider)<.01f,"grounded carve");
                Check(int.TryParse(g.Root.Q<Label>("ski-speed")?.text,out int speed) &&
                    Mathf.Abs(speed-first.rider.speed*3.6f)<6,"visible speed in km/h");
                File.AppendAllText(state,$"Turn at {speed} km/h   chase roll {roll:F2} degrees   ground gap {g.RiderGap(first.rider):F4} m\n");
                Picture("carve"); yield return null;
                Click("free-pause"); yield return wait;
                Click("toggle-lean"); yield return wait;
                Check(Mathf.Abs(Mathf.DeltaAngle(0,Camera.main.transform.eulerAngles.z))<.02f,"horizon lock");
                Click("toggle-lean"); yield return wait;
                Check(g.Root.Q<Button>("toggle-lean").text=="Lean 100%","pause restores lean strength");
                Check(g.Root.Q<Button>("toggle-blur").text=="Blur on","pause reflects Free ski setting");
                Click("free-pause"); yield return wait;
                InputSystem.QueueStateEvent(pad,new GamepadState{rightTrigger=1});
                yield return new WaitForSecondsRealtime(.55f);
                var shader=Resources.Load<Shader>("DownhillBlur");
                Check(shader && shader.isSupported && g.ChaseBlur>.25f && g.ChaseBlur<=1 &&
                    Resources.FindObjectsOfTypeAll<Material>().Any(m=>m.shader==shader && m.GetFloat("_Strength")>.25f),
                    "solo chase sends speed to the blur shader");
                Check(Camera.main.fieldOfView>60 && Camera.main.fieldOfView<=65,"chase opens up at speed");
                Picture("speed"); yield return null;
                Click("free-camera"); yield return wait;
                Check(g.ChaseBlur==0,"helmet view stays clear");
                var kit=g.RiderRoot(first.rider).GetComponentInChildren<SkinnedMeshRenderer>();
                var tips=kit.sharedMesh;
                Check(tips.name=="Helmet equipment" && tips.GetIndexCount(0)>0,"helmet keeps the skis");
                Picture("helmet"); yield return null;
                Click("free-camera"); yield return wait;
                Check(g.ChaseBlur==0,"wide view stays clear");
                Check(kit.sharedMesh.GetIndexCount(0)>tips.GetIndexCount(0),"wide restores the rider");
                Click("free-camera"); yield return wait;
                Check(g.ChaseBlur>0,"return to chase restores blur");
                Click("free-pause"); yield return wait;
                Check(g.ChaseBlur==0,"pause removes motion blur");
                Click("toggle-blur"); yield return wait;
                Click("free-pause"); yield return wait;
                Check(first.rider.speed>13 && g.ChaseBlur==0,"blur stays off at speed after resume");
            }
            finally { InputSystem.RemoveDevice(pad); }
            for(int i=0;i<1300 && first.Progress<.93f;i++)
                first.Step(new Control(-1,i%52<26?.68f:-.68f,true,false));
            float finishDeadline=Time.realtimeSinceStartup+9;
            while(!first.Complete && Time.realtimeSinceStartup<finishDeadline) yield return null;
            yield return wait;
            Check(first.Complete && !first.timeout && first.Form.points>0 && g.Root.Q("next-lift")!=null,"solo finish offers another lift");
            float score=first.Score;
            yield return new WaitForSecondsRealtime(1.6f);
            Check(first.Score==score && first.rider.speed==0 && first.course.finish.Along(first.rider.pos)>0,"braking beyond the line leaves result intact");
            Picture("valley"); yield return null;
            var target=g.Root.Q<Label>("next-piste-name").text;
            Click("next-destination"); yield return wait;
            Check(target!=g.Root.Q<Label>("next-piste-name").text,"change lift");
            Click("previous-destination"); yield return wait;
            Click("next-lift"); yield return wait;
            Check(g.Root.Q("skip-ride")!=null,"lift departs");
            Click("ride-pause"); yield return wait;
            Vector3 stop=Camera.main.transform.position;
            yield return wait;
            Check(g.Paused && Camera.main.transform.position==stop,"pause holds the lift");
            Click("ride-pause"); yield return new WaitForSecondsRealtime(2.5f);
            Check(Vector3.Distance(stop,Camera.main.transform.position)>5,"ride follows the cable");
            Picture("chair"); yield return null;
            Click("skip-ride"); yield return wait;
            Check(g.Race!=first && g.Race.course.run!=first.course.run && g.Race.rider.board==first.rider.board,"new piste and same kit");
            Check(g.Root.Q<Label>("ski-points")?.text==first.Form.points.ToString(),"points continue");
            Check(clock==g.Game.s.tick && ropes.SequenceEqual(g.Game.s.lifts.Select(l=>l.rope)),"practice leaves clock and lifts alone");
            Picture("next-run"); yield return null;
            var nextRun=g.Race;
            for(int i=0;i<1800 && nextRun.Progress<.95f;i++)
                nextRun.Step(new Control(-1,0,true,false));
            float limit=Time.realtimeSinceStartup+36;
            while(g.Race==nextRun && Time.realtimeSinceStartup<limit) yield return null;
            Check(g.Race!=nextRun && g.Race.course.run!=first.course.run && g.Race.course.run!=nextRun.course.run,
                "automatic lift connects to a third piste");
            Click("free-retry"); yield return wait;
            Check(g.Root.Q<Label>("ski-points")?.text==(first.Form.points+nextRun.Form.points).ToString(),"retry keeps only completed runs");
            Click("free-exit"); yield return wait;
            var run=g.Game.s.runs.First(r=>r.plan==5);
            Click("free-"+run.id); yield return wait;
            Click("players-1"); yield return wait;
            Click("surface-3"); yield return wait;
            Click("sky-1"); yield return wait;
            Picture("02-park"); yield return null;
            Click("free-start"); yield return wait;
            var pair=g.Race; var other=pair?.partner;
            Check(other!=null && other.rider.board && !pair.rider.board && Camera.main.rect.width==.5f,"two active cameras and separate riders");
            var keyboard=InputSystem.AddDevice<Keyboard>();
            try
            {
                float until=Time.realtimeSinceStartup+9;
                while(pair.count>0 && Time.realtimeSinceStartup<until) yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.A,Key.RightArrow,Key.DownArrow));
                yield return new WaitForSecondsRealtime(.42f);
                Check(pair.rider.bank<other.rider.bank && pair.rider.speed>other.rider.speed,"keyboard split");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.UpArrow,Key.LeftShift,Key.RightShift));
                yield return new WaitForSecondsRealtime(1.02f);
                Picture("03-split"); yield return null;
                Click("free-pause"); yield return wait;
                int freeze=pair.ticks;
                yield return wait;
                Check(freeze==pair.ticks && g.Paused,"both stop");
                Click("free-pause"); yield return wait;
                int frames=0; float start=Time.realtimeSinceStartup;
                while(Time.realtimeSinceStartup<start+3) { frames++; yield return null; }
                File.AppendAllText(state,$"Split screen   {Screen.width} x {Screen.height}   {frames/(Time.realtimeSinceStartup-start):0.0} fps   {g.Models} instances   {g.Draws} batches\n");
                Picture("04-jump"); yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                // Shorten the trip, leaving the last part to the actual Update loop.
                for(int n=0;n<4800 && pair.Progress<.93f && other.Progress<.93f;n++)
                {
                    pair.Step(new Control(-1,0,true,false,true));
                    other.Step(new Control(-3,0,true,false,true));
                }
                until=Time.realtimeSinceStartup+16;
                while(!pair.Complete && Time.realtimeSinceStartup<until) yield return null;
                yield return wait;
                Check(pair.Complete && !pair.timeout && !other.timeout && run.records.Count==2,"two finishers get separate records");
                Picture("05-results"); yield return null;
                Click("free-replay"); yield return wait;
                Check(g.Root.Q<Button>("free-camera")!=null && other.ghost.metres>0,"two replay riders");
                Click("free-exit"); yield return wait;
                Check(g.Race==null && Camera.main.rect.width==1 && g.Paused && g.Page=="Free","leave split");
                Click("players-0"); yield return wait;
                Click("surface-4"); yield return wait;
                Click("sky-2"); yield return wait;
                Click("free-start"); yield return wait;
                Click("free-camera"); yield return wait;
                Picture("06-helmet"); yield return null;
                Click("free-camera"); yield return wait;
                Picture("07-storm"); yield return null;
                Click("free-camera"); yield return wait;
                Click("free-exit"); yield return wait;
                Click("sky-0"); yield return wait;
                Click("free-start"); yield return new WaitForSecondsRealtime(3);
                Picture("08-powder"); yield return null;
                Click("free-exit"); yield return wait;
                Click("players-1"); yield return wait;
                Click("peaks"); yield return wait;
                for(int heat=0;heat<3;heat++)
                {
                    var q=g.Race; var partner=q.partner;
                    Check(partner!=null && q.course.run.plan==(heat==0?0:heat==1?5:2),"tour leg "+heat);
                    while(!q.Complete && q.Progress<.94f && partner.Progress<.94f)
                    {
                        float steer=heat==0?(q.ticks%60<30?.72f:-.72f):0;
                        q.Step(new Control(-1,steer,true,false,heat==1));
                        partner.Step(new Control(-3,-steer,true,false,heat==1));
                    }
                    until=Time.realtimeSinceStartup+13;
                    while(!q.Complete && Time.realtimeSinceStartup<until) yield return null;
                    yield return wait;
                    Check(q.Complete,"tour leg finishes");
                    Picture("tour-"+heat); yield return null;
                    Click(heat==2?"tour-end":"next-peak"); yield return wait;
                }
                Check(g.Game.s.teamStars>=12 && g.Page=="Free" && Camera.main.rect.width==1,"tour restores free ski");
                var total=g.Game.s.teamStars;
                Click("players-0"); yield return wait;
                string path=g.SavePath;
                Click("free-back"); yield return wait;
                Check(g.Title && File.Exists(path),"practice saved");
                Click("quick-ski"); yield return wait;
                Check(g.Game.s.runs.First(r=>r.plan==5).records.Count==2 && g.Game.s.teamStars==total,"shared record book survives relaunch");
                Click("close"); yield return wait;
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            Click("career"); yield return wait;
            Check(g.Game.InCareer && g.Paused && g.Game.s.lifts.Count==1 && g.SavePath.EndsWith("career.json"),"new career");
            Picture("09-inherit"); yield return null;
            Click("style-1"); yield return wait;
            Picture("10-today"); yield return null;
            Click("office-1"); yield return wait;
            Picture("11-expand"); yield return null;
            Click("office-2"); yield return wait;
            Picture("12-legacy"); yield return null;
            Click("office-0"); yield return wait;
            var game=g.Game;
            var school=game.Construct(game.Plots("school",game.s.lifts[0].bottom).First());
            Check(school!=null,"build a ski school");
            var cafe=game.Construct(game.Plots("cafe",game.s.lifts[0].bottom).First());
            Check(cafe!=null,"build cafe");
            Click("winter-calendar"); yield return wait;
            Click("winter-enter"); yield return wait;
            Picture("broadcast"); yield return null;
            Click("bid-high"); yield return wait;
            Check(game.s.career.bid>game.RivalBid,"broadcast pledge");
            g.Open("Career"); yield return wait;
            Click("open-gates");
            float openDeadline=Time.realtimeSinceStartup+2;
            while(!game.s.opening && Time.realtimeSinceStartup<openDeadline) yield return null;
            Check(!g.Paused && game.s.opening && g.Page==null,$"open gates paused={g.Paused} page={g.Page} opening={game.s.opening}");
            g.Open("Stories"); yield return wait;
            Click("start-class"); yield return wait;
            Check(g.Following?.Instructor==true,"follow Leni");
            var pupil=game.s.people.First(p=>p.school>0 && !p.Instructor);
            g.Follow(pupil.id); yield return wait;
            Click("pin"); yield return wait;
            Check(game.Story(pupil)!=null,"pupil saved");
            Click("story"); yield return wait;
            Picture("13-journal"); yield return null;
            Click("watch-favourite"); yield return wait;
            Check(g.Following==pupil,"pupil found again");
            g.Speed(0);
            // The queue and chair ride vary with the frame when the class departs.
            // Observe the tracked pupil actually skiing down the lesson piste.
            int deadline=game.s.tick+3*Season.Hour;
            while(game.s.tick<deadline && pupil.school>0 &&
                  (pupil.mode!=Activity.Ski || pupil.metres<15)) game.Step();
            Check(pupil.school>0 && pupil.mode==Activity.Ski && pupil.metres>=15,
                $"class on slope (seed {game.s.winter.seed}, tick {game.s.tick}, {pupil.mode}, {pupil.metres:0.0} m)");
            yield return new WaitForSecondsRealtime(1);
            Picture("14-lesson"); yield return null;
            g.Open("Menu"); yield return wait;
            Click("menu-title"); yield return wait;
            Check(g.Title,"career save");
            Click("career"); yield return wait;
            Check(g.Game.s.favourites.Count==1 && g.Game.s.career.style==1 && g.Game.s.people.Any(p=>p.Instructor),"career load");
            g.Open("Play"); yield return wait;
            Click("to-Free"); yield return wait;
            Check(g.Root.Q<Button>("surface-3")==null && g.Game.InCareer,"resort keeps actual conditions");
            Click("free-start"); yield return wait;
            Check(g.Race?.free==true && g.Race.partner==null,"ski your own piste");
            Click("free-exit"); yield return wait;
            Check(g.Paused && g.Game.InCareer && g.Page=="Free","career still paused");
            game=g.Game;
            game.Advance(3*Season.MidnightToMorning-game.s.tick);
            Check(game.s.career.village[Season.Home]>=40,"village celebrated");
            g.Open("Career"); yield return wait;
            Click("office-2"); yield return wait;
            Click("village-view-2"); yield return wait;
            game.Advance(Season.Hour*9);
            yield return wait;
            Picture("15-festival"); yield return null;
            game.Advance(Season.MidnightToMorning-game.s.tick);
            game.s.cash+=60000;
            Check(game.Acquire(Season.Ridge,false) && game.Build(1),"unlock and build");
            var high=game.s.runs.First(p=>p.plan==1);
            g.Inspect(high.id); yield return wait;
            Click("piste-2"); yield return wait;
            Picture("16-park-build"); yield return null;
            Click("park-build"); yield return wait;
            Check(high.park,"park shaped");
            Click("piste-0"); yield return wait;
            Click("ski-this"); yield return wait;
            Click("free-start"); yield return wait;
            Check(g.Race.Category/4==3 && !g.Race.rider.board,"ski the new jumps");
            Click("free-exit"); yield return wait;
            game.Advance(4*Season.Hour);
            Check(game.s.career.summitDay>0,"summit reached");
            g.Open("Career"); yield return wait;
            Click("office-2"); yield return wait;
            Picture("17-milestones"); yield return null;

            // The speed controls also open the gates without closing the office.
            g.Play(career:true); yield return wait;
            Click("style-1"); yield return wait;
            Click("speed8"); yield return new WaitForSecondsRealtime(.55f);
            Check(g.Game.s.opening && g.Game.s.people.Count>0 && g.Root.Q<Button>("career-guest")!=null &&
                g.Root.Q<Button>("first-run")==null && g.Root.Q<Button>("open-gates")?.text=="Back to resort","live career actions after 8x start");
            Picture("18-open"); yield return null;
            g.Speed(0); yield return new WaitForSecondsRealtime(.4f);
            Check(g.Root.Q<Button>("open-gates")?.text=="Resume","career recognises pause");
        }
    }
}
