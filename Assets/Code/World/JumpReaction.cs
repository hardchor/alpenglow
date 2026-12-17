using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One balance correction, timed from takeoff. Peak clearance is monotonic
    // even over a second bump. A camera cut, LOD switch or reload cannot
    // restart the movement. Signs are in the rider's frame (-X is left).
    public readonly struct JumpReaction
    {
        public readonly float weight,compression,twist;
        readonly float wheel,phase,lead,stagger,skill;
        readonly bool board;

        public JumpReaction(Visitor p,Jump jump)
        {
            board=p.board;
            skill=Clamp01(p.skill*.5f);
            float size=SmoothStep(0,1,(jump.peak-.18f)/.58f);
            float t=jump.seconds;
            float settle=jump.landing>0?1-jump.landing:0;
            float open=SmoothStep(0,1,t/.145f)*(1-SmoothStep(0,1,settle));
            weight=open*Lerp(.6f,1,size)*Lerp(1,.74f,skill);
            wheel=size*SmoothStep(0,1,(t-.06f)/.14f)*Lerp(1,.60f,skill);
            lead=board || (p.profile&1)==0?-1:1;
            stagger=Lerp(.67f,.18f,skill)+(board?.23f:0);
            phase=2*PI*Clamp01((t-.05f+settle*.1f)/Lerp(.49f,.65f,skill));
            twist=weight*(board?12:4)*Sin(phase+.32f)*lead;
            // Keep the feet fixed and let the hips absorb the impact.
            compression=jump.landing>0?Sin(PI*settle)*Lerp(.043f,.145f,size):0;
        }

        public (float lift,float sweep) Arm(float sign)
        {
            float angle=phase+sign*lead*stagger;
            float lift=-wheel*Cos(angle)+sign*lead*(board?.17f:.09f)*(1-.65f*skill);
            return (lift,wheel*Sin(angle));
        }

        public float Swing(float sign)
        {
            var (lift,sweep)=Arm(sign);
            return weight*(.95f+lift+.72f*sweep)*(board?sign:1);
        }
    }
}
