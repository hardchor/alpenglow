using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static UnityEngine.Vector3;

namespace Alpenglow
{
    // Each vertex has a hinge and displacement. Downhill legs also have an edge pivot. A soft joint uses the projection
    // of a sleeve or trouser between its two attachment points. Rigid objects use
    // the same transform as the hand or foot that holds them.
    public sealed partial class CharacterImporter
    {
        readonly struct Link
        {
            public readonly Vector3 pivot,rotation,shift,from,gradient;
            public readonly int angleChannel,shiftChannel;
            public Link(int channel,Vector3 centre,Vector3 spin,Vector3 offset=default,int slide=-1)
            {
                pivot=centre; rotation=spin; shift=offset;
                angleChannel=channel; shiftChannel=slide<0?channel:slide;
                from=gradient=zero;
            }
            Link(Link motion,Vector3 a,Vector3 b)
            {
                this=motion; from=a;
                gradient=(b-a)/Max(.001f,(b-a).sqrMagnitude);
            }
            public Link Soft(Vector3 a,Vector3 b) => new(this,a,b);
            public float Weight(Vector3 point)
                => gradient==zero?1:SmoothStep(0,1,Dot(point-from,gradient));
        }

        // The source expert is already leaning left. Centre the shell once
        // at import so the same turn load works in both directions. The hands
        // and poles move with the torso, the cuffs stay with the boots.
        static void CentreExpert(Mesh mesh,Matrix4x4 local,Vector3[] verts,Part[] parts,Dictionary<string,Vector3> centres,Body body)
        {
            var shift=-right*centres["Wind shell"].x;
            var delta=local.inverse.MultiplyVector(shift);
            foreach(var part in body.parts)
                if(!part.group.StartsWith("Equipment",StringComparison.Ordinal)) centres[part.group]+=shift;
            for(int i=0;i<verts.Length;i++)
            {
                string group=parts[i]?.group;
                if(group==null || group.StartsWith("Equipment",StringComparison.Ordinal)) continue;
                float k=group.StartsWith("Trouser",StringComparison.Ordinal)?
                    SmoothStep(0,1,(local.MultiplyPoint3x4(verts[i]).y-.47f)/.48f):1;
                verts[i]+=delta*k;
            }
            mesh.vertices=verts;
            mesh.RecalculateBounds();
        }

