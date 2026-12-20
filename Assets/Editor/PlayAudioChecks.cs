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
        IEnumerable AudioChecks()
        {
            var index=JsonUtility.FromJson<ResortRecordings.Index>(Resources.Load<TextAsset>("Recordings/Catalog").text);
            int total=0;
            foreach(var cue in index.cues)
            {
                var type=cue.mode=="music"?AudioClipLoadType.Streaming:
                    cue.mode=="loop"?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
                foreach(string take in cue.takes)
                {
                    var clip=Resources.Load<AudioClip>("Recordings/"+take);
                    Check(clip && clip.frequency==48000 && clip.channels==(cue.mode=="music"?2:1) && clip.loadType==type,take);
                    total++;
                }
            }
            Check(total>=86,"Incomplete recording library");
            var snow=new Snowpack.Cell(1,Vector2.zero){rough=.4f,icy=.3f,fresh=.1f};
            string Surface(bool board)=>ResortRecordings.Surface(board,snow,true);
            Check(Surface(false)=="ski-ice" && Surface(true)=="board-ice","Ice takes precedence");
            snow.icy=0;
            Check(Surface(false)=="ski-moguls" && Surface(true)=="board-powder","Bumps only affect skis");
            snow.rough=0;
            Check(Surface(false)=="ski-powder","New powder");
            snow.fresh=1;
            Check(Surface(false)=="ski-packed" && Surface(true)=="board-packed","Combed pistes");
            Check(ResortRecordings.Surface(false,null,true)=="ski-packed","Outside a piste");
            AudioSource[] Sources()=>g.GetComponentsInChildren<AudioSource>();
            AudioSource Playing(string id)=>Sources().FirstOrDefault(a=>a.isPlaying && a.clip &&
                (a.clip.name==id || a.clip.name.StartsWith(id+"-")));
            var keyboard=InputSystem.AddDevice<Keyboard>();
            try
            {
                // In batch mode the game view never receives foreground focus.
                g.PreviewAudio=true;
                yield return wait;
                var theme=Playing("first-chair");
                Check(g.Title && theme && theme.loop && theme.spatialBlend==0 && theme.volume>0,"First Chair on title");
                Check(Playing("Wind") && !Playing("applause"),"Mountain air without stage events");
                var intro=new float[2048];
                float level=0,limit=Time.unscaledTime+2;
                while(level<.0001f && Time.unscaledTime<limit)
                {
                    theme.GetOutputData(intro,0);
                    level=Mathf.Max(level,Mathf.Max(intro));
                    yield return null;
                }
                Check(level>.0001f,"Audible title track");
                var quit=g.Root.Q<Button>("title-quit");
                var toggle=g.Root.Q<Button>("title-sound");
                Check(quit!=null && toggle!=null && quit.enabledInHierarchy && quit.worldBound.width>60 &&
                    quit.worldBound.xMax<=g.Root.worldBound.xMax && !quit.worldBound.Overlaps(toggle.worldBound),
                    "Sound and Quit are visible and separate");
                Picture("menu-music"); yield return null;
                Click("title-settings"); yield return wait;
                Check(g.Root.Query<Button>(className:"start-choice").ToList().Count==5 &&
                    !g.Root.Q("fullscreen").worldBound.Overlaps(g.Root.Q("career").worldBound),"Five modes clear of settings");
                Picture("menu-options"); yield return null;
                Click("fullscreen"); yield return wait;
                Check(g.Root.Q("fullscreen").Q(className:"enabled")==null,"Windowed preference");
                Click("fullscreen"); yield return wait;
                Click("narration"); yield return wait;
                Click("title-settings"); yield return wait;
                Click("title-sound");
                yield return wait;
                float position=theme.time;
                Check(position>0 && !Sources().Any(a=>a.isPlaying) &&
                    g.Root.Q<Button>("title-sound").Q(className:"mute-slash")!=null,"Mute the menu");
                Picture("menu-muted"); yield return null;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.V));
                yield return wait;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return wait;
                Check(theme.isPlaying && theme.time>position && theme.time<position+1.5f &&
                    g.Root.Q<Button>("title-sound").Q(className:"mute-slash")==null,"V resumes the title music");
                g.Game.s.tick=7*Season.Hour;
                var demo=g.Game;
                yield return wait;
                Check(demo!=g.Game && theme.isPlaying && theme.time>position,"Title music survives demo restart");
                File.AppendAllText(state,$"First Chair on title, sample peak {level:0.0000}, wind, mute, resume and demo rollover\n");
                g.Play(career:true); yield return wait;
                Check(!Playing("Inheritance"),"Narration off at launch");
                g.Open("Menu"); yield return wait;
                Click("options"); yield return wait;
                Click("settings-1"); yield return wait;
                Picture("sound-settings"); yield return null;
                Click("narration"); yield return wait;
                g.Play(career:true); yield return wait;
                Check(Playing("Inheritance") && g.Paused,"Opening line before unpausing career");
                g.Open("Menu"); yield return wait;
                Click("options"); yield return wait;
                Click("settings-1"); yield return wait;
                Click("toggle-sound"); yield return wait;
                Check(!Playing("Inheritance"),"Mute stops narration");
                Click("toggle-sound"); yield return wait;
                Check(!Playing("Inheritance"),"Unmute does not repeat line");
                Check(g.Save(false),"Save narrated career");
                g.Play(restore:true,career:true); yield return wait;
                Check(!Playing("Inheritance") && g.Game.s.career.narrationHeard==1,"Reload remembers narration");
                g.Game.ChooseStyle(1);
                for(int i=0;i<Season.Hour*2 && !g.Game.s.people.Any(p=>p.mode==Activity.Ski);i++) g.Game.Step();
                var skier=g.Game.s.people.First(p=>p.mode==Activity.Ski);
                g.Follow(skier.id); g.Speed(1); yield return wait;
                Check(Playing("Guest") && g.Game.s.career.narrationHeard==3,"First followed skier");
                g.Play(restore:true,career:true); yield return wait;
                g.Game.ChooseStyle(1);
                g.Game.s.tick=Season.LastLift-1;
                g.Speed(1); yield return wait;
                Check(Playing("Dusk"),"Last lift");
                g.Play(true);
                g.Speed(0);
                g.Open("Music");
                yield return wait;
                Check(!Sources().Any(a=>a.isPlaying),"Title audio stops in a paused season");
                Check(index.cues.Where(c=>c.mode=="music").All(c=>g.Root.Q<Button>("song-"+c.id)!=null),"Set list");
                Click("song-first-chair");
                yield return wait;
                var song=Playing("first-chair");
                Check(song && !song.loop && song.spatialBlend==0 && song.volume>0 && song.time>0,"First Chair playback");
                Animator Member(string id)=>GameObject.Find(id+" placement")?.GetComponentInChildren<Animator>();
                var drums=Member("StageDrummer");
                var keys=Member("StageKeytar");
                var lead=Member("StageGuitarist");
                Check(drums && keys && lead && new[]{drums,keys,lead}.All(a=>
                    a.GetComponentsInChildren<SkinnedMeshRenderer>().Length==3 &&
                    a.GetCurrentAnimatorStateInfo(0).IsName("Verse")),"Live trio and skinned levels");
                var stick=drums.GetComponentsInChildren<Transform>().First(t=>t.name=="Tip_L");
                var initial=stick.position;
                Picture("concert");
                float start=song.time;
                double clock=AudioSettings.dspTime;
                g.Speed(8);
                var samples=new float[2048];
                float peak=0;
                float timeout=Time.unscaledTime+2;
                while(AudioSettings.dspTime-clock<.85 && Time.unscaledTime<timeout)
                {
                    song.GetOutputData(samples,0);
                    peak=Mathf.Max(peak,Mathf.Max(samples));
                    yield return null;
                }
                Check(peak>.0001f,"Music sample output");
                Check(Vector3.Distance(initial,stick.position)>.001f,"Drumstick follows the recording");
                Check(Mathf.Abs(drums.GetCurrentAnimatorStateInfo(0).normalizedTime-song.time/4)<.08f,"Band tempo at 8x");
                Check(song.pitch==1 && System.Math.Abs((song.time-start)-(AudioSettings.dspTime-clock))<.17,"Tempo at 8x");
                g.Speed(1);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.V));
                yield return wait;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return wait;
                float offset=song.time;
                Check(new[]{drums,keys,lead}.All(a=>a.GetCurrentAnimatorStateInfo(0).IsName("Rest")),"Muted musicians rest");
                Check(!song.isPlaying && offset>0 && !Sources().Any(a=>a.isPlaying),"V mute");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.V));
                yield return wait;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                yield return wait;
                Check(song.isPlaying && song.time>offset && song.time<offset+1.5f,"V resumes at offset");
                song.time=13;
                yield return wait;
                Check(drums.GetCurrentAnimatorStateInfo(0).IsName("Break"),"Seek to the First Chair break");
                song.time=59.22f;
                yield return wait;
                Check(drums.GetCurrentAnimatorStateInfo(0).IsName("Rest"),"Silent tail");
                song.time=song.clip.length-.5f;
                yield return new WaitForSecondsRealtime(1.35f);
                Check(Playing("northern-lights")==song && song.time>0,"Next song after natural end");
                Check(Playing("applause"),"Applause between songs");
                g.Speed(0);
                yield return wait;
                Check(!Sources().Any(a=>a.isPlaying),"Paused mix");
                var held=stick.position;
                yield return wait;
                Check(Vector3.Distance(held,stick.position)<.00001f && !drums.GetCurrentAnimatorStateInfo(0).IsName("Rest"),"Pause holds the performance");
                var lift=g.Game.s.lifts.First(l=>l.spinning && l.type=="gondola");
                g.Inspect(lift.id); yield return wait;
                Click("terminal-"+lift.id);
                g.Speed(1);
                yield return new WaitForSecondsRealtime(.75f);
                var motor=Playing("lift-drive");
                Check(motor && motor.loop && motor.spatialBlend==1 && motor.volume>0,"Positional terminal drive");
                float until=Time.unscaledTime+lift.cable.spacing/lift.Speed+1;
                while(!Playing("gondola-door") && Time.unscaledTime<until) yield return null;
                Check(Playing("gondola-door"),"Cabin arrives at the platform");
                g.Open("Transit"); yield return wait;
                var bus=g.Game.NextBus(0,1).bus;
                Check(bus!=null,"Bus route");
                Click("bus-0-east");
                bus.hold=3; bus.door=.68f;
                g.Speed(1);
                yield return wait;
                var engine=Playing("bus-idle");
                Check(engine && engine.loop && engine.spatialBlend==0 && Playing("bus-brake") && !Playing("bus-door"),"Coach stop");
                Check(!song.isPlaying,"Music beyond stage");
                yield return new WaitForSecondsRealtime(.66f);
                var door=Playing("bus-door");
                Check(door && !door.loop,"Doors after brakes");
                bus.door=.15f;
                yield return new WaitForSecondsRealtime(.36f);
                Check(Sources().Count(a=>a.isPlaying && a.clip && a.clip.name.StartsWith("bus-door"))<=1 &&
                    (!Playing("bus-door") || Playing("bus-door")==door),"No duplicate door cue during boarding");
                bus.hold=0;
                yield return new WaitForSecondsRealtime(.88f);
                Check(Playing("bus-drive"),"Bus departure");
                g.Open("Music"); yield return wait;
                Click("song-last-bus"); yield return wait;
                Check(Playing("last-bus"),"Final song selected");
                string music=Path.Combine(Path.GetDirectoryName(g.SavePath),"Music");
                Directory.CreateDirectory(music);
                string file=Path.Combine(music,"Test-"+System.Guid.NewGuid().ToString("N")+".wav");
                File.Copy("Assets/Resources/Recordings/gear.wav",file);
                try
                {
                    g.Open("Music"); yield return wait;
                    Click(Path.GetFileName(file));
                    yield return new WaitForSecondsRealtime(.52f);
                    Click("Watch the band"); yield return wait;
                    Check(song.isPlaying && song.loop && song.clip.name==Path.GetFileNameWithoutExtension(file),"Local WAV");
                    g.Open("Music"); yield return wait;
                    Click("song-last-bus"); yield return wait;
                    Check(Playing("last-bus")==song && !song.loop,"Return to house set");
                }
                finally { File.Delete(file); }
                g.Game.s.tick=Season.LastDance;
                yield return wait;
                Check(!song.isPlaying && !Member("StageGuitarist") && !Member("StageDrummer") && !Member("StageKeytar"),"Curfew");
                Check(Sources().Length<=29,"Bounded source count");
                File.AppendAllText(state,$"{total} recordings, music peak {peak:0.000}, surfaces, set changes, V, tempo, pause, gondola, bus stop, local override, 23:00\n");
            }
            finally
            {
                g.PreviewAudio=false;
                InputSystem.RemoveDevice(keyboard);
            }
        }
    }
}
