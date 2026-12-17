using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public static class FirstScene
    {
        // A material asset for each instanced shader keeps those variants in the player.
        public static void EnsureKits()
        {
            void Include(string shader,string name)
            {
                string path="Assets/Resources/"+name+".mat";
                if(AssetDatabase.LoadAssetAtPath<Material>(path)) return;
                var kit=new Material(Resources.Load<Shader>(shader)){enableInstancing=true};
                AssetDatabase.CreateAsset(kit,path);
            }
            Include("Jackets","SkiKit");
            Include("Resort","VillageKit");
        }

        // The same orange and white mark as game/dist/index.html#brand.
        public static void SetIcon()
        {
            const string asset="Assets/Resources/Alpenglow.png";
            var importer=(TextureImporter)AssetImporter.GetAtPath(asset);
            if(importer.textureCompression!=TextureImporterCompression.Uncompressed || !importer.alphaIsTransparency)
            {
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency=true;
                importer.SaveAndReimport();
            }
            var mark=AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
            if(!mark || mark.width!=1024 || mark.height!=1024) throw new System.Exception("Expected a 1024 px app icon");
            foreach(var target in new[]{UnityEditor.Build.NamedBuildTarget.Unknown,UnityEditor.Build.NamedBuildTarget.Standalone})
            {
                var sizes=PlayerSettings.GetIconSizes(target,IconKind.Any);
                var icons=System.Array.ConvertAll(sizes,_=>mark);
                PlayerSettings.SetIcons(target,icons,IconKind.Any);
                var saved=PlayerSettings.GetIcons(target,IconKind.Any);
                if(saved.Length!=icons.Length || System.Array.Exists(saved,i=>i!=mark))
                    throw new System.Exception("Icon slots did not retain the mark");
                Debug.Log($"PASS {target.TargetName} icons {string.Join(",",sizes)}");
            }
            AssetDatabase.SaveAssets();
        }

        public static void Create()
        {
            EnsureKits();
            SetIcon();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var view = new GameObject("Mountain camera", typeof(Camera), typeof(AudioListener));
            view.tag = "MainCamera";
            var camera = view.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.75f,.873f,.977f);
            camera.fieldOfView = 45;
            camera.nearClipPlane = .14f;
            camera.farClipPlane = 3600;
            camera.allowHDR = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var sun = new GameObject("Morning sun",typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(49,46,0);
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1;
            RenderSettings.sun = sun;
            var volume = new GameObject("Atmosphere",typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal = true;
            string path = "Assets/Settings/Morning.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile,path);
                var vignette = profile.Add<Vignette>();
                vignette.intensity.Override(.14f);
                AssetDatabase.AddObjectToAsset(vignette,profile);
                var bloom = profile.Add<Bloom>();
                bloom.threshold.Override(1.05f);
                bloom.intensity.Override(.12f);
                AssetDatabase.AddObjectToAsset(bloom,profile);
                EditorUtility.SetDirty(profile);
            }
            volume.sharedProfile = profile;
            var quality = System.Array.IndexOf(QualitySettings.names,"PC");
            if (quality >= 0) QualitySettings.SetQualityLevel(quality);
            var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            urp.shadowDistance = 350;
            EditorUtility.SetDirty(urp);
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/Day.asset");
            if (!panel)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel,"Assets/UI/Day.asset");
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/Day.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280,800);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            EditorUtility.SetDirty(panel);
            var go = new GameObject("Alpenglow",typeof(PanelRenderer));
            var obj = new SerializedObject(go.GetComponent<PanelRenderer>());
            obj.FindProperty("m_PanelSettings").objectReferenceValue = panel;
            obj.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Day.uxml");
            obj.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<OpeningDay>();
            const string game = "Assets/Scenes/Glemmtal.unity";
            if (!EditorSceneManager.SaveScene(scene,game)) throw new System.Exception("Scene not saved");
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(game,true)};
            PlayerSettings.companyName = "Alpenglow";
            PlayerSettings.productName = "Alpenglow Season";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone,"io.github.hardchor.alpenglow.beta");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            foreach (var template in new[] {"Assets/Readme.asset","Assets/TutorialInfo","Assets/Scenes/SampleScene.unity"})
                if (AssetDatabase.LoadMainAssetAtPath(template)) AssetDatabase.DeleteAsset(template);
            AssetDatabase.SaveAssets();
            Debug.Log($"PASS scene {scene.path} {urp.name} {quality} HDR {camera.allowHDR} post {data.renderPostProcessing} {profile.name}");
        }
    }
}