        static void Bake(Mesh mesh,Matrix4x4 local,Vector3[] verts,Part[] parts,Body body)
        {
            var id=body.model.Split('_')[0];
            var back=local.inverse;
            var anchor=new Vector4[verts.Length];
            var spin=new Vector4[verts.Length];
            var offset=new Vector4[verts.Length];
            var flex=new Vector4[verts.Length];
            bool dancer=id.StartsWith("Dancer",StringComparison.Ordinal);
            bool chair=id=="SkierSeated" || id=="SnowboarderSeated";
            bool carve=id=="Skier" || id=="SkierExpert" || id=="SkierBeginner" || id=="Snowboarder" ||
                id=="SkierTuck" || id=="SnowboarderTuck" || id=="SkierGhost" || id=="SnowboarderGhost";
            bool board=id.StartsWith("Snowboarder",StringComparison.Ordinal);
            var blades=carve?new Vector4[verts.Length]:null;
            var centres=new Dictionary<string,Vector3>();
            foreach(var group in body.parts) centres[group.group]=group.Middle;
            if(id=="SkierExpert") CentreExpert(mesh,local,verts,parts,centres,body);
            if(id.EndsWith("Lunch",StringComparison.Ordinal))
            {
                // In the source the upright skis pass through the bench.
                // Park them behind it, within the 53 cm strip of decking.
                var behind=back.MultiplyVector(-forward*.66f);
                for(int i=0;i<verts.Length;i++)
                    if(parts[i]?.group=="Parked gear") verts[i]+=behind;
                mesh.vertices=verts;
                mesh.RecalculateBounds();
            }
            var bootFloors=new Dictionary<string,float>();
            if(dancer) foreach(var b in body.parts) bootFloors[b.group]=b.bounds[1];
            int moving=0;
            for(int i=0;i<verts.Length;i++)
            {
                if(parts[i]==null) continue;
                var point=local.MultiplyPoint3x4(verts[i]);
                var link=Pose(id,parts[i].group,point,centres);
                // Traverse uses gesture.z to lean over the bindings. Keep the
                // board and the two skis planted. Translate each upper vertex
                // between the standing pose and a bend around the same waist.
                string group=parts[i].group;
                bool bend=(id=="SkierTraverse" || id=="SnowboarderTraverse") &&
                    group!="Board" && !group.StartsWith("Equipment",StringComparison.Ordinal) &&
                    !group.StartsWith("Trouser",StringComparison.Ordinal);
                if(chair)
                {
                    // The seated mesh has its boots 55 cm ahead of the hip.
                    // Straighten the knees as the soles touch the ramp.
                    bool gear=group=="Board" || group.StartsWith("Equipment",StringComparison.Ordinal);
                    bool leg=group.StartsWith("Trouser",StringComparison.Ordinal);
                    float legWeight=gear?1:leg?SmoothStep(0,1,(point.z+.01f)/.5f)*SmoothStep(0,1,(.18f-point.y)/.26f):0;
                    var delta=back.MultiplyVector(new Vector3(0,-.17f*legWeight*(1-legWeight),-(id=="SkierSeated"?.55f:.63f)*legWeight));
                    flex[i]=new Vector4(delta.x,delta.y,delta.z,2);
                }
                else if(carve || dancer)
                {
                    // A second weight works before the hinge. Keep boots rigid,
                    // absorb pressure in the knees and move the torso as a unit.
                    bool boot=group.StartsWith("Equipment",StringComparison.Ordinal) || group=="Board" || group.StartsWith("Boot ",StringComparison.Ordinal);
                    bool leg=group.StartsWith("Trouser",StringComparison.Ordinal);
                    float bodyWeight=boot?0:leg?SmoothStep(0,1,(point.y-.38f)/.58f):1;
                    var motion=new Vector3(0,-(dancer?.068f:id.Contains("Tuck")?.056f:.131f)*bodyWeight,0);
                    if(leg) motion.z+=Sin(PI*bodyWeight)*.086f;
                    if(blades!=null && (leg || boot))
                    {
                        int side=group.EndsWith(" L",StringComparison.Ordinal)?1:-1;
                        var centre=back.MultiplyPoint3x4(SkiContact.Pivot(board?0:side,id=="SkierBeginner"));
                        float weight=boot?1:link.Weight(point);
                        blades[i]=new Vector4(centre.x,centre.y,centre.z,side*weight);
                    }
                    else if(dancer && (boot || leg))
                    {
                        // Two of the three poses start with a lifted heel.
                        // Let the trouser cuff follow it back onto the ground.
                        string foot=boot?group:group=="Trouser L"?"Boot 0":"Boot 1";
                        if(bootFloors.TryGetValue(foot,out float gap))
                            motion-=up*Max(0,gap)*(1-bodyWeight);
                    }
                    var delta=back.MultiplyVector(motion);
                    flex[i]=new Vector4(delta.x,delta.y,delta.z,2);
                }
                if(!bend && link.rotation==zero && link.shift==zero) continue;
                float k=link.Weight(point);
                if(k<=0) continue;
                var p=back.MultiplyPoint3x4(link.pivot);
                var axis=back.MultiplyVector(link.rotation).normalized*Sign(local.determinant);
                var d=back.MultiplyVector(link.shift)*k;
                anchor[i]=new Vector4(p.x,p.y,p.z,link.angleChannel);
                spin[i]=new Vector4(axis.x,axis.y,axis.z,k*link.rotation.magnitude*Deg2Rad);
                if(bend)
                {
                    var hip=new Vector3(0,.99f,0);
                    var end=point;
                    if(group=="Helmet and gaiter" || group=="Lens and seal" || group=="Balaclava")
                    {
                        var neck=centres["Collar and hood"];
                        end=neck+Quaternion.Euler(19,0,0)*(point-neck);
                    }
                    d=back.MultiplyVector(hip+Quaternion.Euler(30,0,0)*(end-hip)-point);
                }
                offset[i]=new Vector4(d.x,d.y,d.z,bend?2:link.shiftChannel);
                moving++;
            }
            if(moving==0) throw new InvalidDataException(body.model+" has no articulated parts");
            mesh.SetUVs(2,anchor);
            mesh.SetUVs(3,spin);
            mesh.SetUVs(4,offset);
            if(chair || dancer || carve) mesh.SetUVs(5,flex);
            if(blades!=null) mesh.SetUVs(6,blades);
            mesh.Optimize();
        }

