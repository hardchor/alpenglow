using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckDay()
        {
            count=0; v=Valley.Read();
            var a=Resort(0); var b=Resort(0);
            for(int i=0;i<6;i++)
            {
                a.Advance(300);
                for(int j=0;j<300;j++) b.Step();
                Check(a.Save()==b.Save(),"seeded guests, lift, economy, snow and weather "+i);
            }
            Debug.Log("PASS seeded season replay");
            var g=Season.Playground(v);
            foreach(bool board in new[]{false,true})
            {
                var piste=g.s.runs.Find(r=>r.plan==5);
                var run=g.FreeSki(piste,board,true);
                run.count=0;
                var p=run.rider;
                p.speed=17;
                p.jump=new Jump{flying=true,height=g.snow.Top(p.pos)+.01f,seconds=.28f,vertical=-14};
                run.Form.boost=1; run.Form.spin=165;
                run.Step(new Control(-1,1,true,false,true));
                Check(p.mode==Activity.Fall,"under-rotated landing must catch an edge");
                for(int i=0;i<80;i++) run.Step(default);
                Check(p.mode==Activity.Ski && p.speed>0,"automatic recovery");
            }
            EdgesOnSnow(g);
            DayAppearance();
            SharedDay();
            DayDiscoveries();
            RoomReplay();
            RelayRoster();
            LongDay();
            Debug.Log("PASS ski day "+count);
        }

        static void EdgesOnSnow(Season g)
        {
            foreach(bool board in new[]{false,true})
            foreach(int surface in new[]{1,2})
            {
                g.snow.PracticeSnow(surface);
                int aggressive=0,clean=0;
                foreach(var piste in g.s.runs)
                {
                    var r=g.FreeSki(piste,board,true);
                    while(!r.finished)
                        r.Step(new Control(-1,r.ticks%32<16?1:-1,true,false));
                    aggressive+=r.Falls;
                    r=g.FreeSki(piste,board,true);
                    while(!r.finished) r.Step(new Control(-1,0,false,false));
                    clean+=r.Falls;
                }
                Debug.Log($"Edges board={board} snow={surface} aggressive={aggressive} relaxed={clean}");
                Check(aggressive>clean && clean==0,"speed and line affect real snow stability");
            }
        }

        static void LongDay()
        {
            var a=new SkiDay(v); var b=new SkiDay(v);
            var team=a.team;
            for(int i=0;i<45000;i++)
            {
                var turn=i%80<40?54:202;
                var frame=new DayFrame(7,turn,256,0);
                a.Step(frame); b.Step(frame);
                if(a.Digest()!=b.Digest()) throw new Exception("long replay diverged at "+i);
            }
            Debug.Log($"Day at {a.game.Clock} stamps={a.Stamps} descents={team[0].completed}/{team[1].completed}/{team[2].completed} vertical={a.Drop}");
            Check(a.game.Clock=="17:00" && a.Stamps==8 && Array.TrueForAll(team,p=>p.completed>8),"keep skiing past sunset");
            a.Step(new DayFrame(7,0,0,0)); b.Step(new DayFrame(7,(int)DayKey.Assist<<11,0,0));
            Check(a.Digest()!=b.Digest(),"changed control detected");
        }

        static void DayAppearance()
        {
            var day=new SkiDay(v);
            day.Step(new DayFrame(12,0,0,0)); // Host arrives before the other two seats.
            var host=day.team[2];
            Check(day.RiderFor(host.Body)==host,"host alone in lobby");
            Check(day.RiderFor(new Visitor{id=host.Body.id})==null,"guest with same number keeps regular outfit");
            var looks=Resources.Load<MotionLibrary>("DayRiders");
            var shared=Resources.Load<MotionLibrary>("MotionLibrary");
            var palettes=new System.Collections.Generic.HashSet<Material>();
            foreach(var rider in day.team)
            {
                var kit=looks.Find(rider.Name);
                var model=kit.levels[0];
                var baseKit=shared.Find(rider.Board?"AlpineSnowboarder":"AlpineSkier");
                Check(model.GetComponent<Animator>().runtimeAnimatorController==
                    baseKit.levels[0].GetComponent<Animator>().runtimeAnimatorController &&
                    kit.chairOffset==baseKit.chairOffset,"shared sport and seat fit "+rider.Name);
                var lods=model.GetComponent<LODGroup>().GetLODs();
                var near=(SkinnedMeshRenderer)lods[0].renderers[0];
                Check(lods.Length==3 && near.sharedMesh.isReadable && palettes.Add(near.sharedMaterial),
                    "unique colours and readable helmet equipment "+rider.Name);
                for(int i=0;i<lods.Length;i++)
                {
                    var r=(SkinnedMeshRenderer)lods[i].renderers[0];
                    Check(r.sharedMaterial==near.sharedMaterial && r.sharedMesh.bindposes.Length==r.bones.Length &&
                        Array.TrueForAll(r.bones,b=>b!=null) && Array.Exists(r.bones,b=>b.name==(rider.Board?"Board":"Ski_L")),
                        $"equipment and bindings {rider.Name} level {i}");
                }
                Check(kit.party && kit.party!=near.sharedMesh && kit.party.bindposes.Length==near.bones.Length,
                    "bare head on dance floor "+rider.Name);
                // The right half of the palette is the continuous face chart.
                // A missing unwrap leaves the rider wearing garment swatches.
                bool Portrait(Mesh mesh,bool eyes)
                {
                    var uv=mesh.uv;
                    return Array.Exists(uv,p=>p.x<.5f) &&
                        Array.Exists(uv,p=>p.x>.72f && p.x<.78f && p.y>.30f && p.y<.37f) &&
                        (!eyes || Array.Exists(uv,p=>p.x>.78f && p.x<.81f && p.y>.52f && p.y<.56f));
                }
                var palette=near.sharedMaterial.GetTexture("_BaseMap");
                Check(palette && palette.width==2*palette.height && Portrait(near.sharedMesh,false) &&
                    Portrait(((SkinnedMeshRenderer)lods[1].renderers[0]).sharedMesh,false),
                    "face under goggles "+rider.Name);
                var meal=Resources.Load<GameObject>("Models/"+rider.Name+"Lunch");
                var lunch=meal.GetComponentInChildren<MeshFilter>();
                CheckSip(lunch,rider.Name);
                Check(Portrait(kit.party,true) && Portrait(lunch.sharedMesh,true),
                    "bare face at lunch and après-ski "+rider.Name);
                Check(meal.GetComponentInChildren<MeshRenderer>().sharedMaterial==near.sharedMaterial &&
                    lunch.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord4),
                    "matching jacket and articulated lunch "+rider.Name);
            }
        }

        // Measure the imported mesh at the top of the sip. The rim and the
        // lower lip rotate about different hinges in the jacket shader.
        static void CheckSip(MeshFilter lunch,string name)
        {
            var mesh=lunch.sharedMesh;
            var verts=mesh.vertices;
            var uv=mesh.uv;
            var pivot=new System.Collections.Generic.List<Vector4>();
            var spin=new System.Collections.Generic.List<Vector4>();
            var shift=new System.Collections.Generic.List<Vector4>();
            mesh.GetUVs(2,pivot); mesh.GetUVs(3,spin); mesh.GetUVs(4,shift);
            var local=lunch.transform.localToWorldMatrix;
            Vector3 Raised(int i)
            {
                Vector3 centre=pivot[i];
                var tilt=Quaternion.AngleAxis(spin[i].w*Rad2Deg,spin[i]);
                return local.MultiplyPoint3x4(centre+tilt*(verts[i]-centre)+(Vector3)shift[i]);
            }
            int lip=Array.FindIndex(uv,q=>Abs(q.x-.75f)<.001f && Abs(q.y-.33f)<.006f);
            float gap=float.PositiveInfinity;
            for(int i=0;i<verts.Length && lip>=0;i++)
            {
                var point=local.MultiplyPoint3x4(verts[i]);
                if(point.y<.545f || point.y>.556f || shift[i].w!=0 || shift[i].sqrMagnitude<.01f) continue;
                gap=Min(gap,Vector3.Distance(Raised(lip),Raised(i)));
            }
            Check(gap<.025f,$"mug meets lower lip {name} ({gap:F3} m)");
        }

        static void SharedDay()
        {
            var day=new SkiDay(v);
            Check(day.hut!=null,"hut available");
            foreach(var r in day.game.s.runs)
                Check(day.game.FreeSki(r,false,true)!=null && day.Feeder(day.game.s.runs.IndexOf(r))!=null,"piste and lift "+r.name);
            var team=day.team;
            void Step(DayKey a=0,DayKey b=0,DayKey c=0)=>day.Step(new DayFrame(7,(int)a<<11,(int)b<<11,(int)c<<11));
            Step();
            Check(team[1].Body.board && !team[2].Body.board && !team[0].Body.board,"kits");
            for(int i=0;i<4000 && team[0].run.ride==null;i++) Step();
            foreach(var p in team) Debug.Log("Day rider "+p.Name+" "+p.Status+" "+p.completed+" "+p.run.rider.metres+" "+p.run.Falls);
            Check(Array.TrueForAll(team,p=>p.completed==1 && p.run.ride!=null),"one shared ride");
            Check(Array.TrueForAll(team,r=>day.RiderFor(r.Body)==r),"chair passengers retain identity");
            Check(team[0].Body.seat!=team[1].Body.seat && team[1].Body.seat!=team[2].Body.seat,"distinct seats");
            Step(DayKey.Go);
            Check(team[0].run.ride!=null,"single vote cannot skip");
            Step(0,DayKey.Go,DayKey.Go);
            Check(team[0].run.ride==null,"skip together");
            for(int i=0;i<4000 && !Array.TrueForAll(team,p=>p.AtBase);i++) Step();
            Step(DayKey.Hut);
            Check(day.NewsFor(team[0])==null && day.NewsFor(team[1])?.EndsWith("H to join")==true,
                "only friends elsewhere see a hut invite");
            Step(0,DayKey.Party,DayKey.Wait);
            Check(day.NewsFor(team[1])==null && day.NewsFor(team[2])?.EndsWith("P to join")==true,
                "only friends elsewhere see an après invite");
            Check(team[0].stop!=null && team[1].stop.Dancing && team[2].waiting,"rest and dance");
            Check(Array.TrueForAll(team,r=>day.RiderFor(r.Body)==r),"social stops retain identity");
            Step(DayKey.Party);
            Check((team[0].finds&SkiDay.Friends)!=0 && (team[1].finds&SkiDay.Friends)!=0,"shared dance floor");
            Step(DayKey.Right|DayKey.Go,DayKey.Go);
            for(int i=0;i<90;i++) Step();
            Check(team[0].run.ride.lift!=team[1].run.ride.lift && team[2].AtBase,"split party");
            Step(DayKey.Race,DayKey.Race);
            for(int i=0;i<301;i++) Step();
            Check(day.Racing==3 && team[2].AtBase,"race by consent");
            for(int i=0;i<5500 && day.Racing!=0;i++) day.Step(new DayFrame(7,256,0,0));
            Check(day.Racing==0 && team[0].wins+team[1].wins==1 && team[1].Best>0 && team[0].completed==3,"race result and cumulative totals");
        }

        static void DayDiscoveries()
        {
            var day=new SkiDay(v);
            day.Step(new DayFrame(7,0,0,0));
            foreach(var r in day.game.s.runs) if(r.plan is 3 or 7)
            {
                int available=0;
                foreach(float steering in new[]{0f,.3f,.6f,.85f,1f})
                {
                    var q=day.game.FreeSki(r,false,true);
                    float peak=0,speed=0,side=0;
                    while(!q.finished)
                    {
                        q.Step(new Control(-1,r.plan==3?steering:-steering,true,false));
                        float height=day.game.snow.RiseAt(q.rider.pos);
                        if(height>peak) { peak=height; speed=q.rider.speed; side=q.rider.side; }
                    }
                    if(steering==0) Check(q.Form.jumps==0,"centre bypasses the hidden jump");
                    available+=q.Form.jumps;
                    Debug.Log($"Powder {r.plan} {r.name} w={r.width} steer={steering} jumps={q.Form.jumps} peak={peak} v={speed} side={side}");
                }
                Check(available>0,"land a side hit on "+r.name);
            }
            int race=(int)DayKey.Race<<11;
            day.team[0].next=day.game.s.runs.FindIndex(r=>r.plan==7);
            day.Step(new DayFrame(7,race,race,race));
            var team=day.team;
            for(int i=0;i<5000 && day.Racing!=0;i++)
            {
                var turn=i%80<40?78:178;
                day.Step(new DayFrame(7,256+129,256+180,turn));
            }
            Debug.Log($"Powder finds {day.Finds}, jumps {team[0].run.Form.jumps}/{team[1].run.Form.jumps}, turns {team[2].run.Form.turns}");
            Check((day.Finds&SkiDay.Kicker)!=0,"off-centre powder jump can be landed");
            Check((day.Finds&SkiDay.Drift)!=0,"link turns in powder");
            using var practice=new DayRoom(day,2);
            practice.Step(race);
            for(int i=0;i<20;i++) practice.Step(0);
            Check(day.Racing==7,"computer riders accept an invitation");
        }

        static void RelayRoster()
        {
            // Different clients see different parts of the lobby. No one skis
            // until the first confirmed command, regardless of arrival order.
            var host=new SkiDay(v);
            var guest=new SkiDay(v);
            host.SetLobby(4);
            host.SetLobby(5);
            host.SetLobby(4);
            host.SetLobby(7);
            guest.SetLobby(7);
            Check(host.Tick==0 && guest.Tick==0 && host.Lobby && host.Active==7,"lobby preserves the first tick");
            for(int i=0;i<900;i++)
            {
                var f=new DayFrame(i<600?7:6,i<50?256:0,i==140?1<<18:0,0);
                host.Step(f);
                guest.Step(f);
                if(host.Digest()!=guest.Digest()) throw new Exception("Online roster drift at "+i);
            }
            Check(host.Active==6 && !host.Lobby && host.Tick==900,"guest leaves without interrupting the run");
        }

        static void RoomReplay()
        {
            using var host=new DayRoom(new SkiDay(v),2,System.Net.IPAddress.Loopback);
            for(int i=0;i<160;i++) host.Step(256);
            using var j=new DayRoom(new SkiDay(v),0,host.Code);
            using var p=new DayRoom(new SkiDay(v),1,host.Code);
            for(int i=0;i<1800;i++)
            {
                j.Pump(i%40<20?12:244); p.Pump(i==600?(int)DayKey.Race<<11:256);
                host.Step(i==605?(int)DayKey.Race<<11:0);
                if(i%30==0) System.Threading.Thread.Sleep(1);
            }
            for(int i=0;i<200 && (j.day.Tick!=host.day.Tick || p.day.Tick!=host.day.Tick);i++)
            { j.Pump(0); p.Pump(0); System.Threading.Thread.Sleep(1); }
            Check(host.day.Active==7 && j.Ready && p.Ready && host.day.Digest()==j.day.Digest() && j.day.Digest()==p.day.Digest(),"late join three-way TCP replay");
            using(var rejected=new DayRoom(new SkiDay(v),1,host.Code))
            {
                bool closed=false;
                for(int i=0;i<80 && !closed;i++)
                {
                    try { rejected.Pump(0); }
                    catch(Exception e) when(e is InvalidOperationException or System.Net.Sockets.SocketException) { closed=true; }
                    host.Step(0); System.Threading.Thread.Sleep(1);
                }
                Check(closed && host.day.Active==7,"duplicate rider rejected");
            }
            using(var wrong=new System.Net.Sockets.TcpClient())
            {
                wrong.Connect(System.Net.IPAddress.Loopback,int.Parse(host.Code.Split(':','/')[1]));
                wrong.GetStream().Write(new byte[24],0,24);
                for(int i=0;i<10;i++) { host.Step(0); System.Threading.Thread.Sleep(1); }
                Check(wrong.Client.Poll(200000,System.Net.Sockets.SelectMode.SelectRead) &&
                    wrong.Available==0 && host.day.Active==7,"incompatible protocol closed");
            }
            p.Dispose();
            for(int i=0;i<30 && host.day.Active==7;i++) { host.Step(0); System.Threading.Thread.Sleep(1); }
            Check(host.day.Active==5,"disconnected guest removed");
        }
    }
}
