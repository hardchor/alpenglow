using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckPassage()
        {
            v=Valley.Read(); count=0;
            PlazaGeometry();
            LoadedExits();
            Sunrise();
            Debug.Log($"PASS summit and lunch paths {count} checks");
        }

        // Cover every seat. Chair riders leave on the incoming side and
        // gondola riders step onto the centre island between the cabins.
        static void LoadedExits()
        {
            foreach(bool plans in new[]{true,false})
            {
                var departures=new Passage();
                for(int tier=1;tier<=3;tier++)
                {
                    var game=ExitMap(plans);
                    foreach(var lift in game.s.lifts)
                    {
                        lift.level=tier;
                        for(int i=0;i<lift.cable.seats;i++) Mount(game,lift,i);
                    }
                    var users=game.s.people.Select(p=>p.id).ToArray();
                    for(int i=0;i<215;i++)
                    {
                        game.Step();
                        foreach(var id in users) departures.Sample(game,game.Person(id));
                        if(i==1 && tier==2 && !plans)
                        {
                            foreach(var lift in game.s.lifts) lift.closed=true;
                            game=Season.Restore(v,game.Save());
                            Check(game.s.lifts.All(l=>l.spinning && !game.Boarding(l)),"clear the island on a closed lift after reload");
                        }
                    }
                    Check(users.All(id=>game.Person(id)?.mode==Activity.Ski && game.Person(id).metres>12),
                        "every seat reaches the piste at speed "+tier);
                }
                departures.Verify(plans?36:72,false);
                var turns=new Passage();
                var manual=ExitMap(plans);
                foreach(var lift in manual.s.lifts)
                    for(int seat=0;seat<lift.cable.seats;seat++)
                        for(int turn=-1;turn<=1;turn+=2)
                        {
                            manual.s.people.Clear(); manual.s.tick=0;
                            var p=Mount(manual,lift,seat);
                            for(int i=0;i<230;i++)
                            {
                                manual.Step(new Control(p.id,i<140?turn:0,true,false,true));
                                turns.Sample(manual,p);
                            }
                            Check(p.mode==Activity.Ski && p.metres>10,"manual exit "+lift.id+" "+seat+" "+turn);
                        }
                turns.VerifyPlatform();
            }
        }

        static Season ExitMap(bool plans)
        {
            var game=plans?Resort(-1,500000):Season.OpenVisit(v,Resources.Load<TextAsset>("Sunrise").text);
            if(plans) for(int i=0;i<8;i++) Check(game.Build(i),"test lift "+i);
            game.s.opening=true;
            return game;
        }

        static Visitor Mount(Season game,Lift lift,int seat)
        {
            lift.rope=lift.cable.span-lift.Speed*Season.Dt*.5;
            var route=game.net.trips.First(t=>t.First==lift.id && t.legs[1].run>0);
            var p=new Visitor{id=++game.s.visitorId,mode=Activity.Lift,metres=(float)lift.rope,
                plan=route.legs,seat=seat,pace=1,onSnow=true,board=seat%2==1};
            game.s.people.Add(p);
            return p;
        }

        static void PlazaGeometry()
        {
            var square=Resources.Load<GameObject>("Models/MountainPlaza");
            var benches=Resources.Load<GameObject>("Models/PlazaBench").GetComponent<LODGroup>().GetLODs();
            int i=0;
            foreach(var level in square.GetComponent<LODGroup>().GetLODs())
            {
                var body=level.renderers[0].GetComponent<MeshFilter>();
                var local=square.transform.worldToLocalMatrix*body.transform.localToWorldMatrix;
                var copy=Object.Instantiate(body.sharedMesh);
                int seats=Terraces.PrepareSquare(copy,local,copy.vertices);
                Object.DestroyImmediate(copy);
                // The distant square bakes only the five boards per bench.
                // Its free-standing counterpart has two extra support boxes.
                int expected=i==2?2*5*12:benches[i].renderers[0].GetComponent<MeshFilter>().sharedMesh.triangles.Length*2/3;
                Debug.Log($"TRACE plaza LOD{i} replaced {seats} of {expected} seat triangles");
                Check(seats==expected,"two whole benches on plaza LOD"+i);
                i++;
            }
        }

        // Test in cabin space, not against a stationary circle around the wheel.
        // The hull sweeps back across the exit after the passenger has dismounted.
        sealed class Passage
        {
            float cabin=99,bench=99;
            float frame=99,booth=99,strut=99;
            int samples;
            string worst;
            public void VerifyPlatform()
            {
                Debug.Log($"TRACE summit structures {samples} samples, posts {frame:F3}, strut {strut:F3}, hut {booth:F3} m, {worst}");
                Check(samples>0 && frame>.45f && strut>.45f && booth>.45f,"clear the summit hardware: "+worst);
            }
            // Distances in the asset's own frame. Include the padded legs,
            // centre ladder, sill and protruding rail, not just the hut walls.
            void Platform(Lift lift,Visitor p,int tick)
            {
                var axis=lift.cable.Uphill;
                var delta=p.pos-lift.top;
                var x=Vector2.Dot(delta,Right(axis));
                var z=Vector2.Dot(delta,axis);
                float post=Max(Abs(Abs(x)-3.98f)-.29f,Abs(z-4.18f)-.31f);
                float column=Max(Abs(x)-(lift.type=="quad"?.25f:.58f),Abs(z+3.23f)-.61f);
                float hut=Max(Abs(x+7.6f)-2.49f,Abs(z)-1.71f);
                if(Min(post,Min(column,hut))<Min(frame,Min(strut,booth)))
                    worst=$"lift {lift.id} seat {p.seat} {p.mode} tick {tick} local {x:F2},{z:F2}";
                frame=Min(frame,post); strut=Min(strut,column); booth=Min(booth,hut);
                samples++;
            }
            int cabinAt,benchAt,stops,walk,late;
            float held;
            string closest;
            public void Sample(Season game,Visitor p)
            {
                if(p.plaza!=0 && (p.mode==Activity.Visit || p.mode==Activity.Rejoin))
                {
                    var plaza=game.Shop(p.plaza);
                    walk++;
                    for(int i=-1;i<=1;i+=2)
                    {
                        var delta=p.pos-Terraces.PublicBench(plaza,i,out var dir);
                        float separation=Max(Abs(Vector2.Dot(delta,Right(dir)))-1.68f,Abs(Vector2.Dot(delta,dir))-.52f);
                        if(separation<bench) { bench=separation; benchAt=game.s.tick; }
                    }
                }
                if(p.mode!=Activity.Unload && !(p.mode==Activity.Ski && p.metres<14)) return;
                var station=game.Chair(p.lastLift);
                if(station==null || (p.pos-station.top).sqrMagnitude>144) return;
                Platform(station,p,game.s.tick);
                if(station.type!="gondola" || (p.pos-station.top).sqrMagnitude>49) return;
                if(p.mode==Activity.Unload && p.lastMode==Activity.Lift) stops++;
                var cable=station.cable;
                if(p.mode==Activity.Unload && p.lastPos==p.platform && p.pos!=p.platform)
                {
                    if(p.time>=cable.spacing/station.Speed) late++;
                    held=Max(held,p.time);
                }
                for(int i=0;i<cable.count;i++)
                {
                    var d=Season.ChairMetres(station,i);
                    if(d<cable.span-9 || d>cable.span+cable.turn+9) continue;
                    var grip=cable.Rope(cable.CarrierDistance(d),out var axis);
                    var v=p.pos-new Vector2(grip.x,grip.z);
                    float margin=Max(Abs(Vector2.Dot(v,Right(axis)))-1.43f,Abs(Vector2.Dot(v,axis))-1.48f);
                    if(margin<cabin)
                    {
                        cabin=margin; cabinAt=game.s.tick;
                        closest=$"lift {station.id} seat {p.seat} {p.mode} distance from island {(p.pos-p.platform).magnitude:F2} m at {p.time:F2} s";
                    }
                }
            }

            public void Verify(int expected=4,bool lunch=true)
            {
                VerifyPlatform();
                Debug.Log($"TRACE summit exits {stops}, cabin gap {cabin:F3} m at {cabinAt}, {closest}, longest wait {held:F2} s, late departures {late}");
                if(lunch) Debug.Log($"TRACE plaza steps {walk}, bench gap {bench:F3} m at {benchAt}");
                Check((expected==0?stops>4:stops==expected) && cabin<10,"sample every unloading");
                if(lunch) Check(walk>100 && bench<10,"cross the plaza in both directions");
                Check(late==0,"depart within a single interval between cabins");
                Check(cabin>.32f,"the cabin clears the passenger, closest "+cabin);
                if(lunch) Check(bench>.72f,"both skis clear the benches, closest "+bench);
            }
        }
    }
}
