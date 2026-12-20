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
            public float roll,speed;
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

        void RideCamera(SkiLiftRide ride)
        {
            world.Helmet=false;
            var cable=ride.lift.cable;
            var grip=cable.Carrier(ride.passenger.metres,out var heading);
            var focus=grip-Vector3.up*2.35f;
            var back=Valley.Flat(heading);
            var side=Vector3.Cross(Vector3.up,back);
            var from=focus-back*8-side*5+Vector3.up*2.6f;
            from.y=Max(from.y,Game.snow.Top(new Vector2(from.x,from.z))+3);
            view.transform.SetPositionAndRotation(from,Quaternion.LookRotation(focus-from));
            view.fieldOfView=55;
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
            var second=Race.partner;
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
                motion.Update(rider,chase && skiRoll?leanStrength*.01f:0,descending,snap,Paused,dt);
                if(eye==view)
                    SpeedBlur(chase && second==null && descending && !snap && !Paused?motion.speed:0);
                var q=run.course.run.path;
                // Keep the horizon on the fall line through edge changes. Smooth
                // the height separately so the camera never bounces off a mogul.
                var down=(q.Centre(Min(run.course.leg.end,rider.metres+16))-q.Centre(Max(run.course.leg.start,rider.metres-6))).normalized;
                if(down.sqrMagnitude<.01f) down=q.Direction(rider.metres);
                Vector3 foot=world.Position(Game,rider,blend);
                var p=new Vector2(foot.x,foot.z);
                Vector3 f=Valley.Flat(down);
                float grade=Clamp((map.Height(p-down*3)-map.Height(p+down*9))/12,-.06f,.78f);
                float rate=SmoothStep(0,1,(chase?motion.speed:rider.speed)/23);
                bool wide=freeView==2;
                // Keep the rider close as the view opens up. A lower eye line
                // makes nearby snow move faster without changing the simulation.
                float distance=wide?14:5.7f+.25f*rate;
                var origin=foot-distance*f+Vector3.up*((wide?5.8f:2.08f-.32f*rate)+grade*distance);
                var target=foot+Vector3.up*(.89f-grade*2)+f*2;
                if(world.Helmet)
                {
                    origin=foot+Vector3.up*(1.59f-(rider.board?.48f:.54f)*rider.tuck);
                    target=origin+Valley.Flat(Vector2.Lerp(down,rider.heading,.17f))*15-Vector3.up*(15*grade+1.68f);
                }
                if(eye==view)
                {
                    centre=p;
                    world.Subject=foot+Vector3.up*1.12f;
                }
                var head=eye.transform;
                float spring=snap?1:1-Exp(-dt*(world.Helmet?34:14));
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
                var aim=Quaternion.LookRotation(snap?direction:Vector3.Slerp(head.forward,direction,1-Exp(-dt*9)),Vector3.up);
                head.SetPositionAndRotation(here,aim*Quaternion.AngleAxis(motion.roll,Vector3.forward));
                eye.fieldOfView=(world.Helmet?73:wide?49:second==null?55:61)+rate*(chase?10:5);
            }
            Track(view,Race,ref chaseOne);
            if(second!=null) Track(otherView,second,ref chaseTwo);
        }
    }
}
