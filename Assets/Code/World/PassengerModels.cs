using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;
using static Alpenglow.Season;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        readonly Fixture[] busInterior=new Fixture[8];
        static readonly string[] busSeats={null,"Seat1","Seat2","Seat3","Seat4","Seat5","Seat6",
            "Seat7","Seat8","Seat9","Seat10","Seat11","Seat12"};

        void BusRiders(Season g,Coach bus,Vector3 centre,Quaternion rot,float open)
        {
            int id=bus.id;
            var coach=busInterior[id]??=new Fixture(this,"SkiBusInterior",true);
            // Give the front passenger room in the aisle before the cushion
            // swings up. On departure reverse that order. Seat numbers never change.
            float clear=SmoothStep(0,1,open/.42f);
            float fold=Clamp01((open-.42f)/.58f);
            int level=coach.Set(centre,rot,Vector3.Distance(eye,centre)/18,fold);
#if UNITY_EDITOR
            models.Report?.Invoke("SkiBusInterior",level);
#endif
            foreach(var p in g.s.people)
            {
                if(p.mode!=Activity.Bus || p.bus!=id || p.coachSeat<1) continue;
                var point=coach.Node(busSeats[p.coachSeat]).position;
                float ageScale=GuestScale(p);
                if(p.coachSeat==1 && clear>0)
                {
                    var stand=centre+rot*new Vector3(0,CoachFloor,3.52f);
                    if(clear>.58f)
                    {
                        var feet=Vector3.Lerp(point-Vector3.up*.421f,stand,clear);
                        float scale=CrowdFit.Rider*ageScale;
                        models.Put(p.board?"SnowboarderQueue":"SkierQueue",feet-rot*Vector3.up*(CrowdFit.Boot*scale),
                            rot,scale,default,Jacket(p),p);
                        continue;
                    }
                    point=Vector3.Lerp(point,stand+Vector3.up*.56f,clear);
                }
                models.Put("BusPassenger",point,rot,ageScale,default,Jacket(p),p);
            }
        }

        void CloseInteriors(int visible)
        {
            for(int i=0;i<busInterior.Length;i++)
                if((visible&(1<<i))==0) busInterior[i]?.Hide();
        }

        static float Travel(Visitor p,Lift lift,float blend)
            => Max(0,p.metres-(lift.spinning?(1-blend)*lift.Speed*Dt:0));

        Vector3 CabinSeat(Visitor p,Lift lift,float blend,out Quaternion heading,out float seated)
        {
            var cable=lift.cable;
            float d=Travel(p,lift,blend);
            var point=cable.PassengerAt(p.seat,d,out seated);
            float step=SmoothStep(0,1,Min(d,cable.span-d)/(cable.DoorRun*.36f));
            float crossing=(d<cable.span*.5f?-90:90)*step;
            heading=Face(cable.Uphill)*Quaternion.Euler(0,LerpAngle(crossing,p.seat<3?0:180,seated),0);
            var tilt=Wind.Tilt(lift,p.seatCode);
            heading=tilt*heading;
            var grip=cable.Carrier(d,out _);
            return grip+tilt*(point-grip);
        }
    }
}
