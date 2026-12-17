using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckVisits()
        {
            v=Valley.Read(); count=0;
            VisitChecks();
            Sunrise();
            Connections();
            Debug.Log($"PASS invitations {count} checks");
        }

        static void SendBack(Season game,string name,int tracks)
        {
            var json=game.Share("Back to the web");
            var data=JObject.Parse(json);
            Check(((JArray)data["tracks"]).Count==tracks,name+" personal replays");
            string folder="Library/CheckVisits";
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,name+".json"),json);
        }

        static void VisitChecks()
        {
            var loop=VisitFixture()["loop"];
            string json=loop.ToString(Formatting.None);
            var g=Season.OpenVisit(v,json,44);
            var c=g.SurveyCourse(g.Trail(3));
            var host=g.RivalFor(c,false);
            Check(g.Visiting.title=="Alpine loop" && g.s.day==1 && g.s.tick==0 && g.s.cash==32500 &&
                g.s.people.Count==0 && g.s.stays.next.Count==0 && g.s.naturalSnow==88,"fresh valley without imported guests");
            Check(g.s.shuttles==4 && g.s.bridges.SequenceEqual(new[]{0,1,1,0}) && g.s.road.Count(b=>b.Bus)==4,
                "same shuttle service and bridges");
            Check(g.Shop(7).level==3 && g.s.tours.stages.Count==1 && g.s.tours.stages[0].stop==7 && g.TourReady,
                "built the planned restaurant at the intended level");
            Check(host!=null && Abs(host.score-28.633333f)<.001f && g.Visiting.skipped==0 &&
                g.RivalFor(c,true)==null && g.RecordFor(c,false)==null,"Web ski ghost with no local record");
            var before=g.Save();
            var none=JObject.Parse(g.Share("Return"));
            Check(((JArray)none["tracks"]).Count==0 && before==g.Save(),"do not forward the host's track");
            var race=g.Race(c.run,false,false);
            Check(race.prior==null && race.rival==host && race.GhostAt(1),"start against the guest time");
            var trace=loop["tracks"][0]["trace"];
            var at=c.start.pos+new Vector2((int)trace[50],-(int)trace[51])/32;
            var angle=(float)trace[52]/256;
            Check((at-race.ghost.pos).magnitude<.001f && (race.ghost.heading-new Vector2(Sin(angle),-Cos(angle))).magnitude<.005f &&
                Abs(race.ghost.bank+(float)trace[53]/256)<.001f && Abs(race.ghost.tuck-(float)trace[54]/100)<.001f,
                "ghost frame ten in metres, radians, bank and tuck");
            RaceCourse(race);
            Debug.Log($"TRACE ski challenge {host.score:F2} vs {race.Score:F2}, {race.hits}/{race.Gates}, penalty {race.penalty}");
            Check(race.finished && !race.timeout && race.improved && race.Score<host.score && g.RecordFor(c,false)==race.result &&
                g.RivalFor(c,false)==host && g.s.tick==0,"finish with a separate personal record");
            var again=g.Race(c.run,false,false);
            Check(again.prior==race.result && again.Opponent==host,"rematch follows the invited skier");
            SendBack(g,"reply",1);

            void Reject(string text,string reason)
            {
                bool bad=false;
                try { Season.OpenVisit(v,text,44); } catch(InvalidDataException) { bad=true; }
                Check(bad,reason);
            }
            Reject(new string(' ',Invitation.Limit+1),"large file");
            Reject(before,"save is not an invitation");
            Reject(json+json,"two invitations in one file");
            Reject(json.Replace("\"items\":","\"items\":[],\"items\":"),"repeated keys");
            foreach(Action<JToken> breakIt in new Action<JToken>[]{
                t=>t["format"]="save",
                t=>t["items"][3]["id"]=2,
                t=>t["items"][0]["a"]["x"]=0,
                t=>t["items"][1]["pts"]=new JArray(),
                t=>t["items"][1]["width"]=-4,
                t=>t["items"][1]["width"]=21.2,
                t=>t["items"][0]["type"]="lift!",
                t=>t["items"][0]["planId"]=6,
                t=>t["items"][5]["plazaId"]=999,
                t=>t["tracks"][0]["stride"]=0,
                t=>t["tracks"][0]["trace"][0]=100000000,
                t=>t["tracks"][0]["splits"]=new JArray("one"),
                t=>t["tracks"][0]["score"]=0,
                t=>((JArray)t["tracks"]).Add(t["tracks"][0].DeepClone()),
                t=>t["tour"]["stages"]=new JArray(Enumerable.Range(0,11).Select(_=>t["tour"]["stages"][0].DeepClone()))
            })
            {
                var broken=loop.DeepClone();
                breakIt(broken);
                Reject(broken.ToString(Formatting.None),"corrupt item or replay");
            }
            var changed=loop.DeepClone();
            changed["tracks"][0]["line"]="old gates";
            var moved=Season.OpenVisit(v,changed.ToString(Formatting.None),44);
            Check(moved.Visiting.skipped==1 && moved.Visiting.ghosts.Count==0,"drop the unmatched track");
            var legacy=loop.DeepClone();
            legacy["tracks"][0]["stride"]=4;
            legacy["tracks"][0]["trace"]=new JArray(trace.Where((_,i)=>i%5!=4).Select(n=>n.DeepClone()));
            var old=Season.OpenVisit(v,legacy.ToString(Formatting.None),44);
            var oldRace=old.Race(old.Trail(3),false,false);
            Check(oldRace.GhostAt(1) && oldRace.ghost.tuck==0 && (oldRace.ghost.pos-at).magnitude<.001f,"four-component replays");

            var sample=Season.Restore(v,Resources.Load<TextAsset>("Saalbach").text);
            sample.s.people[0].name="Private skier";
            sample.s.cash=777777;
            string save=sample.Save();
            var share=sample.Share("Mountain <trip>");
            var copy=Season.OpenVisit(v,share,44);
            Check(save==sample.Save() && copy.Visiting.title=="Mountain trip" && !share.Contains("Private skier") &&
                copy.s.cash==32500 && copy.s.people.Count==0 && copy.s.tours.stages.Count==2,"no private state shared");
            Check(JObject.Parse(share).Properties().Select(p=>p.Name).SequenceEqual(
                new[]{"format","title","shuttles","bridges","items","tour","tracks"}),"only the public fields");
            SendBack(sample,"saalbach",0);
            for(int i=0;i<8;i++)
            {
                var valley=Resort(i);
                foreach(bool board in new[]{false,true})
                {
                    var r=valley.Race(valley.s.runs[0],board,false);
                    RaceCourse(r);
                    Check(r.finished && !r.timeout,"record the invitation for "+i);
                }
                SendBack(valley,"plan-"+i,2);
            }
        }

        static void Connections()
        {
            foreach(var layout in VisitFixture()["connections"])
            {
                var g=Season.OpenVisit(v,layout.ToString(Formatting.None));
                var player=g.StartTour(false);
                Check(g.s.shuttles==6 && g.s.winter.seed==44 && player?.tour?.stages.Count==4,"six shuttles and a four-stage tour");
                int bus=0,wait=0;
                var times=new System.Collections.Generic.List<string>();
                for(int i=0;i<Season.LastLift && player.tour!=null;i++)
                {
                    g.Step();
                    if(player.mode==Activity.Bus) bus++;
                    if(player.mode==Activity.Waiting) wait++;
                    if(g.s.tours.stamps.Count>times.Count) times.Add(g.Clock);
                }
                var marks=g.s.tours.stamps;
                Debug.Log($"TRACE {g.Visiting.title} {string.Join(", ",times)} by {g.Clock}, stamps {string.Join(",",marks)}, bus {bus*Season.Dt:F2} s, wait {wait*Season.Dt:F2} s");
                Check(bus>0 && wait>0 && marks.Count>=2 && player.laps==marks.Count,"use the published interchange");
                bool east=g.Visiting.title=="Eastbound";
                Check(marks.Select((town,i)=>town==(east?i:3-i)).All(b=>b),"stamp the towns in travel order");
            }
        }

        static void Sunrise()
        {
            var g=Season.OpenVisit(v,Resources.Load<TextAsset>("Sunrise").text);
            Check(g.s.winter.seed==44 && g.s.seed==3323,"separate weather and visitor streams");
            Check(g.s.tours.stages.Count==4 && g.TourReady && g.s.tours.stages[2].stop==11 &&
                g.s.lifts.All(l=>l.level==3 && l.type=="gondola"),"four-village morning route");
            Check(g.Visiting.ghosts.Count==2 && g.Visiting.skipped==0 &&
                Abs(g.RivalFor(g.SurveyCourse(g.Trail(3)),false).score-42.27f)<.01f &&
                Abs(g.RivalFor(g.SurveyCourse(g.Trail(9)),true).score-9.63f)<.01f,"both Sunrise benchmarks");
            SendBack(g,"sunrise",0);
            var player=g.StartTour(false);
            string lunch=null;
            var passage=new Passage();
            var guests=new Passage();
            bool bus=false;
            for(int i=0;i<Season.LastLift && player.tour!=null;i++)
            {
                g.Step();
                passage.Sample(g,player);
                foreach(var other in g.s.people) guests.Sample(g,other);
                if(player.mode==Activity.Break && player.meal==11) lunch??=g.Clock;
                if(player.mode==Activity.Bus) bus=true;
            }
            passage.Verify();
            guests.Verify(0);
            Debug.Log($"TRACE Sunrise {lunch??"no lunch"}, {player.laps} descents by {g.Clock}, {string.Join(",",g.s.tours.stamps)} bus={bus} {g.Message}");
            Check(lunch!=null && player.laps==4 && !bus && g.s.tours.finished==1 &&
                g.s.tours.stamps.SequenceEqual(new[]{0,1,2,3}),"four stamps, lunch and finish before closing");
        }
    }
}
