using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One bar of sixteenths per line. Each hand has its own part. The kit has
    // two toms and two plates. Lowercase notes are taps, capitals are accents.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class DrumPerformance
    {
        static readonly (string right,string left)[] bars={
            ("t.......t.......","....g.......g..."), // 0 quiet pickup
            ("t...t...t...t...","....T.....g.T..."), // 1 kick and backbeat
            ("c.c.c.c.c.c.c.c.","....T....g..T..."), // 2 steady ride
            ("c.c...t.t.t...c.","..g.T..g....T.g."), // 3 syncopated
            ("C...c.c.c.c.c.c.","....T.g.....T..g"), // 4 crash and ride
            ("..c...t...t...c.","t...T...g...T..."), // 5 offbeat
            ("t.t...t.t...T.t.","....T....g...t.T"), // 6 short roll
            ("T..t..t.T.t.T.t.","..t.T..g.t.t.T.."), // 7 alternating fill
            ("c.c.c.c...t.T.t.","....T...T..t.T.."), // 8 ride into toms
            ("T...t.t.T...t...","C.......g...T..."), // 9 left crash
            ("t.....t...t...t.","....t.......T..."), // A sparse
            ("C...c.c.c...c...","T...T..g..g.T..."), // B loud downbeat
            ("....t.......t...","t.......g......."), // C count in
            ("T...............","C..............."), // D ring out
            ("c...t...g...t...","....t..g....T..."), // E half ride
            ("..t...c...c...t.","T..gT.....t.T.g.")  // F two-step
        };
        // Bar cues follow the five recordings in Stage/Catalog order. These
        // are arrangements for the visible kit, not isolated drum stems.
        static readonly string[] sets={
            "A535263846129517B253425842739D00",
            "42362538B323915742384226B5389ED0",
            "0C0C0C0A1A16E2E842384237B2324256",
            "5F5615F7955F45F65F5895F74F5F95D0",
            "CA0A4258B2329357423F4256B538D000"
        };
        const string Personal="E236425891374235";
        readonly Transform root,chest,neck;
        readonly Arm right,left;
        public float RightPlate {get;private set;}
        public float LeftPlate {get;private set;}

        public DrumPerformance(Animator animator)
        {
            root=animator.transform;
            var joints=new Dictionary<string,Transform>();
            foreach(var joint in animator.GetComponentsInChildren<Transform>()) joints[joint.name]=joint;
            chest=joints["Chest"];
            neck=joints["Neck"];
            right=new Arm(joints,"_R",1);
            left=new Arm(joints,"_L",-1);
        }

        readonly struct Note
        {
            public readonly int tick;
            public readonly bool plate;
            public readonly float power;
            public Note(int tick,char hit)
            {
                this.tick=tick;
                plate=hit is 'c' or 'C';
                power=hit switch { 'C'=>1, 'T'=>.9f, 't'=>.51f, 'c'=>tick%4==0?.48f:.32f, _=>.22f };
            }
        }

        static Note Find(string set,bool right,int from,int step)
        {
            // Every part contains a hit in each bar, including the ring-out.
            for(int i=from;i!=from+32*step;i+=step)
            {
                int bar=((i>>4)%set.Length+set.Length)%set.Length;
                var part=bars["0123456789ABCDEF".IndexOf(set[bar])];
                char hit=(right?part.right:part.left)[i&15];
                if(hit!='.') return new Note(i,hit);
            }
            throw new System.InvalidOperationException("Empty drum part");
        }

        readonly struct Stroke
        {
            public readonly Note last,next;
            public readonly float since,until,travel,accent;
            public Stroke(string set,float tick,bool right)
            {
                int start=FloorToInt(tick);
                last=Find(set,right,start,-1);
                next=Find(set,right,start+1,1);
                since=(tick-last.tick)*.125f;
                until=(next.tick-tick)*.125f;
                float span=Min(.42f,since+until);
                travel=SmoothStep(0,1,last.plate?since/span:1-until/span);
                float load=Lerp(last.power,next.power,SmoothStep(0,1,since/(since+until)));
                accent=load*(1-SmoothStep(0,1,Min(since/.23f,until/.35f)));
            }

            // The stick lands on the near lip, behind the pivot. Let the
            // plate flex away from it, then ring down until the next tap.
            public float Tilt => last.plate?-last.power*11*Sin(42*since)*Exp(-8*since):0;
        }

        public void Pose(float beat,int song)
        {
            string set=song>=0 && song<sets.Length?sets[song]:Personal;
            float tick=Repeat(beat*4,set.Length*16);
            var r=new Stroke(set,tick,true);
            var l=new Stroke(set,tick,false);
            RightPlate=r.Tilt;
            LeftPlate=l.Tilt;
            // Shift weight before a reach. Keep the pelvis on the stool.
            float twist=r.accent-l.accent;
            float pulse=Cos((beat-.07f)*2*PI);
            float load=Max(l.accent,r.accent);
            chest.rotation=root.rotation*Quaternion.Euler(3*pulse+4*load,9*twist,-5*twist)*
                Quaternion.Inverse(root.rotation)*chest.rotation;
            neck.rotation=Quaternion.AngleAxis(7*twist,root.up)*
                Quaternion.AngleAxis(5*pulse+4*load,root.right)*neck.rotation;
            right.Play(root,r);
            left.Play(root,l);
        }

        sealed class Arm
        {
            readonly Transform upper,elbow,hand,grip,tip;
            readonly float sign,a,b,stick;

            public Arm(Dictionary<string,Transform> joints,string suffix,float sign)
            {
                this.sign=sign;
                upper=joints["UpperArm"+suffix];
                elbow=joints["Forearm"+suffix];
                hand=joints["Hand"+suffix];
                grip=joints["Grip"+suffix];
                tip=joints["Tip"+suffix];
                a=elbow.localPosition.magnitude;
                b=hand.localPosition.magnitude+grip.localPosition.magnitude;
                stick=tip.localPosition.magnitude;
            }

            public void Play(Transform root,Stroke s)
            {
                // In the drummer's frame the heads are 1.165 m above the stage,
                // centred at (+/- .534, .624). Strike just inside the rim.
                float plate=Lerp(s.last.plate?1:0,s.next.plate?1:0,s.travel);
                float force=Lerp(s.last.power,s.next.power,s.travel);
                float variation=Lerp(Sin(s.last.tick*1.73f),Sin(s.next.tick*1.73f),s.travel);
                // Immediate wrist rebound, a low waiting position between
                // beats and a larger preparation for an accented downswing.
                // Keep contact visible when the streaming audio cursor moves
                // a whole mixer buffer between successive rendered frames.
                float rebound=1-Exp(-Max(0,s.since-.009f)*25);
                float windup=SmoothStep(0,1,1-s.until/.27f);
                float fall=Clamp01((s.until-.009f)/(.06f+.048f*s.next.power));
                fall*=1.32f-.32f*fall;
                float lift=rebound*fall*(.082f+.23f*s.last.power*Exp(-s.since*8)+.40f*s.next.power*windup);
                // Play doubles from the wrist. A full arm stroke cannot
                // fit between successive sixteenths on the same hand.
                lift*=s.since+s.until<.18f?.48f:1-.28f*plate;
                // Let the elbow drop between widely spaced ride notes, with
                // the stick clear of the inner edge before the wrist lowers.
                float relax=s.last.plate && s.next.plate && s.since+s.until>.36f?
                    SmoothStep(0,1,Min(s.since,s.until)/.19f):0;
                float y=1.165f+.400f*plate+lift-.23f*relax;
                // Pass inside the bronze on the way up or down. Avoid
                // dragging the stick through the plate during tom fills.
                float reach=SmoothStep(0,1,(plate-.54f)/.46f)*(1-relax);
                float x=Lerp(.436f+.018f*variation,.545f+.009f*variation,reach);
                float z=Lerp(.61f+.022f*variation,.334f,plate)-lift*.36f;
                float pitch=Clamp(Lerp(-.29f,.30f,plate)+lift*2.12f+.085f*relax,-.35f,.89f);
                var axis=new Vector3(sign*Lerp(.37f,.67f,plate),0,Lerp(.93f,.74f,plate)).normalized;
                var direction=root.TransformDirection(axis*Sqrt(1-pitch*pitch)+Vector3.up*pitch);
                var target=root.TransformPoint(sign*x,y,z)-direction*stick;

                // Two rigid links from shoulder to grip. Solve the elbow
                // outward and down, then pivot the stick about the fingers.
                var delta=target-upper.position;
                float distance=Clamp(delta.magnitude,Abs(a-b)+.001f,a+b-.001f);
                float along=(a*a-b*b+distance*distance)/(2*distance);
                var bend=root.TransformDirection(sign*(.54f+.14f*force),-1,-.4f);
                var plane=Vector3.ProjectOnPlane(bend,delta).normalized;
                var fore=delta.normalized*along+plane*Sqrt(Max(0,a*a-along*along));
                var wrist=delta.normalized*distance-fore;
                upper.rotation=Quaternion.FromToRotation(upper.up,fore)*upper.rotation;
                elbow.rotation=Quaternion.FromToRotation(elbow.up,wrist)*elbow.rotation;
                hand.rotation=Quaternion.FromToRotation(hand.up,wrist)*hand.rotation;
                grip.rotation=Quaternion.FromToRotation(tip.position-grip.position,direction)*grip.rotation;
            }
        }
    }
}
