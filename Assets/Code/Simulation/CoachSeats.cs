using System.IO;
using UnityEngine;

namespace Alpenglow
{
    public sealed partial class Season
    {
        // The FBX files mirror catalogue X. These are one-based numbered markers.
        public static Vector3 BusAnchor(int number) =>
            new(number%2==1?.79f:-.79f,1.61f,3.7f-1.42f*((number-1)/2));
        public const float CoachFloor=1.61f-.421f;
        public static int AnchorNumber(int capacity,int index)
        {
            int lanes=capacity==6?3:capacity;
            return (index/lanes+1)*lanes-index%lanes;
        }
        public static Vector3 ChairAnchor(int capacity,int index)
        {
            int lanes=capacity==6?3:capacity;
            float across=(index%lanes-(lanes-1)*.5f)*(capacity==6?.68f:1.1f);
            return new Vector3(across,capacity==6?-3.78f:-2.95f,capacity==6?(index>=3?.46f:-.46f):0);
        }

        public static Vector2 CabinExit(Lift lift,int index)
        {
            var anchor=ChairAnchor(6,index);
            // Stop a short step behind the axle. Otherwise the corner seat
            // on the second row stands inside the sweep of the turning cabin.
            return Valley.Local(lift.top,lift.cable.Uphill,anchor.x,anchor.z-.27f);
        }

        // Fill from the rear so the seat at the front entrance is the last one used.
        // Recover unnumbered passengers once when reading a pre-seat save.
        void SeatPassengers(int bus)
        {
            int used=0;
            foreach(var p in s.people)
            {
                if(p.mode!=Activity.Bus || p.bus!=bus || p.coachSeat==0) continue;
                if(p.coachSeat<1 || p.coachSeat>BusSeats || (used&(1<<p.coachSeat))!=0)
                    throw new InvalidDataException("Shuttle seat");
                used|=1<<p.coachSeat;
            }
            int next=BusSeats;
            foreach(var p in s.people)
            {
                if(p.mode!=Activity.Bus || p.bus!=bus || p.coachSeat!=0) continue;
                while(next>0 && (used&(1<<next))!=0) next--;
                if(next==0) throw new InvalidDataException("Shuttle capacity");
                p.coachSeat=next--;
            }
        }
    }
}
