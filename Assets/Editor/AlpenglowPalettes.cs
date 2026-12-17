// Optional Unity editor command. Select the imported low-poly folders in Project.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class AlpenglowPalettes
{
    [MenuItem("Assets/Alpenglow/Bind URP palettes")]
    static void Selected()
    {
        foreach (var path in Selection.assetGUIDs.Select(AssetDatabase.GUIDToAssetPath).Where(AssetDatabase.IsValidFolder))
            BindFolder(path);
    }

    public static Texture2D Map(string path, bool srgb)
    {
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        if (t.sRGBTexture != srgb || t.mipmapEnabled || t.textureCompression != TextureImporterCompression.Uncompressed)
        {
            t.sRGBTexture = srgb;
            t.mipmapEnabled = false;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    public static void BindFolder(string folder)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("Install Universal RP before binding palettes.");
        foreach (string first in Directory.GetFiles(folder, "*_LOD0.fbx", SearchOption.AllDirectories))
        {
            string model = first.Replace('\\', '/');
            string id = Path.GetFileNameWithoutExtension(model);
            id = id.Substring(0, id.Length - "_LOD0".Length);
            if (id == "AG660") continue;
            string prefix = model.Substring(0, model.Length - "_LOD0.fbx".Length);
            string maps = prefix.Substring(0, prefix.Length - id.Length) + "Textures/" + id + "_";
            string target = prefix + "_Palette.mat";
            if (!new[] {"BaseColor", "MetalSmooth", "Emission"}.All(k => File.Exists(maps + k + ".png"))) continue;
            var material = AssetDatabase.LoadAssetAtPath<Material>(target);
            if (!material)
            {
                if (File.Exists(target)) throw new IOException("Cannot read " + target);
                var baseColor = Map(maps + "BaseColor.png", true);
                var metallic = Map(maps + "MetalSmooth.png", false);
                var emission = Map(maps + "Emission.png", true);
                if (!baseColor || !metallic || !emission) throw new InvalidDataException(maps);
                material = new Material(shader);
                material.SetTexture("_BaseMap", baseColor);
                material.SetTexture("_MetallicGlossMap", metallic);
                material.SetFloat("_Smoothness", 1f);
                material.SetTexture("_EmissionMap", emission);
                material.SetColor("_EmissionColor", Color.white);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                // URP re-evaluates _EMISSION from this flag when saving the asset.
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                material.EnableKeyword("_EMISSION");
                if (id.StartsWith("ForestSpruce")) material.SetFloat("_Cull", 0f);
                AssetDatabase.CreateAsset(material, target);
            }
            if (File.Exists(maps+"Normal.png") && File.Exists(maps+"Occlusion.png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(maps+"Normal.png");
                if(importer.textureType!=TextureImporterType.NormalMap || importer.mipmapEnabled)
                {
                    importer.textureType=TextureImporterType.NormalMap;
                    importer.sRGBTexture=false;
                    importer.mipmapEnabled=false;
                    importer.textureCompression=TextureImporterCompression.Uncompressed;
                    importer.SaveAndReimport();
                }
                var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(maps+"Normal.png");
                var ao=Map(maps+"Occlusion.png",false);
                if(!normal || !ao) throw new InvalidDataException(maps);
                material.SetTexture("_BumpMap",normal);
                material.SetTexture("_OcclusionMap",ao);
                material.EnableKeyword("_NORMALMAP");
                material.EnableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(material);
            }
            // Respect artist overrides and reuse the exact same asset on every LOD.
            for (int i = 0; i <= 3; i++)
            {
                string path = prefix + "_LOD" + i + ".fbx";
                if (!File.Exists(path)) break;
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var source = new AssetImporter.SourceAssetIdentifier(typeof(Material), id + "_Palette");
                if (importer.GetExternalObjectMap().ContainsKey(source)) continue;
                importer.AddRemap(source, material);
                importer.SaveAndReimport();
            }
        }
        AssetDatabase.SaveAssets();
    }
}
