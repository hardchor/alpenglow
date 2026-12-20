using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckJumps()
        {
            count=0; v=Valley.Read();
            Jumps();
            Debug.Log($"PASS jumps {count} checks");
        }

        static void Jumps()
        {
            foreach(bool board in new[]{false,true})
            {
                TuckSteering(board);
                ClearLine(board);
                Fork(board);
                Crest(board,false,true);
                Crest(board,true,false);
                Crest(board,true,true);
            }
        }

        static void TuckSteering(bool board)
        {
            var g=Season.Playground(v);
            var slope=g.s.runs.Find(r=>r.plan==5);
            foreach(bool guided in new[]{true,false})
            foreach(int direction in new[]{-1,1})
            {
                float Turn(bool low,bool hold)
                {
                    var run=g.FreeSki(slope,board,guided);
                    run.count=0;
                    var p=run.rider;
                    p.speed=18;
                    p.tuck=low?1:0;
                    var start=p.heading;
                    for(int i=0;i<15;i++) run.Step(new Control(-1,direction,hold,false));
                    return Vector2.Angle(start,p.heading);
                }
                float normal=Turn(false,false),tucked=Turn(true,true),release=Turn(true,false);
                Debug.Log($"TRACE turn board={board} guided={guided} side={direction} at 18 m/s over 0.5 s: free {normal:F2} tuck {tucked:F2} release {release:F2} degrees");
                Check(normal>20 && tucked>5 && tucked<normal*.65f,"tuck widens the turn while retaining control");
                Check(release>normal*.8f,"release tuck to regain steering");
            }
        }

        static void ClearLine(bool board)
        {
            float previous=0,free=0;
            for(int mode=0;mode<5;mode++)
            {
                var g=Resort(5,100000);
                g.s.opening=true;
                var p=Rider(g,"Line",23,4.7f);
                p.skill=Min(2,mode); p.board=board; p.steadyUntil=long.MaxValue;
                var run=g.s.runs[0];
                float peak=0,five=0,edge=0;
                for(int tick=1;tick<=240;tick++)
                {
                    g.Step(mode==2?default:new Control(p.id,0,mode==4,false));
                    peak=Max(peak,p.speed);
                    edge=Max(edge,2*Abs(p.side)/run.width);
                    if(tick==150) five=p.speed;
                    Check(p.mode==Activity.Ski && !p.jump.flying,"unbroken groomed descent");
                }
                float distance=p.metres-23;
                string style=mode==2?"guest":mode==4?"tuck":"glide";
                Debug.Log($"TRACE speed {p.Gear} {p.Ability} {style}, at 5s {five*3.6f:F1} peak {peak*3.6f:F1} km/h, {distance:F1} m in 8s");
                Check(edge<1,"stay on piste");
                if(mode==2) { Check(peak*3.6f>=56,"expert guest pace"); continue; }
                Check(peak>previous,"pace increases with skill and tuck");
                previous=peak;
                if(mode==3) { free=distance; Check(five*3.6f>=60 && distance>110,"expert glide"); }
                if(mode!=4) continue;
                Check(peak*3.6f>=73 && peak*3.6f<=90 && distance>free+6,"tuck advantage");
                for(int i=0;i<9;i++) g.Step(new Control(p.id,-1,true,false));
                Check(p.bank<-.2f && p.tuck>.65f,"stay low through a tucked turn");
                for(int i=0;i<9;i++) g.Step(new Control(p.id,1,false,false));
                Check(p.bank>.25f && p.tuck<.1f,"release tuck and change edges");
                int stop=0;
                while(p.speed>.02f && stop<84) { g.Step(new Control(p.id,0,true,true)); stop++; }
                Check(p.speed<=.02f,"brake to a stop");
                for(int i=0;i<30;i++) g.Step(new Control(p.id,0,true,false));
                Check(p.speed>3,"restart downhill");
                for(int i=0;i<900 && p.mode==Activity.Ski && p.Leg.end-p.metres>10;i++)
                    g.Step(new Control(p.id,0,true,false));
                Check(p.mode==Activity.Ski && p.Leg.end-p.metres<=10 && p.speed*3.6f<56,"terminal slowdown");
                Debug.Log($"TRACE speed {p.Gear} stop {stop*Season.Dt:F2} s, approach {p.speed*3.6f:F1} km/h");
            }
        }

        static void Fork(bool board)
        {
            var g=Resort();
            var run=g.s.runs[0];
            var path=run.path;
            float at=path.distance*.49f;
            var fork=new Piste{id=g.s.next++,type="easy",width=24,name="Shortcut",
                pins=new[]{path.Centre(at),run.Finish+Vector2.right*20}};
            g.s.runs.Add(fork);
            g=new Season(v,g.s); g.s.opening=true;
            var p=Rider(g,"Fork",at-1,19);
            p.plan=new[]{new Leg{run=run.id,end=at},new Leg{run=fork.id,end=fork.path.distance}};
            p.board=board; p.skill=2; p.tuck=.9f; p.bank=-.22f; p.steadyUntil=long.MaxValue;
            var heading=p.heading;
            g.Step(new Control(p.id,0,true,false));
            Check(p.Leg.run==fork.id && p.speed>18.5f && p.tuck>.85f && p.bank<-.1f &&
                Vector2.Angle(p.heading,heading)<2,"carry stance and speed through fork");
            Debug.Log($"TRACE speed {p.Gear} fork 19 to {p.speed:F2} m/s");
        }

        static void Crest(bool board,bool worn,bool fast)
        {
            var g=Resort(5,100000);
            g.s.opening=true;
            var run=g.s.runs[0];
            Check(run.name=="Wild Twelve","jump setup "+run.name);
            var p=Rider(g,"Crest",78,fast?20:5);
            p.board=board; p.skill=fast?2:0; p.steadyUntil=long.MaxValue;
            if(worn) foreach(var cell in g.snow.Cells)
            {
                cell.churn=1; cell.polish=cell.fresh=0; cell.Update();
            }
            float highest=0,speed=0;
            int launches=0,landings=0,ticks=0;
            bool reloaded=false;
            for(int i=0;i<350 && p.metres<132;i++)
            {
                var before=p.jump; float v0=p.speed,mark=p.nextMark;
                var previous=p.trail?[0];
                int version=g.snow.Version;
                var heading=p.heading;
                g.Step(new Control(p.id,before.flying?1:0,false,before.flying));
                speed=Max(speed,p.speed);
                if(p.jump.flying)
                {
                    ticks++;
                    float clearance=p.jump.height-g.snow.Top(p.pos);
                    highest=Max(highest,clearance);
                    Check(clearance>=-.001f && clearance<2,"jump height");
                    Check(mark==p.nextMark,"no marks while airborne");
                    Check(previous==p.trail?[0],"no visible trail in flight");
                    Check(g.snow.Version==version,"no snow wear in flight");
                    if(!before.flying) { launches++; continue; }
                    Check(p.speed==v0 && p.heading==heading && p.braking==0 && p.push==0,"no air steering or braking");
                    Check(Abs(p.jump.vertical-before.vertical+Jump.Gravity*Season.Dt)<.00001f,"gravity");
                    if(!reloaded && clearance>.16f)
                    {
                        var saved=Season.Restore(v,g.Save());
                        var copy=saved.Person(p.id);
                        Check(copy.jump.flying && Abs(copy.jump.height-p.jump.height)<.0001f &&
                            Abs(copy.jump.vertical-p.jump.vertical)<.0001f && copy.jump.peak==p.jump.peak,"restore flight");
                        for(int j=0;j<90 && copy.jump.flying;j++) saved.Step();
                        Check(copy.jump.landing==1 && copy.mode==Activity.Ski,"guest lands after reload");
                        reloaded=true;
                    }
                }
                else if(before.flying)
                {
                    landings++;
                    Check(p.jump.landing==1 && p.nextMark>p.metres && p.nextMark!=mark,"fresh mark at touchdown");
                    Check(p.trail[0].start && p.trail[0].at==p.pos,"break trail across gap");
                    Check(g.snow.Version>version,"snow responds to landing");
                }
            }
            Debug.Log($"TRACE jump {p.Gear} worn {worn} fast {fast}, peak speed {speed:F2}, {launches} launches {landings} landings {ticks} air ticks {highest:F3} m");
            Check(p.metres>=132,"complete test section");
            if(!fast || !worn) { Check(ticks==0,"no slow or groomed jumps"); return; }
            Check(speed>18 && highest>.3f && landings>0 && reloaded,"jump and land at speed");
            var race=g.Race(run,board,false);
            for(int j=0;j<900 && !race.finished && race.rider.jump.landing==0;j++)
                race.Step(new Control(-1,0,true,false));
            Check(race.rider.jump.landing==1,"slalom lands on same snow");
            Check(race.rider.trail[0].start,"private track at race touchdown");
        }
    }
}
