using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        static float Heading(Vector2 dir) => Atan2(dir.x,dir.y);
        static float Angle(float a) => Repeat(a+PI,PI*2)-PI;
        static Vector2 Unit(float angle) => new(Sin(angle),Cos(angle));

        // A rider keeps a rhythm and a preferred side through a run. Use the
        // saved identity so watching, reloading or passing never rerolls the line.
        static float SkiLine(Visitor p,Piste run,float d,float remaining,float axis)
        {
            int k=p.skill;
            uint style=unchecked((uint)(p.profile!=0?p.profile:p.id)*2654435761u);
            float rhythm=(style>>24)/255f;
            float width=run.width;
            float frequency=(k==0?.104f:k==1?.153f:.214f)*Lerp(.89f,1.11f,rhythm)*(p.board?.92f:1);
            float bias=k==0?.025f:k==1?.158f:.264f;
            float amplitude=k==0?.217f:k==1?.173f:.118f;
            float outside=((style&256)==0?-1:1)*bias;
            float look=Min(remaining,4.2f+p.speed*(k==2?.38f:.51f));
            float phase=(d+look*.78f)*frequency+(style&255)*(.02454f);
            float wave=Sin(phase);
            float approach=SmoothStep(0,1,(d-p.Leg.start-6)/19);
            float finish=SmoothStep(0,1,(remaining-4)/21);
            float offset=width*(outside+amplitude*wave)*approach*finish;
            var target=run.path.Point(d+look,offset)-p.pos;
            // Lead the change of edge. Aiming only at a distant point cuts
            // across a short arc and washes out the carve as speed increases.
            float lead=Atan(width*amplitude*frequency*Cos(phase))*approach*finish;
            return Angle(Heading(target)-axis)+.27f*lead;
        }

        void AvoidSkiers(Visitor p,Vector2 forward,float width,float caution,ref float turn,ref float brake)
        {
            float skill=Clamp01(.5f*p.skill+(p.trained?.15f:0)-(p.board?.075f:0));
            float horizon=Lerp(1.32f,2.38f,skill)+caution*.22f;
            float peak=0,target=0;
            int obstacle=0;
            var right=Valley.Right(forward);
            foreach(var o in s.people)
            {
                if(o==p || !o.PhysicallyHere) continue;
                var d=o.pos-p.pos;
                float squared=d.sqrMagnitude;
                if(squared>2025 || squared<.000001f) continue;
                float front=Vector2.Dot(d,forward);
                if(front<-.3f || front>p.speed*horizon+5) continue;
                float side=Vector2.Dot(d,right);
                var relative=p.heading*p.speed-o.heading*o.speed;
                float approach=Vector2.Dot(relative,d);
                if(o.mode==Activity.Ski && !o.jump.flying && squared<.72f && approach>2.35f*Sqrt(squared) && Max(p.speed,o.speed)>2.7f)
                {
                    Crash(p,o,approach/Sqrt(squared)); return;
                }
                bool down=o.mode==Activity.Stranded || o.mode==Activity.Fall;
                float t=Clamp(approach/Max(.01f,relative.sqrMagnitude),0,horizon);
                var near=d-t*relative;
                float clearance=(down?4.1f:2.05f+1.05f*skill)+caution*.55f;
                if(near.sqrMagnitude>(clearance+1)*(clearance+1) || approach<=0 && !down && squared>4) continue;
                float risk=SmoothStep(0,1,(clearance+1-near.magnitude)/2.1f)*(1-.64f*t/horizon)
                    *Clamp01((front+.32f)*1.5f);
                float drift=Vector2.Dot(near,right);
                float direction=Abs(drift)>.54f?-Sign(drift):Abs(side)>.42f?-Sign(side):p.id>o.id?1:-1;
                if(p.denied==o.id && p.slide!=0) direction=p.slide;
                // Don't try to squeeze through between a rider and the poles.
                float across=p.side+side;
                if(Abs(across)+clearance>width*.45f) direction=-Sign(across);
                if(risk>peak)
                {
                    target=direction;
                    peak=risk;
                    obstacle=o.id;
                }
                float toward=Max(0,approach/Sqrt(squared));
                float stopping=toward*toward/(2*Max(.45f,front-1.42f));
                brake=Max(brake,risk*Clamp01(stopping/(7.2f-2.85f*caution)));
                if(front>0 && front<5 && Abs(side)<2) brake=Max(brake,Clamp01(toward/3.2f));
            }
            // Commit only to the highest risk pass after considering everyone.
            if(peak<.03f) { p.slide=0; p.denied=0; }
            else if(peak>.1f) { p.denied=obstacle; p.slide=target; }
            turn=Lerp(turn,target*1.04f,Clamp01(peak*(.98f+.54f*skill)));
        }
        void ClearPoles(Visitor p,Piste run,Vector2 tangent,ref float desired,ref float brake)
        {
            var right=Valley.Right(tangent);
            foreach(var l in s.lifts)
            {
                var c=l.cable;
                if(c.CableDistance(p.pos)>24) continue;
                int index=RoundToInt(Vector2.Dot(p.pos-c.bottom,c.Uphill)*(c.masts.Length-1)/c.span);
                for(int i=Max(1,index-1);i<=Min(c.masts.Length-2,index+1);i++)
                {
                    var offset=c.Mast(i)-p.pos;
                    float front=Vector2.Dot(offset,tangent),x=Vector2.Dot(offset,right);
                    if(front<-.9f || front>Max(12,p.speed*1.6f) || Abs(x)>5.5f) continue;
                    float side=Abs(x+p.side)>run.width*.23f ? -Sign(x+p.side) : Abs(x)>.42f ? -Sign(x) : p.id%2==0?1:-1;
                    float aim=Atan2(x+side*3.35f,Max(1.7f,front));
                    if((desired-aim)*side<0) desired=aim;
                    if(front>0 && front<5 && Abs(x)<2) brake=Max(brake,(1-Abs(x)/2)*.82f);
                }
            }
        }

        // Integrate in world metres. The curve gives steering hints and safe edges, never
        // a conveyor speed. Gravity, momentum, grip and traffic act on the actual heading.
        internal bool Ski(Visitor p,Control input,bool race=false)
        {
            var leg=p.Leg;
            var r=Trail(leg.run);
            var q=r.path;
            var near=q.Closest(p.pos,Max(leg.start,p.metres-4),Min(leg.end,p.metres+12));
            float d=p.metres=Max(p.metres-.03f,near.metres),left=leg.end-d;
            float side=p.side=near.side;
            p.lastJump=p.jump;
            if(p.jump.flying)
            {
                p.bank*=Exp(-Dt*8);
                p.skid=p.plume=p.braking=p.push=0;
                p.pos+=p.heading*(p.speed*Dt);
                Contact(p,r,d,race);
                return false;
            }
            float ratio=side/r.width;
            if(!race && left<13)
            {
                foreach(var l in s.lifts)
                    if(Dist(l.bottom,q.Centre(leg.end))<7 && l.cable.Footprint(p.pos)<3.6f) return true;
            }
            if(!race && left<.8f && near.gap<Max(3,r.width*.32f)) return true;
            bool manual=input.id==p.id;
            if((!manual || p.tour!=null) && !race && OfferPlaza(p,r)) return false;
            int k=p.skill;
            float v=p.speed;
            bool stopping=manual && input.brake;
            // A compact stance gives less room to steer. Keep route corrections
            // independent of steering input, and release the edges on braking.
            float compact=manual && !stopping?SmoothStep(0,1,p.tuck/.75f)*SmoothStep(0,1,(v-4)/6):0;
            float steer=input.turn*(1-.55f*compact);
            var tangent=q.Direction(d);
            float axis=Heading(tangent),h=Heading(p.heading);
            float desired=manual && (left>9 || race)?
                steer*(race?.76f:1.12f)-Clamp(ratio*Abs(ratio)*3,-1.45f,1.45f):
                SkiLine(p,r,d,left,axis);
            bool direct=manual && p.technique is {guided:false};
            if(direct)
            {
                // In Direct the stick commands angular velocity in world space.
                // Neutral releases the edge, never seeks the course bearing.
                var form=p.technique;
                form.edge=Lerp(form.edge,input.turn,1-Exp(-Dt*(Abs(input.turn)>.05f?12:9)));
                desired=form.edge;
            }
            else if(race && left<6) desired=Angle(Heading(q.Centre(leg.end)-p.pos)-axis);
            else if(p.technique is {guided:true} && v>8 &&
                (snow.At(p.pos)?.jumpHeight>.05f || snow.At(p.pos+tangent*4)?.jumpHeight>.05f))
            {
                // Commit to the landing before takeoff. Steering cannot
                // correct a bend in the piste once both feet leave the snow.
                var landing=q.Centre(Min(leg.end,d+v)) - p.pos;
                desired+=.55f*Angle(Heading(landing)-axis);
            }
            if(!manual && Abs(ratio)>.31f) desired-=Sign(ratio)*(Abs(ratio)-.31f)*1.6f;
            float brake=stopping?1:0;
            float requested=desired;
            var surface=snow.At(p.pos);
            float rough=surface?.rough??0,ice=surface?.icy??0,bare=surface?.bare??0;
            float caution=Max(ice,rough);
            if(!race)
            {
                if(Stumble(p,r,caution,input.id)) return false;
                AvoidSkiers(p,tangent,r.width,caution,ref desired,ref brake);
                if(!manual && p.assistUntil>s.elapsed) brake=Max(brake,.72f);
                if(p.mode!=Activity.Ski) return false;
            }
            if(!direct) ClearPoles(p,r,tangent,ref desired,ref brake);
            if(!direct && Abs(ratio)>.36f) desired=Lerp(desired,-Sign(ratio)*1.22f,Clamp01((Abs(ratio)-.36f)/.14f));
            if(!race && p.lastLift>0 && Chair(p.lastLift) is Lift lift && (p.pos-lift.top).sqrMagnitude<225)
                desired=lift.cable.PastStation(p.pos,axis,desired,v);
            float diff=direct?desired:Angle(axis+Clamp(desired,-1.29f,1.29f)-h);
            var heading=p.heading;
            float slope=(Terrain.Height(p.pos-heading)-Terrain.Height(p.pos+heading))*.5f;
            float gravity=9.81f*slope/Sqrt(1+slope*slope);
            // Holding tuck commits to a broad arc. Rise a little to edge,
            // but only stand up fully on release, braking or a safety correction.
            bool correcting=desired!=requested || brake>0 || !direct && left<9;
            // Guided runs still follow a bend in the piste with the stick centred.
            float steering=correcting?0:direct?1:SmoothStep(0,1,Abs(input.turn)/.25f);
            compact*=steering;
            float tuck=manual && input.tuck && !stopping ?
                (1-SmoothStep(0,1,Abs(diff)/.85f)*Lerp(.7f,.09f,steering))*(1-.21f*Abs(input.turn))*
                (1-SmoothStep(0,1,brake*2.5f))*SmoothStep(0,1,v/4):0;
            p.tuck=Lerp(p.tuck,tuck,1-Exp(-Dt*(tuck>p.tuck?6:11)));
            float low=manual && !stopping?p.tuck*(1-brake):0;
            bool launch=manual && (race || v<3 || p.push>.05f || input.skate);
            bool push=!stopping && (launch || slope<.13f) && v<5.2f && brake<.15f;
            if(launch && v==0 && p.push<.01f) p.phase=0;
            p.phase+=Dt*(launch?6.2f:p.board?4.9f:4.15f);
            p.push=Lerp(p.push,push?1:0,launch?.27f:.14f);
            // Alternate ski pushes. Only the free foot can kick on a board.
            float stroke=Sin(p.phase);
            gravity+=p.push*(launch?(p.board?Max(0,stroke)*7:Abs(stroke)*4.5f):Max(0,stroke)*2.2f);
            if(rough>.01f || surface is { jumpHeight:>.01f }) gravity+=(snow.RiseAt(p.pos-heading)-snow.RiseAt(p.pos+heading))*2.45f;
            float drag=.17f+(k==0?.0095f:k==1?.0074f:.0058f)*(1-.38f*low)*v*v+rough*(1.14f-.23f*k)-ice*.48f+bare*2.4f;
            float pace=manual?(k==0?6.45f:k==1?11.6f:18.5f):(k==0?5.95f:k==1?10.1f:16.4f)*p.pace;
            bool powder=snow.PracticePowder || snow.Mixed && r.plan is 3 or 7;
            if(powder) drag+=.008f*v*v+.2f*Abs(input.turn);
            if(direct && Abs(ratio)>.5f) drag+=.72f+.0075f*v*v;
            float cruise=pace*(p.board?.96f:1)*(1+.2f*low);
            if(p.school>0 && !manual) cruise=LessonPace(p,cruise);
            if(!race && (p.step+1>=p.plan.Length || p.plan[p.step+1].run==0))
                cruise=Min(cruise,Sqrt(16+(manual?12:7)*Max(0,left)));
            if(!manual)
            {
                cruise*=1-(.25f-.047f*k)*rough-(.21f-.035f*k)*caution;
                if(brake<.15f) gravity+=Max(0,Min(cruise,3.7f+k*1.03f)-v)*1.6f;
            }
            else if(!launch && brake==0 && slope>=0) gravity+=Clamp((4.5f+k-v)*1.7f,0,4.8f);
            float acceleration=gravity-drag-8.8f*(1-.36f*ice)*brake-Max(0,v-cruise)*2.7f-Abs(diff)*.46f;
            float grip=(powder?.82f:1)*(1-.31f*ice)*(p.board?1.06f:1);
            float limit=Min(2.65f,(manual?12+5*k:k==0?4.8f:k==1?9.6f:19.8f)*grip/Max(v,2));
            limit*=1-.62f*compact;
            float yaw=direct?limit*diff:Clamp(diff*3.35f,-limit,limit);
            // Lateral acceleration loads the edges. At rest or traversing
            // straight there is no lean, even with the steering key held.
            float load=Clamp(Atan(v*yaw/9.81f)/.92f,-1,1);
            float style=manual?1:k==0?.68f:k==1?.93f:1;
            p.bank=Lerp(p.bank,load*style,1-Exp(-Dt*8.6f));
            p.turn=Angle(h+yaw*Dt-axis);
            p.heading=Unit(direct?h+yaw*Dt:axis+p.turn);
            p.braking=brake;
            p.speed=Clamp(v+Dt*(acceleration-(stopping?3.6f+.12f*v:0)),manual?0:brake>.4f?1.15f:2.75f,25)
                *(1-Dt*Abs(yaw)*(.087f-.028f*k));
            var delta=p.heading*(p.speed*Dt);
            if(!manual && p.stall>9 && p.stall<9.78f) delta=(Valley.Right(tangent)*(p.id%2==0?1:-1)-tangent*.6f)*Dt*2;
            if(!manual && p.stall>=9.78f) delta=(q.Centre(Min(leg.end,d+8))-p.pos).normalized*Dt*3.5f;
            if(manual || p.skid>0 || p.plume>0) p.CheckStop(stopping,v,Dt);
            float limitSide=r.width*.5f-.55f;
            if(!direct && Abs(side)>limitSide && side*Vector2.Dot(delta,Valley.Right(tangent))>0)
                delta-=Valley.Right(tangent)*Vector2.Dot(delta,Valley.Right(tangent));
            p.pos+=delta;
            Contact(p,r,d,race);
            if(p.jump.flying) return false;
            return left<1.6f && near.gap<Max(2.7f,r.width*.29f) || left<4 && Dist(p.pos,q.Centre(leg.end))<2.1f;
        }

        void Descend(Visitor p,Control input)
        {
            if(!Ski(p,input)) return;
            var leg=p.Leg;
            var r=Trail(leg.run);
            r.visits++; r.visitsToday++;
            r.quality=Max(12,r.quality-.37f*(.2f+.8f*Wear)*Clamp(25/r.width,.7f,1.55f)*Clamp((leg.end-leg.start)/r.path.distance,.4f,1));
            NextLeg(p);
        }
    }
}
