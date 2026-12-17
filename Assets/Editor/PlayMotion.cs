using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.InputSystem.LowLevel;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        // Freeze the same spot and lens for all three frames. The crossfall
        // stays visible behind the tails, independent of chase-camera lag.
        IEnumerable BladeView(Season game,Visitor p)
        {
            var lens=Camera.main;
            var oldPos=lens.transform.position;
            var oldRot=lens.transform.rotation;
            float oldView=lens.fieldOfView,bank=p.bank,speed=p.speed,brake=p.braking;
            int oldSkill=p.skill;
            bool oldBoard=p.board;
            var oldHeading=p.heading;
            var path=game.s.runs[0].path;
            var axis=path.Direction(p.metres);
            p.heading=(axis-Valley.Right(axis)*.65f).normalized;
            // Keep the powder out of the inspection lens. The A/D and board
            // chase views above and below run with normal speed and spray.
            p.speed=3; p.braking=0;
            var root=SkiContact.Carve(game.snow,p.pos,p.heading,0,2,SkiContact.Gear.Parallel,0,out var plane,out _);
            var focus=root+plane*new Vector3(0,.27f,-.21f);
            var eye=root+plane*new Vector3(0,.58f,-3.04f);
            void Close(ScriptableRenderContext context,Camera view)
            {
                if(view!=lens) return;
                view.fieldOfView=38;
                view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye));
            }
            RenderPipelineManager.beginCameraRendering+=Close;
            try
            {
                foreach(bool board in new[]{false,true})
                for(int skill=2;skill>=0;skill--)
                {
                    p.board=board; p.skill=skill;
                    g.Open("Follow");
                    string model=board?"AlpineSnowboarder":"AlpineSkier";
                    string name=board?"deck":"blades";
                    if(skill<2) name+=skill==0?"-beginner":"-intermediate";
                    foreach(float load in new[]{-.85f,0,.85f})
                    {
                        p.bank=load;
                        yield return wait;
                        Check(g.RiderId(p)?.StartsWith(model)==true && Shown(g.RiderId(p)),"edge comparison shows "+model);
                        Picture(name+(load<0?"-left":load>0?"-right":"-flat"));
                        yield return null;
                    }
                }
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering-=Close;
                p.board=oldBoard; p.skill=oldSkill; p.bank=bank;
                p.speed=speed; p.braking=brake; p.heading=oldHeading;
                lens.fieldOfView=oldView;
                lens.transform.SetPositionAndRotation(oldPos,oldRot);
            }
        }

        IEnumerable MouseOrbit(bool chase)
        {
            var cam=Camera.main.transform;
            var mouse=InputSystem.AddDevice<Mouse>();
            var centre=new Vector2(Screen.width*.5f,Screen.height*.5f);
            var delta=new Vector2(80,30);
            try
            {
                var start=cam.eulerAngles;
                foreach(var button in new[]{MouseButton.Right,MouseButton.Middle})
                {
                    // Drag out with one button, then back with the other over four frames.
                    bool back=button==MouseButton.Middle;
                    int steps=back?4:1;
                    var point=back?centre+delta:centre;
                    var step=(back?-delta:delta)/steps;
                    var before=cam.eulerAngles;
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(button));
                    yield return null;
                    for(int i=0;i<steps;i++)
                    {
                        point+=step;
                        InputSystem.QueueStateEvent(mouse,new MouseState{position=point,delta=step}.WithButton(button));
                        yield return null;
                    }
                    InputSystem.QueueStateEvent(mouse,new MouseState{position=point});
                    yield return null;
                    if(chase) { yield return wait; yield return wait; yield return wait; }
                    float turn=DeltaAngle(before.y,cam.eulerAngles.y)*(back?-1:1);
                    float tilt=DeltaAngle(cam.eulerAngles.x,before.x)*(back?-1:1);
                    string result=$"{button} {(chase?"follow":"valley")} orbit {turn:F2} yaw, {tilt:F2} pitch";
                    File.AppendAllText(state,result+"\n");
                    Check(turn>32 && turn<41 && tilt>8 && tilt<12,result);
                }
                Check(Quaternion.Angle(Quaternion.Euler(start),cam.rotation)<1,"opposite mouse drags restore the view");
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        IEnumerable Motion()
        {
            g.Play(true);
            g.Speed(0);
            g.Open(null);
            yield return wait;
            foreach(var frame in MouseOrbit(false)) yield return frame;
            var cam=Camera.main.transform;
            var mouse=InputSystem.AddDevice<Mouse>();
            var middle=new Vector2(Screen.width*.52f,Screen.height*.54f);
            try
            {
                var before=cam.position;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=middle,scroll=Vector2.up});
                yield return null;
                int changes=0;
                float last=0,maxStep=0;
                for(int i=0;i<120 && (last<.001f || i<60);i++)
                {
                    yield return null;
                    float traveled=(cam.position-before).magnitude;
                    Check(traveled+.001f>=last,"single wheel tick never reverses");
                    maxStep=Max(maxStep,traveled-last);
                    if(traveled>last+.001f) changes++;
                    last=traveled;
                    if(changes>=6 && Time.unscaledDeltaTime>.04f && i>18) break;
                }
                Debug.Log($"TRACE wheel {changes} frames, max fraction {maxStep/last:F3}");
                Check(changes>=5 && last>1 && maxStep<last*.42f,$"gradual zoom, {changes} frames, {maxStep:F2} of {last:F2} m");
                float fraction=last/372f; // SeeTown starts the visit at 372 m.
                File.AppendAllText(state,$"Wheel {fraction:P2} closer over {changes} frames\n");
                Check(fraction>.076f && fraction<.087f,$"one wheel step should close about 8%, got {fraction:P2}");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=middle,scroll=Vector2.down});
                yield return wait; yield return wait; yield return wait;
                Check((cam.position-before).magnitude<.45f,"return to the same distance with a reverse tick");
            }
            finally { InputSystem.RemoveDevice(mouse); }
            var game=g.Game;
            var people=game.s.people;
            var p=people.First(a=>a.mode==Activity.Ski);
            var trail=game.s.runs[0];
            people.Clear(); people.Add(p);
            p.plan=new[]{new Leg{run=trail.id,end=trail.path.distance}};
            p.step=p.lastLift=0; p.plaza=0; p.tour=null;
            p.metres=84; p.speed=10; p.heading=trail.path.Direction(84); p.pos=trail.path.Centre(84);
            p.board=false; p.skill=2; p.previous=false; p.braking=p.tuck=p.bank=0;
            g.Follow(p.id);
            Chase(0,40,13);
            yield return wait;
            foreach(var frame in MouseOrbit(true)) yield return frame;
            g.Follow(p.id);
            var keys=InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.C));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                yield return wait;
                Check(g.Manual,"take control of a skier");
                float initialYaw=cam.eulerAngles.y;
                var dir=p.heading;
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.A));
                yield return wait;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                g.Speed(0);
                yield return wait;
                float swing=Abs(DeltaAngle(initialYaw,cam.eulerAngles.y));
                Debug.Log($"TRACE left turn {Vector2.Angle(dir,p.heading):F2} deg, view {swing:F2} deg");
                Check(Vector2.Dot(p.heading,Valley.Right(dir))<-.12f && swing<5.5f,$"A turns skis without orbiting ({swing:F2} degrees)");
                Picture("left-edge");
                yield return null;
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.D));
                g.Speed(1);
                yield return wait; yield return wait;
                InputSystem.QueueStateEvent(keys,new KeyboardState());
                g.Speed(0);
                yield return wait;
                Debug.Log($"TRACE right turn {Vector2.Angle(dir,p.heading):F2} deg, view {Abs(DeltaAngle(initialYaw,cam.eulerAngles.y)):F2} deg");
                Check(Vector2.Dot(p.heading,Valley.Right(dir))>.08f && Abs(DeltaAngle(initialYaw,cam.eulerAngles.y))<6,"change edges with D, stable horizon");
                Picture("right-edge");
                yield return null;
            }
            finally { InputSystem.RemoveDevice(keys); }

            p.previous=false;
            foreach(var frame in BladeView(game,p)) yield return frame;
            p.skill=0; p.speed=3; p.braking=1; p.bank=.12f;
            g.Follow(p.id); Chase(8,38,10);
            yield return wait; yield return wait;
            Picture("snowplough"); yield return null;
            p.board=true; p.skill=2; p.speed=12; p.bank=-.86f; p.braking=0;
            g.Follow(p.id); Chase(-32,20,10);
            yield return wait; yield return wait;
            Picture("board-edge"); yield return null;
            p.Enter(Activity.Fall); p.speed=p.bank=0; p.time=1; p.recovery=3;
            yield return wait; yield return wait;
            Picture("board-fall"); yield return null;
            p.party=1; p.mode=Activity.Party; p.seat=2; p.speed=p.bank=0; p.time=2;
            p.pos=game.Terrace(1,2);
            p.heading=(game.StageCentre-p.pos).normalized;
            g.Follow(p.id); Chase(160,15,7);
            var worldInstance=typeof(OpeningDay).GetField("world",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(g);
            var stage=worldInstance.GetType().GetProperty("Beat");
            for(int i=0;i<3;i++)
            {
                stage.SetValue(worldInstance,i*.38f);
                yield return wait;
                Picture("dance-"+i); yield return null;
            }

            foreach(int seats in new[]{2,4,6})
            {
                var lift=game.s.lifts.First(l=>l.cable.seats==seats);
                var cable=lift.cable;
                p.board=false; p.seat=0; p.seatCode=0; p.party=-1; p.onSnow=true;
                p.heading=cable.Uphill;
                p.plan=new[]{new Leg{lift=lift.id}};
                p.Enter(Activity.Lift);
                lift.spinning=true;
                int n=0;
                foreach(float d in new[]{.06f,seats==6?3.5f:1.04f,seats==6?7.8f:2.4f,11f,cable.span-.26f})
                {
                    lift.rope=p.metres=d;
                    var point=cable.PassengerAt(0,d,out _);
                    p.pos=new Vector2(point.x,point.z);
                    g.Follow(p.id);
                    Chase(seats==6?-98:44,31,10);
                    yield return wait;
                    Picture($"lift-{seats}-{n++}"); yield return null;
                }
            }
        }
    }
}
