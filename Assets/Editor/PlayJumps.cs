using System.Collections;
using System.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        // Hold the clip, speed and heading still. Only the snow profile changes.
        IEnumerable BumpChecks(bool board)
        {
            var p=OnSlope(board);
            var snow=g.Game.snow;
            var patch=snow.Cells.Where(c=>(c.p-p.pos).sqrMagnitude<9).ToArray();
            foreach(var cell in patch) cell.rough=0;
            yield return wait;
            var root=g.RiderRoot(p);
            var bones=root.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(b=>b.name);
            Vector3 Joint(string name)=>root.InverseTransformPoint(bones[name].position);
            float Knee(string side)=>Vector3.Angle(Joint("Shin"+side)-Joint("Thigh"+side),Joint("Foot"+side)-Joint("Shin"+side));
            float knee=(Knee("_L")+Knee("_R"))*.5f;
            var hip=Joint("Hips");
            float head=bones["Head"].position.y;
            foreach(var cell in patch)
            {
                cell.rough=1;
                cell.crest=Max(0,.5f-.16f*(cell.p-p.pos).sqrMagnitude);
            }
            yield return null; yield return null;
            var loaded=Joint("Hips");
            float flex=(Knee("_L")+Knee("_R"))*.5f-knee;
            float drop=hip.y-loaded.y;
            float headRise=bones["Head"].position.y-head;
            Record($"Bump {p.Gear} hip drop {drop:F3} m, knee flex {flex:F1} degrees, head rise {headRise:F3} m");
            Check(drop>.1f && flex>12 && headRise<snow.RiseAt(p.pos)-.05f,"legs absorb the crest");
            Check(Abs(Lowest(root,snow,0))<.055f && !p.jump.flying,"grounded across bump");
            yield return null;
            Check(Vector3.Distance(loaded,Joint("Hips"))<.001f,"paused flex holds");
            foreach(var cell in patch) cell.rough=0;
            yield return null; yield return null;
            Check(Vector3.Distance(hip,Joint("Hips"))<.001f,"extend again on smooth snow");
        }

        // Freeze the line, camera, clip time and clearance so differences
        // between poses come from the reaction rather than the terrain.
        IEnumerable JumpChecks()
        {
            foreach(bool board in new[]{false,true})
            {
                foreach(var frame in BumpChecks(board)) yield return frame;
                var p=OnSlope(board);
                var snow=g.Game.snow;
                Chase(board?69:155,10,4.6f);
                yield return wait;
                var forward=p.heading;
                foreach(int side in new[]{-1,1})
                foreach(int tuck in new[]{0,1})
                {
                    p.tuck=tuck;
                    p.heading=(forward+Valley.Right(forward)*side*.85f).normalized;
                    var right=Valley.Right(p.heading);
                    float grade=(snow.Top(p.pos+right*.29f)-snow.Top(p.pos-right*.29f))/.58f;
                    yield return null; yield return null;
                    var root=g.RiderRoot(p);
                    var bones=root.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(b=>b.name);
                    string anchor=board?"Binding":"SkiContact";
                    var span=bones[anchor+"_R"].position-bones[anchor+"_L"].position;
                    Record($"Bank {p.Gear} tuck {tuck} {grade:F3}, root roll {root.right.y:F3}, {anchor} rise {span.y:F3}");
                    Check(Abs(grade)>.025f && Abs(root.right.y)<Abs(grade)*.2f,"balance across fall line");
                    if(!board) Check(span.y*grade*Vector3.Dot(span,Valley.Flat(right))>0,"uphill ski higher");
                    Check(Abs(Lowest(root,snow,0))<.055f,"pressure edge in the snow");
                }
                p.heading=forward;
                for(int fit=0;fit<4;fit++)
                {
                    p.profile=Profile(fit);
                    yield return null; yield return null;
                    var root=g.RiderRoot(p);
                    var bones=root.GetComponentInChildren<SkinnedMeshRenderer>().bones.ToDictionary(b=>b.name);
                    Vector3 Local(string name)=>root.InverseTransformPoint(bones[name].position);
                    float Hands()=>(Local("Hand_L").y+Local("Hand_R").y)*.5f;
                    foreach(int tuck in new[]{0,1})
                    {
                        p.tuck=tuck;
                        float previous=0;
                        for(int skill=0;skill<3;skill++)
                        {
                            p.skill=skill;
                            p.jump=default;
                            yield return null; yield return null;
                            float rest=Hands(),hip=Local("Hips").y;
                            var air=new Jump{flying=true,seconds=.32f,height=snow.Top(p.pos)+.16f,peak=.16f};
                            p.jump=air;
                            yield return null; yield return null;
                            float small=Hands()-rest;
                            air.peak=.8f; air.height+=.64f; air.seconds=.18f;
                            p.jump=air;
                            yield return null; yield return null;
                            var early=Local("Hand_L");
                            air.seconds=.32f;
                            p.jump=air;
                            yield return null; yield return null;
                            var left=Local("Hand_L");
                            float big=Hands()-rest;
                            air.seconds=.48f;
                            p.jump=air;
                            yield return null; yield return null;
                            var late=Local("Hand_L");
                            float sweep=Vector3.Distance(early,late);
                            Record($"{g.RiderId(p)} {p.Ability} tuck {tuck} hand rise {small:F3} / {big:F3} m, sweep {sweep:F3} m");
                            Check(small>.005f && big>small+.03f,"hands rise with jump size");
                            Check(sweep>.06f && (skill==0 || Abs(previous-big)>.012f),"sweep and skill change");
                            previous=big;
                            foreach(string suffix in new[]{"_L","_R"})
                                Check(board?Vector3.Distance(Local("Binding"+suffix),Local("Sole"+suffix))<.001f:
                                    Vector3.Distance(Local("Pole"+suffix),Local("Grip"+suffix))<.001f,"kit stays attached");
                            air.seconds=.32f; p.jump=air;
                            yield return null; yield return null;
                            Check(Vector3.Distance(left,Local("Hand_L"))<.001f,"same jump time restores hand");
                            if(fit==0 && tuck==0)
                            {
                                Check(Lowest(root,snow,0)>.22f,"equipment clears crest");
                                g.Root.style.display=UnityEngine.UIElements.DisplayStyle.None;
                                yield return null;
                                Picture("jump-"+p.Gear+"-"+p.Ability);
                                yield return null;
                                g.Root.style.display=UnityEngine.UIElements.DisplayStyle.Flex;
                            }
                            air.flying=false; air.landing=.5f; p.jump=air;
                            yield return null; yield return null;
                            Check(hip-Local("Hips").y>.1f && Abs(Lowest(root,snow,0))<.06f,"absorb landing on snow");
                        }
                    }
                }
            }
        }
    }
}
