using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        internal static JObject VisitFixture()=>JObject.Parse(File.ReadAllText("Assets/Editor/VisitTest.json"));
        public static void CheckGateLines()
        {
            v=Valley.Read(); count=0;
            WebGates();
            Debug.Log($"PASS Web course markers {count} checks");
        }

        // Compare centimetres, widths and headings against the actual Web race builder.
        static void WebGates()
        {
            var a=VisitFixture()["each"];
            int mismatch=0,total=0;
            for(int i=0;i<8;i++)
            {
                var sim=Resort(i);
                var course=sim.SurveyCourse(sim.s.runs[0]);
                Check(course.Id(false)==(string)a[i]["key"]+".s","same race distance in plan "+i);
                string[] expected=((string)a[i]["line"]).Split(',');
                string[] gates=course.Line.Split(',');
                int misses=Enumerable.Range(0,expected.Length).Count(j=>j>=gates.Length || expected[j]!=gates[j]);
                total+=expected.Length;
                if(misses>0 || gates.Length!=expected.Length)
                {
                    Debug.Log($"TRACE plan {i} {misses} of {expected.Length} differ. Web {a[i]["line"]} Unity {course.Line}");
                    mismatch+=Math.Max(1,misses);
                }
                var start=new Vector2((float)((double)a[i]["x"]-v.originX),-(float)a[i]["z"]);
                Check(Vector2.Distance(course.start.pos,start)<.01f,"same start on plan "+i);
            }
            Check(mismatch==0,$"{mismatch} of {total} slalom gates differ");
            Debug.Log($"TRACE {total} matching gate signatures across all 8 plans");
        }
    }
}
