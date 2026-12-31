using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool skiRoll=true,skiBlur=true;
        int leanStrength=100;
        ChaseMotion chaseOne,chaseTwo;

        // Keep separate springs for the two riders in split screen.
        struct ChaseMotion
        {
            public float roll,speed,bearing;
            float velocity;

            public void Update(Visitor rider,float strength,bool descending,bool snap,bool paused,float dt)
            {
                if(snap)
                {
                    roll=velocity=0;
                    speed=rider.speed;
                    return;
                }
                if(!paused) speed=Lerp(speed,rider.speed,1-Exp(-dt*5));
                if(strength==0) { roll=velocity=0; return; }
                if(paused || dt<=0) return;

                // Downhill already filters lateral acceleration into bank. Ignore
                // tiny course corrections and ease back to level when edges release.
                float edge=Clamp01((Abs(rider.bank)-.07f)/.93f);
                // Bring moderate turns into view before the rider reaches
                // full edge, as the rider animation does.
                edge+=.55f*edge*(1-edge);
                float pace=SmoothStep(0,1,(rider.speed-3)/9);
                float limit=SmoothStep(6,10,(rider.speed-12)/8);
                float target=descending && !rider.jump.flying
                    ? -Sign(rider.bank)*edge*pace*limit*strength*(1-rider.braking) : 0;
                roll=SmoothDamp(roll,target,ref velocity,.14f,60,dt);
            }
        }
        DownhillBlur blur;
        public float ChaseBlur { get; private set; }
        void ToggleSkiRoll() { skiRoll=!skiRoll; StoreSettings(); needsHud=true; }
        void ToggleSkiBlur() { skiBlur=!skiBlur; StoreSettings(); needsHud=true; }

        void SpeedBlur(float speed)
        {
            ChaseBlur=skiBlur?SmoothStep(0,1,(speed-10)/11):0;
        }

        void RenderChase(ScriptableRenderContext context,Camera camera)
        {
            if(camera!=view || ChaseBlur<=0) return;
            blur??=new DownhillBlur();
            blur.material.SetFloat("_Strength",ChaseBlur);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(blur);
        }

        // Only the solo game camera needs a colour copy. Swap its result into
        // the graph before post processing, leaving the overlay UI untouched.
        sealed class DownhillBlur : ScriptableRenderPass
        {
            public readonly Material material=new Material(Resources.Load<Shader>("DownhillBlur"));
            public DownhillBlur()
            {
                renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture=true;
            }

            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
            {
                var resources=frame.Get<UniversalResourceData>();
                if(resources.isActiveTargetBackBuffer) return;
                var source=resources.activeColorTexture;
                var desc=graph.GetTextureDesc(source);
                desc.name="Downhill blur";
                desc.clearBuffer=false;
                var output=graph.CreateTexture(desc);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source,output,material,0),passName:desc.name);
                resources.cameraColor=output;
            }
        }

        float chairLook;
        void RideCamera(SkiLiftRide ride)
        {
            world.Helmet=false;
            var cable=ride.lift.cable;
            var grip=cable.Carrier(ride.passenger.metres,out var heading);
            var focus=cable.SurfaceLift?cable.SurfaceFoot(0,ride.passenger.metres)+Vector3.up:grip-Vector3.up*2.35f;
            if(room!=null && freeView==1 && !cable.SurfaceLift && ride.lift.type!="gondola")
            {
                world.Helmet=true;
                var forward=Valley.Flat(cable.Uphill);
                chairLook=Lerp(chairLook,ReadControl(-1).turn*85,1-Exp(-7*Time.unscaledDeltaTime));
                var eye=world.Position(Game,ride.passenger)+Vector3.up*.77f+forward*.19f;
                view.transform.SetPositionAndRotation(eye,Quaternion.AngleAxis(chairLook,Vector3.up)*Quaternion.LookRotation(forward-Vector3.up*.16f));
                view.fieldOfView=78;
                centre=ride.passenger.pos;
                world.Subject=eye;
                return;
            }
            var back=Valley.Flat(heading);
            var side=Vector3.Cross(Vector3.up,back);
            var from=focus-back*8-side*5+Vector3.up*2.6f;
            // The high seat back hides the whole group. Keep Wide behind the
            // carrier and use the other external view for the riders.
            bool friends=room!=null && freeView==0 && !cable.SurfaceLift && ride.lift.type!="gondola";
            if(friends)
            {
                var seats=Vector3.zero;
                int count=0;
                foreach(var member in Day.team)
                    if(Day.Here(member.slot) && member.run.ride?.lift==ride.lift)
                    {
                        seats+=world.Position(Game,member.Body);
                        count++;
                    }
                focus=seats/Max(1,count)+Vector3.up*.32f;
                from=focus+back*3.65f+side*.55f+Vector3.up*.25f;
            }
            from.y=Max(from.y,Game.snow.Top(new Vector2(from.x,from.z))+(friends?1.5f:3));
            view.transform.SetPositionAndRotation(from,Quaternion.LookRotation(focus-from));
            view.fieldOfView=friends?46:55;
            centre=ride.passenger.pos;
            world.Subject=focus;
        }

        void ResetSkiCamera()
        {
            SpeedBlur(0);
            chaseOne=chaseTwo=default;
            if(otherView!=null) otherView.enabled=false;
            view.rect=new Rect(0,0,1,1);
            world.PartnerCamera=null;
            world.Helmet=false;
            world.Subject=null;
        }

        void SkiCamera(bool snap)
        {
            if(room!=null && (Local.stop!=null || Local.queue!=null))
            {
                world.Helmet=false; SpeedBlur(0);
                var p=Local.Body;
                centre=p.pos;
                var target=world.Position(Game,p)+Vector3.up;
                var dir=Valley.Flat(p.heading);
                var origin=target-dir*4+Vector3.Cross(Vector3.up,dir)*2+Vector3.up*1.65f;
                if(p.mode==Activity.Break)
                {
                    // Look down the length of one table from inside the wind screens.
                    var cafe=Day.hut;
                    var point=cafe.Table(p.seat);
                    target=new Vector3(point.x,target.y-.39f,point.y);
                    origin=target-Valley.Flat(Valley.Right(cafe.Forward))*2.35f+Vector3.up*.71f;
                }
                else
                {
                    if(p.Dancing)
                    {
                        var floor=Game.Terrace(1,1);
                        target=map.Ground(floor,1);
                        origin=target-Valley.Flat((Game.StageCentre-floor).normalized)*5+Vector3.up*1.65f;
                    }
                    origin.y=Max(origin.y,Game.snow.Top(new Vector2(origin.x,origin.z))+2);
                }
                view.transform.SetPositionAndRotation(origin,Quaternion.LookRotation(target-origin));
                world.Subject=target;
                view.fieldOfView=63;
                return;
            }
            var second=Race.partner;
            if(Race.ride==null) chairLook=0;
            if(Race.ride!=null) { SpeedBlur(0); RideCamera(Race.ride); return; }
            if(second!=null && world.PartnerCamera==null)
            {
                if(otherView==null)
                {
                    otherView=new GameObject("P2 · downhill",typeof(Camera)).GetComponent<Camera>();
                    otherView.transform.SetParent(transform,false);
                    var primary=view.GetUniversalAdditionalCameraData();
                    var secondary=otherView.GetUniversalAdditionalCameraData();
                    secondary.renderPostProcessing=primary.renderPostProcessing;
                    secondary.antialiasing=primary.antialiasing;
                    secondary.antialiasingQuality=primary.antialiasingQuality;
                }
                otherView.CopyFrom(view);
                otherView.enabled=true;
                otherView.depth=view.depth+1;
                view.rect=new Rect(0,0,.5f,1);
                otherView.rect=new Rect(.5f,0,.5f,1);
                world.PartnerCamera=otherView;
            }
            world.Helmet=freeView==1 && second==null;
            float dt=Min(Time.unscaledDeltaTime,.1f);
            float blend=replay>=0 || Paused?1:Clamp01((float)pending);
            void Track(Camera eye,Slalom run,ref ChaseMotion motion)
            {
                var rider=replay>=0 && run.GhostAt(replay,true)?run.ghost:run.rider;
                bool chase=freeView==0;
                bool descending=!run.finished || replay>=0;
                if(!world.Helmet) motion.Update(rider,chase && skiRoll?leanStrength*.01f:0,descending,snap,Paused,dt);
                if(world.Helmet && Paused && !snap) return;
                if(eye==view)
                    SpeedBlur(chase && second==null && descending && !snap && !Paused?motion.speed:0);
                var q=run.course.run.path;
                // Keep the horizon on the fall line through edge changes. Smooth
                // the height separately so the camera never bounces off a mogul.
                var down=(q.Centre(Min(run.course.leg.end,rider.metres+16))-q.Centre(Max(run.course.leg.start,rider.metres-6))).normalized;
                if(down.sqrMagnitude<.01f) down=q.Direction(rider.metres);
                var travel=AlpineWorld.Direction(rider,blend);
                if(world.Helmet) down=travel;
                else if(!run.Form.guided)
                {
                    float wanted=Valley.Yaw(travel);
                    motion.bearing=snap?wanted:LerpAngle(motion.bearing,wanted,1-Exp(-dt*11));
                    down=Valley.Forward(motion.bearing);
                }
                Vector3 foot=world.Position(Game,rider,blend);
                var p=new Vector2(foot.x,foot.z);
                Vector3 f=Valley.Flat(down);
                float grade=Clamp((map.Height(p-down*3)-map.Height(p+down*9))/12,-.78f,.78f);
                float rate=SmoothStep(0,1,(chase?motion.speed:rider.speed)/23);
                bool wide=freeView==2;
                // Keep the rider close as the view opens up. A lower eye line
                // makes nearby snow move faster without changing the simulation.
                float distance=wide?14:5.7f+.25f*rate;
                var origin=foot-distance*f+Vector3.up*((wide?5.8f:2.08f-.32f*rate)+grade*distance);
                var target=foot+Vector3.up*(.89f-grade*2)+f*2;
                if(world.Helmet)
                {
                    // Read the last evaluated pose relative to its feet so camera
                    // travel stays on the interpolated line, even at low frame rates.
                    var right=Valley.Flat(Valley.Right(travel));
                    var offset=world.Rider(rider)?.EyeOffset??Vector3.up*(1.59f-.54f*rider.tuck);
                    float across=Vector3.Dot(offset,right);
                    float lean=-Atan2(across,Max(.7f,offset.y))*Rad2Deg;
                    motion.roll=snap?lean:Lerp(motion.roll,lean,1-Exp(-dt*19));
                    float time=replay>=0?replay:run.Elapsed+run.runOut-(1-blend)*Season.Dt;
                    float chatter=rider.jump.flying?0:rate*(.55f+Abs(rider.bank)*.47f+
                        (Game.snow.At(p)?.rough??0))+.8f*rider.jump.landing;
                    float buzz=chatter*(Sin(time*53)+.43f*Sin(time*79));
                    float shake=chatter*Sin(time*39);
                    float forward=Lerp(.21f,.31f,rider.tuck);
                    origin=foot+f*forward+Vector3.up*(Clamp(offset.y,.83f,1.67f)-grade*forward+buzz*.012f)
                        +right*(across+shake*.009f);
                    float pitch=Atan(grade)*Rad2Deg+11+2*rider.tuck+buzz*.31f;
                    target=origin+15*(Quaternion.AngleAxis(pitch,right)*f+right*(shake*.003f));
                }
                if(eye==view)
                {
                    centre=p;
                    world.Subject=foot+Vector3.up*1.12f;
                }
                var head=eye.transform;
                float spring=snap || world.Helmet?1:1-Exp(-dt*14);
                Vector3 here=Vector3.Lerp(head.position,origin,spring);
                here.y=Lerp(head.position.y,origin.y,snap?1:1-Exp(-dt*(world.Helmet?19:10)));
                here.y=Max(here.y,Game.snow.Top(new Vector2(here.x,here.z))+(world.Helmet?.94f:1.75f));
                if(!world.Helmet && world.Sight!=null)
                {
                    Vector3 centreMass=foot+Vector3.up*.92f;
                    Vector3 start=here;
                    // Walk in along the camera boom on tight bends where the
                    // trees close in, without changing the rider's direction.
                    for(int i=1;i<=5 && !world.Sight.Clear(here,centreMass);i++)
                        here=Vector3.Lerp(start,centreMass+Vector3.up*.45f,i*.15f);
                }
                var direction=(target-here).normalized;
                var aim=Quaternion.LookRotation(snap || world.Helmet?direction:Vector3.Slerp(head.forward,direction,1-Exp(-dt*9)),Vector3.up);
                head.SetPositionAndRotation(here,aim*Quaternion.AngleAxis(motion.roll,Vector3.forward));
                eye.fieldOfView=(world.Helmet?84:wide?49:second==null?55:61)+rate*(chase?10:5);
            }
            Track(view,Race,ref chaseOne);
            if(second!=null) Track(otherView,second,ref chaseTwo);
        }
    }
}
