using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using static UnityEngine.Mathf;
using Touch=UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase=UnityEngine.InputSystem.TouchPhase;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        bool touching,multiple,blocked,swiped;
        Vector2 origin,prior,span;
        int finger,partner;

        void EndTouch()
        {
            if(touching && stroke) FinishTrace();
            touching=multiple=blocked=swiped=false;
        }

        // A gesture belongs to the surface on which it began. Lifting one finger
        // after a pinch must not select a guest or extend a route under the other.
        bool NavigateByTouch(ref Vector2 move)
        {
            var contacts=Touch.activeTouches;
            if(contacts.Count==0)
            {
                if(touching) EndTouch();
                return false;
            }
            if(!touching)
            {
                var t=contacts[0];
                touching=true;
                finger=t.touchId;
                prior=origin=t.startScreenPosition;
                blocked=!t.began || !InFrame(origin) || OverInterface(origin) || pressed;
            }
            if(blocked) return true;
            if(contacts.Count>=2)
            {
                if(stroke) FinishTrace();
                var a=contacts[0];
                var b=contacts[1];
                if(a.touchId!=finger) (a,b)=(b,a);
                bool start=!multiple || b.touchId!=partner;
                multiple=true;
                partner=b.touchId;
                if(contacts.Count!=2 || a.touchId!=finger || a.ended || b.ended ||
                    !InFrame(b.startScreenPosition) || start && OverInterface(b.startScreenPosition))
                {
                    blocked=true;
                    return true;
                }
                var axis=b.screenPosition-a.screenPosition;
                var mid=(a.screenPosition+b.screenPosition)*.5f;
                if(!start && span.sqrMagnitude>100 && axis.sqrMagnitude>100)
                {
                    float scale=span.magnitude/axis.magnitude;
                    float turn=Vector2.SignedAngle(span,axis);
                    zoomRemaining=zoomSpeed=0;
                    if(watch==Watch.Photo) ZoomFinder(scale);
                    else Zoom(scale);
                    if(IsTracking) followYaw-=turn;
                    else
                    {
                        yaw-=turn;
                        PanDrag(mid-prior,ref move);
                    }
                }
                prior=mid;
                span=axis;
                return true;
            }
            var single=contacts[0];
            if(multiple || single.touchId!=finger || single.phase==Phase.Canceled)
            {
                blocked=true;
                return true;
            }
            Vector2 point=single.screenPosition;
            if(!swiped && (point-origin).sqrMagnitude>64) swiped=true;
            bool available=InFrame(point) && !OverInterface(point);
            if(swiped)
            {
                Vector2 delta=point-prior;
                if(IsTracking) Orbit(delta);
                else if(item?.IsTrail==true)
                {
                    pressPoint=origin;
                    if(available && (delta!=Vector2.zero || single.ended)) Trace(point,single.ended);
                }
                else PanDrag(delta,ref move);
                prior=point;
            }
            else if(single.ended && available && Page!="Photo") Tap(point);
            if(single.ended) EndTouch();
            return true;
        }

        void Orbit(Vector2 delta)
        {
            followYaw+=delta.x*.3f;
            followPitch=Clamp(followPitch-delta.y*.22f,-22,82);
        }
        void PanDrag(Vector2 delta,ref Vector2 move)
        {
            float scale=range*2*Tan(view.fieldOfView*Deg2Rad*.5f)/Max(Screen.height,1);
            move-=new Vector2(delta.x,delta.y/Max(.26f,Sin(pitch*Deg2Rad)))*scale;
        }
        void Tap(Vector2 pixel)
        {
            if(drawing==null) Pick(pixel);
            else if(Raycast(pixel,out var point)) DraftAt(point,true);
        }
    }
}
