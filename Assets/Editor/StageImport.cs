// Editor-only. Uses the shared motion importer and the existing palette binder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Alpenglow;
using Performer = Alpenglow.AlpenglowStage;

public static class StageImport
{
    [Serializable] sealed class Manifest { public float[] placement = null; }
    const string Folder = "Assets/Stage";
    static string[] Paths() => Directory.GetDirectories(Folder).OrderBy(f => f).ToArray();

    [MenuItem("Assets/Alpenglow/Build stage prefabs")]
    public static void Build()
    {
        AlpenglowPalettes.BindFolder(Folder);
        var entries = new List<MotionLibrary.Entry>();
        foreach (var dir in Paths())
        {
            string id = Path.GetFileName(dir);
            var files = Directory.GetFiles(dir, id + "_LOD*.fbx").OrderBy(f => f).ToArray();
            if (files.Length == 0) continue;
            if (files.Length != 3) throw new InvalidDataException(id);
            string prefix = dir + "/" + id;
            AlpenglowMotion.Rider(prefix, files);
            var pos = JsonUtility.FromJson<Manifest>(File.ReadAllText(dir + "/manifest.json")).placement;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefix + ".prefab");
            Check(prefab && pos?.Length == 3, id + " placement");
            entries.Add(new MotionLibrary.Entry {id=id, levels=new[]{prefab}, placement=new Vector3(-pos[0],pos[1],pos[2])});
        }
        Check(entries.Count == 12, "Incomplete stage");
        const string path = "Assets/Resources/StageLibrary.asset";
        var library = AssetDatabase.LoadAssetAtPath<MotionLibrary>(path);
        if (!library)
        {
            library = ScriptableObject.CreateInstance<MotionLibrary>();
            AssetDatabase.CreateAsset(library, path);
        }
        library.entries = entries.ToArray();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
    }

    static void Check(bool value, string error)
    {
        if (!value) throw new InvalidDataException(error);
    }

    // Sample the actual skinned skeleton independently of frame rate. Each
    // plate must respond to its own hand, including on a seek into a fill.
    public static void VerifyDrummer()
    {
        var instance=Object.Instantiate(Resources.Load<MotionLibrary>("StageLibrary").Find("StageDrummer").levels[0]);
        try
        {
            var animator=instance.GetComponent<Animator>();
            var player=new Performer(animator,Performer.Role.Drums);
            var joints=instance.GetComponentsInChildren<Transform>().ToDictionary(t=>t.name);
            var tips=new[]{joints["Tip_R"],joints["Tip_L"]};
            var grips=new[]{joints["Grip_R"],joints["Grip_L"]};
            var old=new Vector3[2];
            string[] plates={"Cymbal_L","Cymbal_R"};
            int heads=0,cymbals=0,strokes=0;
            float peak=0;
            for(int song=0;song<5;song++)
            {
                bool wasLive=false;
                int beats=0;
                for(int frame=0;frame<64*120;frame++)
                {
                    double time=frame/120.0;
                    player.Sample(true,false,time,120,song,0,0);
                    if(player.Current=="Rest") { wasLive=false; continue; }
                    for(int i=0;i<2;i++)
                    {
                        var pt=tips[i].position;
                        if(wasLive) peak=Mathf.Max(peak,Vector3.Distance(pt,old[i]));
                        old[i]=pt;
                        if(Mathf.Abs(Vector3.Distance(pt,grips[i].position)-.322875f)>.0001f)
                            throw new InvalidDataException("Drumstick length");
                        float x=pt.x*(i==0?1:-1);
                        float rim=new Vector2(x-.86f,pt.z-.504f).magnitude;
                        float head=new Vector2(x-.534f,pt.z-.624f).magnitude;
                        if(pt.y<1.164f || rim<.375f && pt.y<1.55f)
                            throw new InvalidDataException($"Stick through kit song {song} at {time} hand {i} {pt:F5}");
                        if(frame%15!=0) continue;
                        if(head<.23f && Mathf.Abs(pt.y-1.165f)<.002f) { heads++; beats++; }
                        if(rim<.38f && Mathf.Abs(pt.y-1.565f)<.002f) { cymbals++; beats++; }
                    }
                    wasLive=true;
                }
                Check(beats>150,"Sparse part "+song+" "+beats);
                strokes+=beats;
            }
            Debug.Log($"Drums: {strokes} strokes, {heads} heads, {cymbals} plates, largest 120 Hz step {peak:F4} m");
            Check(peak<.08f,"Discontinuous stick path "+peak);
            player.Sample(true,false,2,120,1,0,0);
            Check(player.RigDegrees("MirrorBall",4)==-90 && player.RigDegrees("Spot_1",2)==12,"stage timing");
            player.Sample(true,false,1.5,120,1,0,0);
            Check(Mathf.Abs(tips[0].position.y-1.565f)<.002f && Mathf.Abs(tips[1].position.y-1.165f)<.002f,"Independent backbeat");
            player.Sample(true,false,1.54,120,1,0,0);
            float tilt=player.RigDegrees(plates[0],3.08f);
            Check(tilt < -2 && Mathf.Abs(player.RigDegrees(plates[1],3.08f))<.01f,"Ride rings on its own side");
            var held=tips[1].position;
            player.Sample(false,true,7,120,2,0,0);
            Check(tips[1].position==held && player.RigDegrees(plates[0],3.08f)==tilt,"Pause holds sticks and plates");
            player.Sample(false,false,2,120,1,0,0);
            Check(player.RigDegrees("MirrorBall",4)==0 && player.RigDegrees(plates[0],4)==0,"stage stopped");
        }
        finally { Object.DestroyImmediate(instance); }
    }

    public static void Verify()
    {
        Build();
        VerifyDrummer();
        var report = new List<string>{"id\tlod\ttriangles\tbones\tclips\tframes\tpeakLoopMetres"};
        var cues = new List<string>{"id\trole\tslot\tsong\tseconds\tclip\tphase"};
        var mesh = new Mesh();
        foreach (var dir in Paths())
        {
            string id = Path.GetFileName(dir);
            string prefix = dir + "/" + id;
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefix + ".prefab"));
            var animator = instance.GetComponent<Animator>();
            var role = id.StartsWith("Floor") ? Performer.Role.Guest :
                       id.StartsWith("Terrace") ? Performer.Role.Regular :
                       id == "StageDrummer" ? Performer.Role.Drums :
                       id == "StageGuitarist" ? Performer.Role.Guitar :
                       id == "StageKeytar" ? Performer.Role.Keytar : throw new InvalidDataException(id);
            var player = new Performer(animator, role);
            var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skins.Length == 3, id);
            var joints = skins[0].bones.ToDictionary(b=>b.name);
            Vector3[] Points()=>skins[0].bones.Select(b=>b.position).ToArray();
            float Error(Vector3[] before)=>before.Zip(Points(),Vector3.Distance).Max();
            var rest = Points();
            var keys = joints.Values.Where(t => t.name.StartsWith("Key") && t.name != "Keytar")
                .ToDictionary(t => t, t => t.localPosition);
            if (role == Performer.Role.Keytar) Check(keys.Count == 8, id + " keys");
            var sections = new HashSet<string>();
            for(int i=0;i<16;i++)
            {
                player.Sample(true,false,i*4+.155,120,0,i,0,.03f);
                sections.Add(player.Current);
            }
            Check(sections.Count >= 3, id + " sections");
            var before = Points();
            player.Sample(false,true,78,120,1,7,0);
            Check(Error(before)<.00001f, id+" pause");
            player.Sample(false,false,81,120,1,12,0,.02f);
            if(role != Performer.Role.Regular && role != Performer.Role.Guest)
            {
                Check(player.Current=="Rest" && Error(rest)<.00001f, id+" stop");
                player.Sample(true,false,7,120,1,0,0);
                Check(Error(rest)>.02f, id+" resume");
            }
            else Check(player.Current=="Talk"||player.Current=="Listen"||player.Current=="Sip", id+" quiet");
            if(role==Performer.Role.Regular)
            {
                player.Sample(true,false,4,120,0,0,1);
                Check(player.Current=="Toast" && Mathf.Abs(joints["Rim"].position.y-1.58f)<.015f,id+" rim");
            }
            int slot = id.StartsWith("Terrace") ? (id.Contains("Joshs")?4:id.Contains("Burgis")?2:0) + (id.EndsWith("B")?1:0) :
                id=="FloorGroove"?2:id=="FloorShuffle"?1:0;
            var test = new Performer(animator, role, slot);
            for (int song = 0; song < 5; song++)
            {
                foreach (double seconds in Enumerable.Range(0,16).Select(i=>4*i+.27).Concat(new double[]{0,.5,59.1,60,60.6,61.9,63.9,64}))
                {
                    float clock=(float)seconds;
                    float toast = Mathf.SmoothStep(0,1,(Mathf.Cos(clock*2.05f)+.18f)*1.68f);
                    test.Sample(true,false,seconds,120,song,clock,toast);
                    var state = animator.GetCurrentAnimatorStateInfo(0);
                    Check(state.IsName(test.Current), id+" cue");
                    cues.Add(FormattableString.Invariant($"{id}\t{role}\t{slot}\t{song}\t{seconds:R}\t{test.Current}\t{state.normalizedTime:R}"));
                }
            }
            var clips=animator.runtimeAnimatorController.animationClips;
            for(int lod=0;lod<3;lod++)
            {
                var skin=skins[lod];
                Check(skin.bones.All(b=>joints[b.name]==b),id+" skeleton");
                Check(skin.sharedMaterial && skin.sharedMaterial.GetTexture("_BaseMap"),id+" palette");
                int frames=0;
                float seam=0;
                foreach(var clip in clips)
                {
                    int n=Mathf.RoundToInt(clip.length*24);
                    Vector3[] start=null;
                    for(int i=0;i<=n;i++)
                    {
                        animator.Play("Base Layer."+clip.name,0,i/(float)n);
                        animator.Update(0);
                        Check(animator.GetCurrentAnimatorStateInfo(0).IsName(clip.name),id+" "+clip.name);
                        if(i==0)start=Points();
                        if(clip.name=="Rest" || (i==n && clip.isLooping))seam=Mathf.Max(seam,Error(start));
                        skin.BakeMesh(mesh);
                        Check(mesh.bounds.size.sqrMagnitude>1 && mesh.bounds.size.sqrMagnitude<25,id+" bounds");
                        if(role==Performer.Role.Drums)
                            foreach(string k in new[]{"L","R"})
                            {
                                var h=joints["Grip_"+k].position;
                                var tip=joints["Tip_"+k].position;
                                var butt=joints["Butt_"+k].position;
                                Check(tip.z>h.z+.12f && butt.z<h.z-.034f && Mathf.Abs(Vector3.Distance(tip,h)-.322875f)<.0001f,id+" stick");
                            }
                        if (role == Performer.Role.Keytar && clip.name != "Rest" &&
                            i % (clip.name == "Break" ? 6 : 12) == 0)
                        {
                            var struck = keys.Where(p => Vector3.Distance(p.Key.localPosition, p.Value) > .0049f).Single().Key;
                            Check(Mathf.Min(Vector3.Distance(struck.position, joints["MiddleTip"].position),
                                Vector3.Distance(struck.position, joints["IndexTip"].position)) < .0001f, id+" missed key");
                        }
                        if(role==Performer.Role.Guitar)
                        {
                            var bridge=joints["Bridge"].position;
                            var shaft=joints["Nut"].position-bridge;
                            var across=Vector3.Cross(shaft,joints["Guitar"].position-bridge);
                            var normal=Vector3.Cross(shaft,across).normalized;
                            foreach(string key in new[]{"Pick","Fret"})
                                Check(Mathf.Abs(Vector3.Dot(joints[key].position-bridge,normal))<.0001f,id+" string plane");
                        }
                        frames++;
                    }
                }
                Check(seam<.0001f,id+" seam "+seam);
                report.Add($"{id}\t{lod}\t{skin.sharedMesh.triangles.Length/3}\t{skin.bones.Length}\t{clips.Length}\t{frames}\t{seam:R}");
            }
            Object.DestroyImmediate(instance);
        }
        Object.DestroyImmediate(mesh);
        File.WriteAllLines("Library/StageCues.tsv",cues);
        File.WriteAllLines("Library/StageImports.tsv",report);
        Debug.Log("Stage verified levels "+(report.Count-1));
    }
}
