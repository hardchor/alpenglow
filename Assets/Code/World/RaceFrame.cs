using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    // Match the timed opening in horizontal metres. Both feet are measured
    // independently because the slope can curve or meet a station apron.
    public sealed class RaceFrame
    {
        public readonly Matrix4x4 pose;
        public readonly float scale;
        readonly Snowpack snow;
        readonly Gate gate;
        readonly float y,left,right;
        readonly bool start,arch;

        public static bool Fits(string id) => id=="StartLine" || id=="FinishArch" || id=="Closure" || id=="AvalancheWarning" ||
            id=="SlalomRed" || id=="SlalomBlue" || id=="NightGateBlue" || id=="NightGateRed";

        // Warning and closure FBXs have the same four-metre post sockets
        // as a race gate. Keep the signs rigid and seat each post on the snow.
        public static Gate[] WarningGates(Season game,Incident warning)
        {
            if(!warning.avalanche)
            {
                var cable=game.Chair(warning.facility).cable;
                return new[]{new Gate(cable.Station(0,8),cable.Uphill,0,5.1f)};
            }
            var run=game.Trail(warning.facility);
            Gate Marker(float d)=>new(run.path.Centre(d),run.path.Direction(d),d,run.width*.5f+.8f);
            return new[]{Marker(warning.start),Marker(warning.end)};
        }

        public RaceFrame(Season game,Gate gate,string id)
        {
            this.gate=gate;
            snow=game.snow;
            start=id=="StartLine";
            arch=id=="FinishArch";
            y=snow.Top(gate.pos);
            var side=Right(gate.dir)*gate.half;
            left=snow.Top(gate.pos-side)-y;
            right=snow.Top(gate.pos+side)-y;
            var centre=new Vector3(gate.pos.x,y,gate.pos.y);
            pose=Matrix4x4.TRS(centre,Quaternion.LookRotation(Flat(gate.dir)),Vector3.one);
            scale=Max(1,gate.half/(start?5.6f:arch?8:4));
        }

        public Vector3 Fit(Vector3 p)
        {
            float foot=p.x<0?left:right;
            if(!start && !arch)
                return p+new Vector3(Sign(p.x)*(gate.half-4),foot,0);

            p.x*=gate.half/(arch?8:5.6f);
            // The finish stripe and inflatable arch share one mesh.
            if(start || Abs(p.y-.117f)<.005f && Abs(p.z)<.62f)
            {
                var point=Local(gate.pos,gate.dir,p.x,p.z);
                p.y=snow.Top(point)-y+.025f;
            }
            else
            {
                // Both uprights meet the same level crossbar above the piste.
                float beam=Max(0,Max(left,right)-1.5f);
                p.y+=Lerp(foot,beam,Clamp01(p.y/5.5f));
            }
            return p;
        }

        public const float NetLength=2.52f;
        public static Matrix4x4 SafetyNet(Snowpack field,Vector2 middle,Vector2 dir)
        {
            var half=dir*(NetLength*.5f);
            float a=field.Top(middle-half),b=field.Top(middle+half);
            var position=new Vector3(middle.x,(a+b)*.5f,middle.y);
            var matrix=Matrix4x4.TRS(position,Quaternion.LookRotation(Flat(dir)),Vector3.one);
            // Shear the fabric along the course while keeping the stanchions vertical.
            matrix.m12=(b-a)/NetLength;
            return matrix;
        }

        public Matrix4x4 Pole(Matrix4x4 local,float time)
        {
            var pivot=local.MultiplyPoint3x4(Vector3.zero);
            var sway=Quaternion.AngleAxis(1.2f*Sin(time*4+Sign(pivot.x)),Vector3.right);
            return Matrix4x4.TRS(Fit(pivot)-sway*pivot,sway,Vector3.one)*local;
        }
    }
}
