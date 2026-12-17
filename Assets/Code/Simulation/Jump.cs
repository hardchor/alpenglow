using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Recent contact points for the close view. The persistent wear belongs
    // to Snowpack. Timed runs can show a trail without wearing the resort.
    public sealed class SkiTrail
    {
        readonly (Vector2 at, bool start)[] points=new (Vector2,bool)[24];
        int next;
        public int Count { get; private set; }
        public (Vector2 at,bool start) this[int age] => points[(next+points.Length-1-age)%points.Length];
        public void Clear() => Count=next=0;
        public void Mark(Vector2 at,bool landing)
        {
            points[next]=(at,landing || Count==0 || (this[0].at-at).sqrMagnitude>5);
            next=(next+1)%points.Length;
            Count=Min(Count+1,points.Length);
        }
    }

    // Height is absolute in the same frame as Snowpack.Top. An old save
    // has an all-zero state and starts with its edges on the snow.
    [System.Serializable]
    public struct Jump
    {
        public bool flying;
        public float height,vertical,seconds,peak,landing;
        public const float Gravity=9.81f, Recovery=.24f;

        public static Jump Pose(Visitor p,float blend)
        {
            var a=p.lastJump;
            var b=p.jump;
            if(!p.previous || p.lastMode!=Activity.Ski || blend>=1) return b;
            if(a.flying)
            {
                float t=blend*Season.Dt;
                a.height+=t*(a.vertical-.5f*Gravity*t);
                a.vertical-=Gravity*t;
                a.seconds+=t;
                a.peak=Lerp(a.peak,b.peak,blend);
                return a;
            }
            if(a.landing>0) a.landing=Lerp(a.landing,b.landing,blend);
            return a;
        }
    }

    public sealed partial class Season
    {
        // Called once after horizontal movement, including in timed races.
        // On touchdown start a fresh cut even if the last mark was nearby.
        void Contact(Visitor p,Piste run,float metres,bool race)
        {
            ref var air=ref p.jump;
            bool landed=air.flying;
            if(air.flying)
            {
                air.height+=Dt*(air.vertical-.5f*Jump.Gravity*Dt);
                air.vertical-=Jump.Gravity*Dt;
                air.seconds+=Dt;
                float floor=snow.Top(p.pos);
                if(air.height>floor)
                {
                    air.peak=Max(air.peak,air.height-floor);
                    return;
                }
                air.height=floor;
                air.flying=false;
                air.landing=1;
            }
            else if(air.landing>0)
            {
                air.landing-=Dt/Jump.Recovery;
                if(air.landing<=0) air=default;
            }
            else if(p.speed>=8 && p.detour==null && metres<p.Leg.end-3 && Launch(p)) return;
            if(p.speed>.5f && (landed || metres>=p.nextMark))
            {
                (p.trail??=new SkiTrail()).Mark(p.pos,landed);
                if(!race)
                {
                    snow.LeaveTracks(p);
                    snow.Carve(p.pos,run.Depth(metres),p.bank,p.braking,p.board,Wear,TemperatureAt(p.pos));
                }
                p.nextMark=metres+1;
            }
        }

        bool Launch(Visitor p)
        {
            var point=p.pos;
            float rise=snow.RiseAt(point);
            if(rise<.12f) return false;
            var dir=p.heading;
            float ramp=rise-snow.RiseAt(point-dir);
            float exit=snow.RiseAt(point+dir)-rise;
            float speed=p.speed;
            if(ramp<.08f || exit>.02f || (ramp-exit)*speed*speed<=Jump.Gravity) return false;
            float release=SmoothStep(0,1,(speed-8)/8)*(1-.65f*p.braking);
            float lift=Min(3.2f,ramp*speed*.5f)*release;
            if(lift<.45f) return false;
            float grade=(Terrain.Height(point-dir)-Terrain.Height(point+dir))*.5f;
            float vertical=lift-speed*grade;
            float height=snow.Top(point);
            if(height+Dt*(vertical-.5f*Jump.Gravity*Dt)<=snow.Top(point+dir*(speed*Dt))+.015f) return false;
            p.jump=new Jump{flying=true,height=height,vertical=vertical};
            return true;
        }
    }
}
