using Unity.Collections;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        // Measure the imported mesh, excluding the raised mugs, hands, flags
        // and carried skis. Bounds of the whole object include these props.
        static void CrowdSizes()
        {
            DanceFloors();
            var game=Resort();
            var library=Resources.Load<MotionLibrary>("StageLibrary");
            Check(library && library.entries.Length==12,"stage library in player");
            string[] clubs={"Pauls","Burgis","Joshs"};
            for(int i=0;i<clubs.Length;i++)
            {
                Check(clubs[i]==game.clubs[i].Model,"toast order "+clubs[i]);
                foreach(string side in new[]{"A","B"})
                {
                    var id="Terrace"+clubs[i]+side;
                    var entry=library.Find(id);
                    var member=UnityEngine.Object.Instantiate(entry.levels[0]);
                    try
                    {
                        var performer=new AlpenglowStage(member.GetComponent<Animator>(),AlpenglowStage.Role.Regular,i*2+(side=="A"?0:1));
                        for(int window=0;window<3;window++)
                        {
                            float t=window*2*PI/2.05f;
                            performer.Sample(true,false,7,120,0,t,Season.Toast(t));
                            Check((performer.Current=="Toast")==(i==window),id+" toast window "+window);
                        }
                        var mesh=new Mesh();
                        foreach(var skin in member.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            skin.BakeMesh(mesh);
                            float bottom=float.PositiveInfinity;
                            foreach(var pt in mesh.vertices) bottom=Min(bottom,skin.transform.TransformPoint(pt).y);
                            Check(Abs(bottom)<.008f,id+" deck contact "+bottom);
                        }
                        UnityEngine.Object.DestroyImmediate(mesh);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(member); }
                }
            }
            for(int lod=0;lod<3;lod++)
            {
                void Height(string id,float scale,float centre=0,float width=.21f,float target=1.77f,float sole=0)
                {
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Characters/{id}/{id}_LOD{lod}.fbx");
                    var filter=asset.GetComponentInChildren<MeshFilter>();
                    var mesh=filter.sharedMesh;
                    var local=filter.transform.localToWorldMatrix;
                    using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                    using var points=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                    data[0].GetVertices(points);
                    float foot=float.PositiveInfinity,top=float.NegativeInfinity;
                    foreach(var vertex in points)
                    {
                        var pt=local.MultiplyPoint3x4(vertex);
                        foot=Min(foot,pt.y);
                        if(Abs(pt.x-centre)<width) top=Max(top,pt.y);
                    }
                    float height=(top-foot)*scale;
                    Check(Abs(foot-sole)<.006f,$"{id} LOD{lod} boot plane {foot:F3}");
                    Check(Abs(height-target)<.09f,$"{id} LOD{lod} height {height:F3} m");
                }
                for(int i=0;i<game.clubs.Length;i++)
                {
                    var club=game.clubs[i];
                    var stand=CrowdFit.Regulars(v,club);
                    Check(Abs(stand.m13-game.Rack(i,0).y)<.003f,"regulars stand on the rack deck");
                    foreach(int side in new[]{-1,1})
                        Height("Regulars"+(i+1),CrowdFit.Regular,side*.92f,.33f);
                }
                Height("Villager",CrowdFit.Walker(false));
                Height("VillageChild",CrowdFit.Walker(true),target:1.26f);
                foreach(string id in new[]{"Singer","Guitarist","Drummer"}) Height(id,CrowdFit.Musician);
                for(int i=0;i<6;i++)
                {
                    var (scale,sole)=CrowdFit.Spectator(i);
                    Height("RaceSpectator"+(i==0?"":i.ToString()),scale,width:.16f,sole:sole);
                }
                for(int i=1;i<=3;i++) Height("Dancer"+i,CrowdFit.Dancer);
                foreach(string sport in new[]{"Skier","Snowboarder"})
                {
                    foreach(string pose in new[]{"Carry","Queue","Goggles","Wave"})
                        Height(sport+pose,CrowdFit.Rider,sole:CrowdFit.Boot);
                    LunchGear(sport+"Lunch",lod);
                }
            }
            Debug.Log("PASS crowd heights, boot planes and parked lunch gear across three detail levels");
        }

        static void DanceFloors()
        {
            var game=Resort();
            game.s.tick=7*Season.Hour;
            game.s.opening=true;
            game.s.people.Clear();
            for(int club=0;club<3;club++)
            for(int slot=0;slot<10;slot++)
            {
                int id=++game.s.visitorId;
                var p=new Visitor{id=id,profile=id,party=club,seat=slot,board=slot%2==0,
                    name="Guest",pos=game.RackStop(club,slot),nightOut=true};
                p.Enter(Activity.ToParty);
                game.s.people.Add(p);
            }
            game.Advance(6*Season.Hz);
            game=Season.Restore(v,game.Save());
            game.Advance(Season.Hz);
            for(int club=0;club<3;club++)
            {
                Check(game.s.show.admissions[club]==10,"one admission per dancer at "+club);
                float close=100,far=0;
                var facing=Vector2.zero;
                foreach(var p in game.s.people)
                {
                    if(p.party!=club) continue;
                    Check(p.Dancing && p.Parked && v.Offset(p.pos)<-8.3f,"on the dance floor and clear of road "+p.id);
                    facing+=p.heading;
                    float nearest=100;
                    foreach(var q in game.s.people)
                        if(q!=p && q.party==club) nearest=Min(nearest,Vector2.Distance(p.pos,q.pos));
                    close=Min(close,nearest);
                    far=Max(far,nearest);
                    p.recovery=p.time+6;
                }
                Check(close>1.35f && far-close>.15f,$"dance spacing at {club} from {close} to {far}");
                Check(facing.magnitude<8,"guests turn towards each other at "+club);
            }
            game.Advance(6*Season.Hz-3);
            Check(game.s.people.FindAll(p=>p.rack==RackStep.StepAway && !p.Parked).Count==30,
                "every guest collects their equipment before departure");
            Debug.Log("PASS dance floors, 30 admissions, spacing, headings, reload and pickup");
        }

        static void LunchGear(string id,int lod)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Characters/{id}/{id}_LOD{lod}.fbx");
            var filter=asset.GetComponentInChildren<MeshFilter>();
            var mesh=filter.sharedMesh;
            var local=filter.transform.localToWorldMatrix;
            using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var points=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
            using var shifts=new NativeArray<Vector4>(mesh.vertexCount,Allocator.Temp);
            data[0].GetVertices(points);
            data[0].GetUVs(4,shifts);
            foreach(float size in new[]{1f,.72f})
            {
                float bottom=float.PositiveInfinity,bodyDrop=0;
                float nearest=float.PositiveInfinity,farthest=float.NegativeInfinity;
                for(int i=0;i<points.Length;i++)
                {
                    var point=local.MultiplyPoint3x4(points[i]);
                    var shift=shifts[i];
                    float dy=shift.w==2?local.MultiplyVector(shift).y*CrowdFit.LunchDrop(size):0;
                    if(Abs(point.x)<.6f) bodyDrop=Max(bodyDrop,Abs(dy));
                    else
                    {
                        bottom=Min(bottom,Terraces.Bench+(point.y+dy)*size);
                        nearest=Min(nearest,-point.z*size);
                        farthest=Max(farthest,-point.z*size);
                    }
                }
                Check(bodyDrop<.001f && Abs(bottom)<.003f,$"{id} LOD{lod}, size {size}, kit above floor {bottom:F3} m");
                // Hip at 0.95 m from the table, bench edge at 1.162 m and deck edge at 1.695 m.
                Check(nearest>.22f && farthest<.73f,$"{id} LOD{lod}, size {size}, kit behind bench {nearest:F3} to {farthest:F3} m");
            }
        }
    }
}
