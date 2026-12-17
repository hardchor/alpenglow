using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Alpenglow
{
    // One whole assembly per level. Keep the FBX transforms (including sockets) untouched.
    public static class ModelLibrary
    {
        const string Prefabs = "Assets/Resources/Models";
        const string Cat = "Assets/Models/Vehicles/AG660/AG660";
        static readonly float[][] thresholds = {
            null, new [] { .00035f }, new [] { .045f, .00035f },
            new [] { .115f, .034f, .00035f }, new [] { .18f,.077f,.03f,.00035f }
        };

        static void BindCat()
        {
            var paint = AssetDatabase.LoadAssetAtPath<Material>(Cat+"_Paint.mat");
            if (!paint)
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit");
                if (!lit) throw new InvalidOperationException("URP Lit missing");
                paint = new Material(lit);
                const string folder = "Assets/Models/Vehicles/AG660/Textures/AG660_";
                paint.SetTexture("_BaseMap", AlpenglowPalettes.Map(folder+"BaseColor.png",true));
                paint.SetTexture("_MetallicGlossMap", AlpenglowPalettes.Map(folder+"MetalSmooth.png",false));
                paint.SetTexture("_EmissionMap", AlpenglowPalettes.Map(folder+"Emission.png",true));
                paint.SetFloat("_Smoothness",1);
                paint.SetColor("_EmissionColor",Color.white);
                paint.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                paint.EnableKeyword("_METALLICSPECGLOSSMAP");
                paint.EnableKeyword("_EMISSION");
                AssetDatabase.CreateAsset(paint,Cat+"_Paint.mat");
            }
            var glass = AssetDatabase.LoadAssetAtPath<Material>(Cat+"_Glass.mat");
            if (!glass)
            {
                glass = new Material(paint.shader);
                glass.SetColor("_BaseColor", new Color(.26f,.42f,.51f,.56f));
                glass.SetFloat("_Smoothness",.84f);
                glass.SetFloat("_Surface",1f);
                glass.SetFloat("_Blend",0);
                glass.SetOverrideTag("RenderType","Transparent");
                glass.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                glass.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                glass.SetFloat("_ZWrite",0);
                glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                glass.SetShaderPassEnabled("ShadowCaster",false);
                glass.renderQueue=(int)RenderQueue.Transparent;
                AssetDatabase.CreateAsset(glass, Cat+"_Glass.mat");
            }
            for (int i=0; i<4; i++)
            {
                var path = Cat+"_LOD"+i+".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                foreach (string name in new[] {"AG660_Paint","AG660_Glass"})
                {
                    var key = new AssetImporter.SourceAssetIdentifier(typeof(Material),name);
                    if (importer.GetExternalObjectMap().ContainsKey(key)) continue;
                    importer.AddRemap(key,name == "AG660_Paint" ? paint : glass);
                }
                if (AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path);
            }
        }

        // Read vertex buffers only for the parts that deform in the simulation. No per-tree
        // or per-guest CPU copies.
        public static void PrepareMechanisms()
        {
            foreach(var path in Directory.GetFiles("Assets/Models","*.fbx",SearchOption.AllDirectories))
            {
                string name=Path.GetFileNameWithoutExtension(path);
                string id=name.Split(new[]{"_LOD"},StringSplitOptions.None)[0];
                bool terrace=Terraces.Dining(id);
                bool square=id=="MountainPlaza" || id=="PlotMarkers" || id=="PlotSelected" || id=="PlazaLanterns";
                if(!terrace && !square && !RaceFrame.Fits(id) && !name.Contains("Queue_LOD") && !name.StartsWith("Pylon_LOD") &&
                    name!="AG660_LOD0" && name!="AG660_LOD1") continue;
                bool required=!path.Contains("/Characters/");
                if(AssetImporter.GetAtPath(path) is not ModelImporter importer) continue;
                if(importer.isReadable==required && (!terrace || !importer.optimizeMeshPolygons)) continue;
                importer.isReadable=required;
                if(terrace) importer.optimizeMeshPolygons=false;
                importer.SaveAndReimport();
            }
            VerifyFurniture();
            Debug.Log("PASS motion buffers");
        }

        public static void VerifyFurniture()
        {
            int checkedLevels=0;
            foreach(string path in Directory.GetFiles("Assets/Models/Buildings","*.fbx",SearchOption.AllDirectories))
            {
                string id=Path.GetFileNameWithoutExtension(path).Split(new[]{"_LOD"},StringSplitOptions.None)[0];
                if(!Terraces.Dining(id)) continue;
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var door=model.GetComponentsInChildren<Transform>().First(t=>t.name==id+"_Door");
                var f=model.GetComponentInChildren<MeshFilter>();
                var nodes=model.GetComponentsInChildren<Transform>();
                float front=door.position.z;
                bool plaza=id.StartsWith("Plaza");
                var groups=Terraces.Groups(f.sharedMesh,f.transform.localToWorldMatrix,front,plaza);
                if(!f.sharedMesh.isReadable || groups.Max()!=(plaza?6:2) ||
                    nodes.Count(t=>t.name.Contains("_Table_") && Mathf.Abs(t.position.z-front-3)<.001f)!=2)
                    throw new InvalidDataException("Patio layout of "+path);
                var vertices=f.sharedMesh.vertices;
                for(int table=1;table<=2;table++)
                {
                    var bounds=new Bounds();
                    bool first=true;
                    for(int i=0;i<groups.Length;i++)
                    {
                        if(groups[i]!=table) continue;
                        var point=f.transform.TransformPoint(vertices[i]);
                        if(first) { bounds.center=point; first=false; }
                        else bounds.Encapsulate(point);
                    }
                    if(bounds.size.x<1.6f || bounds.size.z<1.6f || bounds.min.y>.72f)
                        throw new InvalidDataException($"Missing table {table} in {path}  {bounds}");
                }
                checkedLevels++;
            }
            if(checkedLevels<54) throw new InvalidDataException("Missing restaurant terraces");
            Debug.Log("PASS terrain fit on "+checkedLevels+" dining assemblies");
        }

        // The FBXs are already linked. Re-saving a prefab only to refresh mesh data
        // changes its local object IDs in source control. Rebuild when its layout changes.
        static bool Matches(string path,LODGroup fresh)
        {
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(!root || !root.TryGetComponent<LODGroup>(out var saved)) return false;
            if(!Mathf.Approximately(saved.size,fresh.size) || saved.localReferencePoint!=fresh.localReferencePoint)
                return false;
            var old=saved.GetLODs();
            var next=fresh.GetLODs();
            if(old.Length!=next.Length || root.transform.childCount!=next.Length) return false;
            for(int i=0;i<next.Length;i++)
            {
                if(old[i].screenRelativeTransitionHeight!=next[i].screenRelativeTransitionHeight ||
                   old[i].renderers.Length!=next[i].renderers.Length) return false;
                var child=root.transform.GetChild(i);
                for(int j=0;j<next[i].renderers.Length;j++)
                {
                    var r=old[i].renderers[j];
                    if(!r || !r.transform.IsChildOf(child) ||
                       PrefabUtility.GetCorrespondingObjectFromSource(r)!=
                       PrefabUtility.GetCorrespondingObjectFromSource(next[i].renderers[j])) return false;
                }
            }
            return true;
        }

        [MenuItem("Alpenglow/Build model prefabs")]
        public static void Build()
        {
            FirstScene.EnsureKits();
            AlpenglowPalettes.BindFolder("Assets/Models");
            BindCat();
            PrepareMechanisms();
            if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder("Assets/Resources","Models");
            int count=0, levels=0, changed=0;
            foreach (var first in Directory.GetFiles("Assets/Models","*_LOD0.fbx",SearchOption.AllDirectories).OrderBy(f=>f))
            {
                string prefix=first.Substring(0,first.Length-9).Replace('\\','/');
                string id=Path.GetFileName(prefix);
                var paths=Enumerable.Range(0,4).Select(n=>prefix+"_LOD"+n+".fbx").Where(File.Exists).ToArray();
                var root = new GameObject(id);
                try
                {
                    var group = root.AddComponent<LODGroup>();
                    var lods = new LOD[paths.Length];
                    for (int j=0;j<paths.Length;j++)
                    {
                        var model=AssetDatabase.LoadAssetAtPath<GameObject>(paths[j]);
                        if (!model) throw new FileNotFoundException(paths[j]);
                        var child=(GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);
                        var renderers = child.GetComponentsInChildren<MeshRenderer>();
                        if (renderers.Length == 0) throw new InvalidDataException(paths[j]);
                        foreach (var renderer in renderers)
                        {
                            var mat = renderer.sharedMaterial;
                            if (!mat || !AssetDatabase.GetAssetPath(mat).EndsWith(".mat"))
                                throw new InvalidDataException("Unbound "+paths[j]+" "+renderer.name+" "+mat?.name);
                            if (!mat.enableInstancing)
                            {
                                mat.enableInstancing=true;
                                EditorUtility.SetDirty(mat);
                            }
                        }
                        lods[j] = new LOD(thresholds[paths.Length][j],renderers);
                        levels++;
                    }
                    group.SetLODs(lods);
                    group.RecalculateBounds();
                    string path=Prefabs+"/"+id+".prefab";
                    if(!Matches(path,group))
                    {
                        if(!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new IOException("Unable to save "+id);
                        changed++;
                    }
                    count++;
                }
                finally { Object.DestroyImmediate(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"PASS checked {count} prefabs with {levels} levels, rewrote {changed}");
            Verify();
            CheckImports.RunWithPalettes();
        }

        public static void Verify()
        {
            CharacterImporter.Verify();
            var all = Resources.LoadAll<GameObject>("Models");
            int levels=0;
            foreach (var prefab in all)
            {
                var group=prefab.GetComponent<LODGroup>();
                var lods = group.GetLODs();
                if (group.size<=0 || lods.Length!=prefab.transform.childCount) throw new InvalidDataException(prefab.name);
                for(int i=0;i<lods.Length;i++)
                {
                    var child=prefab.transform.GetChild(i);
                    if (lods[i].renderers.Any(r=>!r || !r.transform.IsChildOf(child) || !r.sharedMaterial))
                        throw new InvalidDataException(child.name);
                    if (prefab.name=="AG660")
                    {
                        var mesh=child.GetComponentsInChildren<MeshFilter>();
                        var nodes=child.GetComponentsInChildren<Transform>();
                        var comb=nodes.Single(n=>n.name=="AG660_CombContact");
                        if (Mathf.Abs(comb.position.z+5.07f)>.01f ||
                            mesh.Sum(m=>(int)m.sharedMesh.GetIndexCount(0)/3)!=new[]{89655,31047,10828,5650}[i])
                            throw new InvalidDataException("AG 660 contact or mesh "+i+" "+comb.position);
                    }
                    levels++;
                }
            }
            if (all.Length < 224 || levels < 577) throw new InvalidDataException("Incomplete model set");
            Debug.Log($"PASS loaded {all.Length} model prefabs and {levels} LOD assemblies, AG 660 comb 5.07 m behind root");
        }
    }
}
