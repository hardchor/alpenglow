using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckCourse()
        {
            v=Valley.Read(); count=0;
            CourseMarkers();
            Debug.Log($"PASS course geometry    {count} checks");
        }
        static void CourseAssets()
        {
            var g=Resort(1);
            var course=g.SurveyCourse(g.s.runs[0]);
            int levels=0,pivots=0,painted=0;
            float error=0;
            foreach(string id in new[]{"StartLine","FinishArch","SlalomRed","SlalomBlue","NightGateRed","NightGateBlue"})
            {
                bool goal=id=="FinishArch",start=id=="StartLine";
                var gate=start?course.start:goal?course.finish:course.gates[0];
                var frame=new RaceFrame(g,gate,id);
                var model=Resources.Load<GameObject>("Models/"+id);
                foreach(var lod in model.GetComponent<LODGroup>().GetLODs())
                {
                    int stems=0,body=0,ink=0;
                    foreach(var render in lod.renderers)
                    {
                        var local=model.transform.worldToLocalMatrix*render.transform.localToWorldMatrix;
                        var mesh=render.GetComponent<MeshFilter>().sharedMesh;
                        Check(mesh.isReadable,"Race mesh readable "+mesh.name);
                        if(render.name.Contains("Pole_"))
                        {
                            var pivot=(frame.pose*frame.Pole(local,1.52f)).MultiplyPoint3x4(Vector3.zero);
                            var foot=new Vector2(pivot.x,pivot.z);
                            error=Max(error,Abs(Abs(gate.Side(foot))-gate.half),Abs(gate.Along(foot)));
                            error=Max(error,Abs(pivot.y-g.snow.Top(foot)-.161f));
                            pivots++; stems++;
                            continue;
                        }
                        body++;
                        if(!start && !goal) continue;
                        foreach(var p in mesh.vertices)
                        {
                            var v=local.MultiplyPoint3x4(p);
                            if(!start && (v.y<.11f || v.y>.125f || Abs(v.z)>.6f)) continue;
                            var pos=frame.pose.MultiplyPoint3x4(frame.Fit(v));
                            var foot=new Vector2(pos.x,pos.z);
                            error=Max(error,Abs(pos.y-g.snow.Top(foot)-.025f));
                            ink++; painted++;
                        }
                    }
                    Check(body==1 && (stems==2 || stems==0),"Whole race assembly "+id);
                    if(start || goal) Check(ink>30,"Dyed snow at every distance for "+id);
                    levels++;
                }
            }
            Debug.Log($"TRACE {levels} course assemblies, {pivots} flex stems, {painted} stripe vertices, worst {error:F5} m");
            Check(levels>=18 && pivots>=16 && painted>256 && error<.002f,"Imported flex stems and stripes match the slope");
        }
        static void CourseMarkers()
        {
            CourseAssets();
            foreach(var id in new[]{"AvalancheWarning","Closure"})
            {
                var model=Resources.Load<GameObject>("Models/"+id);
                foreach(var lod in model.GetComponent<LODGroup>().GetLODs())
                    foreach(var render in lod.renderers)
                        Check(render.GetComponent<MeshFilter>().sharedMesh.isReadable,
                            "both warning posts and the barrier arms must follow the terrain: "+render.name);
            }
            float worst=0,paint=0;
            int feet=0;
            for(int plan=0;plan<8;plan++)
            {
                var g=Resort(plan);
                var course=g.SurveyCourse(g.s.runs[0]);
                void Inspect(Gate gate,string id,float width)
                {
                    var frame=new RaceFrame(g,gate,id);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var pc=gate.pos+Right(gate.dir)*gate.half*sign;
                        var expected=new Vector3(pc.x,g.snow.Top(pc)+(id=="StartLine"?.025f:0),pc.y);
                        var origin=frame.pose.MultiplyPoint3x4(frame.Fit(new Vector3(sign*width,0,0)));
                        worst=Max(worst,Vector3.Distance(origin,expected));
                        feet++;
                    }
                    if(id!="StartLine" && id!="FinishArch") return;
                    for(int i=-24;i<=24;i++)
                    {
                        var p=frame.pose.MultiplyPoint3x4(frame.Fit(new Vector3(width*i/24,.117f,.05f)));
                        float dy=p.y-g.snow.Top(new Vector2(p.x,p.z));
                        paint=Max(paint,Abs(dy-.025f));
                    }
                }
                Inspect(course.start,"StartLine",5.6f);
                Inspect(course.finish,"FinishArch",8);
                var finish=course.finish;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 last=default;
                    float gap=0;
                    for(int i=0;i<7;i++)
                    {
                        var mid=Local(finish.pos,finish.dir,sign*(finish.half+2.1f),i*RaceFrame.NetLength-10);
                        var net=RaceFrame.SafetyNet(g.snow,mid,finish.dir);
                        var a=net.MultiplyPoint3x4(Vector3.back*1.26f);
                        var b=net.MultiplyPoint3x4(Vector3.forward*1.26f);
                        if(i>0) gap=Max(gap,Vector3.Distance(last,a));
                        gap=Max(gap,Abs(g.snow.Top(new Vector2(b.x,b.z))-b.y));
                        last=b;
                    }
                    Check(gap<.002f,"Joined finish barriers at ground level "+plan);
                }
                foreach(var gate in course.gates) Inspect(gate,"SlalomRed",4);
                var run=g.s.runs[0];
                var risk=new Incident{facility=run.id,avalanche=true,start=run.path.distance*.12f,end=run.path.distance*.72f};
                var ends=RaceFrame.WarningGates(g,risk);
                Check(ends.Length==2 && ends[0].pos==run.path.Centre(risk.start) && ends[1].pos==run.path.Centre(risk.end)
                    && Abs(ends[0].half-run.width*.5f-.8f)<.00001f && ends[0].half==ends[1].half,
                    "mark both ends of the threatened section "+plan);
                foreach(var gate in ends)
                {
                    Inspect(gate,"AvalancheWarning",4);
                    Inspect(gate,"Closure",4);
                }
                var lift=g.s.lifts[0];
                var grid=RaceFrame.WarningGates(g,new Incident{facility=lift.id});
                Check(grid.Length==1 && grid[0].pos==lift.cable.Station(0,8) && grid[0].half==5.1f,"power warning at the queue "+plan);
                Inspect(grid[0],"AvalancheWarning",4);
                Inspect(grid[0],"Closure",4);
            }
            Debug.Log($"TRACE slalom and warning gates {feet} endpoints, worst position error {worst:F4} m, stripe height error {paint:F4} m");
            Check(feet>100 && worst<.002f,"Every pair of posts meets the measured opening on the snow");
            Check(paint<.002f,"Start and finish stripes follow the snow");
        }
    }
}
