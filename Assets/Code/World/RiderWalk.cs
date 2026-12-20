using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Pose the same Alpine-1 body and equipment on foot. All distances are
    // relative to this prefab's leg length, boot soles and hand grips.
    internal sealed class RiderWalk
    {
        readonly Transform root,hips,spine,chest,neck,head,gear,deck;
        readonly Side left,right;
        readonly float size,leg,tail;
        readonly Transform[] joints;
        readonly Quaternion[] dance;
        static readonly Quaternion down=Quaternion.Euler(0,180,180);

        sealed class Side
        {
            public readonly Transform thigh,shin,foot,sole,arm,elbow,hand,grip,ski,pole,tip;
            public readonly float sign;
            public Side(Dictionary<string,Transform> nodes,string suffix,float sign)
            {
                this.sign=sign;
                thigh=nodes["Thigh"+suffix]; shin=nodes["Shin"+suffix];
                foot=nodes["Foot"+suffix]; sole=nodes["Sole"+suffix];
                arm=nodes["UpperArm"+suffix]; elbow=nodes["Forearm"+suffix];
                hand=nodes["Hand"+suffix]; grip=nodes["Grip"+suffix];
                ski=nodes["Ski"+suffix]; pole=nodes["Pole"+suffix];
                nodes.TryGetValue("PoleTip"+suffix,out tip);
            }
        }

        public RiderWalk(Dictionary<string,Transform> nodes,Transform root,bool board)
        {
            this.root=root;
            hips=nodes["Hips"]; spine=nodes["Spine"]; chest=nodes["Chest"];
            neck=nodes["Neck"]; head=nodes["Head"]; gear=nodes["Gear"];
            deck=board?nodes["Board"]:null;
            left=new Side(nodes,"_L",-1);
            right=new Side(nodes,"_R",1);
            size=spine.localPosition.y/.151f;
            leg=left.shin.localPosition.y+left.foot.localPosition.y;
            tail=board?nodes["BoardNose"].localPosition.y:nodes["SkiTip_L"].localPosition.y-.14f*size;
            joints=new[]{hips,spine,chest,neck,head,left.arm,left.elbow,left.hand,right.arm,right.elbow,right.hand,
                left.thigh,left.shin,left.foot,right.thigh,right.shin,right.foot};
            dance=new Quaternion[joints.Length];
        }

        // All limb bones run along local Y. Solve the knee or elbow in the
        // bend plane, keeping both segment lengths even at full extension.
        void Reach(Transform upper,Transform lower,float endLength,Vector3 target,Vector3 bend,bool keepTwist=false)
        {
            var delta=target-upper.position;
            float a=lower.localPosition.y;
            float d=Clamp(delta.magnitude,Abs(a-endLength)+.001f,a+endLength-.001f);
            float along=(a*a-endLength*endLength+d*d)/(2*d);
            var axis=delta.normalized;
            var across=Vector3.ProjectOnPlane(bend,axis).normalized;
            var first=axis*along+across*Sqrt(Max(0,a*a-along*along));
            if(keepTwist)
            {
                upper.rotation=Quaternion.FromToRotation(upper.up,first)*upper.rotation;
                lower.rotation=Quaternion.FromToRotation(lower.up,axis*d-first)*lower.rotation;
                return;
            }
            var basis=root.rotation*down;
            upper.rotation=Quaternion.FromToRotation(-root.up,first)*basis;
            lower.rotation=Quaternion.FromToRotation(-root.up,axis*d-first)*basis;
        }

        // Blend from the sampled clip, preserving both segment lengths.
        void Aim(Transform start,Transform end,Vector3 direction,float weight)
        {
            var turn=Quaternion.FromToRotation(end.position-start.position,root.rotation*direction);
            start.rotation=Quaternion.Slerp(Quaternion.identity,turn,weight)*start.rotation;
        }

        public Vector3 LeftSole => left.sole.position;
        public Vector3 RightSole => right.sole.position;

        public void Tow(Valley terrain,Route cable,int seat,float metres,float towSize)
        {
            float pull=AlpineWorld.TowWeight(cable,metres);
            var arm=seat==0?right:left;
            if(pull<=0) return;
            var grip=cable.Rope(metres,out var heading);
            var pose=AlpineWorld.TowPose(terrain,cable,metres,grip,towSize);
            var hand=(Vector3)pose+Quaternion.Euler(pose.w,0,0)*Vector3.down*(seat==0?.484f:.59f);
            var target=grip+Quaternion.LookRotation(Valley.Flat(heading))*hand;
            var hint=root.right*arm.sign-root.up;
            Reach(arm.arm,arm.elbow,arm.hand.localPosition.y+arm.grip.localPosition.y,
                Vector3.Lerp(arm.grip.position,target,pull),hint,true);
        }

        // Glance along the line between pushes, then down at the bindings.
        public void Wait(float clock,float skate,float check)
        {
            float still=1-skate;
            float glance=Sin(clock*.93f)*SmoothStep(0,1,(Sin(clock*1.71f)+.36f)*.9f)*(1-check);
            chest.rotation=Quaternion.AngleAxis(5*glance*still,root.up)*chest.rotation;
            neck.rotation=Quaternion.AngleAxis(16*glance*still,root.up)*
                Quaternion.AngleAxis((23*check+2*Sin(clock*2.35f))*still,root.right)*neck.rotation;
        }

        float compression;
        public void Balance(Visitor p,Jump jump,Snowpack snow,float blend,float elapsed,Vector2 skiOffsets,float tuckWeight)
        {
            // Sample the mound along the running surface. The nose starts to
            // rise before the feet reach the crest. In flight, sample the lip
            // we left so the next mound cannot move the legs through the air.
            var dir=AlpineWorld.Direction(p,blend);
            var at=AlpineWorld.Pos(p,blend);
            if(jump.flying) at-=dir*(p.speed*jump.seconds);
            float front=snow.RiseAt(at+dir*.87f),back=snow.RiseAt(at-dir*.87f);
            float rise=(front+2*snow.RiseAt(at)+back)*.25f;
            if(elapsed<0) compression=0;
            // Carry the hips inside a loaded turn while the ski/board contacts
            // stay planted. The same leg solve absorbs bumps and the inside knee.
            float carve=0;
            if(!jump.flying && (p.technique!=null || p.skill>0))
            {
                float bank=p.previous?Lerp(p.lastBank,p.bank,blend):p.bank;
                carve=Sign(bank)*SmoothStep(0,1,Abs(bank))*SmoothStep(0,1,p.speed/10)*(1-p.braking);
                if(p.technique==null) carve*=p.skill==1?.34f:.65f;
            }
            float skid=jump.flying?0:p.skid*SmoothStep(0,1,p.speed/4);
            if(skid==0 && tuckWeight==0 && carve==0 && rise<=0 && compression<.001f && !jump.flying && jump.landing<=0) return;
            var pose=new JumpReaction(p,jump);
            float load=SmoothStep(0,1,p.speed/5)*(1-.4f*p.tuck)*(1-p.push);
            float travel=Min(.205f,rise*.39f)*load;
            float pitch=Clamp(Atan2(front-back,1.74f)*Rad2Deg,-17,17)*load;
            if(jump.flying)
            {
                float release=SmoothStep(0,1,jump.seconds/.21f);
                travel=Lerp(travel,.075f*SmoothStep(0,1,(jump.peak-.18f)/.48f),release);
                pitch=0;
            }
            // Smooth the load across snow cells and touchdown. Pausing must
            // freeze the legs, even while the camera moves.
            float target=Max(pose.compression,travel+Abs(carve)*.072f+.088f*skid);
            compression=elapsed<0?target:Lerp(compression,target,1-Exp(-elapsed*24));
            if(compression>0 || tuckWeight>0)
            {
                var bootA=left.foot.rotation;
                var bootB=right.foot.rotation;
                var bendA=left.shin.position-(left.thigh.position+left.foot.position)*.5f;
                var bendB=right.shin.position-(right.thigh.position+right.foot.position)*.5f;
                var a=left.foot.position+Vector3.up*skiOffsets.x;
                var b=right.foot.position+Vector3.up*skiOffsets.y;
                // Counter the rapid pitch of the gear, keeping the head quiet.
                // On a board this lowers the leading hip first, then the rear.
                var axis=root.right;
                var hinge=deck?axis*.48f-root.forward*.877f:axis;
                float fold=compression*43;
                if(tuckWeight>0)
                {
                    // Hinge over the thighs on skis. Sit toward the heel edge
                    // on a board, keeping weight between the two bindings.
                    var sink=deck?root.forward*.09f-axis*.075f-root.up*.13f:
                        -root.forward*.04f-root.up*.10f;
                    hips.position+=sink*(size*tuckWeight);
                    var lean=Quaternion.AngleAxis((deck?23:30)*tuckWeight,hinge);
                    hips.rotation=lean*hips.rotation;
                    neck.rotation=Quaternion.Inverse(lean)*neck.rotation;
                    TuckArm(left);
                    TuckArm(right);
                }
                if(skid>0)
                {
                    hips.position-=root.forward*(size*.108f*skid);
                    spine.rotation=Quaternion.AngleAxis(-9*skid,root.right)*spine.rotation;
                }
                if(carve!=0)
                {
                    hips.position+=root.right*(size*carve*(deck?.086f:.117f));
                    spine.rotation=Quaternion.AngleAxis(-carve*(deck?6:8),root.forward)*spine.rotation;
                    neck.rotation=Quaternion.AngleAxis(carve*4,root.forward)*neck.rotation;
                }
                hips.position+=size*(root.forward*(pitch*.005f)-(root.up+Vector3.Cross(hinge,root.up)*.24f)*compression);
                hips.rotation=Quaternion.AngleAxis(pitch*.68f,axis)*hips.rotation;
                spine.rotation=Quaternion.AngleAxis(pitch*.19f,axis)*Quaternion.AngleAxis(fold,hinge)*spine.rotation;
                neck.rotation=Quaternion.AngleAxis(-fold*.8f,hinge)*neck.rotation;
                Flex(left,a,bendA,bootA);
                Flex(right,b,bendB,bootB);
            }
            if(pose.weight<=0) return;
            chest.rotation=Quaternion.AngleAxis(pose.twist,root.up)*chest.rotation;
            Arm(left);
            Arm(right);

            void Flex(Side side,Vector3 foot,Vector3 bend,Quaternion boot)
            {
                Reach(side.thigh,side.shin,side.foot.localPosition.y,foot,bend,keepTwist:true);
                side.foot.rotation=boot;
            }

            void TuckArm(Side side)
            {
                if(!deck)
                {
                    Aim(side.elbow,side.hand,new Vector3(-side.sign*.35f,.48f,1),tuckWeight);
                    return;
                }
                Aim(side.arm,side.elbow,new Vector3(-.25f,-1,-side.sign*.65f),tuckWeight);
                Aim(side.elbow,side.hand,new Vector3(.8f,-.5f,-side.sign*.38f),tuckWeight);
            }

            void Arm(Side side)
            {
                float sign=side.sign;
                var (lift,sweep)=pose.Arm(sign);
                // A regular boarder's left shoulder leads along the board.
                Vector3 outwards=deck?new Vector3(.48f*sign,0,-.877f*sign):Vector3.right*sign;
                Vector3 forward=deck?new Vector3(.877f,0,.48f):Vector3.forward;
                // In a tuck the hands already sit high in front of the face.
                float tuck=.28f*p.tuck;
                Aim(side.arm,side.elbow,outwards+forward*(-.23f+.58f*sweep)+Vector3.up*(tuck-.19f+.62f*lift),pose.weight);
                Aim(side.elbow,side.hand,outwards*.65f+forward*(.65f+.52f*sweep)+Vector3.up*(tuck+.24f+.85f*lift),pose.weight);
                if(!deck) Aim(side.pole,side.tip,new Vector3(sign*.16f,-.5f,-1),pose.weight);
            }
        }

        float cycle,previousMetres,pace;
        // A full cycle is two steps. Integrate changes of pace instead of
        // rescaling the entire journey when a guest slows at a corner.
        float Advance(Visitor p,float blend,float elapsed)
        {
            float metres=AlpineWorld.WalkMetres(p,blend);
            float speed=Min(3.6f,p.speed);
            float delta=metres-previousMetres;
            previousMetres=metres;
            bool reset=elapsed<0 || elapsed>.35f || delta<-.001f || delta>1.5f;
            pace=reset?speed:MoveTowards(pace,speed,elapsed*13);
            float length=leg*Clamp(.69f+.65f*pace/size,.72f,1.94f);
            length*=SmoothStep(0,1,pace/(.81f*size));
            float period=Max(.23f*leg,length);
            cycle=Repeat(reset?metres/period+(p.id%23)*.137f:cycle+delta/period,1);
            return length;
        }

        // Roll a rigid boot around its heel on arrival, then the toe on
        // departure. In between, the sole stays fixed in the world. The
        // swing joins the stance at the same velocity at both ends.
        Vector3 Foot(Side side,float length,float weight,float hurry,Valley crossing,out Quaternion boot)
        {
            float t=Repeat(cycle+(side==left?.5f:0),1);
            float stance=Lerp(.60f,.50f,hurry);
            float swing=Clamp01((t-stance)/(1-stance));
            float forward=length*(stance*.5f-t+SmoothStep(0,1,swing));
            float lift=Sin(PI*swing);
            float toe=SmoothStep(0,1,(t-stance+.13f)/.21f)*(1-SmoothStep(0,1,(swing-.22f)/.50f));
            float heel=1-SmoothStep(0,1,t/.12f)+SmoothStep(0,1,(swing-.70f)/.30f);
            float pitch=((deck?24:17)*toe-11*heel)*weight;
            float pivot=Sign(pitch)*.149f*size;
            float roll=pitch*Deg2Rad;
            float y=pivot*Sin(roll)+leg*lift*lift*(.073f+.047f*hurry)*weight;
            float x=side.thigh.localPosition.x+side.sign*size*.024f*lift*weight;
            var yaw=Quaternion.Euler(0,side.sign*5,0);
            var sole=new Vector3(x,y,forward)+yaw*Vector3.forward*(pivot*(1-Cos(roll)));
            var at=root.TransformPoint(sole);
            var facing=root.rotation*yaw;
            if(crossing!=null)
            {
                // A step can span the flat deck and the ramp. Fit the boot
                // between heel and toe without pitching the entire rider.
                var mid=new Vector2(at.x,at.z);
                var axis=facing*Vector3.forward;
                var half=new Vector2(axis.x,axis.z)*(.149f*size);
                float heelY=AlpineWorld.FootCrossing(crossing,mid-half);
                float toeY=AlpineWorld.FootCrossing(crossing,mid+half);
                at.y=Max(AlpineWorld.FootCrossing(crossing,mid),.5f*(heelY+toeY))+y;
                pitch+=Atan2(heelY-toeY,.298f*size)*Rad2Deg;
            }
            boot=facing*Quaternion.Euler(pitch,0,0)*Quaternion.Inverse(side.sole.localRotation);
            return at-boot*side.sole.localPosition;
        }

        // Lower the pelvis before a long step would pull a boot off the floor.
        float Excess(Side side,Vector3 ankle)
        {
            var gap=side.thigh.position-ankle;
            float h=Vector3.Dot(gap,root.up);
            return h-Sqrt(Max(0,(leg-.004f)*(leg-.004f)-gap.sqrMagnitude+h*h));
        }

        void Step(Side side,Vector3 ankle,Quaternion boot,float armSwing,float dock,float hold)
        {
            Reach(side.thigh,side.shin,side.foot.localPosition.y,ankle,root.forward+root.right*(side.sign*.085f));
            side.foot.rotation=boot;

            var palm=new Vector3(.316f*side.sign,-.583f+.071f*Max(0,armSwing),.06f+.253f*armSwing);
            if(hold>0 && (side==right || !deck))
            {
                var grip=new Vector3(.374f*side.sign,(side==right && deck?-.46f:-.31f)+.024f*armSwing,
                    (deck?.125f:.235f)+(deck?.065f:.052f)*armSwing);
                var rackGrip=new Vector3(side==right?.19f:.07f,-.21f,.47f);
                palm=Vector3.Lerp(palm,Vector3.Lerp(grip,rackGrip,dock),hold);
            }
            var target=neck.position+root.rotation*(palm*size);
            Reach(side.arm,side.elbow,side.hand.localPosition.y+side.grip.localPosition.y,target,
                -root.forward+root.right*(side.sign*.34f));
            side.hand.rotation=side.elbow.rotation;
        }

        // The clip hides Gear. Keep these same skis, poles and board at a
        // world-space slot even while the rider moves or changes detail.
        void Equipment(Season g,Visitor p,float dock,float swing=0)
        {
            gear.localScale=Vector3.one;
            var grip=right.grip.position;
            var anchor=dock>0?g.Rack(p.party,p.seat):grip;
            var rack=dock>0?Quaternion.Euler(3,g.clubs[p.party].yaw+180,0):root.rotation;
            var resting=anchor+rack*Vector3.up*tail;
            if(deck)
            {
                var flat=root.rotation*Quaternion.Euler(-8+4*swing,2*swing,-90)*Quaternion.Euler(-90,180,0);
                var centre=Vector3.Lerp(grip-root.up*(.135f*size),resting,dock);
                deck.SetPositionAndRotation(centre,Quaternion.Slerp(flat,rack,dock));
                return;
            }
            void Pair(Side side)
            {
                float sign=side.sign;
                var point=Vector3.Lerp(grip-root.up*(.16f*size),resting,dock);
                var tilt=Quaternion.Slerp(root.rotation*Quaternion.Euler(-4*swing,0,-7),rack,dock);
                var axis=Vector3.right*(Lerp(.022f,.08f,dock)*sign);
                side.ski.SetPositionAndRotation(point+tilt*(axis*size),tilt*Quaternion.Euler(0,sign*90*(1-dock),0));
                var pole=left.grip.position+root.right*(sign*.023f*size);
                var parked=anchor+rack*new Vector3(sign*.034f,1.075f,-.074f)*size;
                var trail=root.rotation*Quaternion.Euler(38+7*swing,0,0);
                side.pole.SetPositionAndRotation(Vector3.Lerp(pole,parked,dock),Quaternion.Slerp(trail,rack,dock)*down);
            }
            Pair(left); Pair(right);
        }

        void Dance(DanceStep step)
        {
            // Sink into the beat with the knees. Keep each boot at the
            // imported step target, including the raised heel of a shuffle.
            var a=left.foot.position;
            var b=right.foot.position;
            var bootA=left.foot.rotation;
            var bootB=right.foot.rotation;
            float bounce=step.energy*step.pulse;
            hips.position-=root.up*(size*(.009f+.066f*bounce));
            Reach(left.thigh,left.shin,left.foot.localPosition.y,a,root.forward-root.right*.15f,true);
            Reach(right.thigh,right.shin,right.foot.localPosition.y,b,root.forward+root.right*.15f,true);
            left.foot.rotation=bootA;
            right.foot.rotation=bootB;
            float sway=step.energy*step.sway;
            chest.rotation=Quaternion.AngleAxis(9*sway,root.up)*Quaternion.AngleAxis(6*sway,root.forward)*chest.rotation;
            neck.rotation=Quaternion.AngleAxis(9*bounce,root.right)*neck.rotation;
            if(step.move==0 || step.accent<=0) return;
            Arm(left);
            Arm(right);

            void Arm(Side arm)
            {
                float side=arm.sign;
                float mix=step.accent;
                Vector3 palm;
                switch(step.move)
                {
                    case 1: // Clap in front of the chest.
                        palm=new Vector3(side*(.068f+.26f*(1-step.pulse)),-.11f+.045f*sway,.42f);
                        break;
                    case 2: // One fist above the shoulder.
                        if(side!=step.lead) return;
                        palm=new Vector3(side*.31f+.09f*sway,.21f+.31f*step.pulse,.22f);
                        break;
                    case 3: // Both hands up, rock side to side.
                        palm=new Vector3(side*.42f+.18f*sway,.4f+.095f*side*sway,.14f);
                        break;
                    default: // Alternate elbows on the backbeat.
                        palm=new Vector3(side*(.35f+.1f*step.pulse),-.09f+.23f*side*sway,.3f-.14f*side*sway);
                        break;
                }
                var goal=neck.position+root.rotation*(palm*size);
                var target=Vector3.Lerp(arm.grip.position,goal,mix);
                var bend=side*root.right*.85f-root.up*.58f-root.forward*.55f;
                var hint=Vector3.Lerp((arm.elbow.position-arm.arm.position).normalized,bend,mix);
                Reach(arm.arm,arm.elbow,arm.hand.localPosition.y+arm.grip.localPosition.y,target,hint,true);
            }
        }

        public void Pose(Season g,Visitor p,float blend,Dictionary<string,Transform> floor,float time,float elapsed,float beat)
        {
            float mix=p.Dancing?SmoothStep(0,1,p.time/.42f):
                p.rack==RackStep.ToRack?1-SmoothStep(0,1,p.rackTime/.34f):0;
            if(mix>0 && floor!=null)
            {
                // Both skeletons share the same local axes. Never copy limb lengths.
                foreach(var joint in joints) joint.localRotation=floor[joint.name].localRotation;
                hips.localPosition=floor["Hips"].localPosition*(spine.localPosition.y/floor["Spine"].localPosition.y);
                Dance(new DanceStep(p,beat));
                float bottom=Min(root.InverseTransformPoint(left.sole.position).y,root.InverseTransformPoint(right.sole.position).y);
                hips.position-=root.up*bottom;
            }
            if(p.Parked && p.party>=0) Equipment(g,p,1);
            float length=Advance(p,blend,elapsed);
            if(mix>=1) return;
            var hipPose=hips.localPosition;
            if(mix>0)
                for(int i=0;i<joints.Length;i++) dance[i]=joints[i].localRotation;
            float dock=0,hold=p.Parked?0:1;
            if(p.Handling)
            {
                float t=Clamp01((p.rackTime-(1-blend)*Season.Dt)/Season.RackSeconds);
                if(p.rack==RackStep.Collect) t=1-t;
                // Release the grip only once the tails rest on the deck.
                dock=SmoothStep(0,1,t/.75f);
                hold=1-SmoothStep(0,1,(t-.75f)*4);
            }
            float weight=SmoothStep(0,1,pace/(.81f*size));
            float hurry=SmoothStep(0,1,(pace/size-1.08f)/1.44f);
            float phase=(cycle-.033f)*2*PI;
            float sway=Sin(phase)*weight,twist=Cos(phase)*weight;
            float breath=Sin(time*2.35f+p.id);
            float idle=(1-weight)*(1-dock);
            float look=Sin(time*1.04f+p.id)*(.38f+.62f*idle)*(1-dock);
            float lean=hold*dock;
            float load=.5f+.5f*Cos(2*phase-.5f);
            float height=leg*(.969f-weight*(.045f+.017f*hurry)*load)+size*(.093f-.034f*lean+.004f*breath);
            hips.SetPositionAndRotation(root.TransformPoint(size*(.035f*sway+.015f*look*idle),height,-.033f*size),
                root.rotation*Quaternion.Euler(0,-6*twist,2.1f*sway));
            var crossing=p.mode==Activity.Crossing?g.Terrain:null;
            var a=Foot(left,length,weight,hurry,crossing,out var bootA);
            var b=Foot(right,length,weight,hurry,crossing,out var bootB);
            hips.position-=root.up*Max(0,Max(Excess(left,a),Excess(right,b)));
            float incline=3+5*hurry+11*lean+weight*load;
            spine.rotation=root.rotation*Quaternion.Euler(incline,3*twist,-1.7f*sway);
            chest.rotation=root.rotation*Quaternion.Euler(incline+1+.7f*breath,7*twist+2*look,-3*sway);
            neck.rotation=head.rotation=root.rotation*Quaternion.Euler(1+12*lean+1.4f*load*weight,9*look+1.7f*twist,-sway);
            float swing=Cos(phase-.24f)*weight;
            Step(left,a,bootA,swing,dock,hold);
            Step(right,b,bootB,-swing,dock,hold);
            if(!p.Parked) Equipment(g,p,dock,swing);
            if(mix<=0) return;
            hips.localPosition=Vector3.Lerp(hips.localPosition,hipPose,mix);
            for(int i=0;i<joints.Length;i++)
                joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,dance[i],mix);
        }
    }
}
