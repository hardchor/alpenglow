using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One manually evaluated Generic skeleton per visible rider. The clip library
    // stays on the prefab, but only simulation time advances this mix.
    internal sealed class RiderAnimator
    {
        enum Take { Glide, Tuck, CarveLeft, CarveRight, Snowplough, SideSlip, Brake, Skate,
                    Fall, Recover, ChairBoard, ChairRide, ChairUnload, Dance, Count }
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly AnimationClipPlayable[] players=new AnimationClipPlayable[(int)Take.Count];
        readonly float[] target=new float[(int)Take.Count], weights=new float[(int)Take.Count];
        readonly float[] phases=new float[(int)Take.Count], lengths=new float[(int)Take.Count];
        readonly Transform placement;
        readonly Transform seat,goggles;
        readonly SkinnedMeshRenderer uniform;
        readonly Mesh full;
        Mesh equipment;
        public Vector3 EyeOffset => goggles.position-placement.position;

        // Keep the original skin and bindings. Filter triangles only once on
        // entering Helmet, so the tips still skate, carve and rise over bumps.
        public void Helmet(bool on,bool dancing=false)
        {
            if(!on)
            {
                var skin=dancing && partyOutfit?partyOutfit:full;
                if(uniform.sharedMesh!=skin) uniform.sharedMesh=skin;
                return;
            }
            if(!equipment)
            {
                var bones=uniform.bones;
                var gear=Array.ConvertAll(bones,n=>n.name is "Ski_L" or "Ski_R" or "Board" or "Binding_L" or "Binding_R");
                var weights=full.boneWeights;
                var faces=full.triangles;
                int count=0;
                for(int i=0;i<faces.Length;i+=3)
                {
                    int bone=weights[faces[i]].boneIndex0;
                    if(!gear[bone]) continue;
                    for(int j=0;j<3;j++) faces[count++]=faces[i+j];
                }
                equipment=UnityEngine.Object.Instantiate(full);
                equipment.name="Helmet equipment";
                equipment.SetTriangles(faces,0,count,0,false);
                equipment.UploadMeshData(true);
            }
            if(uniform.sharedMesh!=equipment) uniform.sharedMesh=equipment;
        }
        readonly RiderContact contact;
        readonly RiderWalk walk;
        readonly Vector3 offset;
        readonly LODGroup group;
        readonly Mesh partyOutfit;
        readonly bool board;
        readonly float[] previousTarget=new float[(int)Take.Count];
        float last;
        public readonly string Id;
        public int Level { get; private set; }=-1;
        public Visitor Owner { get; private set; }
        public string Action {get; private set;}
        public float Phase {get; private set;}
        public float Gap {get; private set;}
        public Transform Root => placement;
        public Vector3 LeftSole => walk.LeftSole;
        public Vector3 RightSole => walk.RightSole;

        public RiderAnimator(MotionLibrary.Entry source,Transform parent,bool board)
        {
            Id=source.id;
            this.board=board;
            offset=source.chairOffset;
            placement=new GameObject(Id+" placement").transform;
            placement.SetParent(parent,false);
            var prefab=UnityEngine.Object.Instantiate(source.levels[0],placement,false);
            var nodes=new Dictionary<string,Transform>();
            foreach(var node in prefab.GetComponentsInChildren<Transform>()) nodes[node.name]=node;
            seat=nodes["SeatContact"];
            goggles=nodes["GoggleView"];
            group=prefab.GetComponent<LODGroup>();
            partyOutfit=source.party;
            uniform=(SkinnedMeshRenderer)group.GetLODs()[0].renderers[0];
            full=uniform.sharedMesh;
            contact=new RiderContact(nodes,board);
            walk=new RiderWalk(nodes,placement,board);
            var animator=prefab.GetComponent<Animator>();
            var clips=animator.runtimeAnimatorController.animationClips;
            animator.runtimeAnimatorController=null;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion=false;
            graph=PlayableGraph.Create(Id);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph,(int)Take.Count);
            foreach(var clip in clips)
            {
                if(!Enum.TryParse<Take>(clip.name,out var take)) continue;
                int index=(int)take;
                lengths[index]=clip.length;
                var sourceClip=players[index]=AnimationClipPlayable.Create(graph,clip);
                sourceClip.SetSpeed(0);
                graph.Connect(sourceClip,0,mixer,index);
            }
            AnimationPlayableOutput.Create(graph,Id,animator).SetSourcePlayable(mixer);
            graph.Play();
        }

        public void Release()
        {
            Owner=null;
            placement.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            if(graph.IsValid()) graph.Destroy();
            if(equipment) UnityEngine.Object.Destroy(equipment);
        }

        void Set(Take take,float weight,float phase)
        {
            int i=(int)take;
            target[i]=weight;
            phases[i]=Clamp01(phase);
        }
        void Loop(Take take,float weight,float clock)
            => Set(take,weight,Repeat(clock/lengths[(int)take],1));

        void Ski(Visitor p,float clock,float blend)
        {
            float bank=p.previous && p.lastMode==Activity.Ski?Lerp(p.lastBank,p.bank,blend):p.bank;
            // Each directional take follows sin(pi*t)^1.48. Sample the turn
            // from lateral load, not a repeating left-right metronome.
            float load=Clamp01(Abs(bank)*(p.skill==0?.74f:p.skill==1?.92f:1.04f));
            // Engage the baked edges earlier on a player carve. Keep the authored
            // maximum edge angle and release the load during a slow traverse.
            if(p.technique!=null) load+=load*(1-load)*.88f*SmoothStep(0,1,p.speed/10);
            float brake=p.skid>0?p.skid:SmoothStep(0,1,(p.braking-.26f)/.72f);
            float slip=board && p.skill==0?SmoothStep(0,1,(5.5f-p.speed)/3.2f)*.86f:0;
            float wedge=board?slip:p.Wedge;
            float stop=brake*(1-wedge);
            float skate=Clamp01(p.push)*(1-brake)*(1-load);
            float free=(1-stop)*(1-skate);
            float carve=SmoothStep(0,1,load/.145f);
            // Full phase is standing across the slope. Hold the loaded part
            // of the skid at speed, then extend the legs without pointing downhill.
            float check=p.skid==0?brake:brake*Lerp(.89f,.585f,SmoothStep(0,1,p.speed/5));
            Set(Take.Brake,stop,check);
            Set(Take.Skate,(1-stop)*skate,Repeat(p.phase/(2*PI),1));
            if(wedge>0) Loop(board?Take.SideSlip:Take.Snowplough,free*wedge,clock);
            free*=1-wedge;
            // Keep the tuck through steering corrections. Give the directional
            // take more weight as the edges load and the rider comes up.
            float tuck=Clamp01(p.tuck)*(1-.32f*load);
            Loop(Take.Tuck,free*tuck,clock);
            free*=1-tuck;
            Set(bank<0?Take.CarveLeft:Take.CarveRight,free*carve,Asin(Pow(load,1/1.48f))/PI);
            Loop(Take.Glide,free*(1-carve),clock);
        }

        void Evaluate(bool reset,float time,bool direct)
        {
            float dt=time-last;
            last=time;
            // A paused frame must preserve an unfinished blend, including when
            // the player zooms. Allow a new pose when scrubbing a frozen scene.
            bool seek=false;
            for(int i=0;i<target.Length;i++)
            {
                if(dt==0 && previousTarget[i]!=target[i]) seek=true;
                previousTarget[i]=target[i];
            }
            float t=reset || seek || dt<0 || dt>.32f || direct?1:1-Exp(-dt*23);
            int best=0;
            for(int i=0;i<weights.Length;i++)
            {
                if(target[i]==0 && weights[i]==0) continue;
                float w=Lerp(weights[i],target[i],t);
                if(w<.0001f) w=0;
                weights[i]=w;
                if(w>weights[best]) best=i;
                mixer.SetInputWeight(i,w);
                if(w>0) players[i].SetTime(phases[i]*lengths[i]);
            }
            Action=names[best];
            Phase=phases[best];
            graph.Evaluate(0);
        }
        static readonly string[] names=Enum.GetNames(typeof(Take));

        public static bool OnFoot(Season g,Visitor p) => p.mode==Activity.Party ||
            p.mode==Activity.Queue && g.Chair(p.Leg.lift)?.type=="gondola" ||
            p.mode==Activity.Unload && g.Chair(p.lastLift)?.type=="gondola" ||
            !p.onSnow && (
            p.mode is Activity.ToParty or Activity.Leave or Activity.Visit or Activity.Approach or
                Activity.Crossing or Activity.Rejoin or Activity.Rest);

        public void Show(Season g,Visitor p,float blend,float time,float beat,Vector3 position,Quaternion rotation,
            float projected,Lift chair,float distance,Building plaza,bool snow,Jump jump,
            Dictionary<string,Transform> floor,float towSize=0)
        {
            bool reset=Owner!=p;
            if(reset)
            {
                placement.gameObject.SetActive(true);
                Owner=p;
            }
            int level=projected>(!reset && Level==0?.173f:.202f)?0:
                projected>(!reset && Level<=1?.058f:.073f)?1:2;
            // The bare head shares the near mesh's bone order.
            if(partyOutfit && p.Dancing) level=0;
            if(level!=Level) group.ForceLOD(Level=level);
            Array.Clear(target,0,target.Length);
            float clock=time+p.id*.331f;
            float seated=0;
            bool walking=OnFoot(g,p);
            bool fallen=p.mode==Activity.Fall || p.mode==Activity.Stranded && p.injured;
            bool surface=chair?.cable.SurfaceLift==true;
            if(surface) Loop(Take.Glide,1,clock);
            else if(chair!=null)
            {
                var cable=chair.cable;
                float near=Min(distance,cable.span-distance);
                bool up=distance<cable.span*.5f;
                position=cable.PassengerAt(p.seat,distance,out seated);
                if(!up) position+=Valley.Flat(cable.Uphill)*.68f;
                float t=Clamp01(near/2.26f);
                float ride=SmoothStep(0,1,(near-2.26f)/.78f);
                Set(up?Take.ChairBoard:Take.ChairUnload,1-ride,up?t:1-t);
                Loop(Take.ChairRide,ride,clock);
            }
            else if(walking) Set(Take.Dance,1,Repeat(beat*.25f+(p.id%7)*.143f,1));
            else if(fallen)
            {
                float age=Max(0,p.time-(1-blend)*Season.Dt);
                float rise=Min(1.26f,p.recovery*.48f);
                if(p.mode==Activity.Fall && rise>0 && age>p.recovery-rise)
                    Set(Take.Recover,1,1-(p.recovery-age)/rise);
                else Set(Take.Fall,1,age/Min(.91f,Max(.4f,p.recovery*.48f)));
            }
            else if(p.mode==Activity.Ski) Ski(p,clock,blend);
            else
            {
                float skate=SmoothStep(0,1,p.speed/2.6f)*(p.mode==Activity.Unload?.18f:1);
                float check=.47f*Season.CheckBindings(p,time)*(1-skate);
                Loop(Take.Glide,1-skate-check,clock);
                Loop(Take.Tuck,check,clock);
                Set(Take.Skate,skate,AlpineWorld.PushPhase(p,blend));
            }
            // A guest can reverse direction at a rack in a single simulation tick.
            if(walking && p.previous && !reset && weights[(int)Take.Dance]>0 && time>=last)
                rotation=Quaternion.RotateTowards(placement.rotation,rotation,540*(time-last));
            placement.SetPositionAndRotation(position,rotation);
            float walkDelta=reset || weights[(int)Take.Dance]==0?-1:time-last;
            float elapsed=reset || !p.previous || p.lastMode!=Activity.Ski ? -1 : time-last;
            Evaluate(reset,time,chair!=null && !surface || walking || weights[(int)Take.Dance]>0);
            Gap=0;
            if(walking)
            {
                walk.Pose(g,p,blend,floor,time,walkDelta,beat);
                if(!p.Dancing) Action=p.Parked?"Walk":"Carry";
                return;
            }
            if(p.mode==Activity.Queue)
                walk.Wait(clock,weights[(int)Take.Skate],Season.CheckBindings(p,time));
            if(chair!=null && !surface)
            {
                var cable=chair.cable;
                var targetSeat=cable.Carrier(distance,out _)+rotation*(Season.ChairAnchor(cable.seats,p.seat)+offset);
                placement.position+=(targetSeat-seat.position)*seated;
                if(seated>=.9999f) Gap=Vector3.Distance(targetSeat,seat.position);
            }
            else if(snow)
            {
                if(!jump.flying && p.mode==Activity.Ski && p.skid>0)
                    contact.SetEdges(placement,p.skid*weights[(int)Take.Brake]*SmoothStep(0,1,p.speed/5));
                Gap=contact.Ground(placement,g.snow,plaza,fallen,weights[(int)Take.Skate],jump.flying);
                if(p.mode==Activity.Ski) walk.Balance(p,jump,g.snow,blend,elapsed,contact.SkiOffsets,weights[(int)Take.Tuck]);
            }
            if(towSize>0)
                walk.Tow(g.Terrain,chair.cable,p.seat,distance,towSize);
            contact.Attach(board?weights[(int)Take.Skate]+weights[(int)Take.ChairBoard]+
                weights[(int)Take.ChairRide]+weights[(int)Take.ChairUnload]:0,snow && !fallen && !jump.flying?g.snow:null);
        }
    }
}
