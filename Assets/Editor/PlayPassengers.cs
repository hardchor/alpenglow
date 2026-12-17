using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Alpenglow
{
    public sealed partial class PlayChecks
    {
        void Chase(float yaw,float pitch,float distance)
        {
            void Set(string key,float value) =>
                g.GetType().GetField(key,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(g,value);
            Set("followYaw",yaw); Set("followPitch",pitch); Set("followRange",distance);
        }

        // The demo can open just before the cars reach the open span.
        Visitor GondolaRider()
        {
            var game=g.Game;
            for(int i=0;i<15*Season.Hz;i++)
            {
                var rider=game.s.people.FirstOrDefault(p=>p.mode==Activity.Lift && game.Chair(p.Leg.lift).type=="gondola" &&
                    p.metres>38 && p.metres<game.Chair(p.Leg.lift).cable.span-20);
                if(rider!=null) return rider;
                game.Step();
            }
            throw new System.InvalidOperationException("No gondola passenger reached the open span within 15 seconds");
        }

        // Fill one moving gondola and a coach in an isolated copy of the demo.
        IEnumerable Passengers()
        {
            g.Play(true);
            g.Speed(0);
            var game=g.Game;
            var people=game.s.people;
            var rider=GondolaRider();
            var lift=game.Chair(rider.Leg.lift);
            var group=people.Where(p=>p.mode==Activity.Lift && p.Leg.lift==lift.id && p.seatCode==rider.seatCode)
                .Concat(people.Where(p=>p.mode==Activity.Ski)).Take(6).ToArray();
            for(int i=0;i<6;i++)
            {
                var p=group[i];
                p.mode=Activity.Lift; p.plan=rider.plan; p.step=rider.step; p.metres=rider.metres;
                p.seat=i; p.seatCode=rider.seatCode; p.heading=lift.cable.Uphill;
                p.jacket=i; p.previous=false;
            }
            g.Follow(group[1].id);
            Chase(12,18,6);
            yield return wait; yield return wait;
            Picture("cabin");
            yield return null;
            foreach(int i in new[]{1,4})
            {
                g.Follow(group[i].id);
                yield return wait;
                Click("passenger");
                yield return wait;
                var dir=Camera.main.transform.forward;
                var axis=Valley.Flat(lift.cable.Uphill);
                Check(g.Passenger && Vector3.Dot(dir,axis)*(i==1?1:-1)>.72f,"look out through window for row "+i);
                Picture("window"+i);
                yield return null;
            }
            g.Play(true);
            g.Speed(0);
            game=g.Game;
            var bus=game.s.road.First(b=>b.Bus);
            bus.dir=1; bus.x=game.map.towns[1].x+109; bus.hold=0;
            group=game.s.people.Where(p=>p.mode==Activity.Ski).Take(12).ToArray();
            for(int i=0;i<12;i++)
            {
                var p=group[i];
                p.mode=Activity.Bus; p.bus=bus.id; p.coachSeat=i+1;
                p.pos=bus.Position(game.map); p.heading=game.map.AlongRoad(bus.x);
                p.trip=new Transfer{dir=1,from=1,to=2}; p.previous=false; p.jacket=i;
            }
            g.Follow(group[6].id);
            Chase(-58,2,6.6f);
            yield return wait; yield return wait;
            Check(g.Following.mode==Activity.Bus,"occupied vehicle");
            var centre=game.map.Ground(bus.Position(game.map),.137f);
            var mount=Object.FindObjectsByType<Transform>().Where(n=>n.name=="SkiBusInterior mount")
                .OrderBy(n=>(n.position-centre).sqrMagnitude).First();
            var parts=mount.GetComponentsInChildren<Transform>();
            for(int i=1;i<=12;i++)
            {
                var socket=parts.First(n=>n.name=="SkiBusInterior_Seat"+i);
                Check(Vector3.Distance(mount.InverseTransformPoint(socket.position),Season.BusAnchor(i))<.001f,"bus seat "+i);
            }
            var carriage=parts.First(n=>n.name=="SkiBusInterior_Carriage");
            var hinge=parts.First(n=>n.name=="SkiBusInterior_FoldSeat");
            var atRest=carriage.localPosition;
            var down=hinge.localRotation;
            Picture("busRiders");
            yield return null;
            bus.hold=4.06f;
            yield return wait;
            Check(Quaternion.Angle(down,hinge.localRotation)<.1f,"seat stays down while passenger moves");
            bus.hold=3.45f;
            yield return wait;
            Check(Quaternion.Angle(down,hinge.localRotation)>89 &&
                Mathf.Abs(Vector3.Distance(carriage.localPosition,atRest)-.557f)<.001f,"fold and slide at stop");
            Picture("door");
            yield return null;
            // Use an actual guest and imported rig in an isolated copy. Seek
            // directly to the crest of the phone gesture with no buses in sight.
            g.Play(true);
            g.Speed(0);
            game=g.Game;
            var subject=game.s.people.First(o=>o.mode==Activity.Waiting && o.id%3==1 &&
                o.trip.rank==0 && o.trip.from==1 && o.trip.dir==1);
            foreach(var coach in game.s.road) if(coach.Bus) coach.dir=-1;
            float peak=((Mathf.PI*.5f+Mathf.PI*2*20)/.39f-subject.id*2.4f)/(.85f+subject.id%7*.051f);
            game.s.elapsed=Mathf.RoundToInt(peak*Season.Hz);
            g.Follow(subject.id);
            Chase(0,-5,3.8f);
            yield return wait; yield return wait;
            bool PhoneInHand(float height)
            {
                var place=game.Terrain.Ground(subject.pos,height+(Mathf.Abs(game.Terrain.Offset(subject.pos))<8.5f?.16f:0));
                return Object.FindObjectsByType<Transform>().Any(node=>
                    node.name=="SmartphoneCamera_Grip" && Mathf.Abs(node.position.y-place.y)<.06f &&
                    Vector3.Distance(node.position,place)<.65f);
            }
            subject.profile=Profile(1);
            yield return wait;
            Check(game.Platform(subject,1).photo && PhoneInHand(1.23f),"junior raises phone to eye level");
            subject.profile=Profile(0);
            yield return wait;
            Check(PhoneInHand(1.71f),"adult raises phone to eye level");
            Picture("taking-photo");
            yield return null;
            bus=game.s.road.First(b=>b.Bus);
            bus.dir=1; bus.x=game.map.towns[1].x+14-20; bus.speed=8; bus.town=-1;
            yield return wait;
            Check(game.Platform(subject,1).wave>.9f && !PhoneInHand(1.71f),"put phone away for the shuttle");
            Picture("waving");
            yield return null;
            var inLine=game.s.people.First(o=>o.mode==Activity.Queue);
            inLine.loading=inLine.previous=false;
            inLine.onSnow=true;
            inLine.speed=0;
            game.s.elapsed=Mathf.RoundToInt((Mathf.PI*.5f+Mathf.PI*2*100-inLine.id*4)/1.12f*Season.Hz);
            g.Follow(inLine.id);
            Chase(109,8,4.2f);
            yield return wait; yield return wait;
            Check(Season.CheckBindings(inLine,game.Seconds)>.98f,"look down at bindings");
            Picture("bindings");
            yield return null;
        }
    }
}
