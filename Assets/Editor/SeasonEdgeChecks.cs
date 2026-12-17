using UnityEngine;
using UnityEditor;
using Unity.Collections;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckEdges()
        {
            count=0; v=Valley.Read();
            SkiEdges();
            Debug.Log($"PASS ski edges {count} checks");
        }

        // Reconstruct a cross section from the actual imported vertices, not
        // the assumed width of a ski or the inclination of the skier's torso.
        static void SkiEdges()
        {
            var g=Resort(2);
            var path=g.s.runs[0].path;
            var at=path.Centre(84);
            var downhill=path.Direction(84);
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            float minSki=1,minDeck=1,minCross=1,maxCross=-1;
            foreach(var name in new[]{"SkierExpert","Skier","SkierBeginner","SkierTuck","SkierGhost",
                "Snowboarder","SnowboarderTuck","SnowboarderGhost"})
            for(int lod=0;lod<2;lod++)
            {
                bool novice=name=="SkierBeginner",deck=name.StartsWith("Snowboarder",System.StringComparison.Ordinal);
                var gear=deck?SkiContact.Gear.Snowboard:novice?SkiContact.Gear.Beginner:SkiContact.Gear.Parallel;
                string label=$"{name} LOD{lod}";
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/Characters/{name}/{name}_LOD{lod}.fbx");
                var f=asset.GetComponentInChildren<MeshFilter>();
                var local=f.transform.localToWorldMatrix;
                var mesh=f.sharedMesh;
                using var data=MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var verts=new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                using var spins=new NativeArray<Vector4>(mesh.vertexCount,Allocator.Temp);
                using var feet=new NativeArray<Vector4>(mesh.vertexCount,Allocator.Temp);
                data[0].GetVertices(verts);
                data[0].GetUVs(3,spins);
                data[0].GetUVs(6,feet);
                for(int s=deck?0:-1;s<=1;s+=2)
                {
                    var pivot=SkiContact.Pivot(s,novice);
                    var toe=Quaternion.Euler(0,novice?-s*SkiContact.ToeIn:0,0);
                    Vector3 a=Vector3.right*10,b=Vector3.left*10;
                    float counter=0;
                    bool front=false,rear=false,rigid=true;
                    float headLeft=float.PositiveInfinity,headRight=float.NegativeInfinity;
                    for(int i=0;i<verts.Length;i++)
                    {
                        var point=local.MultiplyPoint3x4(verts[i]);
                        if(name=="SkierExpert" && point.y>2.05f)
                        {
                            headLeft=Min(headLeft,point.x);
                            headRight=Max(headRight,point.x);
                        }
                        if(!deck && point.x*s<=0) continue;
                        var rail=Quaternion.Inverse(toe)*(point-pivot);
                        var foot=feet[i];
                        bool boot=point.y>.15f && point.y<.31f && Abs(foot.w)==1;
                        float z=deck?(lod==0?.7951f:.9396f):(lod==0?.84f:.52f);
                        bool basePoint=Abs(rail.z-z)<.008f && rail.y<.003f;
                        if(!basePoint && !boot) continue;
                        rigid&=(deck?Abs(foot.w)==1:foot.w==s) && (local.MultiplyPoint3x4(foot)-pivot).sqrMagnitude<1e-7f
                            && Abs(spins[i].w*Rad2Deg-SkiContact.Lean)<.01f;
                        if(boot)
                        {
                            front|=point.z>.2f; rear|=point.z<-.2f;
                            continue;
                        }
                        if(rail.x<a.x) a=rail;
                        if(rail.x>b.x) b=rail;
                        counter=spins[i].w*Rad2Deg;
                    }
                    if(name=="SkierExpert")
                        Check(Abs((headLeft+headRight)*.5f)<.085f,label+" neutral head over bindings");
                    Check(rigid,label+" boot and running surface share their pivot and roll");
                    if(deck) Check(front && rear,label+" board has both bindings");
                    Check(b.x-a.x>(deck?.46f:.115f),label+" both running edges present");
                    foreach(float cross in new[]{-.65f,.65f})
                    foreach(float size in new[]{1f,CrowdFit.Rider,CrowdFit.Rider*.72f})
                    for(int skill=0;skill<3;skill++)
                    foreach(float edge in new[]{-.85f,0,.85f})
                    {
                        var heading=(downhill+Valley.Right(downhill)*cross).normalized;
                        float wedge=novice && skill==0?1:0;
                        var root=SkiContact.Carve(g.snow,at,heading,edge,skill,gear,wedge,out var plane,out var pair,size);
                        float bank=(plane*Vector3.right).y;
                        minCross=Min(minCross,bank); maxCross=Max(maxCross,bank);
                        float roll=(s<0?pair.x:pair.y)*Rad2Deg;
                        float support=s<0?pair.z:pair.w;
                        var turn=Quaternion.AngleAxis(roll,Vector3.forward);
                        var balance=Quaternion.AngleAxis(edge*(counter-SkiContact.Lean),Vector3.forward);
                        var ankle=pivot+Vector3.right*(s*wedge*SkiContact.Splay);
                        var yaw=toe*Quaternion.Euler(0,-s*wedge*SkiContact.WedgeYaw,0);
                        Vector3 Point(Vector3 rail) => root+Vector3.up*support+plane*(balance*(ankle+yaw*(turn*rail)))*size;
                        var l=Point(a);
                        var r=Point(b);
                        float Gap(Vector3 pt) => pt.y-g.snow.Top(new Vector2(pt.x,pt.z));
                        float rise=Vector3.Dot(r-l,plane*Vector3.up);
                        float direction=wedge>0?-s:edge;
                        if(direction==0) Check(Abs(rise)<.002f,"parallel release");
                        else
                        {
                            float minimum=(wedge>0?.009f:deck?.17f:.04f)*size;
                            Check(-Sign(direction)*rise>minimum,$"{label}, skill {skill}, edge {edge}, rise {rise:F4} m");
                            if(skill==2)
                            {
                                if(deck) minDeck=Min(minDeck,Abs(rise));
                                else minSki=Min(minSki,Abs(rise));
                            }
                            float gap=Gap(direction<0?l:r);
                            low=Min(low,gap); high=Max(high,gap);
                            Check(Gap(direction<0?r:l)>gap+minimum*.65f,$"{label} free edge above the snow, skill {skill}, load {edge}, bank {bank:F3}");
                            Check(gap>-.012f && gap<.026f,$"{label} pressure edge gap {gap:F4} m");
                        }
                    }
                }
            }
            Check(minCross<-.02f && maxCross>.02f,$"opposing banks {minCross:F3} and {maxCross:F3}");
            foreach(float load in new[]{-.85f,.85f})
            {
                foreach(var type in new[]{SkiContact.Gear.Parallel,SkiContact.Gear.Snowboard})
                {
                    float last=0;
                    for(int skill=0;skill<3;skill++)
                    {
                        SkiContact.Carve(g.snow,at,downhill,load,skill,type,0,out _,out var pair);
                        Check(-Sign(load)*pair.x>last && -Sign(load)*pair.y>last,"skill deepens both edges");
                        if(type==SkiContact.Gear.Snowboard)
                            Check(pair.x==pair.y && pair.z==pair.w,"rigid board under both feet");
                        else Check((Abs(pair.x)-Abs(pair.y))*load>0,"outside ski rolls further");
                        last=Max(Abs(pair.x),Abs(pair.y));
                    }
                }
                SkiContact.Carve(g.snow,at,downhill,load,0,SkiContact.Gear.Beginner,1,out _,out var wedge);
                Check(wedge.x<0 && wedge.y>0 && (Abs(wedge.x)-Abs(wedge.y))*load>0,"wedge on both inside edges");
            }
            Debug.Log($"TRACE edges 8 poses, 2 LODs, cross-slopes {minCross:F3} to {maxCross:F3}, 3 skills. At ±0.85 expert load min ski rise {minSki:F4} m, board {minDeck:F4} m, pressure gap {low:F4} to {high:F4} m");
        }
    }
}
