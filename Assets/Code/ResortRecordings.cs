using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Playback state belongs to this listener. Never advance the season's
    // random sequence by picking another sound.
    public sealed class ResortRecordings
    {
        [Serializable] public sealed class Index { public Cue[] cues; }
        [Serializable] public sealed class Cue
        {
            public string id,mode,title;
            public int bpm;
            public string[] takes;
            int next;
            public AudioClip Next()
            {
                string take=takes[next];
                next=(next+1)%takes.Length;
                var clip=Resources.Load<AudioClip>("Recordings/"+take);
                if(clip) return clip;
                // The public project includes the original synthesised score and
                // effects. Licensed studio takes are optional local overrides.
                string fallback=mode=="music"?"LastRunHome":id switch {
                    "ski-packed" or "board-packed" or "ski-ice" or "board-ice" or "ski-moguls"=>"Edges",
                    "ski-powder" or "board-powder" or "ski-brake" or "board-brake"=>"Powder",
                    "bells" or "cowbells"=>"VillageBell",
                    "lift-drive" or "groom-drive" or "groom-idle" or "bus-drive" or "bus-idle"=>"Motor",
                    "bus-door" or "gondola-door"=>"Doors",
                    "cheer" or "applause"=>"Bonus",
                    "fall" or "slide-crack"=>"Miss",
                    _=>null
                };
                return fallback==null?null:Resources.Load<AudioClip>("Sound/"+fallback);
            }
        }
        public readonly List<Cue> songs=new();
        readonly Dictionary<string,Cue> library=new();
        readonly Dictionary<string,Voice> loops=new();
        readonly Dictionary<string,object> states=new();
        readonly List<Voice> shots=new();
        readonly Transform root;
        readonly AnimationCurve flat=AnimationCurve.Constant(0,1,1);
        float volume;
        int frame;

        public ResortRecordings(Transform root)
        {
            this.root=root;
            var index=JsonUtility.FromJson<Index>(Resources.Load<TextAsset>("Recordings/Catalog").text);
            foreach(var cue in index.cues)
            {
                library.Add(cue.id,cue);
                if(cue.mode=="music" && (cue.id=="last-run-home" ||
                    Resources.Load<AudioClip>("Recordings/"+cue.takes[0]))) songs.Add(cue);
            }
        }

        public static string Surface(bool board,Snowpack.Cell cell,bool snowfall)
        {
            // A transfer can cross ground outside a surveyed piste.
            if(cell?.icy>.22f) return board?"board-ice":"ski-ice";
            if(!board && cell?.rough>.23f) return "ski-moguls";
            if(snowfall && cell?.Ridges<.6f) return board?"board-powder":"ski-powder";
            return board?"board-packed":"ski-packed";
        }

        sealed class Voice
        {
            public AudioSource source;
            public string id;
            public int last;
            public float level;
        }
        Voice NewVoice(string name,bool loop)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(root,false);
            var src=obj.AddComponent<AudioSource>();
            src.playOnAwake=false;
            src.loop=loop;
            src.dopplerLevel=0;
            // Apply the same smooth distance gain as the web mixer once.
            // Unity supplies the speaker direction for local mono sources.
            src.rolloffMode=AudioRolloffMode.Custom;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff,flat);
            src.spatialize=false;
            return new Voice{source=src};
        }

        public void Begin(float level) { volume=level; frame++; }
        public void End()
        {
            foreach(var voice in loops.Values)
            {
                var src=voice.source;
                float goal=voice.last==frame?voice.level*volume:0;
                src.volume=Lerp(src.volume,goal,.45f);
                if(goal==0 && src.volume<.0005f && voice.id!=null)
                {
                    src.Stop();
                    voice.id=null;
                }
            }
            foreach(var voice in shots)
                if(voice.source.isPlaying) voice.source.volume=volume*voice.level;
        }
        public void Silence(bool reset)
        {
            foreach(var voice in loops.Values)
            {
                if(voice.id==null) continue;
                voice.source.Stop(); voice.id=null;
            }
            foreach(var voice in shots) if(voice.source.isPlaying) voice.source.Stop();
            if(reset) states.Clear();
        }
        public bool Enter(string slot,object current)
        {
            states.TryGetValue(slot,out var previous);
            if(ReferenceEquals(previous,current)) return false;
            states[slot]=current;
            return current!=null;
        }
        static void Place(AudioSource src,Vector3? at)
        {
            src.spatialBlend=at.HasValue?1:0;
            if(at.HasValue) src.transform.position=at.Value;
        }

        public void Loop(string slot,string id,float gain,Vector3? at=null,float pitch=1,float pan=0)
        {
            if(gain<.0005f) return;
            if(!loops.TryGetValue(slot,out var voice))
                loops.Add(slot,voice=NewVoice("Resort · "+slot,true));
            var src=voice.source;
            voice.last=frame;
            voice.level=gain;
            Place(src,at);
            src.panStereo=pan;
            src.pitch=pitch;
            if(voice.id==id) return;
            voice.id=id;
            src.Stop();
            src.volume=0;
            src.clip=library[id].Next();
            if(src.clip) src.Play();
        }

        public void Shot(string id,float gain,Vector3? at=null)
        {
            if(gain*volume<.001f) return;
            Voice voice=null;
            foreach(var candidate in shots)
                if(!candidate.source.isPlaying && candidate.last!=frame) { voice=candidate; break; }
            if(voice==null)
            {
                if(shots.Count>=10) return;
                shots.Add(voice=NewVoice("Resort · event",false));
            }
            var src=voice.source;
            Place(src,at);
            voice.last=frame;
            voice.level=gain;
            src.volume=gain*volume;
            src.clip=library[id].Next();
            if(src.clip) src.Play();
        }
        public AudioClip Next(string id) => library[id].Next();
    }
}
