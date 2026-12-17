using UnityEngine;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void ResetSkiCamera()
        {
            if(otherView!=null) otherView.enabled=false;
            view.rect=new Rect(0,0,1,1);
            world.PartnerCamera=null;
            world.Helmet=false;
            world.Subject=null;
        }

        void SkiCamera(bool snap)
        {
            var second=Race.partner;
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
            void Track(Camera eye,Slalom run)
            {
                var rider=replay>=0 && run.GhostAt(replay,true)?run.ghost:run.rider;
                var q=run.course.run.path;
                // Keep the horizon on the fall line through edge changes. Smooth
                // the height separately so the camera never bounces off a mogul.
                var down=(q.Centre(Min(run.course.leg.end,rider.metres+16))-q.Centre(Max(run.course.leg.start,rider.metres-6))).normalized;
                if(down.sqrMagnitude<.01f) down=q.Direction(rider.metres);
                Vector3 foot=world.Position(Game,rider,blend);
                var p=new Vector2(foot.x,foot.z);
                Vector3 f=Valley.Flat(down);
                float grade=Clamp((map.Height(p-down*3)-map.Height(p+down*9))/12,-.06f,.78f);
                float rate=SmoothStep(0,1,rider.speed/23);
                bool wide=freeView==2;
                float distance=wide?14:5.7f+1.35f*rate;
                var origin=foot-distance*f+Vector3.up*((wide?5.8f:2.08f)+grade*distance);
                var target=foot+Vector3.up*(.89f-grade*2)+f*2;
                if(world.Helmet)
                {
                    origin=foot+Vector3.up*(1.59f-.38f*rider.tuck);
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
                var rotation=Quaternion.LookRotation(target-here,Vector3.up);
                head.SetPositionAndRotation(here,Quaternion.Slerp(head.rotation,rotation,snap?1:1-Exp(-dt*9)));
                eye.fieldOfView=(world.Helmet?73:wide?49:second==null?55:61)+rate*5;
            }
            Track(view,Race);
            if(second!=null) Track(otherView,second);
        }
    }
}