        static Link Pose(string id,string part,Vector3 point,Dictionary<string,Vector3> at)
        {
            bool l=part.EndsWith(" L",StringComparison.Ordinal) || part.EndsWith(" 0",StringComparison.Ordinal);
            int hand=l?0:1;
            float side=l?1:-1;
            bool arm=part=="Sleeve L" || part=="Sleeve R";
            bool glove=part=="Mitten L" || part=="Mitten R";
            bool head=part=="Face" || part=="Knitted hat" || part=="Goggles";
            bool trouser=part=="Trouser L" || part=="Trouser R";
            bool equipment=part=="Equipment L" || part=="Equipment R";
            bool pole=part=="Pole L" || part=="Pole R";
            bool helmet=part=="Helmet and gaiter" || part=="Lens and seal";
            Link Arm(Link joint,Vector3 basePoint) => arm?joint.Soft(basePoint,at[l?"Mitten L":"Mitten R"]):joint;

            if(id=="Fox" || id=="FoxCub")
            {
                float s=id=="Fox"?1:.72f;
                if(part=="Brush") return new Link(2,new Vector3(0,.69f,-.37f)*s,up*24+right*9);
                bool front=part.StartsWith("Front",StringComparison.Ordinal);
                if(front || part.StartsWith("Hind",StringComparison.Ordinal))
                {
                    bool near=part.EndsWith("left",StringComparison.Ordinal);
                    var root=new Vector3(near?.08f:-.16f,front?.58f:.64f,front?.3f:-.26f)*s;
                    return new Link(near==front?0:1,root,right*35);
                }
                if(part!="Torso" && part!="Ruff") return new Link(3,new Vector3(0,.74f,.25f)*s,right*16);
                return default;
            }

            if(id.StartsWith("Regulars",StringComparison.Ordinal))
            {
                // Both glasses meet at the centre in the sculpted pose. Lower
                // them between toasts, keeping handles and mittens together.
                bool first=part.StartsWith("Left ",StringComparison.Ordinal) || part=="Stein -1";
                string label=first?"Left ":"Right ";
                string suffix=first?" R":" L";
                float s=first?1:-1;
                if(part==label+"Sleeve"+suffix || part==label+"Mitten"+suffix || part.StartsWith("Stein",StringComparison.Ordinal))
                {
                    var elbow=new Vector3(s*.52f,1.19f,.15f);
                    var wrist=at[label+"Mitten"+suffix];
                    var joint=new Link(0,wrist,forward*(s*12),new Vector3(s*.26f,-.44f,.13f));
                    return part==label+"Sleeve"+suffix?joint.Soft(elbow,wrist):joint;
                }
                if(part==label+"Face" || part==label+"Goggles" || part==label+"Knitted hat")
                    return new Link(1,at[label+"Face"],up*(-s*14));
                return default;
            }

            if(id.EndsWith("Lunch",StringComparison.Ordinal))
            {
                if(part=="Parked gear") return new Link(2,zero,zero,-up);
                if(head) return new Link(0,new Vector3(0,.68f,.055f),right*7);
                if(part=="Cocoa" || !l && (arm || glove))
                {
                    // Match the near rim to the lips after the seven-degree nod.
                    // Ski Day uses a taller seated head than the crowd.
                    var mug=new Link(0,new Vector3(-.12f,.55f,.51f),-right*21+forward*7,
                        id=="DayLunch"?new Vector3(.113f,.254f,-.157f):new Vector3(.089f,.164f,-.157f));
                    return Arm(mug,new Vector3(-.35f,.36f,.16f));
                }
                if(l && (arm || glove)) return Arm(new Link(1,zero,zero,up*.031f),new Vector3(.35f,.36f,.16f));
                return default;
            }

            if(id=="Villager" || id=="VillageChild")
            {
                bool child=id=="VillageChild";
                float s=child?.77f:1;
                var facing=Quaternion.Euler(0,child?83.5f:77,0);
                if(head) return new Link(3,at["Face"],up*12);
                if(arm || glove)
                    return new Link(0,facing*new Vector3(side*.4f,1.62f,0)*s,facing*right*(side*18));
                if(trouser || part.StartsWith("Snow boot",StringComparison.Ordinal))
                    return new Link(0,facing*new Vector3(side*.2f,.9f,0)*s,facing*right*(-side*16),up*(.097f*s),l?1:2);
                return default;
            }

            if(id.StartsWith("RaceSpectator",StringComparison.Ordinal))
            {
                if(head) return new Link(2,at["Face"],up*16);
                if(arm || glove || part=="Flagstaff" || part=="Woven flag")
                {
                    var p=at["Wind shell"]+new Vector3(.21f*side,.28f,0);
                    return new Link(hand,p,forward*(side*19));
                }
                return default;
            }

            if(id.StartsWith("Dancer",StringComparison.Ordinal))
            {
                if(part.StartsWith("Boot ",StringComparison.Ordinal)) return default;
                float sway=id=="Dancer2"?-.111f:.126f;
                var hip=new Vector3(sway,0,.016f);
                if(trouser) return new Link(2,zero,zero,hip).Soft(up*.26f,up*.92f);
                if(arm || glove)
                    return new Link(hand,at["Wind shell"]+new Vector3(side*.19f,.32f,0),forward*(side*18)+right*10,hip,2);
                return head?new Link(3,at["Face"],right*8+up*5,hip,2):new Link(2,zero,zero,hip);
            }
            if(head) return new Link(3,at["Face"],right*9+up*6);
            if(id=="Drummer")
            {
                if(part!="Drum sticks" && !arm && !glove) return default;
                bool first=part=="Drum sticks"?point.x>0:l;
                var elbow=first?new Vector3(.60f,1.25f,.12f):new Vector3(-.51f,1.25f,.17f);
                var hit=new Link(first?0:1,elbow,right*(first?43:53));
                return Arm(hit,elbow);
            }
            if(id=="Guitarist")
            {
                if(!arm && !glove) return default;
                if(l) return Arm(new Link(0,new Vector3(.15f,1.07f,.30f),forward*21),new Vector3(.15f,1.07f,.30f));
                return Arm(new Link(1,zero,zero,new Vector3(-.153f,.08f,-.013f)),new Vector3(-.75f,1.18f,.19f));
            }
            if(id=="Singer" && (arm || glove))
                return l?new Link(0,new Vector3(.23f,1.32f,-.04f),forward*43-right*24):
                    new Link(1,new Vector3(-.23f,1.32f,-.04f),up*7);

            if(id.EndsWith("Fallen",StringComparison.Ordinal))
                return helmet?new Link(3,at["Helmet and gaiter"],up*12,up*.054f):default;
            if(helmet && id=="SkierBeginner") return new Link(2,at["Helmet and gaiter"],up*13);
            if(helmet)
                return new Link(3,at["Helmet and gaiter"],up*(id.EndsWith("Seated",StringComparison.Ordinal)?29:16));
            if(id.EndsWith("Seated",StringComparison.Ordinal))
            {
                bool board=id=="SnowboarderSeated";
                if(equipment || trouser || part=="Board")
                {
                    var leg=new Link(board?0:hand,new Vector3(0,-.045f,.44f),right*(board?6:9));
                    return trouser?leg.Soft(new Vector3(0,0,.25f),new Vector3(0,-.3f,.53f)):leg;
                }
                return default;
            }
            if(id.EndsWith("Carry",StringComparison.Ordinal))
            {
                if(equipment || trouser)
                    return new Link(0,new Vector3(.145f*side,1.05f,0),right*(-side*15),up*.108f,l?1:2);
                if(!l && (arm || glove)) return new Link(0,new Vector3(-.26f,1.9f,.09f),-right*22);
                return default;
            }
            if(id.EndsWith("Queue",StringComparison.Ordinal) || id.EndsWith("Goggles",StringComparison.Ordinal) ||
               id.EndsWith("Wave",StringComparison.Ordinal))
            {
                if(l || !arm && !glove) return default;
                if(id.EndsWith("Wave",StringComparison.Ordinal))
                    return Arm(new Link(1,new Vector3(-.4f,2.25f,.35f),forward*17,PlatformHand.Wave,0),new Vector3(-.3f,1.94f,0));
                if(id.EndsWith("Goggles",StringComparison.Ordinal))
                    return Arm(new Link(0,zero,zero,PlatformHand.Goggles),new Vector3(-.4f,2,.17f));
                return Arm(new Link(0,zero,zero,(PlatformHand.Goggles+PlatformHand.Wave)*.5f),new Vector3(-.26f,1.9f,.09f));
            }

            // Undo torso roll at the feet. The edge hinge rolls each ski
            // or the shared snowboard in the local snow frame.
            if(trouser || equipment || part=="Board")
            {
                if(id=="SnowboarderTraverse" && l)
                {
                    var push=new Link(0,new Vector3(.19f,1,-.2f),right*24,up*.097f,1);
                    return trouser?push.Soft(new Vector3(.1f,1,0),new Vector3(.19f,.28f,-.2f)):push;
                }
                if(id.EndsWith("Traverse",StringComparison.Ordinal)) return default;
                var level=new Link(2,zero,forward*SkiContact.Lean);
                return trouser?level.Soft(up*1.12f,up*.47f):level;
            }
            if(arm || glove || pole)
            {
                var shoulder=at["Wind shell"]+new Vector3(side*.23f,.27f,0);
                if(id.StartsWith("Snowboarder",StringComparison.Ordinal))
                    return new Link(hand,shoulder,right*(side*22));
                var push=new Link(hand,shoulder,right*(id=="SkierTuck"?5:22));
                return Arm(push,shoulder);
            }
            return default;
        }
    }
}
