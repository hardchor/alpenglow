using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        public WorkOrder Driver {get;set;}
        public WorkOrder InsideCab {get=>models.InsideCab; set=>models.InsideCab=value;}

        // Use the track footprint to smooth the angle across terrain triangles.
        // Rotate around the working comb so the cut stays under the tiller.
        static Pose MachinePose(Season g,WorkOrder job,float blend)
        {
            if(job.previousHeading.sqrMagnitude<.5f) blend=1;
            var at=Vector2.Lerp(job.previousPos,job.pos,blend);
            var dir=Vector2.Lerp(job.previousHeading,job.heading,blend).normalized;
            var side=Right(dir);
            float Bed(float x,float z) => g.Terrain.Height(at+x*side+z*dir);
            float fl=Bed(-1.32f,1.66f),fr=Bed(1.32f,1.66f),bl=Bed(-1.32f,-1.66f),br=Bed(1.32f,-1.66f);
            var fore=Flat(dir)+Vector3.up*((fl+fr-bl-br)/6.64f);
            var cross=Flat(side)+Vector3.up*((fr+br-fl-bl)/5.28f);
            var rotation=Quaternion.LookRotation(fore,Vector3.Cross(fore,cross));
            var comb=g.Terrain.Ground(at-dir*Snowpack.CombOffset,.046f);
            return new Pose(comb+rotation*Vector3.forward*Snowpack.CombOffset,rotation);
        }

        public void CabCamera(Season g,WorkOrder job,float blend)
        {
            var bed=MachinePose(g,job,blend);
            var eye=bed.position+bed.rotation*new Vector3(0,2.57f,.54f);
            camera.fieldOfView=Clamp(64/Min(1,camera.aspect/1.45f),64,80);
            camera.transform.SetPositionAndRotation(eye,bed.rotation*Quaternion.Euler(10.5f,0,0));
        }

        // Anchor the dashes to the end of the service lane. They follow the snow
        // surface and share the depth-tested mesh used by the ski tracks.
        void PassMarkers(Season g,WorkOrder job)
        {
            var lane=job.Lane;
            float left=lane.Length-job.metres;
            for(int i=Max(0,CeilToInt((left-58)/3));i*3<=left+12;i++)
            {
                float d=lane.Length-i*3;
                if(d<0) break;
                var origin=lane.Point(d);
                var dir=lane.Facing(d);
                var right=Right(dir);
                Vector3 Point(float x,float z)
                {
                    var q=origin+right*x+dir*z;
                    return new Vector3(q.x,g.snow.Top(q)+.085f,q.y);
                }
                const int aqua=0x27f8e5;
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*Snowpack.Width*.5f;
                    grooves.Quad(Point(x-.08f,-1.5f),Point(x-.08f,0),Point(x+.08f,0),Point(x+.08f,-1.5f),aqua);
                }
                if(i==0)
                {
                    for(int s=-1;s<=1;s+=2)
                    {
                        var pole=Point(3.35f*s,0);
                        grooves.Box(pole+Vector3.up,new Vector3(.09f,2,.09f),0xff9926);
                        grooves.Box(pole+Vector3.up*1.72f+Flat(right)*(.4f*s),new Vector3(.8f,.45f,.05f),
                            0xffb52b,Face(dir));
                    }
                    for(int j=-6;j<6;j++)
                    {
                        float x=j*.5f;
                        grooves.Quad(Point(x,-.25f),Point(x,.25f),Point(x+.5f,.25f),Point(x+.5f,-.25f),
                            j%2==0?0xf9fbff:0x102536);
                    }
                }
                else if(i%2==0)
                {
                    grooves.Quad(Point(-.65f,-.13f),Point(0,.42f),Point(0,.1f),Point(-.65f,-.45f),aqua);
                    grooves.Quad(Point(0,.42f),Point(.65f,-.13f),Point(.65f,-.45f),Point(0,.1f),aqua);
                }
            }
        }
    }
}
