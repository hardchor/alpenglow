using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Route
    {
        // The hull is 2.86 x 2.96 m. Occupants of a quad span 4.4 m, with ski
        // tips up to 1.82 m ahead. Check both ropes against the finished ground.
        [NonSerialized] float[] designMasts;
        // Machine plinths in the supplied station FBXs have different deck
        // heights. Seat both treads 4 mm above the snow, with the drive and
        // terminal cable moving down together. Foundations keep their survey.
        const float Wheel=5.7f, Tread=Snowpack.Skin+.004f;
        public float Foundation(bool summit)
        {
            if(SurfaceLift) return BedHeight(summit?span:0);
            var values=designMasts??masts;
            return (summit?values[^1]:values[0])-Wheel;
        }
        public Vector3 Terminal(bool summit) =>
            Valley.Flat(summit?top:bottom)+Vector3.up*((summit?masts[^1]:masts[0])-(Carpet?0:SurfaceLift?TowHeight:Wheel));

        public float Bay => span/(masts.Length-1);
        public float Guide => Min(7.15f,Bay*.58f);
        float Section(int i,float metres,out float sag)
        {
            float start=i==0?Guide:0;
            float clear=Bay-start-(i==masts.Length-2?Guide:0);
            float a=Clamp01((metres-start)/clear);
            sag=Min(4.5f,clear*.12f)*a*(1-a);
            return a;
        }

        // The three sheaves share a rocker. Its tangent bisects the incoming
        // and outgoing spans including sag. The grip follows the same line.
        public float SheaveGrade(int mast)
        {
            float Slope(int i,float side)
            {
                float gap=Bay-(i==0 || i==masts.Length-2?Guide:0);
                return (masts[i+1]-masts[i]+side*Min(4.5f,gap*.12f))/gap;
            }
            return .5f*(Slope(mast-1,1)+Slope(mast,-1));
        }

        // Grooved wheel radius .143 m plus the .037 m cable radius.
        public static float AxleOffset(float grade)=>.18f*Sqrt(1+grade*grade);

        float RopeHeight(float u)
        {
            float f=u*(masts.Length-1);
            int i=Min((int)f,masts.Length-2);
            float a=Section(i,(f-i)*Bay,out float sag);
            float height=Lerp(masts[i],masts[i+1],a)-sag;
            int mast=RoundToInt(f);
            float z=(f-mast)*Bay;
            if(mast<=0 || mast>=masts.Length-1 || Abs(z)>=3.2f) return height;
            return Lerp(masts[mast]+z*SheaveGrade(mast),height,SmoothStep(0,1,(Abs(z)-1.05f)/2.15f));
        }

        // Do not change the reusable plan or keep a raised pylon after its
        // neighbouring station is removed. Cable phase, pitch and fares stay fixed.
        internal Route FitCable(Valley ground)
        {
            if(SurfaceLift) return this;
            var q=(Route)MemberwiseClone();
            q.designMasts=designMasts??masts;
            q.masts=(float[])q.designMasts.Clone();
            q.masts[0]+=Tread-.217f;
            q.masts[^1]+=Tread-.2605f;
            int n=masts.Length-1;
            var axis=Uphill;
            var side=Valley.Right(axis);
            float width=seats==4?2.31f:seats==6?1.43f:1.18f;
            float length=seats==6?1.48f:1.82f;
            int steps=CeilToInt(Bay*2);
            for(int i=0;i<n;i++)
            {
                float raise=0;
                for(int j=0;j<=steps;j++)
                {
                    float d=Bay*j/steps;
                    float a=Section(i,d,out float sag);
                    float share=(i>0?1-a:0)+(i<n-1?a:0);
                    if(share<.001f) continue;
                    float h=Lerp(q.masts[i],q.masts[i+1],a)-sag;
                    var centre=bottom+axis*(i*Bay+d);
                    float surface=float.NegativeInfinity;
                    for(int across=-1;across<=1;across++)
                    for(int along=-1;along<=1;along++)
                    {
                        var p=centre+axis*(along*length)+side*(across*width);
                        surface=Max(surface,Max(ground.Height(p-side*radius),ground.Height(p+side*radius)));
                    }
                    float clearance=4.65f+1.25f*Min(1,share*3);
                    raise=Max(raise,(surface+clearance-h)/Max(.08f,share));
                }
                if(i>0) q.masts[i]+=raise;
                if(i<n-1) q.masts[i+1]+=raise;
            }
            return q;
        }
    }
}
