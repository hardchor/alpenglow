using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // One pendulum per grip, shared by every passenger, camera and level of detail.
    // The rope and boarding times remain entirely under simulation control.
    public sealed class LiftWind
    {
        struct Swing
        {
            public int passengers;
            public float angle,velocity,size;
            public Quaternion tilt;
        }
        readonly Dictionary<int,Swing[]> lines=new();
        Season scene;
        SkiLiftRide transfer;
        double previous;

        public float TowSize(Lift lift,int carrier)
        {
            if(!lines.TryGetValue(lift.id,out var line) || line[carrier].passengers==0) return 0;
            return line[carrier].size/line[carrier].passengers;
        }

        public Quaternion Tilt(Lift lift,int carrier) =>
            !lift.cable.SurfaceLift && lines.TryGetValue(lift.id,out var line) ? line[carrier].tilt : Quaternion.identity;

        public static float Distance(Lift lift,int carrier,float blend,SkiLiftRide ride)
        {
            var q=lift.cable;
            float shift=lift.spinning?(1-blend)*lift.Speed*Season.Dt:0;
            float d=lift==ride?.lift?ride.passenger.metres-carrier*q.spacing:Season.ChairMetres(lift,carrier)-shift;
            return q.CarrierDistance(Repeat(d,q.length));
        }

        public void Update(Season g,float blend,SkiLiftRide ride,SkiDay day=null)
        {
            if(day!=null) ride=null;
            double now=ride?.seconds??((g.s.elapsed-1.0+blend)/Season.Hz);
            // Fast-forward can skip several seconds. Keep the existing swing
            // and bound the catch-up work instead of restarting every frame.
            float delta=Clamp01((float)(now-previous));
            if(scene!=g || transfer!=ride)
            {
                lines.Clear();
                scene=g;
                transfer=ride;
                delta=0;
            }
            previous=now;
            foreach(var lift in g.s.lifts)
            {
                int n=lift.cable.count;
                if(!lines.TryGetValue(lift.id,out var line) || line.Length!=n)
                    lines[lift.id]=new Swing[n];
                else for(int i=0;i<n;i++) { line[i].passengers=0; line[i].size=0; }
            }
            if(lines.Count>g.s.lifts.Count)
                foreach(int id in new List<int>(lines.Keys))
                    if(g.Chair(id)==null) lines.Remove(id);

            // Free ski draws a private transfer in place of the resort's guests.
            void Board(Visitor p)
            {
                ref var slot=ref lines[p.Leg.lift][p.seatCode];
                slot.passengers++;
                slot.size+=AlpineWorld.GuestScale(p);
            }
            if(day!=null)
            {
                foreach(var p in day.team) if(day.Here(p.slot) && p.run.ride!=null) Board(p.Body);
            }
            else if(ride!=null) Board(ride.passenger);
            else foreach(var p in g.s.people)
                if(p.mode==Activity.Lift) Board(p);

            float direction=g.Weather.direction;
            var wind=new Vector2(Cos(direction),-Sin(direction));
            foreach(var lift in g.s.lifts)
            {
                var q=lift.cable;
                if(q.SurfaceLift) continue;
                float cross=Vector2.Dot(Valley.Right(q.Uphill),wind)*g.WindAt(lift);
                float strength=Clamp01(Abs(cross)/Season.WindLimit(lift.type));
                float limit=q.seats==6?9:12;
                float force=Sign(cross)*strength*strength*limit;
                var line=lines[lift.id];
                for(int i=0;i<line.Length;i++)
                {
                    float d=Distance(lift,i,blend,day?.RideFor(lift)??ride);
                    Advance(ref line[i],q,d,(float)now+lift.id*13.727f,delta,force,limit);
                }
            }
        }

        // A gust crosses both sides of the span together. Vary its arrival,
        // duration and strength without drawing from the resort's random stream.
        static float Gust(float t)
        {
            float block=Floor(t/5);
            float seed=Repeat(Sin(block*127.1f+12.37f)*4321,1);
            float age=t-block*5-2.5f-Sin(block*33.1f)*.86f;
            float pulse=SmoothStep(1,0,Abs(age)/(.82f+.6f*seed));
            return .23f+.09f*Sin(t*.89f)+.055f*Sin(t*1.41f)+pulse*(.31f+.69f*seed*seed)*.85f;
        }

        static void Advance(ref Swing s,Route q,float d,float time,float delta,float force,float limit)
        {
            float half=q.length*.5f;
            float along=d<half?d:q.span-(d-half);
            float clear=Min(along,q.span-along)-SkiLiftRide.TerminalMargin;
            if(clear<=0)
            {
                s=default;
                s.tilt=Quaternion.identity;
                return;
            }
            float load=Clamp01((float)s.passengers/q.seats);
            float stiffness=q.seats==6?2.76f:3.61f;
            float damping=.76f+.26f*load;
            float target=force*(1-.28f*load)*Gust(time-along*.031f);
            // Bound the integration step when the resort runs at high speed.
            int steps=CeilToInt(delta*Season.Hz);
            if(steps>0)
            {
                float dt=delta/steps;
                for(int i=0;i<steps;i++)
                {
                    s.velocity+=dt*(stiffness*(target-s.angle)-damping*s.velocity);
                    s.angle+=dt*s.velocity;
                }
            }

            // Ease into the limit, then guide the hanger past towers and doors.
            float bend=Abs(s.angle)/limit;
            if(bend>.78f) bend=1-.22f*Exp(-((bend-.78f)/.22f));
            float gap=Abs(along-Round(along/q.Bay)*q.Bay);
            float exposure=SmoothStep(0,1,clear/14)*SmoothStep(.33f,1,(gap-1)/8);
            s.tilt=Quaternion.AngleAxis(Sign(s.angle)*limit*bend*exposure,Valley.Flat(q.Uphill));
        }
    }
}
