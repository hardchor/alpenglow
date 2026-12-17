using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckFleet()
        {
            v=Valley.Read();
            count=0;
            Fleet();
            Debug.Log($"PASS crews    {count} checks");
        }
        static void Fleet()
        {
            for(int i=0;i<8;i++)
            {
                var g=Resort(i,90000);
                var r=g.s.runs[0];
                var s=g.s;
                s.opening=true;
                s.tick=Season.LastLift+1;
                r.quality=36;
                Check(!g.Request(r) && g.AdjustFleet(1) && !g.Request(r) && g.Staff(1),"pairing "+i);
                Check(g.Request(r) && !r.Open && g.net.trips.Count==0,"access "+r.name+" "+g.Message);
                Check(!g.AdjustFleet(-1) && !g.Staff(-1),"reserved teams");
                var job=g.Job(r.id);
                Check(job.Count%2==0,"return passes");
                g.Advance(300);
                Check(job.Working && job.metres>0 && r.quality>36,"in progress "+i);
                var loaded=Season.Restore(v,g.Save());
                var live=loaded.Job(r.id);
                Check(live.pass==0 && live.pos==job.pos && live.metres==job.metres && !loaded.s.runs[0].Open,"restore "+i);
                int turns=0;
                for(int tick=0;tick<20500 && loaded.Busy>0;tick++)
                {
                    if(live.phase==WorkPhase.Turning) turns++;
                    loaded.Step();
                }
                r=loaded.s.runs[0];
                Debug.Log($"TRACE fleet {i} {r.name} {job.Count} passes   {turns} turning ticks   {loaded.Clock}");
                Check(loaded.Busy==0 && r.quality==100 && r.Open && loaded.s.groomed==1 && r.groomedOn==1,"finish "+i+" "+loaded.Message);
                Check(Abs(turns-(job.Count-1)*75)<=job.Count && loaded.net.trips.Count==1,"turns and reopen "+i);
            }
            var real=Resort();
            real.Advance(3500);
            PrintState(real,"saving");
            var snapshot=real.Save();
            var restored=Season.Restore(v,snapshot);
            Debug.Log($"TRACE snapshot count {real.s.people.Count} to {restored.s.people.Count} riders {real.s.riders} to {restored.s.riders} cash {real.s.cash:R} to {restored.s.cash:R} bytes {snapshot.Length}");
            Check(real.s.people.Count==restored.s.people.Count && real.s.riders==restored.s.riders && Math.Abs(real.s.cash-restored.s.cash)<.00001,"people restored");
            Check(real.snow.Pack()==restored.snow.Pack(),"wear restored");
            real.Advance(600); restored.Advance(600);
            PrintState(restored,"loaded");
            Check(real.s.laps==restored.s.laps && Math.Abs(real.s.books.Net-restored.s.books.Net)<.00001,"resume behaviour");
            string folder=Path.Combine(Path.GetTempPath(),"Glemmtal-test-"+Guid.NewGuid().ToString("N"));
            var slot=new SaveSlot(Path.Combine(folder,"editor-test.json"));
            try
            {
                slot.Write(real);
                int expected=real.s.tick;
                real.Advance(30);
                slot.Write(real);
                Check(slot.Read(v).s.tick==expected+30,"slot write");
                File.WriteAllText(slot.path,"truncated");
                var recovery=slot.Read(v);
                Check(slot.Recovered && recovery.s.tick==expected,"backup recovery");
                slot.Write(recovery);
                Check(File.ReadAllText(slot.path+".damaged")=="truncated" && slot.Read(v).s.tick==expected,"retain damaged original");
            }
            finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
        }
    }
}
