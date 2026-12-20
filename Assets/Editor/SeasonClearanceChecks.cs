using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckClearance()
        {
            count=0; v=Valley.Read();
            LiftClearance();
            Debug.Log($"PASS cable and platform clearances {count} checks");
        }
        // Confirm that the wide tread still sits at the expected level on each
        // close and middle LOD, independently of the station sockets.
        static void DeckModel(string id,float height)
        {
            var model=Resources.Load<GameObject>("Models/"+id);
            var levels=model.GetComponent<LODGroup>().GetLODs();
            for(int i=0;i<3;i++)
            {
                float extent=0;
                foreach(var renderer in levels[i].renderers)
                {
                    if(!renderer.name.EndsWith("_Body")) continue;
                    var local=model.transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
                    foreach(var vertex in renderer.GetComponent<MeshFilter>().sharedMesh.vertices)
                    {
                        var p=local.MultiplyPoint3x4(vertex);
                        if(Abs(p.y-height)<.0005f) extent=Max(extent,Abs(p.x));
                    }
                }
                Check(extent>4.1f,$"{id} LOD{i} deck at {height} m, width {extent*2}");
            }
        }
        static void LiftClearance()
        {
            var sunrise=Season.OpenVisit(v,Resources.Load<TextAsset>("Sunrise").text);
            var resort=Resort(-1,500000);
            for(int i=0;i<8;i++) Check(resort.Build(i),"fit plan "+i);
            foreach(string prefix in new[]{"Double","Quad","Gondola"})
                for(int level=1;level<=3;level++)
                {
                    DeckModel(prefix+"Base_V"+level,.217f);
                    DeckModel(prefix+"Summit_V"+level,.2605f);
                }
            int samples=0;
            float ground=10,deck=10,eye=10,tread=10;
            foreach(var g in new[]{sunrise,resort})
                foreach(var l in g.s.lifts)
                {
                    var q=l.cable;
                    float minimum=100;
                    bool car=q.seats==6;
                    float halfWidth=car?1.43f:q.seats==4?2.31f:1.18f;
                    float halfLength=car?1.48f:1.82f;
                    float hanger=car?4:3.82f; // Include boots and equipment below a chair.
                    for(int i=0;i<=CeilToInt(q.length*4);i++)
                    {
                        float d=i*.25f;
                        var grip=q.Rope(d,out var axis);
                        var origin=new Vector2(grip.x,grip.z);
                        for(int x=-1;x<=1;x++)
                            for(int z=-1;z<=1;z++)
                            {
                                var pt=Valley.Local(origin,axis,x*halfWidth,z*halfLength);
                                float gap=grip.y-hanger-g.snow.Top(pt);
                                tread=Min(tread,gap-q.HangerDrop(d));
                                minimum=Min(minimum,gap);
                                samples++;
                            }
                        if(d>4 && d<q.span-4)
                            for(int seat=0;seat<q.seats;seat++)
                            {
                                var anchor=Season.ChairAnchor(q.seats,seat);
                                var pt=Valley.Local(origin,axis,anchor.x,car?(seat>=3?-1.52f:1.52f):.65f);
                                float height=grip.y-q.HangerDrop(d)+anchor.y+(car?1.33f:1.16f)-g.snow.Top(pt);
                                eye=Min(eye,height);
                            }
                    }
                    ground=Min(ground,minimum);
                    foreach(bool top in new[]{false,true})
                    {
                        float level=q.Terminal(top).y+(top?.2605f:.217f);
                        var origin=top?l.top:l.bottom;
                        for(int i=-3;i<=3;i++)
                            foreach(bool board in new[]{false,true})
                            {
                                var p=Valley.Local(origin,q.Uphill,i,top?0:2.1f);
                                var root=SkiContact.Place(g.snow,p,q.Uphill,board,out var rot);
                                var edge=root+rot*Vector3.up*(board?SkiContact.Board:SkiContact.Ski);
                                deck=Min(deck,edge.y-level);
                                Check(Abs(edge.y-level)<.01f,l.name+" equipment meets the tread");
                            }
                    }
                    for(int i=0;i<q.masts.Length;i++)
                    {
                        float up=q.Rope(i*q.Bay,out _).y;
                        float down=q.Rope(q.length*.5f+q.span-i*q.Bay,out _).y;
                        if(i>0 && i<q.masts.Length-1)
                        {
                            float grade=q.SheaveGrade(i);
                            float centre=up-Route.AxleOffset(grade);
                            foreach(float z in new[]{-.85f,0,.85f})
                            {
                                float d=i*q.Bay+z;
                                float y=q.Rope(d,out _).y;
                                float gap=(y-centre-z*grade)/Sqrt(1+grade*grade);
                                Check(Abs(gap-.18f)<.001f && Abs(y-q.Rope(q.length*.5f+q.span-d,out _).y)<.001f,
                                    $"{l.name} cable seated on both sheaves at {i} / {z}");
                            }
                        }
                        Check(Abs(up-q.masts[i])<.001f && Abs(up-down)<.001f,l.name+" grip and sheave "+i);
                    }
                }
            Debug.Log($"TRACE cable: {samples} samples, line {ground:F4}, lowered {tread:F4}, eye {eye:F4}, skis on deck {deck:F4}");
            Check(ground>.45f,"both directions clear the snow with passengers");
            Check(tread>0,"lowered seats clear the snow at both stations: "+tread);
            Check(eye>1.5f,"passenger view above ground");
            Check(deck>-.002f,"skis and boards clear the platform");
        }
    }
}
