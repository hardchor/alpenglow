// Rigid models only. AlpenglowMotion.Verify and StageImport.Verify check the skinned libraries separately.
// Unity -batchmode -nographics -quit -projectPath ... -executeMethod CheckImports.Run
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Linq;
using System.Globalization;

public static class CheckImports
{
    static string XYZ(Vector3 v) =>
        string.Join(",", new[] { v.x, v.y, v.z }.Select(x => x.ToString("R", CultureInfo.InvariantCulture)));

    static void CheckPalette(string path, Material mat)
    {
        string prefix = path.Substring(0, path.LastIndexOf("_LOD", System.StringComparison.Ordinal));
        string id = Path.GetFileName(prefix);
        if (AssetDatabase.GetAssetPath(mat) != prefix + "_Palette.mat" ||
            mat.shader.name != "Universal Render Pipeline/Lit" ||
            !mat.IsKeywordEnabled("_METALLICSPECGLOSSMAP") || !mat.IsKeywordEnabled("_EMISSION") ||
            mat.GetFloat("_Cull") != (id.StartsWith("ForestSpruce") ? 0f : 2f))
            throw new InvalidDataException(path + " has the wrong material");

        foreach (var (slot, suffix) in new[] {
            ("_BaseMap", "BaseColor"), ("_EmissionMap", "Emission"), ("_MetallicGlossMap", "MetalSmooth") })
        {
            var t = mat.GetTexture(slot);
            if (!t || t.name != id + "_" + suffix || t.mipmapCount != 1)
                throw new InvalidDataException(path + " has an invalid " + slot);
            var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            if (importer.sRGBTexture != (suffix != "MetalSmooth"))
                throw new InvalidDataException(path + " has the wrong colour space on " + slot);
        }
    }

    public static void RunWithPalettes()
    {
        AlpenglowPalettes.BindFolder("Assets/Models");
        Verify(true);
    }

    public static void Run() => Verify(false);

    static void Verify(bool checkMaps)
    {
        using var report = new StreamWriter("Library/imports.tsv");
        foreach (var path in Directory.GetFiles("Assets/Models", "*_LOD*.fbx", SearchOption.AllDirectories).OrderBy(x => x))
        {
            if (Path.GetFileName(path).StartsWith("AG660_")) continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset) throw new InvalidDataException(path);
            var root = Object.Instantiate(asset);
            var nodes = root.GetComponentsInChildren<Transform>();
            var meshes = root.GetComponentsInChildren<MeshFilter>();
            var slots = root.GetComponentsInChildren<MeshRenderer>().SelectMany(r => r.sharedMaterials).Distinct().ToList();
            if (slots.Count != 1 || !slots[0]) throw new InvalidDataException(path);
            if (checkMaps) CheckPalette(path, slots[0]);
            int triangles = 0;
            var bounds = new Bounds();
            bool first = true;
            foreach (var f in meshes)
            {
                Mesh m = f.sharedMesh;
                if (!m || m.uv.Length != m.vertexCount || m.subMeshCount != 1) throw new InvalidDataException(path);
                triangles += m.triangles.Length / 3;
                foreach (var p in m.vertices)
                {
                    var q = f.transform.TransformPoint(p);
                    if (first) bounds = new Bounds(q, Vector3.zero);
                    else bounds.Encapsulate(q);
                    first = false;
                }
            }
            report.WriteLine(string.Join("\t", Path.GetFileNameWithoutExtension(path), triangles, meshes.Length,
                slots.Count, XYZ(bounds.min), XYZ(bounds.max), slots[0].mainTexture?.name ?? "-",
                string.Join("|", nodes.Select(t => t.name + ":" + XYZ(t.position))),
                string.Join("|", meshes.Select(f => f.name))));
            Object.DestroyImmediate(root);
        }
    }
}
