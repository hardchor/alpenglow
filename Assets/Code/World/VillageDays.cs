using UnityEngine;
using static Alpenglow.Valley;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        // Keep the road and bus shelters usable. Decorations hang from the
        // verges with 5.4 m of headroom over the carriageway.
        void VillageDays(Season g,Geometry art)
        {
            if(!g.InCareer) return;
            for(int i=0;i<map.towns.Length;i++)
            {
                int level=g.VillageLevel(i);
                if(level==0) continue;
                float hub=map.towns[i].x;
                int tint=g.s.career.style switch { 1=>0x27baa3,2=>0xc43631,3=>0xebaa3d,4=>0x9775d6,_=>0xbe3334 };
                for(int pair=0;pair<(level==3?4:2);pair++)
                {
                    float x=hub+(pair%2==0?1:-1)*(pair<2?14:27);
                    var dir=map.AlongRoad(x);
                    var a=map.Beside(x,-5.35f);
                    var b=map.Beside(x,5.35f);
                    At(facilities,"Banner",a,Yaw(dir),1,.08f);
                    At(facilities,"Banner",b,Yaw(-dir),1,.08f);
                    if(level<2) continue;
                    float top=Max(map.Height(a),map.Height(b))+6.35f;
                    Vector3 u=Flat(a)+Vector3.up*top, v=Flat(b)+Vector3.up*top;
                    art.Bar(map.Ground(a),u,.083f,0x35435a);
                    art.Bar(map.Ground(b),v,.083f,0x35435a);
                    var last=u;
                    for(int j=1;j<=16;j++)
                    {
                        float f=j/16f;
                        var p=Vector3.Lerp(u,v,f)-Vector3.up*(.6f*Sin(PI*f));
                        art.Bar(last,p,.035f,0x343649);
                        if(j<16)
                        {
                            art.Box(p-Vector3.up*.085f,new Vector3(.145f,.19f,.145f),0xffd692);
                            if(level==3 && j%2==0)
                                art.Box(p-Vector3.up*.32f,new Vector3(.059f,.51f,.46f),j%4==0?tint:0xfff0d7,
                                    Quaternion.Euler(0,Yaw(dir),0));
                        }
                        last=p;
                    }
                    lamps.Add((map.Beside(x,0),12));
                }
            }
        }
    }
}
