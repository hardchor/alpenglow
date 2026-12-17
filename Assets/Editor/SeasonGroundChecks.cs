using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckGround()
        {
            count=0; v=Valley.Read();
            Platforms();
            Debug.Log($"PASS terminal ground {count} checks");
        }
        static void Platforms()
        {
            var g=Resort(-1,500000);
            for(int i=0;i<8;i++) Check(g.Build(i),"sites "+i);
            var prior=g.s.lifts[0];
            float worst=0,under=0;
            int samples=0;
            foreach(var lift in g.s.lifts)
                foreach(bool top in new[]{false,true})
                {
                    var q=lift.cable;
                    var origin=top?q.top:q.bottom;
                    float target=v.Height(origin);
                    for(int i=-16;i<=16;i++)
                        for(int j=0;j<=32;j++)
                        {
                            float lateral=4.175f*i/16f;
                            float along=top?Lerp(-5.4f,5.4f,j/32f):4.2f*j/32f;
                            var pos=Valley.Local(origin,q.Uphill,lateral,along);
                            float error=g.snow.Top(pos)-Snowpack.Skin-target;
                            worst=Max(worst,error); under=Min(under,error);
                            samples++;
                        }
                }
            Debug.Log($"TRACE terminal floor {samples} samples, worst {under:F4} to {worst:F4} m");
            Check(worst<.013f && under>-.013f,"pad must meet the terminal floor on both banks");
            var point=prior.bottom+prior.cable.Uphill*3.9f;
            float original=v.Height(point);
            var loaded=Season.Restore(v,g.Save());
            Check(Abs(loaded.snow.Top(point)-g.snow.Top(point))<.0001f,"same height after reload");
            Check(Abs(loaded.snow.Top(point)-Snowpack.Skin-original)>.1f,"engineered locally");
            Check(g.SellFacility(prior) && Abs(g.snow.Top(point)-Snowpack.Skin-original)<.0001f,"sale restores the natural surface");
            Check(Abs(loaded.snow.Top(point)-g.snow.Top(point))>.1f,"other resort is independent");
            Check(Abs(v.Height(point)-original)<.0001f,"untouched survey");
            foreach(var village in v.towns)
            {
                var road=v.Beside(village.x,0);
                Check(Abs(g.snow.Top(road)-Snowpack.Skin-v.Height(road))<.001f,"keep the road at "+village.name);
            }
        }
    }
}
