using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Alpenglow
{
    // Blender's editable groups don't survive FBX import without a skeleton. The
    // sidecar identifies the original triangle ranges. Apply weights at import,
    // before Unity optimises the index buffer. Keep meshes GPU-only at runtime.
    public sealed partial class CharacterImporter : AssetPostprocessor
    {
        // Older distant meshes skipped the postprocessor entirely. Their
        // cached imports predate the dependencies registered below.
        public override uint GetVersion() => 1;

        const string Sets = "Assets/Editor/CharacterGroups.json";
        const string Folder = "Assets/Models/Characters/";
        [Serializable] sealed class Part
        {
            public string group = "";
            public int end = 0;
            public float[] bounds = null;
            public Vector3 Corner(int i) => new(bounds[i],bounds[i+1],bounds[i+2]);
            public Vector3 Middle => (Corner(0)+Corner(3))*.5f;
        }
        [Serializable] sealed class Body
        {
            public string model = "";
            public Part[] parts = null;
        }
        [Serializable] sealed class Catalogue { public Body[] bodies = null; }
        static Body[] Read() => JsonUtility.FromJson<Catalogue>(File.ReadAllText(Sets)).bodies;

        void OnPreprocessModel()
        {
            if(assetPath.StartsWith(DayOutfits.Folder,StringComparison.Ordinal))
            {
                var kit=(ModelImporter)assetImporter;
                kit.isReadable=true;
                kit.importAnimation=false;
                return;
            }
            if(!assetPath.StartsWith(Folder,StringComparison.Ordinal) || assetPath.EndsWith("_LOD2.fbx",StringComparison.Ordinal)) return;
            var importer=(ModelImporter)assetImporter;
            importer.optimizeMeshPolygons=false;
            importer.weldVertices=false;
        }

        void OnPostprocessModel(GameObject root)
        {
            if(assetPath.StartsWith(DayOutfits.Folder,StringComparison.Ordinal))
            {
                context.DependsOnSourceAsset("Assets/Editor/DayOutfits.cs");
                context.DependsOnSourceAsset("Assets/Editor/CharacterMotion.cs");
                DayLunch(root);
                return;
            }
            if(!assetPath.StartsWith(Folder,StringComparison.Ordinal)) return;
            context.DependsOnSourceAsset(Sets);
            context.DependsOnSourceAsset("Assets/Editor/CharacterMotion.cs");
            context.DependsOnSourceAsset("Assets/Code/World/SkiContact.cs");
            context.DependsOnSourceAsset("Assets/Editor/CharacterImporter.cs");
            string key=Path.GetFileNameWithoutExtension(assetPath);
            var groups=Read();
            bool distant=key.EndsWith("_LOD2",StringComparison.Ordinal);
            string source=distant?key[..^1]+"0":key;
            var body=Array.Find(groups,b=>b.model==source);
            if(body==null) return;
            var filter=root.GetComponentsInChildren<MeshFilter>().Single();
            var mesh=filter.sharedMesh;
            var local=filter.transform.localToWorldMatrix;
            var verts=mesh.vertices;
            if(distant)
            {
                FitHeads(mesh,local,verts,null,body);
                if(key.Contains("Lunch"))
                {
                    // The silhouette has no part names. The parked skis and
                    // board start 74 cm from the hip, clear of the 45 cm sleeve.
                    var kit=body.parts.Single(p=>p.group=="Parked gear");
                    var labels=verts.Select(v=>Mathf.Abs(local.MultiplyPoint3x4(v).x)>.6f?kit:null).ToArray();
                    Bake(mesh,local,verts,labels,body);
                }
                return;
            }
            var indices=mesh.triangles;
            if(indices.Length!=body.parts[^1].end*3)
                throw new InvalidDataException(key+" face count differs from Blender");
            var parts=new Part[verts.Length];
            int i=0;
            foreach(var part in body.parts)
            {
                var min=Vector3.positiveInfinity;
                var max=Vector3.negativeInfinity;
                for(;i<part.end*3;i++)
                {
                    int v=indices[i];
                    var p=local.MultiplyPoint3x4(verts[v]);
                    min=Vector3.Min(min,p);
                    max=Vector3.Max(max,p);
                    if(parts[v]!=null && parts[v].group!=part.group)
                        throw new InvalidDataException($"{key} shares vertices between {parts[v].group} and {part.group}");
                    parts[v]=part;
                }
                if(Vector3.Distance(min,part.Corner(0))>.0005f || Vector3.Distance(max,part.Corner(3))>.0005f)
                    throw new InvalidDataException($"{key} {part.group} bounds {min:F4} to {max:F4} differ from {part.Corner(0):F4} to {part.Corner(3):F4}");
            }
            FitHeads(mesh,local,verts,parts,body);
            Bake(mesh,local,verts,parts,body);
        }

        // Fit each complete head before baking hinges. Keep faces centred
        // above scarves, and keep the bottom of a helmet inside the hood.
        // Only the two detailed meshes have the artist's named face sets.
        static void FitHeads(Mesh mesh,Matrix4x4 local,Vector3[] verts,Part[] parts,Body body)
        {
            if(body.model.StartsWith("Fox",StringComparison.Ordinal)) return;
            bool pair=body.model.StartsWith("Regulars",StringComparison.Ordinal);
            bool fallen=body.model.Contains("Fallen");
            var back=local.inverse;
            foreach(var face in body.parts)
            {
                bool helmet=face.group=="Helmet and gaiter";
                if(!helmet && face.group is not ("Face" or "Left Face" or "Right Face")) continue;
                string prefix=pair?face.group[..^4]:"";
                var hat=helmet?face:Array.Find(body.parts,b=>b.group==prefix+"Knitted hat");
                var neck=face.Middle;
                if((helmet && !fallen) || body.model.Contains("Lunch")) neck.y=face.bounds[1];
                const float fit=.69f;
                if(parts==null)
                {
                    // The silhouette mesh has one unlabelled surface. Match
                    // crown height, keeping the support plane and seat fixed.
                    if(fallen) return;
                    float floor=Mathf.Max(0,body.parts.Min(b=>b.bounds[1]));
                    float crown=hat.bounds[4];
                    float target=neck.y+(crown-neck.y)*fit;
                    // The flag bearers have taller pom-poms at LOD2. Only
                    // sample the head column, the flag reaches much higher.
                    if(body.model.StartsWith("RaceSpectator",StringComparison.Ordinal))
                        crown=verts.Select(v=>local.MultiplyPoint3x4(v)).Where(p=>Mathf.Abs(p.x)<.2f).Max(p=>p.y);
                    float ratio=(target-floor)/(crown-floor);
                    for(int i=0;i<verts.Length;i++)
                    {
                        var pt=local.MultiplyPoint3x4(verts[i]);
                        pt.y-=Mathf.Max(0,pt.y-floor)*(1-ratio);
                        verts[i]=back.MultiplyPoint3x4(pt);
                    }
                    break;
                }
                string lens=helmet?"Lens and seal":prefix+"Goggles";
                for(int i=0;i<verts.Length;i++)
                {
                    var part=parts[i];
                    if(part!=face && part!=hat && part?.group!=lens && part?.group!="Balaclava") continue;
                    var pt=local.MultiplyPoint3x4(verts[i]);
                    verts[i]=back.MultiplyPoint3x4(neck+(pt-neck)*fit);
                }
            }
            mesh.vertices=verts;
            mesh.RecalculateBounds();
        }
        public static void Rebuild()
        {
            foreach(var body in Read())
            {
                string path=Folder+body.model.Split('_')[0]+"/"+body.model;
                AssetDatabase.ImportAsset(path+".fbx",ImportAssetOptions.ForceUpdate);
                if(path.EndsWith("_LOD0",StringComparison.Ordinal))
                    AssetDatabase.ImportAsset(path[..^1]+"2.fbx",ImportAssetOptions.ForceUpdate);
            }
            Verify();
        }
        public static void Verify()
        {
            int count=0,total=0;
            foreach(var body in Read())
            {
                string name=body.model.Split('_')[0];
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+"/"+body.model+".fbx");
                var mesh=prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
                if(mesh.isReadable || mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord2)!=4 ||
                   mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord3)!=4 ||
                   mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord4)!=4)
                    throw new InvalidDataException(body.model+" missing GPU articulation");
                count++;
                total+=body.parts.Length;
            }
            if(count<86) throw new InvalidDataException("Character coverage "+count);
            Debug.Log($"PASS checked {total} fitted Blender groups on {count} FBX models");
        }
    }
}
