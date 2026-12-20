// Runtime. One player per generated prefab. Sample from the actual audio playhead.
using System;
using UnityEngine;

namespace Alpenglow
{
    public sealed class AlpenglowStage
    {
        public enum Role { Vocal, Drums, Guitar, Regular, Guest, Keytar }
        static readonly string[] Sections = { "Verse", "Chorus", "Break" };
        static readonly string[] Charts = { "0102011202110102", "0012101120101220", "0210201201011210", "0201102012101102", "0010102102111020" };
        static readonly double[] First = { .5,0,0,0,0 };
        static readonly double[] End = { 60,59.1,64,61.9,60.6 };
        readonly Animator animator;
        readonly Role role;
        readonly DrumPerformance drums;
        readonly int slot;
        readonly Transform[] bones;
        readonly Vector3[] positions;
        readonly Quaternion[] rotations;
        float fade = 1;
        int state;
        public string Current { get; private set; }

        public AlpenglowStage(Animator animator, Role role, int slot = 0)
        {
            this.animator = animator;
            this.role = role;
            if (role == Role.Drums) drums = new DrumPerformance(animator);
            this.slot = slot;
            animator.speed = 0;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bones = animator.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
            positions = new Vector3[bones.Length];
            rotations = new Quaternion[bones.Length];
            Play("Rest", 0, 0);
        }

        static int Wrap(int n, int count) => ((n % count) + count) % count;

        public void Sample(bool playing, bool paused, double seconds, float bpm, int song,
            float time, float toast, float deltaSeconds = 0)
        {
            if (paused) return;
            int pair = slot / 2;
            if (role == Role.Regular && toast > 0 &&
                Wrap(Mathf.FloorToInt(time * 2.05f / (2 * Mathf.PI) + .5f), 3) == pair)
            {
                Play("Toast", Mathf.Clamp01(toast), deltaSeconds);
                return;
            }
            bool house = song >= 0 && song < Charts.Length;
            bool live = (!house || seconds >= First[song] && seconds < End[song]) && playing && double.IsFinite(seconds) && seconds >= 0 && float.IsFinite(bpm) && bpm > 0;
            bool people = role == Role.Regular || role == Role.Guest;
            if (!live && !people)
            {
                Play("Rest", 0, 0);
                return;
            }
            double beat = live ? seconds * bpm / 60 : 0;
            int phrase = (int)Math.Floor(beat / 8);
            if (people && (!live || role == Role.Regular && Wrap(phrase + pair + song, 3) != 0))
            {
                double u = time / (4.6 + .32 * (pair % 3)) + .37 * pair;
                int cycle = (int)Math.Floor(u);
                bool sip = role == Role.Regular && Wrap(cycle + slot * 2, 5) == 3;
                Play(sip ? "Sip" : Wrap(cycle + slot, 2) != 0 ? "Listen" : "Talk",
                    (float)(u - cycle), deltaSeconds);
                return;
            }
            int style = people ? slot : 0;
            string section = Sections[Charts[house ? song : 0][Wrap(phrase + style, 16)] - '0'];
            Play(section, (float)((beat + .093 * (style % 5)) % 8 / 8), deltaSeconds);
            drums?.Pose((float)beat, song);
        }

        internal void Floor(float beat,int song,float dt)
        {
            string chart=Charts[song>=0 && song<Charts.Length?song:0];
            int phrase=Mathf.FloorToInt(beat/8);
            Play(Sections[chart[Wrap(phrase+slot,chart.Length)]-'0'],Mathf.Repeat(beat,8)/8,dt);
        }

        // Add to the imported rest angle. Keep the previous transform on pause.
        // Unity reverses X. Ball yaw therefore has the opposite sign to Web.
        public float RigDegrees(string part, float beat)
        {
            if (Current == "Rest" || !float.IsFinite(beat) || beat < 0) return 0;
            // Cymbal labels use stage left and right in the original Web frame.
            if (part == "Cymbal_L") return drums?.RightPlate ?? 0;
            if (part == "Cymbal_R") return drums?.LeftPlate ?? 0;
            if (part == "MirrorBall") return (float)(-360 * (beat % 16) / 16);
            if (part.StartsWith("Spot_", StringComparison.Ordinal))
                return (float)(12 * Math.Sin(Math.PI * beat / 4 + (part[^1] - '1') * .8));
            return 0;
        }

        void Play(string key, float phase, float delta)
        {
            if (key != Current)
            {
                fade = drums == null && Current != null && key != "Rest" && key != "Toast" && delta > 0 ? 0 : 1;
                if (fade == 0)
                    for (int i=0; i<bones.Length; i++)
                    {
                        positions[i] = bones[i].localPosition;
                        rotations[i] = bones[i].localRotation;
                    }
                Current = key;
                state = Animator.StringToHash("Base Layer." + key);
            }
            animator.Play(state, 0, phase);
            animator.Update(0);
            if (fade >= 1) return;
            fade = Mathf.Min(1, fade + Mathf.Max(0, delta) / .13f);
            float w = Mathf.SmoothStep(0, 1, fade);
            for (int i=0; i<bones.Length; i++)
            {
                var t = bones[i];
                t.localPosition = Vector3.Lerp(positions[i], t.localPosition, w);
                t.localRotation = Quaternion.Slerp(rotations[i], t.localRotation, w);
            }
        }
    }
}
