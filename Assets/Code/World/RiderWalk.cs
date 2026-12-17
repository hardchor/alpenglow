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

        float compression;
        public void Balance(Visitor p,Jump jump,Snowpack snow,float blend,float elapsed,Vector2 skiOffsets)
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
            if(rise<=0 && compression<.001f && !jump.flying && jump.landing<=0) return;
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
            float target=Max(pose.compression,travel);
            compression=elapsed<0?target:Lerp(compression,target,1-Exp(-elapsed*24));
            if(compression>0)
            {
                var bendA=left.shin.position-(left.thigh.position+left.foot.position)*.5f;
                var bendB=right.shin.position-(right.thigh.position+right.foot.position)*.5f;
                var a=left.foot.position+Vector3.up*skiOffsets.x;
                var b=right.foot.position+Vector3.up*skiOffsets.y;
                // Counter the rapid pitch of the gear, keeping the head quiet.
                // On a board this lowers the leading hip first, then the rear.
                var axis=root.right;
                var hinge=deck?axis*.48f-root.forward*.877f:axis;
                float fold=compression*43;
                hips.position+=size*(root.forward*(pitch*.005f)-(root.up+Vector3.Cross(hinge,root.up)*.24f)*compression);
                hips.rotation=Quaternion.AngleAxis(pitch*.68f,axis)*hips.rotation;
                spine.rotation=Quaternion.AngleAxis(pitch*.19f,axis)*Quaternion.AngleAxis(fold,hinge)*spine.rotation;
                neck.rotation=Quaternion.AngleAxis(-fold*.8f,hinge)*neck.rotation;
                Flex(left,a,bendA);
                Flex(right,b,bendB);
            }
            if(pose.weight<=0) return;
            chest.rotation=Quaternion.AngleAxis(pose.twist,root.up)*chest.rotation;
            Arm(left);
            Arm(right);

            void Flex(Side side,Vector3 foot,Vector3 bend)
            {
                var boot=side.foot.rotation;
                Reach(side.thigh,side.shin,side.foot.localPosition.y,foot,bend,keepTwist:true);
                side.foot.rotation=boot;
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

        void Step(Side side,float cycle,float stride,float dock,float hold)
        {
            // The stance foot travels backwards exactly as fast as the body.
            float t=Repeat(cycle+(side==left?.5f:0),1);
            float swing=Max(0,2*t-1);
            float reach=t<.5f?1-4*t:2*SmoothStep(0,1,swing)-1;
            float lift=Sin(PI*swing)*stride;
            var sole=new Vector3(side.thigh.localPosition.x,.105f*leg*lift,.36f*leg*reach*stride);
            var boot=root.rotation*Quaternion.Euler(14*lift*(1-2*swing),side.sign*5,0)*
                Quaternion.Inverse(side.sole.localRotation);
            var ankle=root.TransformPoint(sole)-boot*side.sole.localPosition;
            Reach(side.thigh,side.shin,side.foot.localPosition.y,ankle,root.forward);
            side.foot.rotation=boot;

            float armSwing=-reach*stride;
            var palm=new Vector3(.322f*side.sign,-.585f,.06f+.205f*armSwing);
            if(hold>0 && (side==right || !deck))
            {
                var grip=new Vector3(.37f*side.sign,side==right && deck?-.46f:-.31f,.263f+.03f*armSwing);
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
        void Equipment(Season g,Visitor p,float dock)
        {
            gear.localScale=Vector3.one;
            var grip=right.grip.position;
            var anchor=dock>0?g.Rack(p.party,p.seat):grip;
            var rack=dock>0?Quaternion.Euler(3,g.clubs[p.party].yaw+180,0):root.rotation;
            var resting=anchor+rack*Vector3.up*tail;
            if(deck)
            {
                var flat=root.rotation*Quaternion.Euler(-8,0,-90)*Quaternion.Euler(-90,180,0);
                var centre=Vector3.Lerp(grip-root.up*(.135f*size),resting,dock);
                deck.SetPositionAndRotation(centre,Quaternion.Slerp(flat,rack,dock));
                return;
            }
            void Pair(Side side)
            {
                float sign=side.sign;
                var point=Vector3.Lerp(grip-root.up*(.16f*size),resting,dock);
                var tilt=Quaternion.Slerp(root.rotation*Quaternion.Euler(0,0,-7),rack,dock);
                var axis=Vector3.right*(Lerp(.022f,.08f,dock)*sign);
                side.ski.SetPositionAndRotation(point+tilt*(axis*size),tilt*Quaternion.Euler(0,sign*90*(1-dock),0));
                var pole=left.grip.position+root.right*(sign*.023f*size);
                var parked=anchor+rack*new Vector3(sign*.034f,1.075f,-.074f)*size;
                var swing=root.rotation*Quaternion.Euler(32,0,0);
                side.pole.SetPositionAndRotation(Vector3.Lerp(pole,parked,dock),Quaternion.Slerp(swing,rack,dock)*down);
            }
            Pair(left); Pair(right);
        }

        public void Pose(Season g,Visitor p,float blend)
        {
            float mix=p.Dancing?SmoothStep(0,1,p.time/.42f):
                p.rack==RackStep.ToRack?1-SmoothStep(0,1,p.rackTime/.34f):0;
            if(p.Parked && p.party>=0) Equipment(g,p,1);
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
            float distance=p.walked-(p.previous?(1-blend)*Vector2.Distance(p.lastPos,p.pos):0);
            float cycle=distance/(1.44f*leg)+p.id*.137f;
            float stride=Clamp01(p.speed/1.45f);
            float sway=Sin(cycle*2*PI)*stride;
            float twist=Cos(cycle*2*PI)*stride;
            float lean=hold*dock;
            float height=leg*(.98f-.066f*twist*twist)+size*(.093f-.034f*lean);
            hips.SetPositionAndRotation(root.TransformPoint(.029f*size*sway,height,-.033f*size),
                root.rotation*Quaternion.Euler(0,4*twist,0));
            spine.rotation=root.rotation*Quaternion.Euler(4+9*lean,-3*twist,-1.7f*sway);
            chest.rotation=root.rotation*Quaternion.Euler(5+11*lean,-6*twist,-2*sway);
            neck.rotation=head.rotation=root.rotation*Quaternion.Euler(1+12*lean,-3*twist,0);
            Step(left,cycle,stride,dock,hold);
            Step(right,cycle,stride,dock,hold);
            if(!p.Parked) Equipment(g,p,dock);
            if(mix<=0) return;
            hips.localPosition=Vector3.Lerp(hips.localPosition,hipPose,mix);
            for(int i=0;i<joints.Length;i++)
                joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,dance[i],mix);
        }
    }
}
