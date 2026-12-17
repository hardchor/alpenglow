using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckContact()
        {
            count=0; v=Valley.Read();
            Contact();
            Debug.Log($"PASS snow contact {count} checks");
        }
        static void Contact()
        {
            float worst=0,loft=0;
            int samples=0;
            for(int plan=0;plan<v.routes.Length;plan++)
            {
                var g=Resort(plan);
                var path=g.s.runs[0].path;
                for(float d=5;d<path.distance-4;d+=3.8f)
                {
                    var p=path.Centre(d);
                    var dir=path.Direction(d);
                    foreach(bool board in new[]{true,false})
                    {
                        var root=SkiContact.Place(g.snow,p,dir,board,out var rot);
                        // Probe both running edges on a fresh course. Use the actual
                        // model bounds instead of the nominal root at the binding.
                        float closest=10;
                        for(int i=-1;i<=1;i++)
                        for(int j=-1;j<=1;j+=2)
                        {
                            var at=root+rot*new Vector3(j*(board?.246f:.32f),board?-.06121f:.04923f,i*.87f);
                            float gap=at.y-g.Terrain.Height(new Vector2(at.x,at.z))-.036f;
                            worst=Min(worst,gap); closest=Min(closest,gap);
                            samples++;
                        }
                        loft=Max(loft,closest);
                    }
                }
            }
            var demo=Resort();
            var pack=demo.snow;
            var course=demo.s.runs[0].path;
            var a=pack.At(course.Centre(course.distance*.44f));
            var right=pack.At(a.p+Vector2.right*.75f);
            var lower=pack.At(a.p+Vector2.down*.75f);
            var diag=pack.At(a.p+new Vector2(.75f,-.75f));
            a.rough=right.rough=lower.rough=diag.rough=1;
            a.crest=.3f; right.crest=.2f; lower.crest=0; diag.crest=.1f;
            Check(Abs(pack.RiseAt(a.p+new Vector2(.5625f,-.1875f))-.2f)<.0002f,"Upper snow triangle");
            Check(Abs(pack.RiseAt(a.p+new Vector2(.1875f,-.5625f))-.1f)<.0002f,"Lower snow triangle");
            var standing=SkiContact.Place(pack,a.p,Vector2.up,true,out var slope);
            var boardBase=standing+slope*Vector3.up*SkiContact.Board;
            Check(boardBase.y>=pack.Top(new Vector2(boardBase.x,boardBase.z)),"Board clears mogul");
            Debug.Log($"Ski contact    {samples} samples    {worst:F4} m penetration    {loft:F4} m above");
            Check(worst>-.013f && loft<.026f,"Contact limits for skis and boards on all eight plans");
        }
    }
}
