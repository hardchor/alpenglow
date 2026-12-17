using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        IEnumerable GhostStarts()
        {
            foreach(var key in g.Game.Visiting.ghosts.Keys.ToArray())
            {
                Click("ghost-"+key);
                g.Speed(0);
                var race=g.Race;
                Check(race!=null && race.rival?.key==key,"take on "+key);
                // Brake on the line. An opponent less than 1.9 m away is hidden.
                var brake=new Control(-1,0,false,true);
                for(int i=0;i<200 && race.Elapsed<1.17f;i++) race.Step(brake);
                Check(race.GhostAt(race.Elapsed),"opponent ahead on "+key);
                string pose=race.rider.board?"SnowboarderGhost":"SkierGhost";
                yield return wait;
                Picture(pose);
                yield return null;
                Check(Shown(pose),"show the other rider in "+pose);
                g.EndRace();
                g.Open("Visits");
                yield return wait;
            }
        }

        IEnumerable Overtaking()
        {
            // Isolate two different outfits so the draw report can identify
            // each individual. Make one pass directly between eye and skis.
            g.Play(true);
            g.Speed(0);
            var game=g.Game;
            var rider=game.s.people.First(p=>p.mode==Activity.Ski && p.metres>30);
            game.s.people.RemoveAll(p=>p!=rider);
            rider.board=false; rider.skill=1; rider.tuck=0; rider.speed=0;
            g.Follow(rider.id);
            Chase(0,-8,9);
            yield return wait; yield return wait;
            var camera=Camera.main.transform;
            var eye=camera.position;
            var start=new Vector2(eye.x,eye.z);
            var toward=(rider.pos-start).normalized;
            var board=new Visitor{id=++game.s.visitorId,heading=toward,mode=Activity.Rejoin,
                onSnow=true,board=true,jacket=6,pos=start+toward*.82f};
            game.s.people.Add(board);
            yield return wait;
            yield return null;
            Check(g.RiderId(rider)!=null && g.RiderId(board)==null && !Shown("SnowboarderTraverse"),"keep the skier visible during an overtake");
            Picture("overtaking");
            yield return null;
            board.pos=Vector2.Lerp(start,rider.pos,.63f)+Valley.Right(toward)*2;
            yield return wait;
            Check(g.RiderId(rider)!=null && g.RiderId(board)!=null,"show both riders as they draw level");
            Check(Vector3.Distance(camera.position,eye)<.08f && g.Following==rider,"traffic does not steer the camera");
            Picture("alongside");
            yield return null;
        }

        IEnumerable CloseDetails()
        {
            // One deck, two rows, five pairs of skis and five boards. Hold the
            // framing while the guests leave, so an abandoned rack fails too.
            g.Play(true);
            g.Speed(0);
            var game=g.Game;
            var club=game.clubs[1];
            var party=game.s.people.Where(p=>p.mode==Activity.Ski).Take(10).ToArray();
            Check(party.Length==10,"ten dancers");
            for(int i=0;i<party.Length;i++)
            {
                var p=party[i];
                p.mode=Activity.Party; p.party=1; p.seat=i; p.board=i%2==1;
                p.previous=false; p.speed=0; p.time=2; p.pos=game.Terrace(1,i); p.heading=-Valley.Forward(club.yaw);
            }
            g.Follow(party[2].id);
            Chase(6,17,9);
            yield return wait;
            Picture("ski-rack");
            yield return null;
            // The close view parks the actual equipment bones. The crowd
            // renderer must also fill the rack when the rigs are culled.
            foreach(var p in party)
            {
                var rider=g.RiderRoot(p);
                if(!rider) continue;
                var gear=rider.GetComponentsInChildren<Transform>().First(t=>t.name==(p.board?"Board":"Ski_L"));
                Check(Vector3.Distance(gear.position,game.Rack(1,p.seat))<1,"equipment in its own slot");
            }
            g.RigsEnabled=false;
            yield return wait;
            bool equipped=Shown("ParkedSnowboard") && Shown("ParkedSkis");
            foreach(var p in party) { p.mode=Activity.Leave; p.party=-1; p.onSnow=false; }
            yield return wait;
            yield return null;
            g.RigsEnabled=true;
            Check(!Shown("ParkedSkis") && !Shown("ParkedSnowboard"),"gear leaves with its owner");

            // Change the real depth bands on a single piste. Inspect the same
            // point after snowfall without rebuilding the resort or camera.
            g.Play();
            g.Speed(0);
            game=g.Game;
            Check(game.Build(0),"meadow check");
            var run=game.s.runs[0];
            run.bands=Enumerable.Repeat(76d,run.Sections).ToArray();
            for(int i=run.Sections/2-3;i<=run.Sections/2+3;i++) run.bands[i]=0;
            run.ReadDepth();
            game.snow.Cover(game.s.runs);
            g.Inspect(run.id);
            yield return wait;
            Click("Inspect snow");
            yield return wait;
            string Reading() => g.Root.Q<Label>("snow-reading")?.text;
            Check(Reading()?.Contains(" 0 cm snow")==true,"show zero at the bare patch");
            Picture("thaw");
            yield return null;
            bool meadow=Shown("Grass") && Shown("DryGrass") && Shown("SlateChip");
            System.Array.Fill(run.bands,76d);
            run.ReadDepth();
            game.snow.Cover(game.s.runs);
            yield return wait;
            yield return null;
            Check(Reading()?.Contains(" 76 cm snow")==true,"selected patch updates with the depth");
            Picture("fresh-cover");
            yield return null;
            Check(!Shown("Grass") && !Shown("DryGrass") && !Shown("SlateChip"),"snow covers exposed ground");
            Click("Whole piste");
            yield return wait;
            Check(Reading()?.StartsWith("Click a patch")==true,"whole piste clears the selected cell");
            Check(equipped && meadow,$"equipment on the deck {equipped}, grass and slate on thin snow {meadow}");
        }
    }
}
