using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        // Relative X and tuck are unchanged. North/south, banking and yaw change
        // handedness. Applying the same transform exchanges the two conventions.
        static int ReflectHeading(int angle)=>RaceLine.RoundLikeWeb(
            Math.Atan2(Math.Sin(angle/256d),-Math.Cos(angle/256d))*256);

        void ReadReplays(JArray tracks)
        {
            if(tracks.Count==0) return;
            var courses=new Dictionary<string,Course>();
            foreach(var run in s.runs)
            {
                var course=SurveyCourse(run);
                if(course==null) continue;
                courses[course.Id(false)]=courses[course.Id(true)]=course;
            }
            foreach(var entry in tracks)
            {
                var item=Item(entry);
                var key=Text(item["key"]);
                if(key==null || !courses.TryGetValue(key,out var course) || Text(item["line"])!=course.Line)
                {
                    Visiting.skipped++;
                    continue;
                }
                Invitation.Require(!Visiting.ghosts.ContainsKey(key),"Repeated ghost for this course");
                double raw=Number(item["raw"]),score=Number(item["score"]);
                Invitation.Require(raw>0 && raw<=181 && score>=raw && score<1200,"Invalid race time");
                var record=new RaceRecord{key=key,line=course.Line,raw=(float)raw,score=(float)score};
                double previous=0;
                foreach(var value in Entries(item["splits"],course.gates.Count))
                {
                    double split=Number(value);
                    Invitation.Require(split>=previous && split<=score+.001,"Out-of-order gate split");
                    previous=split;
                    record.splits.Add((float)split);
                }
                int stride=Whole(item["stride"],4,5);
                int length=stride*(1+(int)Math.Floor(raw*10+.0001));
                var trace=Entries(item["trace"],length);
                Invitation.Require(trace.Count==length,"Missing replay frames");
                for(int i=0;i<length;i+=stride)
                {
                    int x=Whole(trace[i],-80000,80000);
                    int y=-Whole(trace[i+1],-80000,80000);
                    Invitation.Require(map.Inside(course.start.pos+new Vector2(x,y)/32),"Replay outside Glemmtal");
                    record.trace.Add(x);
                    record.trace.Add(y);
                    record.trace.Add(ReflectHeading(Whole(trace[i+2],-805,805)));
                    record.trace.Add(-Whole(trace[i+3],-512,512));
                    record.trace.Add(stride==5?Whole(trace[i+4],0,100):0);
                }
                Visiting.ghosts.Add(key,record);
            }
        }

        static JObject ReplayData(RaceRecord r,Course c)
        {
            var trace=new JArray();
            for(int i=0;i<r.trace.Count;i+=5)
            {
                trace.Add(r.trace[i]);
                trace.Add(-r.trace[i+1]);
                trace.Add(ReflectHeading(r.trace[i+2]));
                trace.Add(-r.trace[i+3]);
                trace.Add(r.trace[i+4]);
            }
            return new JObject {
                ["key"]=r.key,["line"]=c.Line,["score"]=r.score,["raw"]=r.raw,
                ["splits"]=new JArray(r.splits),["trace"]=trace,["stride"]=5
            };
        }

        JObject PositionData(Vector2 p)=>new(){["x"]=map.originX+(double)p.x,["z"]=-(double)p.y};
        JObject Describe(Facility f)
        {
            var item=new JObject{["id"]=f.id,["type"]=f.type,["level"]=f.level,["name"]=Invitation.Label(f.name,f.spec.name)};
            if(f.plan>=0) item["planId"]=f.plan;
            switch(f)
            {
                case Lift lift:
                    item["a"]=PositionData(lift.bottom);
                    item["b"]=PositionData(lift.top);
                    break;
                case Piste r:
                    var pts=new JArray();
                    foreach(var pin in r.path.SurveyPins)
                        pts.Add(new JObject{["x"]=map.originX+pin.east,["z"]=pin.south});
                    item["pts"]=pts;
                    item["width"]=r.width;
                    break;
                case Building b when b.type=="plaza":
                    item["run"]=b.run; item["d"]=b.along; item["side"]=-b.side; item["inset"]=b.inset;
                    break;
                case Building b when b.plaza>0:
                    item["plazaId"]=b.plaza; item["plot"]=b.plot;
                    break;
                case Building b:
                    item.Merge(PositionData(b.pos));
                    item["yaw"]=Math.PI-b.yaw*Math.PI/180;
                    break;
            }
            return item;
        }

        public string Share(string title)
        {
            if(net.trips.Count==0) throw new InvalidDataException("Open a lift and a return piste first");
            if(s.shuttles is not (2 or 4 or 6)) throw new InvalidDataException("Set 2, 4 or 6 buses in Transit to share with the web game");
            var list=new JArray();
            foreach(var f in Facilities.OrderBy(o=>o.id)) if(f.type!="gate") list.Add(Describe(f));
            var bridges=new JArray();
            for(int i=0;i<s.bridges.Length;i++) if(s.bridges[i]!=0) bridges.Add(i);
            var data=new JObject {
                ["format"]=Invitation.Format,["title"]=Invitation.Label(title,"Glemmtal"),
                ["shuttles"]=s.shuttles,["bridges"]=bridges,["items"]=list
            };
            if(s.tours.stages.Count>0)
            {
                var stages=new JArray();
                foreach(var stage in s.tours.stages)
                {
                    var item=new JObject{["key"]=stage.key};
                    if(stage.stop>0) item["stop"]=stage.stop;
                    stages.Add(item);
                }
                data["tour"]=new JObject {["name"]=Invitation.Label(s.tours.name,"Valley tour",32),["stages"]=stages};
            }
            var tracks=new JArray();
            foreach(var record in s.best)
            {
                if(tracks.Count==10) break;
                if(record.trace==null || record.trace.Count==0) continue;
                if(!int.TryParse(record.key?.Split('.')[0],out int id)) continue;
                var course=SurveyCourse(Trail(id));
                // Legacy records have no gate signature. Keep the time locally.
                if(course==null || course.Line!=record.line ||
                    record.key!=course.Id(false) && record.key!=course.Id(true)) continue;
                tracks.Add(ReplayData(record,course));
            }
            data["tracks"]=tracks;
            var json=data.ToString(Formatting.None);
            // Recheck with the public reader, including layout, size and gate matches.
            var test=OpenVisit(map,json,s.winter.seed);
            Invitation.Require(test.Visiting.skipped==0,"A gate has moved since this race");
            return json;
        }
    }
}
