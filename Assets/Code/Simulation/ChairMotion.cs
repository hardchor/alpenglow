using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using static Alpenglow.Season;

namespace Alpenglow
{
    // Rope phase determines tickets. Use that same phase to slow the cabin at
    // the doors, lower the seat to the platform and pose its passengers.
    public sealed partial class Route
    {
        public float DoorRun => Min(7.5f,span*.23f);
        public float CarrierDistance(float d)
        {
            if(seats!=6 || d<=0 || d>=span) return d;
            float near=Min(d,span-d);
            // Slow to one fifth line speed at the door. Give back the
            // accumulated time gradually instead of surging off the guide.
            float ramp=Min(8.4f,span*.2f);
            float easing=Clamp01(1-near/ramp);
            float lag=ramp*(.8f/3)*(1-easing*easing*easing)
                *SmoothStep(1,0,(near-ramp)/Min(30,span*.27f));
            return d<span*.5f?d-lag:d+lag;
        }

        public Vector3 Carrier(float metres,out Vector2 heading)
        {
            float d=CarrierDistance(metres);
            return Rope(d,out heading)-Vector3.up*(SurfaceLift?0:HangerDrop(d));
        }

        public float HangerDrop(float d)
        {
            // Terminal treads are 0.217 and 0.2605 above their origins.
            // Boots hang 0.87 below a seat. A cabin sill sits 3.78 below its grip.
            float lower=Min(d,length-d),upper=Abs(span-d);
            float floor=5.7f-(lower<upper?.217f:.2605f);
            float drop=floor-(seats==6?4.07f:3.93f);
            return drop*SmoothStep(0,1,(Guide-Min(lower,upper))/Max(.5f,Guide-1.6f));
        }

        // At the chair, wait just ahead of the bench. At the gondola, form
        // two rows on the island alongside the open door.
        public Vector2 Pickup(int seat)
        {
            if(SurfaceLift) { var at=SurfaceFoot(seat,0); return new Vector2(at.x,at.z); }
            var a=ChairAnchor(seats,seat);
            return seats==6?Local(bottom,Uphill,a.x,.12f-a.z):
                Local(bottom,Uphill,a.x-radius,.86f);
        }
        public Vector3 PassengerAt(int index,float metres,out float seated)
        {
            if(SurfaceLift) { seated=0; return SurfaceFoot(index,metres); }
            float d=Clamp(metres,0,span);
            bool top=d>span*.5f,car=seats==6;
            float near=Min(d,span-d);
            var grip=Carrier(d,out _);
            var a=ChairAnchor(seats,index);
            var seat=grip+Flat(Right(Uphill)*a.x+Uphill*a.z)+Vector3.up*a.y;
            float deck=Terminal(top).y+(top?.2605f:.217f);
            if(car)
            {
                float t=Clamp01(near/DoorRun);
                seated=SmoothStep(0,1,(t-.73f)/.27f);
                if(t>=1) return seat;
                var island=top?Local(this.top,Uphill,a.x,a.z-.27f):Pickup(index);
                var step=Flat(island)+Vector3.up*(deck-.108f);
                // Walk across the sill before turning to sit. Remain level
                // with the moving floor while the suspension takes the load.
                var door=grip+Flat(Right(Uphill)*1.32f+Uphill*(a.z*.55f))-Vector3.up*3.79f;
                float walk=Clamp01(t/.58f);
                var enter=Vector3.Lerp(step,door,Lerp(walk,SmoothStep(0,1,walk),.42f));
                var inside=seat-Vector3.up*((1-seated)*.052f);
                return Vector3.Lerp(enter,inside,SmoothStep(0,1,(t-.32f)/.68f));
            }
            // Return a continuous ski sole trajectory. The renderer changes
            // origin from boot to seat only as the knees finish flexing.
            seated=SmoothStep(0,1,(near-.18f)/1.92f);
            float lead=top?0:.86f*(1-SmoothStep(0,1,d/1.76f));
            var sole=seat+Flat(Uphill)*lead;
            sole.y=Lerp(deck+.006f,seat.y-.87f,seated);
            return sole;
        }
    }
}
