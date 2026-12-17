using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckEntries()
        {
            count=0; v=Valley.Read();
            ChaletEntries();
            Debug.Log($"PASS village approaches {count} checks");
        }

        static void ChaletEntries()
        {
            int paved=0, stepped=0, posts=0, trees=0, figures=0, treads=0;
            float initial=0, least=float.MaxValue, most=float.MinValue, high=0, deepest=0, highRiser=0;
            float Clearance(Vector3 p) => p.y-v.Height(new Vector2(p.x,p.z));
            foreach(var house in v.village)
            {
                if(!string.IsNullOrEmpty(house.apres)) continue;
                var entry=new ChaletEntry(v,house);
                int reach=house.church?14:11;
                float width=house.church?3:1.55f;
                for(int side=-1;side<=1;side++)
                {
                    initial=Max(initial,.05f+.08f*house.scale-entry.Ground(1.55f*side,reach));
                    if(entry.steps!=0) continue;
                    for(int i=4*3;i<=3*reach;i++)
                    {
                        var p=entry.garden.MultiplyPoint3x4(new Vector3(side*width,.08f,i/3f));
                        float h=Clearance(p);
                        least=Min(least,h); most=Max(most,h);
                    }
                }
                if(entry.steps==0) { paved++; continue; }

                stepped++;
                treads+=entry.steps;
                Check(!house.church && entry.tread*house.scale>.17f && entry.rise>0 && entry.rise<=.19001f,
                    "stone stair dimensions at "+house.at);
                highRiser=Max(highRiser,entry.rise);
                float foundation=Min(-1.7f*house.scale,entry.footing);
                float worst=float.MinValue;
                for(int side=-1;side<=1;side+=2)
                    for(int i=-10;i<=10;i++)
                        worst=Max(worst,Max(foundation-entry.Ground(i*.548f,side*4.26f),
                            foundation-entry.Ground(side*5.48f,i*.426f)));
                Check(worst<=0,"support each corner of the chalet at "+house.at);
                deepest=Max(deepest,-foundation);
                // Inspect both ends of each course and the ground beneath its centre.
                float exposed=float.MinValue;
                for(int k=1;k<=entry.steps;k++)
                {
                    float front=ChaletEntry.Sill+k*entry.tread,back=front-entry.tread;
                    var bottom=Min(entry.Base(front),entry.Base(back));
                    for(int side=-1;side<=1;side++)
                        for(int j=0;j<=2;j++)
                        {
                            float at=entry.Ground(side*ChaletEntry.Half,Lerp(back,front,j*.5f));
                            exposed=Max(exposed,bottom-at);
                        }
                }
                Check(exposed<=0,"no air under the stone courses at "+house.at);
                float tip=entry.Level(entry.steps)-Max(entry.Ground(ChaletEntry.Half,ChaletEntry.End),
                    entry.Ground(-ChaletEntry.Half,ChaletEntry.End));
                Check(Abs(tip-.05f)<.001f,"apron connects steps to snow");
                high=Max(high,tip);

                var anchor=entry.propPose.MultiplyPoint3x4(Vector3.zero);
                if(entry.prop=="TimberFence")
                {
                    for(int i=-3;i<=3;i++)
                    {
                        var p=entry.propPose.MultiplyPoint3x4(Vector3.right*(i*1.5f));
                        Check(Clearance(p)<=0 && Clearance(p)>-.23f,"fence posts sit in the snow at "+house.at);
                        posts++;
                    }
                }
                else if(entry.prop=="Snowman")
                {
                    Check(Abs(Clearance(anchor)-.035f)<.001f,"snowman stands upright on the hill");
                    figures++;
                }
                else if(entry.prop=="GardenSpruce")
                {
                    Check(Abs(Clearance(anchor)+.15f)<.001f,"spruce rooted on the hill");
                    trees++;
                }
            }
            Debug.Log($"TRACE chalet entries {paved} garden paths, {stepped} flights with {treads} steps, {figures} snowmen, {posts} fence posts, {trees} spruces. Previous gap {initial:F3} m, paving {least:F3} to {most:F3} m, stair foot {high:F3} m, max riser {highRiser:F3} m, deepest footing {deepest:F3} m");
            Check(paved+stepped==v.village.Length-3 && stepped>0 && initial>5 && least>=.03f && most<.12f,
                "every residential entry meets the surveyed hillside");
        }
    }
}
