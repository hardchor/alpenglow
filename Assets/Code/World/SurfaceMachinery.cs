using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using Motion=Alpenglow.ModelBank.Motion;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        void SurfaceStation(Lift lift,Geometry art,Quaternion rotation)
        {
            var c=lift.cable;
            if(!c.Carpet)
            {
                carriers.Add(lift.id,(models.Get(c.seats==2?"TBarCarrier":"PlatterCarrier"),new ModelDetail[c.count]));
                Cable(art,c);
            }
            lamps.Add((lift.bottom,9));
            lamps.Add((lift.top,8));
            // Follow the snow, including the apron behind the drive. The two
            // lanes converge only once both guests have cleared the reader.
            var green=new Geometry(); var red=new Geometry();
            for(int i=0;i<=c.Lanes;i++)
            {
                float x=c.QueueX+(i-c.Lanes*.5f)*1.84f;
                Vector3 Post(float d)=>map.Ground(c.Station(x,d));
                for(int j=0;j<=4;j++)
                {
                    var p=Post(5.2f+j*2.85f);
                    art.Bar(p,p+Vector3.up*1.04f,.074f,0x263e50);
                    if(j>0) art.Bar(Post(5.2f+(j-1)*2.85f)+Vector3.up*.83f,p+Vector3.up*.83f,.045f,0xe78c32);
                }
                var head=Post(5.2f)+Vector3.up*1.08f;
                green.Box(head,Vector3.one*.19f,0x35ed99,rotation);
                red.Box(head,Vector3.one*.19f,0xf44830,rotation);
            }
            Add(green,"Boarding",works); Add(red,"Please wait",works);
            readers.Add((lift,works[^2],works[^1]));
            if(!lift.Open) At(facilities,"Closure",c.Station(c.QueueX,16.9f),Yaw(c.Uphill)+180);
        }

        static float Degrees(double travel,float radius)=>(float)(travel%(2*PI*radius))*Rad2Deg/radius;

        void SurfaceMachinery(Lift l,float blend,SkiLiftRide ride)
        {
            var q=l.cable;
            double travel=ride?.lift==l?ride.passenger.metres:l.surfaceTravel-(l.spinning?(1-blend)*l.Speed*Season.Dt:0);
            if(q.Carpet)
            {
                var a=q.Terminal(false);
                var axis=(q.Terminal(true)-a).normalized;
                var rotation=Quaternion.LookRotation(axis);
                var roller=new Motion(wheels:Degrees(travel,.128f));
                models.Put("CarpetEntry",a+axis,rotation,1,roller);
                models.Put("CarpetExit",q.Terminal(true)-axis,rotation,1,roller);
                int n=q.Sections;
                float step=(q.TrackLength-2)/n;
                var scale=new Vector3(1,1,step/4);
                var tread=new Motion(clock:Repeat((float)(travel/scale.z%.2),.2f));
                var belt=models.Get("MagicCarpet");
                var roof=q.kind=="coveredCarpet"?models.Get("CarpetCanopy"):null;
                for(int i=0;i<n;i++)
                {
                    var origin=a+axis*(1+i*step);
                    var matrix=Matrix4x4.TRS(origin,rotation,scale);
                    models.Put(belt,matrix,1,tread);
                    if(roof!=null && !models.Blocks(origin+axis*(step*.5f),2.6f,2.8f))
                        models.Put(roof,matrix);
                }
                return;
            }

            var facing=Face(q.Uphill);
            var wheel=new Motion(wheels:Degrees(travel,q.radius));
            models.Put("DragDrive",q.Terminal(false),facing,1,wheel);
            models.Put("DragReturn",q.Terminal(true),facing,1,wheel);
            var sheaves=new Motion(wheels:Degrees(travel,.184f));
            for(int i=1;i<q.masts.Length-1;i++)
                models.Put("DragTower",Flat(q.Mast(i))+Vector3.up*(q.masts[i]-Route.TowHeight),facing,1,sheaves);
            var (model,details)=carriers[l.id];
            for(int i=0;i<q.count;i++)
            {
                float d=LiftWind.Distance(l,i,blend,ride);
                var grip=q.Rope(d,out var dir);
                float load=Wind.TowSize(l,i);
                Vector4 pose=default;
                if(load>0)
                {
                    float progress=d>q.length-.15f?0:d;
                    pose=TowPose(map,q,progress,grip,load);
                }
                models.Put(model,Matrix4x4.TRS(grip,Face(dir),Vector3.one),1,new Motion(pose:pose),
                    detail:details[i]??=new ModelDetail());
            }
        }

        // Socket coordinates in the placement frame. Use the same extended eye
        // for the mesh and both riders' reaching hands, including mixed ages.
        internal static Vector4 TowPose(Valley terrain,Route q,float d,Vector3 grip,float size)
        {
            var foot=q.SurfaceFoot(0,d);
            float snow=terrain.Height(new Vector2(foot.x,foot.z))+Snowpack.Skin;
            float pull=TowWeight(q,d);
            const float pitch=24;
            var hip=new Vector3(0,snow-grip.y+.82f*size,-Route.TowLead-.12f);
            var socket=new Vector3(0,q.seats==2?-1.089f:-1.076f,q.seats==2?.055f:0);
            var eye=Vector3.Lerp(Vector3.down*1.33f,hip-Quaternion.Euler(pitch,0,0)*socket,pull);
            return new Vector4(eye.x,eye.y,eye.z,pitch*pull);
        }
        internal static float TowWeight(Route q,float d)=>SmoothStep(0,1,Min(d,q.RideLength-d)/1.45f);
    }
}
