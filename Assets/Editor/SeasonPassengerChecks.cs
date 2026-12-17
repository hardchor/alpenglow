using System;
using System.Linq;
using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckSeats()
        {
            v=Valley.Read(); count=0;
            SeatChecks();
            ShuttleChecks();
            Debug.Log($"PASS seats {count} checks");
        }
        static void SeatChecks()
        {
            void Socket(string id,string name,Vector3 expected)
            {
                var root=Resources.Load<GameObject>("Models/"+id).transform;
                var sockets=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==id+"_"+name).ToArray();
                Check(sockets.Length>0,id+" has "+name);
                foreach(var t in sockets)
                {
                    var local=root.InverseTransformPoint(t.position);
                    Check((local-expected).magnitude<.001f,$"{id} {name} on {t.parent.name} expected {expected} at {local}");
                }
            }
            foreach(int seats in new[]{2,4,6})
            {
                string id=seats==2?"DoubleCarrier":seats==4?"QuadCarrier":"GondolaCarrier";
                for(int i=0;i<seats;i++) Socket(id,"Seat"+Season.AnchorNumber(seats,i),Season.ChairAnchor(seats,i));
                var q=Array.Find(v.routes,r=>r.seats==seats);
                for(int i=0;i<q.Lanes;i++)
                {
                    string gate=id.Replace("Carrier","Queue");
                    int n=q.LaneNumber(i);
                    Socket(gate,"Reader"+n,new Vector3(q.LaneX(i)+.92f,0,-4.95f));
                    Socket(gate,"Reader"+(n+1),new Vector3(q.LaneX(i)-.92f,0,-4.95f));
                }
            }
            for(int i=1;i<=Season.BusSeats;i++) Socket("SkiBus","Seat"+i,Season.BusAnchor(i));
            Socket("BusPassenger","SeatContact",Vector3.zero);
            Socket("GondolaPassenger","SeatContact",new Vector3(0,.365f,-.192f));
            var body=Resources.Load<GameObject>("Models/BusPassenger").GetComponent<LODGroup>().GetLODs()[0].renderers[0];
            float floor=Season.BusAnchor(1).y+body.bounds.min.y;
            Check(Mathf.Abs(floor-Season.CoachFloor)<.001f,"boots meet the coach floor at "+floor);

            var g=Resort(Array.FindIndex(v.routes,r=>r.seats==6));
            var lift=g.s.lifts[0];
            lift.rope=lift.cable.span-lift.Speed*Season.Dt*.5;
            g.s.opening=true;
            var axis=lift.cable.Uphill;
            for(int i=0;i<6;i++) g.s.people.Add(new Visitor{id=++g.s.visitorId,mode=Activity.Lift,
                metres=(float)lift.rope,plan=g.net.trips[0].legs,seat=i,pace=1,onSnow=true});
            g.Step();
            for(int i=0;i<6;i++)
            {
                var p=g.s.people[i];
                var local=Season.ChairAnchor(6,i);
                var pos=p.pos-lift.top;
                var x=Vector2.Dot(pos,Valley.Right(axis));
                var z=Vector2.Dot(pos,axis);
                Check(p.mode==Activity.Unload && Mathf.Abs(x)<.83f && Mathf.Abs(z)<.85f,
                    $"seat {i} must leave onto the island between the cabins, got {x:F2} m by {z:F2} m");
                Check(Mathf.Abs(x-local.x)<.001f && Mathf.Abs(z-local.z+.27f)<.001f,"keep both rows separate behind the turn");
                var hut=lift.cable.Hut(true);
                Check(Vector2.Distance(hut,p.pos)>3.4f,"clear the operator hut");
            }
        }
    }
}
