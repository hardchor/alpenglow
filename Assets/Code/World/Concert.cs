using System.Collections.Generic;
using UnityEngine;
using Role=Alpenglow.AlpenglowStage.Role;

namespace Alpenglow
{
    // A profile keeps its footwork and preferred arm across camera changes.
    // The lower body shares a sampled clip. Each guest adds their own accents.
    internal readonly struct DanceStep
    {
        public const int Count=12;
        public readonly int slot,move;
        public readonly float beat,energy,sway,pulse,accent,lead;
        public static int Slot(Visitor guest) => (int)((uint)(guest.profile>0?guest.profile:guest.id)%Count);
        public static float Footwork(int slot,float clock)
        {
            // Four groups per clip. Some step on the offbeat, some in double time.
            float offset=(slot/3) switch { 0=>0,1=>1.48f,2=>.07f,_=>1.88f };
            return clock*(slot>=6?2:1)+offset;
        }
        public DanceStep(Visitor guest,float clock)
        {
            int id=guest.profile>0?guest.profile:guest.id;
            uint seed=unchecked((uint)id*2654435761u);
            slot=Slot(guest);
            beat=Footwork(slot,clock);
            float personal=clock+((seed>>8)&15)*.027f-.2f;
            float phrase=personal+((seed>>16)&7);
            move=((Mathf.FloorToInt(phrase/8)+(int)(seed>>24))%5+5)%5;
            lead=(seed&1)==0?1:-1;
            energy=.48f+.5f*((seed>>12)&7)/7;
            sway=Mathf.Sin(Mathf.PI*personal)*lead;
            pulse=.5f+.5f*Mathf.Cos(2*Mathf.PI*personal);
            float into=Mathf.Repeat(phrase,8);
            accent=Mathf.SmoothStep(0,1,Mathf.Min(into,8-into)/1.25f);
        }
    }

    internal sealed partial class AlpineWorld
    {
        sealed class Performer
        {
            public readonly Transform parent;
            public readonly Vector3 offset;
            public readonly AlpenglowStage player;
            public readonly Dictionary<string,Transform> pose;
            public int sampled=-1;

            public Performer(Transform root,MotionLibrary.Entry entry,Role role,int slot)
            {
                parent=new GameObject(entry.id+" placement").transform;
                parent.SetParent(root,false);
                offset=entry.placement;
                var prefab=Object.Instantiate(entry.levels[0],parent,false);
                var animator=prefab.GetComponent<Animator>();
                player=new AlpenglowStage(animator,role,slot);
                // Only Sample advances this skeleton. Automatic updates would
                // overwrite the crossfade after the game has posed the bones.
                animator.keepAnimatorStateOnDisable=true;
                animator.enabled=false;
                if(role!=Role.Guest) return;
                // Only borrow the choreography. Keep each visitor's fitted body,
                // helmet, jacket and equipment on the original Alpine-1 skeleton.
                prefab.GetComponent<LODGroup>().enabled=false;
                foreach(var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.enabled=false;
                pose=new();
                foreach(var bone in prefab.GetComponentsInChildren<Transform>()) pose[bone.name]=bone;
            }
        }

        readonly MotionLibrary stageLibrary=Resources.Load<MotionLibrary>("StageLibrary");
        readonly Performer[] cast=new Performer[9], dancers=new Performer[DanceStep.Count];
        static readonly string[] terraceIds={"TerracePaulsA","TerracePaulsB","TerraceBurgisA","TerraceBurgisB","TerraceJoshsA","TerraceJoshsB"};
        static readonly string[] danceIds={"FloorSwing","FloorShuffle","FloorGroove"};
        bool playing,hold;
        double seconds;
        float tempo;
        int songIndex;
        AlpenglowStage drummer;
        public float Beat {get;set;}
        float floorBeat;

        public void Music(bool audible,bool paused,double position,float bpm,int track)
        {
            hold=paused;
            if(hold) return;
            playing=audible;
            seconds=position;
            tempo=bpm;
            songIndex=track;
            Beat=audible?(float)(seconds*tempo/60):0;
            // Keep a quiet dance floor moving when the camera leaves earshot.
            // Rejoin the nearest beat without jumping poses on unmute or seek.
            float dt=Mathf.Min(Time.unscaledDeltaTime,.08f);
            floorBeat+=dt*(audible?tempo/60:2);
            if(audible)
            {
                float error=Mathf.Repeat(Beat-floorBeat+.5f,1)-.5f;
                floorBeat+=Mathf.Clamp(error,-dt*.72f,dt*.72f);
            }
        }

        void Sample(Performer actor,Season g,bool first)
        {
            if(hold && !first) return;
            actor.player.Sample(playing,false,seconds,tempo,songIndex,g.Seconds,Season.Toast(g.Seconds),
                first?0:Time.unscaledDeltaTime);
        }

        Dictionary<string,Transform> Dance(Visitor guest)
        {
            if(!guest.Parked) return null;
            int slot=DanceStep.Slot(guest);
            var actor=dancers[slot]??=new Performer(root,stageLibrary.Find(danceIds[slot%3]),Role.Guest,slot);
            if(actor.sampled!=Time.frameCount && (!hold || actor.sampled<0))
            {
                actor.player.Floor(DanceStep.Footwork(slot,floorBeat),songIndex,actor.sampled<0?0:Time.unscaledDeltaTime);
                actor.sampled=Time.frameCount;
            }
            return actor.pose;
        }

        void Band(Season g)
        {
            bool open=g.s.tick<Season.LastDance;
            var centre=map.Ground(g.StageCentre);
            var rot=Quaternion.Euler(0,g.StageYaw,0);
            bool visible=open && models.Visible(centre+Vector3.up*2,7);
            PlaceActor(0,"StageGuitarist",Role.Guitar,0,visible,centre,rot);
            PlaceActor(1,"StageDrummer",Role.Drums,0,visible,centre,rot);
            PlaceActor(2,"StageKeytar",Role.Keytar,0,visible,centre,rot);
            drummer=visible?cast[1].player:null;
            for(int i=0;i<g.clubs.Length;i++)
            {
                var house=g.clubs[i];
                var deck=CrowdFit.Regulars(map,house);
                bool terrace=open && models.Visible(deck.MultiplyPoint3x4(Vector3.up),2.6f);
                for(int slot=i*2;slot<i*2+2;slot++)
                    PlaceActor(3+slot,terraceIds[slot],Role.Regular,slot,terrace,deck.GetPosition(),deck.rotation,house.scale);
            }

            void PlaceActor(int index,string id,Role role,int slot,bool show,Vector3 origin,Quaternion facing,float spacing=1)
            {
                var actor=cast[index];
                if(!show)
                {
                    if(actor!=null && actor.parent.gameObject.activeSelf) actor.parent.gameObject.SetActive(false);
                    return;
                }
                bool first=actor==null || !actor.parent.gameObject.activeSelf;
                actor=cast[index]??=new Performer(root,stageLibrary.Find(id),role,slot);
                if(first) actor.parent.gameObject.SetActive(true);
                actor.parent.SetPositionAndRotation(origin+facing*(actor.offset*spacing),facing);
                Sample(actor,g,first);
            }
        }
    }
}
