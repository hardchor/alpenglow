using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        void Record(string line)=>File.AppendAllText(state,line+"\n");

        // Use the rendered skin, independently of the contact markers used for placement.
        static float Lowest(Transform actor,Snowpack snow,int lod)
        {
            var skin=(SkinnedMeshRenderer)actor.GetComponentInChildren<LODGroup>().GetLODs()[lod].renderers[0];
            var mesh=new Mesh();
            skin.BakeMesh(mesh);
            float min=float.PositiveInfinity;
            foreach(var v in mesh.vertices)
            {
                var point=skin.transform.TransformPoint(v);
                if(point.y>actor.position.y+.9f) continue;
                min=Min(min,point.y-snow.Top(new Vector2(point.x,point.z)));
            }
            UnityEngine.Object.Destroy(mesh);
            return min;
        }

        static int Profile(int fit)=>new[]{1,5,2,7}[fit];

        Visitor OnSlope(bool board)
        {
            g.Play(true);
            g.Speed(0);
            var game=g.Game;
            var p=game.s.people.First(v=>v.mode==Activity.Ski);
            game.s.people.RemoveAll(v=>v!=p);
            var trail=game.s.runs[0];
            p.plan=new[]{new Leg{run=trail.id,end=trail.path.distance}};
            p.step=p.lastLift=p.plaza=0; p.tour=null; p.profile=1;
            p.metres=62; p.speed=10; p.heading=trail.path.Direction(p.metres); p.pos=trail.path.Centre(p.metres);
            p.board=board; p.skill=2; p.previous=false; p.push=p.braking=p.tuck=p.bank=0;
            g.Follow(p.id);
            return p;
        }

        IEnumerable RiderChecks()
        {
            yield return wait;
            foreach(var frame in JumpChecks()) yield return frame;
            var p=OnSlope(false);
            var game=g.Game;
            var names=new HashSet<string>();
            float peak=0,air=0,seam=0;
            int samples=0;
            var chair=game.s.lifts.First(l=>l.cable.seats==4);
            var run=p.plan;
            var heading=p.heading;
            var pos=p.pos;
            foreach(bool board in new[]{false,true})
            for(int fit=0;fit<4;fit++)
            {
                p.profile=Profile(fit); p.board=board;
                p.plan=run; p.step=0; p.pos=pos; p.metres=62; p.heading=heading;
                p.Enter(Activity.Ski);
                g.Follow(p.id); Chase(154,12,4.7f);
                p.skill=2; p.bank=-.9f;
                yield return wait; yield return wait;
                string id=g.RiderId(p);
                Check(id!=null && names.Add(id),"different kit for each sport and fit "+id);
                var root=g.RiderRoot(p);
                Check(root.GetComponentsInChildren<SkinnedMeshRenderer>().Length==3,"three skinned levels");
                var joints=root.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(t=>t.name,t=>t);
                float Foot(string side)=>Vector3.Distance(joints["Binding_"+side].position,joints["Sole_"+side].position);
                foreach(float load in new[]{-.9f,0f,.9f})
                {
                    p.bank=load;
                    yield return null; yield return null;
                    string action=load<0?"CarveLeft":load>0?"CarveRight":"Glide";
                    Check(g.RiderAction(p)==action,"turn follows load "+id+" "+g.RiderAction(p));
                    if(board) Check(Foot("L")<.001f && Foot("R")<.001f,"both boots on the board");
                    else foreach(string side in new[]{"L","R"})
                        Check(Vector3.Distance(joints["Pole_"+side].position,joints["Grip_"+side].position)<.001f,"poles at mittens");
                    float gap=Lowest(root,game.snow,g.RiderLevel(p));
                    peak=Max(peak,-gap); air=Max(air,gap);
                    samples++;
                    Record($"{id}  {action}  lowest {gap:F4} m");
                    if(load<0) { Picture(id); yield return null; }
                }
                float phase=g.RiderPhase(p);
                int seen=0;
                foreach(float distance in new[]{5f,17f,40f,5f})
                {
                    Chase(15,18,distance);
                    yield return wait; yield return wait;
                    Check(g.RiderRoot(p)==root && Abs(g.RiderPhase(p)-phase)<.0001f,"same skeleton and clip time across zoom");
                    seen|=1<<g.RiderLevel(p);
                }
                Check(seen==7,"all three LODs on one skeleton "+seen);
                p.plan=new[]{new Leg{lift=chair.id}};
                p.seat=p.seatCode=0; p.heading=chair.cable.Uphill;
                p.Enter(Activity.Lift);
                g.Follow(p.id); Chase(55,19,6);
                foreach(float d in new[]{.02f,1f,3.8f,16f,chair.cable.span-.35f})
                {
                    chair.rope=p.metres=d;
                    var point=chair.cable.PassengerAt(0,d,out float sit);
                    p.pos=new Vector2(point.x,point.z);
                    g.Follow(p.id); Chase(55,19,6);
                    yield return wait;
                    if(sit>=1)
                    {
                        var mark=Season.RiderSeat(chair,p,out var direction);
                        float ahead=Vector3.Dot(joints["SeatContact"].position-mark,Valley.Flat(direction));
                        float expected=new[]{.124f,.208f,.146f,.133f}[fit];
                        seam=Max(seam,Abs(ahead-expected));
                        Check(g.RiderAction(p)=="ChairRide" && g.RiderGap(p)<.001f && Abs(ahead-expected)<.001f,"seat fit "+id);
                        if(board) Check(Foot("L")<.001f && Foot("R")>.1f,"rear boot clear of binding");
                    }
                    if(d==.02f) Check(g.RiderAction(p)=="ChairBoard","pickup");
                    if(d>chair.cable.span-1) Check(g.RiderAction(p)=="ChairUnload","release "+g.RiderAction(p));
                    if(d==16f && fit==1) { Picture(id+"-seat"); yield return null; }
                }
            }
            Record($"Contact {samples} poses, max penetration {peak:F4} m, max air {air:F4} m, chair error {seam:F5} m");
            Check(peak<.01f && air<.01f,"on-snow equipment contact");
            foreach(var frame in WalkingChecks()) yield return frame;
            foreach(var frame in FootbridgeWalk()) yield return frame;
            foreach(var frame in TerraceVisits()) yield return frame;
            foreach(var frame in Actions()) yield return frame;
            foreach(var frame in Crowd()) yield return frame;
            foreach(var frame in Reel()) yield return frame;
            foreach(var frame in Junctions()) yield return frame;
        }

        // A straight pass along the pavement isolates sole motion from turns.
        // Measure the rendered bones after playback, including the heel roll.
        IEnumerable WalkingChecks()
        {
            foreach(bool board in new[]{false,true})
            for(int fit=0;fit<4;fit++)
            {
                var p=OnSlope(board);
                var game=g.Game;
                p.profile=Profile(fit);
                p.Enter(Activity.Rest);
                p.onSnow=false; p.hasWalk=true; p.plan=Array.Empty<Leg>();
                var start=game.map.Beside(game.map.towns[2].x-36,-6.76f);
                p.heading=game.map.AlongRoad(start.x); p.pos=start;
                p.speed=1.32f; p.walked=0;
                g.Follow(p.id); Chase(80,9,4.2f);
                yield return wait;
                var body=g.RiderRoot(p);
                var joints=body.GetComponentsInChildren<Transform>().ToDictionary(n=>n.name);
                var soles=new[]{joints["Sole_L"],joints["Sole_R"]};
                float size=joints["Spine"].localPosition.y/.151f;
                var last=new Vector3[2];
                float slip=0,clearance=0,miss=0,heel=0,toe=0;
                int flat=0;
                for(int i=0;i<54;i++)
                {
                    p.walked+=p.speed*Season.Dt;
                    p.pos=start+p.heading*p.walked;
                    game.s.elapsed++;
                    yield return null;
                    float support=float.PositiveInfinity;
                    for(int j=0;j<2;j++)
                    {
                        var local=body.InverseTransformPoint(soles[j].position);
                        float roll=Vector3.Dot(soles[j].forward,body.up);
                        heel=Max(heel,roll); toe=Max(toe,-roll);
                        support=Min(support,local.y-.149f*size*Abs(roll));
                        clearance=Max(clearance,local.y);
                        if(i>0 && Max(Abs(last[j].y),Abs(local.y))<.0005f)
                        {
                            slip=Max(slip,Abs(local.z-last[j].z+p.speed*Season.Dt));
                            flat++;
                        }
                        last[j]=local;
                    }
                    miss=Max(miss,Abs(support));
                }
                Record($"Walk {g.RiderId(p)}  {flat} flat samples, peak slide {slip:F5} m, contact error {miss:F5} m, swing {clearance:F3} m");
                Check(flat>=10 && slip<.001f && miss<.003f,"support boot planted");
                Check(heel>.12f && toe>.22f && clearance>.06f*size,"heel strike, toe push and swing");
                var frozen=soles[0].position;
                Chase(80,9,17);
                yield return wait;
                Check(body==g.RiderRoot(p) && Vector3.Distance(frozen,soles[0].position)<.001f,"paused stride survives zoom");
                p.speed=0; p.stay=2;
                game.s.elapsed+=7;
                yield return null; yield return null;
                Check(body==g.RiderRoot(p) && soles.All(t=>Abs(body.InverseTransformPoint(t.position).y)<.001f),
                    "same guest settles on both feet");
            }
        }

        IEnumerable FootbridgeWalk()
        {
            var p=OnSlope(false);
            var map=g.Game.map;
            var centre=map.Beside(map.towns[2].x,14.44f);
            p.Enter(Activity.Crossing);
            p.onSnow=false; p.trip=new Transfer(); p.heading=Vector2.down;
            p.speed=2.8f; p.walked=0;
            p.pos=centre+Vector2.up*7.5f;
            Chase(55,12,5);
            yield return wait;
            var soles=g.RiderRoot(p).GetComponentsInChildren<Transform>().Where(n=>n.name is "Sole_L" or "Sole_R").ToArray();
            float last=g.RiderRoot(p).position.y,step=0,error=0,sink=0;
            for(int i=1;i<=150;i++)
            {
                p.walked=i*.1f;
                p.pos=centre+Vector2.up*(7.5f-p.walked);
                g.Game.s.elapsed++;
                yield return null;
                float y=g.RiderRoot(p).position.y;
                step=Max(step,Abs(y-last));
                if(Abs(7.5f-p.walked)<5.65f) error=Max(error,Abs(y-map.Height(centre)-.55f));
                last=y;
                foreach(var sole in soles)
                for(int end=-1;end<=1;end++)
                {
                    var pt=sole.position+sole.forward*(end*.149f);
                    float z=pt.z-centre.y;
                    float h=Lerp(.55f,z>0?.142f:0,(Abs(z)-5.68f)/1.4f);
                    sink=Max(sink,map.Height(centre)+h-pt.y);
                }
                if(i==75) Picture("footbridge");
                if(i==139) Picture("footbridge-ramp");
            }
            Record($"Footbridge peak rise or drop per 10 cm {step:F4} m, deck error {error:F4} m, peak boot penetration {sink:F4} m");
            Check(soles.Length==2 && sink<.015f,"heel and toe follow both ramps");
            Check(step<.06f && error<.002f,"continuous approaches and level bridge deck");
        }

        IEnumerable TerraceVisits()
        {
            foreach(bool board in new[]{false,true})
            for(int fit=0;fit<4;fit++)
            {
                var p=OnSlope(board);
                var game=g.Game;
                int club=fit%3;
                int admissions=game.s.show.admissions[club];
                p.profile=Profile(fit);
                yield return wait;
                var body=g.RiderRoot(p);
                Check(body!=null,"start terrace visit on snow");
                var bones=body.GetComponentsInChildren<Transform>().ToDictionary(n=>n.name);
                var head=bones["Head"];
                var gear=bones[board?"Board":"Ski_L"];
                float height=(head.position-bones["Neck"].position).magnitude;
                p.Enter(Activity.ToParty);
                p.plan=Array.Empty<Leg>(); p.party=club; p.seat=fit+(board?5:0);
                p.onSnow=false; p.laps=p.limit; p.nightOut=true; p.speed=2;
                p.heading=-Valley.Forward(game.clubs[club].yaw);
                p.pos=game.RackStop(club,p.seat)-p.heading*2.7f;
                var slot=game.Rack(club,p.seat);
                var stop=game.RackStop(club,p.seat);
                g.Follow(p.id); Chase(22,17,6);
                var stages=new List<string>();
                Vector3? parked=null;
                bool sampled=false;
                for(int i=0;i<100;i++)
                {
                    game.Advance(4);
                    yield return null; yield return null;
                    string state=p.party<0?"Exit":p.rack!=RackStep.None?p.rack.ToString():p.Dancing?"Dance":"Approach";
                    if(stages.Count==0 || stages[^1]!=state) stages.Add(state);
                    Check(body==g.RiderRoot(p) && Abs((head.position-bones["Neck"].position).magnitude-height)<.001f,
                        "same rider and scale through "+state);
                    Check(bones["Gear"].lossyScale.x>.99f,"equipment stays full size through "+state);
                    if(p.Handling) Check(Vector2.Distance(p.pos,game.RackStop(club,p.seat))<.04f,"reach the rack first");
                    if(p.Parked)
                    {
                        parked??=gear.position;
                        Check(Vector3.Distance(gear.position,slot)<1 && Vector3.Distance(gear.position,parked.Value)<.002f,
                            "stationary equipment through "+state);
                    }
                    if(p.Dancing)
                    {
                        Check(g.RiderAction(p)=="Dance","dance with same outfit");
                        if(!sampled && p.time>.55f)
                        {
                            sampled=true;
                            float sole=Min(body.InverseTransformPoint(bones["Sole_L"].position).y,
                                body.InverseTransformPoint(bones["Sole_R"].position).y);
                            Check(Abs(sole)<.003f,"floor contact "+g.RiderId(p)+" "+sole);
                            var clubName=game.clubs[club].Model;
                            if(!board) Picture("floor-"+clubName+"-"+fit);
                        }
                        p.recovery=Min(p.recovery,6);
                    }
                    if(!p.Parked && !p.Handling)
                    {
                        Check(Vector3.Distance(bones["Grip_R"].position,gear.position)<.24f,"carry own equipment");
                        if(!board) Check(Vector3.Distance(bones["Grip_L"].position,bones["Pole_L"].position)<.04f,"poles in hand");
                    }
                    if(fit==0 && !board && p.Handling && p.rackTime<.14f)
                    {
                        var copy=Season.Restore(game.map,game.Save());
                        var same=copy.s.people.First(v=>v.id==p.id);
                        Check(same.rack==p.rack && Abs(same.rackTime-p.rackTime)<.001f,"resume "+state);
                        copy.Advance(Season.Hz);
                        Check(same.rack!=p.rack,"finish "+state+" on reload");
                    }
                    if(p.party<0)
                    {
                        Check(Vector2.Dot(p.pos-stop,Valley.Forward(game.clubs[club].yaw))>1,"step clear of the deck");
                        break;
                    }
                }
                Check(sampled && string.Join(",",stages)=="Approach,Stow,ToFloor,Dance,ToRack,Collect,StepAway,Exit" &&
                    game.s.show.admissions[club]==admissions+1,"one admission and pickup "+string.Join(",",stages));
                Record("Terrace "+g.RiderId(p)+"  "+string.Join(" ",stages));
            }
        }

        IEnumerable Actions()
        {
            foreach(bool board in new[]{false,true})
            {
                var p=OnSlope(board);
                Chase(142,12,5);
                yield return wait; yield return wait;
                string kit=g.RiderId(p);
                void Expect(string action)=>Check(g.RiderId(p)==kit && g.RiderAction(p)==action,
                    kit+" expected "+action+" got "+g.RiderAction(p));
                p.tuck=1; yield return null; yield return null;
                Expect("Tuck");
                p.tuck=0; p.push=1; p.phase=PI; yield return null; yield return null;
                Expect("Skate");
                p.push=0; p.braking=1; yield return null; yield return null;
                Expect("Brake");
                p.skill=0; p.speed=2; p.braking=board?0:1; yield return null; yield return null;
                Expect(board?"SideSlip":"Snowplough");
                Picture(board?"sideslip":"wedge");
                yield return null;
                p.speed=0; p.Enter(Activity.Fall); p.time=1; p.recovery=3;
                yield return null; yield return null;
                Expect("Fall");
                Picture(board?"fall-board":"fall-skis");
                yield return null;
                p.time=2.38f; yield return null; yield return null;
                Expect("Recover");
                Picture(board?"recover-board":"recover-skis");
                yield return null;
                p.Enter(Activity.Ski); p.skill=2; p.braking=0; p.bank=-.9f;
                yield return null; yield return null;
                Expect("CarveLeft");
                p.bank=.9f;
                g.Game.s.elapsed++;
                yield return null; yield return null;
                Expect("CarveRight");
                var joints=g.RiderRoot(p).GetComponentInChildren<SkinnedMeshRenderer>().bones;
                var hip=joints.First(t=>t.name=="Hips");
                var midway=hip.position;
                yield return wait;
                Check(Vector3.Distance(midway,hip.position)<.001f,"paused mid-turn");
                g.Game.s.elapsed+=7;
                yield return null; yield return null;
                Check(Vector3.Distance(midway,hip.position)>.02f,"turn finishes after resume");
            }
        }

        IEnumerable Junctions()
        {
            foreach(int side in new[]{-1,1})
            {
                g.Play(); g.Speed(0);
                var game=g.Game;
                game.s.cash=50000;
                Check(game.Build(0),"junction starter");
                var run=game.s.runs[0];
                var path=run.path;
                float at=path.distance*.74f;
                var travel=path.Direction(at-5);
                var right=Valley.Right(travel);
                var spur=new Piste{id=game.s.next++,type="easy",width=24,name="Shortcut",
                    pins=new[]{path.Centre(at),path.Centre(at)+travel*20+side*right*16,run.Finish+Vector2.right*side*20}};
                game.s.runs.Add(spur);
                game=new Season(game.map,game.s);
                typeof(OpeningDay).GetProperty("Game").SetValue(g,game);
                Check(game.AddStage(game.net.trips.Find(t=>t.legs.Length==2 && t.Last==run.id)),"through run");
                var p=game.StartTour(false);
                p.step=1; p.mode=Activity.Ski; p.metres=at-31; p.pos=path.Centre(p.metres);
                p.heading=path.Direction(p.metres); p.speed=10; p.previous=false;
                g.Follow(p.id); Chase(0,14,13);
                yield return wait; yield return wait;
                string branch=side<0?"Left":"Right";
                Picture("junction-"+branch);
                yield return null;
                var nodes=UnityEngine.Object.FindObjectsByType<Transform>();
                foreach(string sign in new[]{branch,"Straight"})
                {
                    string key="PisteSign"+sign;
                    var junction=game.map.Ground(path.Centre(at));
                    var ground=nodes.Where(n=>n.name==key+"_Ground")
                        .OrderBy(n=>(n.position-junction).sqrMagnitude).FirstOrDefault();
                    Check(ground!=null,"render "+key+" at junction");
                    var siblings=ground.parent.GetComponentsInChildren<Transform>();
                    var face=siblings.First(n=>n.name==key+"_Face");
                    var arrow=siblings.First(n=>n.name==key+"_ArrowTip").position-face.position;
                    Check(Vector3.Dot(face.position-ground.position,Valley.Flat(travel))<-.12f,"post faces approaching guest");
                    Check(sign=="Straight"?arrow.y>.28f:Vector3.Dot(arrow,Valley.Flat(right))*side>.75f,"arrow points "+sign);
                }
            }
        }

        IEnumerable Crowd()
        {
            var p=OnSlope(false);
            var game=g.Game;
            var path=game.s.runs[0].path;
            Chase(6,18,8);
            for(int i=1;i<400;i++)
            {
                float d=Max(2,path.distance-2);
                float at=Repeat(53+i/9*4.6f,d);
                var v=new Visitor{id=10000+i,profile=10000+i,plan=p.plan,mode=Activity.Ski,
                    name="Test "+i,metres=at,pos=path.Point(at,(i%9-4)*1.98f),heading=path.Direction(at),
                    board=i%3==0,skill=i%3,onSnow=true,speed=9};
                game.s.people.Add(v);
            }
            Record($"Crowd renderer test, 400 skiers and snowboarders, {Screen.width} x {Screen.height}, {SystemInfo.graphicsDeviceName}, simulation positions held");
            try
            {
                foreach(bool enabled in new[]{false,true,true,false})
                {
                    g.RigsEnabled=enabled;
                    var samples=new List<float>();
                    var draw=new List<float>();
                    for(int i=-35;i<90;i++)
                    {
                        foreach(var rider in game.s.people) rider.bank=.84f*Sin(.096f*i+rider.id);
                        game.s.elapsed++;
                        double start=Time.realtimeSinceStartupAsDouble;
                        yield return null;
                        if(i<0) continue;
                        samples.Add((float)((Time.realtimeSinceStartupAsDouble-start)*1000));
                        draw.Add(g.DrawMillis);
                    }
                    samples.Sort(); draw.Sort();
                    Record($"Skinned {enabled}   rigs {g.AnimatedRiders}   frame ms median {samples[45]:F2} p95 {samples[85]:F2}   world CPU ms median {draw[45]:F2} p95 {draw[85]:F2}");
                    Check(enabled?g.AnimatedRiders==24 && g.RiderId(p)!=null:g.AnimatedRiders==0,"bounded pool with a protected subject");
                    if(enabled) { Picture("crowd"); yield return null; }
                }
            }
            finally { g.RigsEnabled=true; }
        }

        IEnumerable Reel()
        {
            if(Environment.GetEnvironmentVariable("ALPENGLOW_REEL")!="1") yield break;
            string folder=Path.Combine(dir,"frames");
            Directory.CreateDirectory(folder);
            float old=Time.captureDeltaTime;
            var display=g.Root.style.display;
            int n=0;
            void Shot()=>ScreenCapture.CaptureScreenshot(Path.Combine(folder,$"frame-{n++:D4}.png"));
            try
            {
                Time.captureDeltaTime=Season.Dt;
                g.Root.style.display=UnityEngine.UIElements.DisplayStyle.None;
                foreach(bool board in new[]{false,true})
                {
                    var p=OnSlope(board);
                    Chase(board?-135:23,board?11:13,board?6.2f:6.4f);
                    for(int i=0;i<16;i++) yield return null;
                    for(int i=0;i<120;i++)
                    {
                        g.Game.Step(new Control(p.id,i<23?-.82f:i<66?.85f:i<105?-.82f:.55f,false,false));
                        Check(p.mode==Activity.Ski,"stay on course through the turn");
                        Shot(); yield return null;
                    }
                }
                var seated=OnSlope(true);
                var game=g.Game;
                var lift=game.s.lifts.First(l=>l.cable.seats==4);
                seated.seat=seated.seatCode=0; seated.speed=0;
                seated.heading=lift.cable.Uphill;
                seated.plan=new[]{new Leg{lift=lift.id}};
                seated.Enter(Activity.Lift);
                lift.spinning=true;
                g.Follow(seated.id);
                Chase(70,13,6.2f);
                for(int i=-20;i<86;i++)
                {
                    float d=Max(i,0)*Season.Dt*lift.Speed;
                    lift.rope=seated.metres=d;
                    var point=lift.cable.PassengerAt(0,d,out _);
                    seated.pos=new Vector2(point.x,point.z);
                    game.s.elapsed++;
                    if(i>=0) Shot();
                    yield return null;
                }
                for(int i=-20;i<=68;i++)
                {
                    float d=lift.cable.span-(68-Max(i,0))*Season.Dt*lift.Speed;
                    lift.rope=seated.metres=d;
                    var point=lift.cable.PassengerAt(0,d,out _);
                    seated.pos=new Vector2(point.x,point.z);
                    if(i==-20) { g.Follow(seated.id); Chase(70,13,6.2f); }
                    game.s.elapsed++;
                    if(i>=0) Shot();
                    yield return null;
                }
                Record($"Rendered {n} in-game frames at {Season.Hz} Hz.");
            }
            finally { Time.captureDeltaTime=old; g.Root.style.display=display; }
        }
    }
}
