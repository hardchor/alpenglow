using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Alpenglow
{
    public sealed partial class CharacterImporter
    {
        // Tools/ski-day.py writes the lunch hinges in the second UV channel.
        // Leave the rest of the terraced guests on the shared importer.
        static void DayLunch(GameObject root)
        {
            var filter=root.GetComponentsInChildren<MeshFilter>().Single(f=>f.name=="Lunch");
            var mesh=filter.sharedMesh;
            var local=filter.transform.localToWorldMatrix;
            var verts=mesh.vertices;
            var groups=new[]{"Shell","Face","Sleeve L","Sleeve R","Mitten L","Mitten R","Cocoa","Parked gear"};
            var labels=mesh.uv2.Select(pt=>Mathf.RoundToInt(pt.x)).ToArray();
            if(labels.Length!=verts.Length) throw new InvalidDataException("Missing lunch hinges");
            var parts=groups.Select((group,index)=>
            {
                var min=Vector3.positiveInfinity;
                var max=Vector3.negativeInfinity;
                for(int i=0;i<verts.Length;i++) if(labels[i]==index)
                {
                    var p=local.MultiplyPoint3x4(verts[i]);
                    min=Vector3.Min(min,p);
                    max=Vector3.Max(max,p);
                }
                if(min.x>max.x) throw new InvalidDataException("Missing group "+group);
                return new Part {group=group,bounds=new[]{min.x,min.y,min.z,max.x,max.y,max.z}};
            }).ToArray();
            mesh.uv2=null;
            Bake(mesh,local,verts,labels.Select(i=>parts[i]).ToArray(),new Body{model="DayLunch",parts=parts});
        }
    }

    public static class DayOutfits
    {
        internal const string Folder="Assets/SkiDay/";
        [MenuItem("Assets/Alpenglow/Build Ski Day outfits")]
        public static void Build()
        {
            AlpenglowPalettes.BindFolder(Folder);
            var shared=Resources.Load<MotionLibrary>("MotionLibrary");
            const string path="Assets/Resources/DayRiders.asset";
            var day=AssetDatabase.LoadAssetAtPath<MotionLibrary>(path);
            if(!day)
            {
                day=ScriptableObject.CreateInstance<MotionLibrary>();
                AssetDatabase.CreateAsset(day,path);
            }
            day.entries=Enumerable.Range(0,3).Select(i=>
            {
                var rider=new DayRider(i);
                var original=shared.Find(rider.Board?"AlpineSnowboarder":"AlpineSkier");
                var prefix=Folder+rider.Name;
                var kit=AssetDatabase.LoadAssetAtPath<GameObject>(prefix+"_LOD0.fbx");
                var material=AssetDatabase.LoadAssetAtPath<Material>(prefix+"_Palette.mat");
                if(!material || !kit) throw new InvalidDataException(prefix);
                var model=Object.Instantiate(original.levels[0]);
                var meal=new GameObject(rider.Name+"Lunch");
                try
                {
                    model.name=rider.Name;
                    var bones=model.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
                    var group=model.GetComponent<LODGroup>();
                    var lods=group.GetLODs();
                    var skins=kit.GetComponentsInChildren<SkinnedMeshRenderer>().ToDictionary(r=>r.name);
                    if(!skins["Snow0"].bones.Select(b=>b.name).SequenceEqual(skins["Party"].bones.Select(b=>b.name)))
                        throw new InvalidDataException(prefix+" has different dance bindings");
                    for(int j=0;j<lods.Length;j++)
                    {
                        var src=skins["Snow"+j];
                        var dst=(SkinnedMeshRenderer)lods[j].renderers[0];
                        dst.sharedMesh=src.sharedMesh;
                        dst.bones=src.bones.Select(b=>bones[b.name]).ToArray();
                        dst.sharedMaterial=material;
                    }
                    var prefab=PrefabUtility.SaveAsPrefabAsset(model,prefix+".prefab");
                    var lunch=kit.GetComponentsInChildren<MeshFilter>().Single(f=>f.name=="Lunch");
                    var body=Object.Instantiate(lunch.gameObject,meal.transform,false);
                    var renderer=body.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    var tables=meal.AddComponent<LODGroup>();
                    tables.SetLODs(new[]{new LOD(.002f,new Renderer[]{renderer})});
                    tables.RecalculateBounds();
                    if(!prefab || !PrefabUtility.SaveAsPrefabAsset(meal,"Assets/Resources/Models/"+meal.name+".prefab"))
                        throw new InvalidDataException(prefix);
                    return new MotionLibrary.Entry{id=rider.Name,levels=new[]{prefab},chairOffset=original.chairOffset,party=skins["Party"].sharedMesh};
                }
                finally { Object.DestroyImmediate(meal); Object.DestroyImmediate(model); }
            }).ToArray();
            EditorUtility.SetDirty(day);
            AssetDatabase.SaveAssets();
            Debug.Log("PASS built three Ski Day outfits");
        }
    }
}
