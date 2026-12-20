using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        // Stay with the visitor from the first gate to the last stamp. In the
        // short fourth lift the previous passenger view went into graded snow.
        IEnumerable FollowSunrise()
        {
            var p=g.Following;
            var game=g.Game;
            bool island=false,lunch=false,walk=false;
            int windows=0,departures=0;
            bool turning=false,leaving=false;
            float[] positions={9,23,34.5f};
            while(p.tour!=null && game.s.tick<Season.LastLift)
            {
                game.Step();
                if(game.s.tick%900==0) yield return null;
                if(p.mode==Activity.Ski && p.lastLift>departures && p.metres>=9.5f)
                {
                    departures=p.lastLift;
                    yield return wait; yield return wait;
                    var centre=game.Chair(p.lastLift).cable.Terminal(true);
                    var lens=Camera.main.transform.position-centre;
                    float wheel=new Vector2(lens.x,lens.z).magnitude;
                    Check(wheel>4.5f || lens.y<4.8f,"chase camera outside the return wheel on lift "+p.lastLift);
                    var frame=Camera.main.WorldToViewportPoint(game.Terrain.Ground(p.pos,1));
                    Check(frame.z>0 && frame.x>.14f && frame.x<.86f && frame.y>.12f && frame.y<.88f,"skier in frame after lift "+p.lastLift);
                    Picture("first-turn-"+p.lastLift);
                    yield return null;
                }
                if(p.mode==Activity.Unload && p.lastLift==6 && !island)
                {
                    island=true;
                    var lift=game.Chair(6);
                    var diff=p.pos-lift.top;
                    Check(diff.magnitude<1 && p.onSnow,"Saalbach exit onto the centre island");
                    yield return wait; yield return wait;
                    var landingEye=Camera.main.transform.position;
                    float side=Vector2.Dot(new Vector2(landingEye.x,landingEye.z)-lift.top,lift.cable.Uphill);
                    Check(side>5,"the summit camera clears the drive column");
                    Picture("summit-exit");
                    yield return null;
                }
                if(!turning && p.mode==Activity.Unload && p.lastLift==8 && p.time>.86f)
                {
                    turning=true;
                    yield return wait; yield return wait;
                    Picture("turning-cabin");
                    yield return null;
                }
                if(p.mode==Activity.Break && p.meal==11 && !lunch)
                {
                    lunch=true;
                    yield return wait;
                    Picture("high-traverse");
                    yield return null;
                }
                if(p.mode==Activity.Rejoin && !p.onSnow && p.time>1 && p.time<=1+Season.Dt)
                {
                    yield return wait;
                    var boots=g.RiderRoot(p).position;
                    float rise=boots.y-game.Terrain.Height(new Vector2(boots.x,boots.z));
                    Check(rise>=.094f && rise<=.146f,"walking on the restaurant path and plaza paving");
                    Picture("restaurant-walk");
                    yield return null;
                }
                if(lunch && !walk && p.onSnow && p.plaza==10)
                {
                    walk=true;
                    yield return wait; yield return wait;
                    var visitor=game.Terrain.Ground(p.pos,1.48f);
                    Check(Vector3.Distance(Camera.main.transform.position,visitor)<7,"inside the terrace blinds");
                    Picture("rejoin");
                    yield return null;
                }
                if(walk && !leaving && p.mode==Activity.Rejoin && p.onSnow && Vector2.Distance(p.pos,game.Shop(10).pos)>6.4f)
                {
                    leaving=true;
                    yield return wait; yield return wait;
                    Picture("plaza-exit");
                    yield return null;
                }
                if(p.mode!=Activity.Lift || p.Leg.lift!=8 || windows==3 || p.metres<positions[windows]) continue;
                yield return wait;
                var camera=Camera.main.transform;
                var eye=camera.position;
                var at=new Vector2(eye.x,eye.z);
                Check(g.Passenger && eye.y-game.snow.Top(at)>1.5f,"Vorderglemm window "+windows+" above the slope");
                Picture("vorderglemm-"+windows++);
                yield return null;
                if(windows==2)
                {
                    int tick=game.s.tick;
                    var direction=camera.forward;
                    g.Finder("view");
                    yield return wait;
                    Check(g.Page=="Photo" && g.Passenger && Vector3.Dot(direction,camera.forward)>.999f &&
                        Vector3.Distance(eye,camera.position)<.02f,"frame the same passenger window");
                    Click("shutter");
                    yield return wait; yield return wait;
                    Check(g.Page=="Gallery" && game.FindPrint("view")!=null &&
                        game.s.tick==tick && g.Following==p,"review without losing the guest");
                    Picture("passenger-postcard");
                    yield return null;
                    Click("close");
                    yield return wait;
                    Check(g.Page=="Follow" && g.Following==p && g.Manual && g.Paused && g.Passenger &&
                        game.s.tick==tick && Vector3.Distance(eye,camera.position)<.02f,"return to the paused seat");
                    g.Speed(1);
                    g.Finder("view");
                    yield return wait;
                    Click("shutter");
                    yield return wait;
                    int frozen=game.s.tick;
                    yield return wait;
                    Check(g.Page=="Gallery" && g.Paused && frozen>tick && game.s.tick==frozen,
                        "hold a moving ride while checking the picture");
                    Click("resume-view");
                    Check(g.Following==p && !g.Paused && g.Rate==1 && g.Manual && g.Passenger,"resume a live tour");
                    g.Speed(0);
                }
            }
            Check(turning && leaving && departures==8,"cabin sweep, plaza exit and first turns");
            Check(island && lunch && walk && windows==3 && game.s.tours.best==4 && game.s.tours.finished==1,
                $"four stamps at {game.Clock}, exit {island}, terrace {lunch}, back on skis {walk}, windows {windows}");
        }

        IEnumerable Visits()
        {
            g.Play(true);
            g.Speed(4);
            g.Speed(0);
            g.SeeTown(3);
            g.Open("Menu");
            yield return wait;
            Check(g.Save(false),"prepare the home slot");
            var valley=g.Game;
            var saved=valley.Save();
            string root=Path.GetDirectoryName(g.SavePath);
            var slots=Directory.GetFiles(root,"*.json*").ToDictionary(file=>file,File.ReadAllText);
            Check(slots.Keys.Any(file=>file.EndsWith("season.json")) &&
                slots.Keys.Any(file=>file.EndsWith("saalbach.json")),"two home slots");
            Click("share");
            yield return wait;
            Check(g.Page=="Visits" && !g.Visiting,"invitation panel");
            var input=g.Root.Q<TextField>("invite-name");
            input.value="Test reply";
            Click("invite-write");
            yield return wait;
            var exported=new DirectoryInfo(g.InvitationsFolder).GetFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).First();
            var temp=Season.OpenVisit(valley.map,File.ReadAllText(exported.FullName));
            Check(temp.Visiting.title=="Test reply" && temp.s.lifts.Count==5,"written layout");
            Picture("invitations");
            yield return null;
            var origin=Camera.main.transform.position;
            Click("sunrise");
            yield return wait;
            Check(g.Visiting && g.Game.s.tick==0 && g.Paused && g.SavePath==null && !g.Save(false) &&
                g.Game.Visiting.ghosts.Count==2,"interactive Sunrise at eight, no autosave slot");
            Picture("sunrise");
            yield return null;
            foreach(var frame in GhostStarts()) yield return frame;
            Click("visit-tour");
            g.Speed(0);
            yield return wait;
            Check(g.Manual && g.Following==g.Game.CurrentTour && g.Following.tour.stages.Count==4,"depart from the invitation");
            for(int i=0;i<2000 && g.Following.mode!=Activity.Lift;i++) g.Game.Step();
            Check(g.Following.mode==Activity.Lift,"boarded the first gondola");
            foreach(var frame in FollowSunrise()) yield return frame;
            g.Open("Visits");
            yield return wait;
            Click("return-home");
            g.Open("Visits");
            yield return wait;
            Check(g.Game==valley && g.Game.Save()==saved && g.Paused && g.Rate==4 &&
                Vector3.Distance(Camera.main.transform.position,origin)<.015f,"return to the same home clock, camera and speed");
            File.WriteAllText(Path.Combine(g.InvitationsFolder,"web.json"),
                SeasonChecks.VisitFixture()["loop"].ToString(Formatting.None));
            Click("invite-refresh");
            yield return wait;
            Click("invite-file-0");
            yield return wait;
            Check(!g.Visiting && g.Root.Q<Button>("confirm")!=null,"preview from disk");
            Picture("visit-preview");
            yield return null;
            Click("confirm");
            yield return wait;
            Check(g.Visiting && g.Game.Visiting.title=="Alpine loop","load the Web invitation");
            var c=g.Game.SurveyCourse(g.Game.Trail(3));
            Click("ghost-"+c.Id(false));
            yield return wait;
            Check(g.Race!=null && g.Race.rival!=null && g.Race.prior==null,"invited start line");
            SeasonChecks.RaceCourse(g.Race);
            yield return wait;
            Check(g.Race.finished && g.Race.Score<g.Race.rival.score && !g.Save(),"visitor wins and still cannot save");
            Picture("beat-ghost");
            yield return null;
            g.EndRace();
            g.Open("Visits");
            yield return wait;
            int files=Directory.GetFiles(g.InvitationsFolder).Length;
            Click("invite-write");
            yield return wait;
            Check(Directory.GetFiles(g.InvitationsFolder).Length==files+1,"a reply file after the win");
            var reply=new DirectoryInfo(g.InvitationsFolder).GetFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).First();
            var back=Season.OpenVisit(g.Game.map,File.ReadAllText(reply.FullName));
            Check(back.Visiting.ghosts[c.Id(false)].score==g.Game.RecordFor(c,false).score,"visitor reply has only personal best");
            bool blocked=false;
            try { new SaveSlot(slots.Keys.First()).Write(g.Game); } catch(InvalidDataException) { blocked=true; }
            Check(blocked,"disk guard on visit objects");
            Click("return-home");
            yield return wait;
            Check(g.Game==valley && g.Game.Save()==saved && g.Paused && g.Rate==4 && !g.Visiting &&
                slots.All(entry=>entry.Value==File.ReadAllText(entry.Key)) &&
                Directory.GetFiles(root,"*.json*").Length==slots.Count,"home and backup files stayed byte-identical");
            int earlier=valley.s.tick;
            string sample=g.SavePath;
            g.Speed(1);
            yield return wait;
            g.Speed(0);
            g.Open("Visits");
            yield return wait;
            int departure=valley.s.tick;
            Click("sunrise");
            yield return wait;
            var preserved=new SaveSlot(sample).Read(valley.map);
            Check(g.Visiting && departure>earlier && preserved.s.tick==departure && preserved.s.laps==valley.s.laps &&
                preserved.s.lifts.Count==5,"home advances up to departure even if the player quits during a visit");
            Click("return-home");
            yield return wait;
        }
    }
}
