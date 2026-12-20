// Editor-only helper. Put this file and AlpenglowPalettes.cs in Assets/Editor.
// Each Assets/Motion/<id> contains the contents of the model's Exports/Unity folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using Alpenglow;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class AlpenglowMotion
{
    const string Library = "Assets/Motion";
    static bool Cyclic(string name) => name is "Glide" or "Carve" or "Tuck" or "Skate"
        or "Snowplough" or "SideSlip" or "Dance" or "ChairRide"
        or "Verse" or "Chorus" or "Break" or "Talk" or "Listen" or "Sip" or "Rest";

    static string ShortName(string s) => s.Substring(s.LastIndexOf('|') + 1);

    static AnimationClip[] Clips(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
        .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).OrderBy(c => c.name).ToArray();

    static void Check(bool success, string message)
    {
        if (!success) throw new InvalidDataException(message);
    }

    static void Prepare(string path)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        var takes = imp.defaultClipAnimations;
        Check(takes.Length > 0, path + " needs motion takes");
        bool changed = imp.animationType != ModelImporterAnimationType.Generic || imp.optimizeGameObjects
            || imp.animationCompression != ModelImporterAnimationCompression.Off || !imp.importAnimation;
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.importAnimation = true;
        imp.optimizeGameObjects = false;
        imp.animationCompression = ModelImporterAnimationCompression.Off;
        foreach (var take in takes)
        {
            take.name = ShortName(take.name);
            take.loopTime = Cyclic(take.name);
            take.lockRootRotation = take.lockRootHeightY = take.lockRootPositionXZ = true;
            take.keepOriginalOrientation = take.keepOriginalPositionY = take.keepOriginalPositionXZ = true;
        }
        var prior = imp.clipAnimations;
        if (changed || prior.Length != takes.Length ||
            !prior.Zip(takes, (x, y) => x.name == y.name && x.loopTime == y.loopTime).All(v => v))
        {
            imp.clipAnimations = takes;
            imp.SaveAndReimport();
        }
    }

    static AnimatorController Controller(string prefix, AnimationClip[] clips)
    {
        string file = prefix + ".controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(file);
        if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(file);
        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
        var machine = controller.layers[0].stateMachine;
        int i = 0;
        foreach (var clip in clips.OrderBy(c => c.name == "Glide" ? "" : c.name))
        {
            var state = machine.states.Select(c => c.state).FirstOrDefault(s => s.name == clip.name);
            if (!state)
                state = machine.AddState(clip.name, new Vector3(280 + 245 * (i % 3), 60 + (i / 3) * 70, 0));
            state.motion = clip;
            if (clip.name == "Glide" || clip.name == "Rest") machine.defaultState = state;
            i++;
        }
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    internal static void Rider(string prefix, string[] paths)
    {
        foreach (string path in paths) Prepare(path);
        var clips = Clips(paths[0]);
        var controller = Controller(prefix, clips);
        var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]));
        try
        {
            model.name = Path.GetFileName(prefix);
            var poses = model.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            var near = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var anim = model.GetComponent<Animator>();
            if (!anim) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            var lods = new LOD[paths.Length];
            // Reuse a single skeleton and controller. A zoom never restarts a clip.
            for (int i = 0; i < paths.Length; ++i)
            {
                var r = near;
                if (i != 0)
                {
                    var src = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]).GetComponentInChildren<SkinnedMeshRenderer>();
                    r = new GameObject("Uniform" + i).AddComponent<SkinnedMeshRenderer>();
                    r.transform.SetParent(near.transform.parent, false);
                    r.transform.localPosition = near.transform.localPosition;
                    r.transform.localRotation = near.transform.localRotation;
                    r.transform.localScale = near.transform.localScale;
                    r.sharedMesh = src.sharedMesh;
                    r.sharedMaterials = near.sharedMaterials;
                    r.rootBone = near.rootBone;
                    r.bones = src.bones.Select(b => poses[b.name]).ToArray();
                }
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 4.8f);
                lods[i] = new LOD(i == 0 ? .22f : i == 1 ? .069f : .002f, new Renderer[] { r });
            }
            var group = model.GetComponent<LODGroup>();
            if (!group) group = model.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.size = 1.86f;
            group.localReferencePoint = new Vector3(0, .85f, 0);
            Check(PrefabUtility.SaveAsPrefabAsset(model, prefix + ".prefab"), prefix);
        }
        finally { Object.DestroyImmediate(model); }
    }

    [Serializable] sealed class Manifest { public float[] chairOffset = null; }

    [MenuItem("Assets/Alpenglow/Build shared motion prefabs")]
    public static void Build()
    {
        Check(Directory.Exists(Library), "Expected " + Library);
        AlpenglowPalettes.BindFolder(Library);
        var entries = new List<MotionLibrary.Entry>();
        foreach (string dir in Directory.GetDirectories(Library).OrderBy(f => f))
        {
            var id = Path.GetFileName(dir);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(dir+"/manifest.json"));
            var files = Directory.GetFiles(dir, id + "_LOD*.fbx").OrderBy(f => f).ToArray();
            var entry = new MotionLibrary.Entry {id=id};
            if (manifest.chairOffset != null && manifest.chairOffset.Length==3)
            {
                Check(files.Length == 3, dir);
                string prefix = dir + "/" + id;
                Rider(prefix, files);
                entry.levels = new[] {AssetDatabase.LoadAssetAtPath<GameObject>(prefix+".prefab")};
                var offset = manifest.chairOffset;
                entry.chairOffset = new Vector3(-offset[0],offset[1],offset[2]);
            }
            else entry.levels = files.Select(f=>AssetDatabase.LoadAssetAtPath<GameObject>(f)).ToArray();
            Check(entry.levels.Length>0 && entry.levels.All(x=>x),dir);
            entries.Add(entry);
        }
        const string output = "Assets/Resources/MotionLibrary.asset";
        var bank = AssetDatabase.LoadAssetAtPath<MotionLibrary>(output);
        if (!bank)
        {
            bank = ScriptableObject.CreateInstance<MotionLibrary>();
            AssetDatabase.CreateAsset(bank, output);
        }
        bank.entries = entries.ToArray();
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
    }

    // Exercise runtime state lookup and shared bones on the generated prefab.
    static void CheckController(GameObject prefab, AnimationClip[] clips)
    {
        var instance = Object.Instantiate(prefab);
        var baked = new Mesh();
        try
        {
            var animator = instance.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0);
            var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skins.Length == 3 && skins.All(s=>s.bones.Length==42), prefab.name + " missing LOD");
            var bones = skins[0].bones.ToDictionary(b=>b.name);
            foreach (var s in skins)
                Check(s.bones.All(b=>bones[b.name] == b), prefab.name + " unshared bones");
            foreach (var clip in clips)
            {
                animator.Play("Base Layer." + clip.name, 0, .25f);
                animator.Update(0);
                Check(animator.GetCurrentAnimatorStateInfo(0).IsName(clip.name), prefab.name + " state " + clip.name);
                if (clip.name=="Dance") Check(bones["Gear"].localScale.x < .001f, "Dance equipment");
            }
            animator.Play("Base Layer.Glide", 0, 0);
            animator.Update(0);
            var start = bones["Hips"].position;
            var bind = skins.Select(s=>{ s.BakeMesh(baked); return baked.vertices; }).ToArray();
            animator.Play("Base Layer.Carve", 0, .25f);
            animator.Update(0);
            Check(Vector3.Distance(bones["Hips"].position,start) > .12f, prefab.name+" static controller");
            for (int i=0;i<skins.Length;++i)
            {
                skins[i].BakeMesh(baked);
                Check(baked.vertices.Zip(bind[i],Vector3.Distance).Max()>.1f, prefab.name+" frozen LOD "+i);
            }
        }
        finally
        {
            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(instance);
        }
    }

    static void CheckFurniture(GameObject model, string id, int lod)
    {
        var nodes = model.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
        Transform Node(string part) => nodes[id + "_" + part];
        void At(string part, Vector3 point)
        {
            Check(Vector3.Distance(Node(part).position, point) < .0001f, id + " " + part + " position");
        }
        bool bus = id == "SkiBusInterior";
        if (bus)
        {
            At("Floor", new Vector3(0,1.189f,0));
            for (int j=0; j<12; ++j)
                At("Seat"+(j+1), new Vector3(j%2==0?.79f:-.79f, 1.61f, 3.7f-1.42f*(j/2)));
            At("FoldingContact", Node("Seat1").position);
        }
        else At("Counter", new Vector3(0,1.066f,1.104f));
        if (lod==3)
        {
            Check(model.GetComponentsInChildren<MeshRenderer>().Length == 1, id + " far mesh");
            return;
        }
        var mechanism = new Alpenglow.AlpenglowFixtures(model.transform);
        for (int j=0; j<=32; ++j)
        {
            float t = 1f-Mathf.Abs(1f-j/16f);
            mechanism.Set(t);
            if (bus)
            {
                if (j==8 || j==24) At("FoldingContact", new Vector3(.79f,1.792f,3.518f));
                if (j==16)
                {
                    At("FoldingContact", new Vector3(.79f,1.792f,2.961f));
                    foreach (var r in Node("Carriage").GetComponentsInChildren<MeshRenderer>())
                        Check(r.bounds.max.z < 3.08f, "Doorway obstruction");
                }
            }
            else
            {
                At("LowerShutter", new Vector3(0,.786f+.56f*t,1.468f));
                At("UpperShutter", new Vector3(0,2.466f-.56f*t,1.468f));
            }
        }
        if (bus) At("FoldingContact", Node("Seat1").position);
    }

    // Batch regression in a private project. Sample the shipped clips, not just import settings.
    public static void Verify()
    {
        Build();
        var report = new List<string>{"model\tlod\ttriangles\tmeshes\tbones\tclips\tframes\tpeakContactMetres\tpeakLoopMetres"};
        foreach (string path in Directory.GetFiles(Library, "*_LOD*.fbx", SearchOption.AllDirectories).OrderBy(f => f))
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var model = Object.Instantiate(src);
            try
            {
                string prefix = path.Substring(0, path.LastIndexOf("_LOD", StringComparison.Ordinal));
                string id = Path.GetFileName(prefix);
                var lod = int.Parse(path.Substring(prefix.Length + 4, 1));
                var renderers = model.GetComponentsInChildren<Renderer>();
                var clips = Clips(path);
                int tris = 0;
                foreach (var r in renderers)
                {
                    Check(r.sharedMaterial && AssetDatabase.GetAssetPath(r.sharedMaterial)==prefix+"_Palette.mat", path+" palette");
                    var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>().sharedMesh;
                    tris += (int)mesh.GetIndexCount(0) / 3;
                }
                int bones = 0, frames = 0;
                float peak = 0, seam = 0;
                var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
                if (skin)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefix + ".prefab");
                    Check(prefab.GetComponent<Animator>().runtimeAnimatorController &&
                        prefab.GetComponent<LODGroup>().GetLODs().Length == 3, id + " prefab");
                    if (lod==0) CheckController(prefab, clips);
                    var nodes = model.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
                    bones = skin.bones.Length;
                    Check(bones == 42 && clips.Length == 14, path + " skeleton or actions");
                    bool board = id.StartsWith("AlpineSnowboarder");
                    string[] sides = {"L", "R"};
                    var sole = sides.ToDictionary(k=>k,k=>nodes["Ski_"+k].InverseTransformPoint(nodes["Sole_"+k].position));
                    foreach (var clip in clips)
                    {
                        bool loop = Cyclic(clip.name);
                        Check(clip.isLooping == loop && clip.length>0, path + " " + clip.name);
                        int count = Mathf.RoundToInt(clip.length*24);
                        Vector3[] start = null;
                        for (int f=0; f<=count; ++f)
                        {
                            clip.SampleAnimation(model,clip.length*f/count);
                            frames++;
                            if (f==0) start = skin.bones.Select(b=>b.position).ToArray();
                            if (loop && f==count)
                                for (int k=0;k<bones;k++) seam = Mathf.Max(seam,Vector3.Distance(start[k],skin.bones[k].position));
                            Check(nodes["Root"].position.sqrMagnitude < 1e-8f, path + " root drift");
                            if (clip.name=="Dance") continue;
                            foreach (string s in sides)
                            {
                                if (board && s=="R" && (clip.name=="Skate" || clip.name.StartsWith("Chair"))) continue;
                                Vector3 anchor=board ? nodes["Binding_"+s].position : nodes["Ski_"+s].TransformPoint(sole[s]);
                                peak=Mathf.Max(peak,Vector3.Distance(anchor,nodes["Sole_"+s].position));
                                if (!board)
                                    peak=Mathf.Max(peak,Vector3.Distance(nodes["Pole_"+s].position,nodes["Grip_"+s].position));
                            }
                        }
                    }
                    var baked = new Mesh();
                    var carve = clips.First(c=>c.name=="Carve");
                    carve.SampleAnimation(model,0);
                    skin.BakeMesh(baked);
                    var before = baked.vertices;
                    carve.SampleAnimation(model,carve.length*.25f);
                    skin.BakeMesh(baked);
                    Check(baked.vertices.Zip(before,Vector3.Distance).Max()>.1f, path+" no skin movement");
                    Object.DestroyImmediate(baked);
                }
                else if (id=="SkiBusInterior" || (id.StartsWith("Market") && id!="MarketDeck" && id!="MarketLights"))
                    CheckFurniture(model, id, lod);
                var row = FormattableString.Invariant($"{id}\t{lod}\t{tris}\t{renderers.Length}\t{bones}\t{clips.Length}\t{frames}\t{peak:G7}\t{seam:G7}");
                Debug.Log("Motion check " + row);
                report.Add(row);
                Check(peak < .001f && seam < .001f, row);
            }
            finally { Object.DestroyImmediate(model); }
        }
        File.WriteAllLines("Library/MotionImports.tsv", report);
    }
}
