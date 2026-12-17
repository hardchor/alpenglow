using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        readonly List<(Vector2 point,Vector2 facing,int side,bool chalet)> walks=new();

        void VillageWalks()
        {
            void Add(Vector2 point,Vector2 facing,bool chalet)
            {
                if(paths.Blocked(point) || snow.At(point)?.edge>.2f) return;
                int side=map.Bank(point);
                float y=map.Offset(point);
                if(side<0?y> -8.8f:y<22.6f) return;
                float dx=point.x-map.towns[map.District(point.x)].x;
                if(Abs(dx)<20 && Abs(y)<30 || Abs(dx-43)<9) return;
                foreach(var c in clubs) if((point-c.at).sqrMagnitude<15.8f*15.8f) return;
                foreach(var place in walks) if((point-place.point).sqrMagnitude<3.15f*3.15f) return;
                walks.Add((point,facing,side,chalet));
            }
            foreach(var house in map.village)
            {
                if(house.church || !string.IsNullOrEmpty(house.apres) || Abs(map.Offset(house.at))>44) continue;
                var dir=Valley.Forward(house.yaw);
                var door=house.at+dir*(house.radius+2.42f);
                if(map.Bank(door)==map.Bank(house.at)) Add(door,-dir,true);
            }
            var rnd=new System.Random(6132);
            for(int side=-1;side<=1;side+=2)
                for(float x=-1060;x<1060;x+=3.8f+5.4f*(float)rnd.NextDouble())
                {
                    float d=side<0?-9.2f-(float)rnd.NextDouble()*7:23+(float)rnd.NextDouble()*7;
                    Add(map.Beside(x,d),map.AlongRoad(x)*-side,false);
                }
        }

        bool Destination(Visitor p)
        {
            if(walks.Count==0) VillageWalks();
            bool visiting=Random01()<.58f;
            int side=map.Bank(p.pos);
            float reach=Max(148,Abs(map.Offset(p.pos))+50);
            float best=float.PositiveInfinity;
            bool found=false;
            foreach(var place in walks)
            {
                if(place.side!=side) continue;
                float gap=Dist(p.pos,place.point);
                if(gap<9 || gap>reach || gap>best) continue;
                bool taken=false;
                foreach(var other in s.people)
                {
                    if(other==p || other.indoors) continue;
                    if(other.mode==Activity.Rest && other.hasWalk && (other.stroll-place.point).sqrMagnitude<8 ||
                        other.PhysicallyHere && (other.pos-place.point).sqrMagnitude<2.4f)
                    { taken=true; break; }
                }
                if(taken) continue;
                float score=gap+Random01()*34+(visiting==place.chalet?0:34);
                if(score>=best) continue;
                p.stroll=place.point; p.look=place.facing; p.doorstep=place.chalet;
                best=score; found=true;
            }
            if(!found) return false;
            p.hasWalk=true;
            p.nextWalk=p.time+56+Random01()*13;
            p.detour=null;
            return true;
        }

        void Rest(Visitor p)
        {
            // Doorways can be reused by other guests while a visitor warms up inside.
            bool reopening=net.trips.Count>0;
            if(p.indoors && (reopening || p.stay<=Dt))
                foreach(var other in s.people)
                    if(other!=p && other.PhysicallyHere && (p.pos-other.pos).sqrMagnitude<1.55f*1.55f) return;
            p.delay-=Dt;
            if(p.delay<=0)
            {
                if(reopening) { PlanTrip(p); return; }
                if(p.time>130+p.id*31%89) { GoHome(p); return; }
                p.delay=.85f+Random01()*3.8f;
            }
            if(p.stay>0)
            {
                p.stay-=Dt;
                p.speed=0;
                p.heading=Vector2.Lerp(p.heading,p.look,.14f).normalized;
                if(p.stay<=0) p.indoors=p.hasWalk=false;
                return;
            }
            if(!p.hasWalk || p.time>=p.nextWalk || paths.Blocked(p.stroll))
            {
                if(p.restDay!=s.day)
                {
                    p.restDay=s.day;
                    var venue=ChooseVenue(p,Wish(p),out _,out _);
                    if(venue!=null) { Reserve(p,venue); return; }
                    if(Invite(p)) return;
                }
                if(!Destination(p)) { GoHome(p); return; }
            }
            if(Abs(map.Offset(p.pos))<39) p.onSnow=false;
            if(!Walk(p,p.stroll,p.onSnow?3.9f:2.55f,p.doorstep?1.1f:.77f)) return;
            p.indoors=p.doorstep; p.onSnow=false; p.speed=0;
            p.stay=p.indoors?9+22*Random01():1+3.5f*Random01();
        }
    }
}
