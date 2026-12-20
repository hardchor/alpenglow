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
