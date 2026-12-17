using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Review
    {
        public long elapsed;
        public int profile;
        public bool invited;
        public int person, venue, lift, run, mood, wait, fare, points, day, queue;
        public string clock, name, piste, cause, wish;
    }

    public sealed partial class ResortData
    {
        public List<Review> reviews=new();
    }

    public sealed partial class Season
    {
        public int Booked(int building)
        {
            int n=0;
            foreach(var p in s.people) if(p.service==building) n++;
            return n;
        }
        public bool SetPrice(Building b,int tariff)
        {
            if(b==null || !b.spec.Service || b.type=="bench" || tariff<0 || tariff>2 || Get(b.id)!=b) return false;
            b.tariff=tariff;
            return true;
        }
        string Wish(Visitor p)
        {
            if(!p.trained && p.skill==0 && (p.laps==1 || p.id%4==0)) return "school";
            if(!p.rented && p.laps==1 && p.id%3==0) return "rental";
            if(p.laps>=p.limit) return p.id%3==0?"lodge":"bar";
            return "cafe";
        }
        Building ChooseVenue(Visitor p,string want,out string reason,out float penalty,bool night=false)
        {
            bool nearby=false;
            Building best=null;
            float top=float.NegativeInfinity;
            bool lunch=Hosting("lunch");
            foreach(var b in s.buildings)
            {
                if(b.plaza!=0 || !b.Open || !b.spec.Service || map.Bank(b.pos)!=map.Bank(p.pos) ||
                    night && b.type!="bar" && b.type!="lodge") continue;
                float distance=Dist(b.pos,p.pos);
                if(b.type=="lodge" && p.hotel!=0) continue;
                if(distance>=93 || b.type=="school" && (p.trained || p.skill==2) || b.type=="rental" && p.rented) continue;
                nearby=true;
                int booked=Booked(b.id);
                if(booked>=b.Seats) continue;
                bool food=b.type=="cafe" || b.type=="bar";
                float score=(b.id==p.meet?7:0)+(b.id==p.favorite?3:0)+
                    (p.segment==GuestKind.Luxury && b.type=="restaurant"?3:0)+(b.type=="bar"?Rush*(b.tariff==2?3:1.75f):0)+(b.type==want?4:0)+
                    (lunch && food?6:0)+(food?.6f:0)-b.tariff*.52f-distance/110-booked*.06f+Random01()*.95f;
                if(score>top) { top=score; best=b; }
            }
            penalty=11;
            reason=nearby?"Full venues":"No nearby stop";
            if(best==null) return null;
            bool preferred=best.type==want;
            var tariff=map.tariffs[best.tariff];
            float bonus=best.type=="bar"?Rush*(best.tariff==2?.35f:.14f):0;
            float chance=Clamp(tariff.chance+bonus+(preferred?.15f:0)+(lunch?.25f:0),0,.985f);
            reason=tariff.mood<0?"Venue prices":preferred?"Great run":"Missing favourite";
            penalty=(preferred?-3:2)-tariff.mood;
            return Random01()<chance?best:null;
        }
        Building Review(Visitor p,Piste r)
        {
            string wish=p.segment==GuestKind.Friends && Rush>.3f?"bar":Hosting("lunch")?"cafe":Rush>0 && Random01()<Rush*.66f?"bar":Wish(p);
            string reason=p.mealMood<0?"Venue prices":"Great run";
            float loss=-3-p.mealMood;
            Building offer=p.meal>0?null:ChooseVenue(p,wish,out reason,out loss);
            float mood=98+(p.trained?6:0)+(p.rented?3:0);
            float largest=0;
            string complaint="Great run";
            void Deduct(float penalty,string issue)
            {
                mood-=penalty;
                if(penalty>largest) { largest=penalty; complaint=issue; }
            }
            Deduct((100-r.quality)*.34f,"Worn piste");
            Deduct(p.delay*.68f,"Lift queue");
            Deduct(Min(16,Max(0,p.rideWait-48)*.18f),"Bus wait");
            Deduct(Max(0,r.Grade-p.skill)*6,"Too steep");
            Deduct(Max(0,p.passPrice-58)*.55f,"Pass price");
            Deduct(p.sore?9:0,"Fall");
            Deduct(loss,reason);
            p.mood=Clamp(Valley.RoundCash(mood),15,100);
            if(p.mood>=90 || largest<7 && p.mood>=80) complaint=reason=="Missing favourite"?reason:"Great run";
            s.reviews.Insert(0,new Review {elapsed=s.elapsed,person=p.id,profile=p.profile,name=p.name,day=s.day,clock=Clock,run=r.id,piste=r.name,
                lift=p.lastLift,venue=p.meal>0?p.meal:offer?.id??0,cause=complaint,wish=wish,mood=p.mood,
                queue=RoundToInt(p.delay),wait=RoundToInt(p.rideWait),points=RoundToInt(largest),fare=p.passPrice});
            if(s.reviews.Count>60) s.reviews.RemoveAt(60);
            p.rideWait=0; p.meal=p.mealMood=0;
            return offer;
        }
        void Reserve(Visitor p,Building b)
        {
            p.service=b.id;
            p.quote=b.Price(map);
            p.menu=b.tariff;
            p.speed=Min(p.speed,8.5f);
            p.bank=0;
            p.returning=false;
            p.Enter(Activity.Visit);
        }
        bool OfferPlaza(Visitor p,Piste run)
        {
            if(p.meal!=0 || !Accepting(run)) return false;
            foreach(var q in s.buildings)
            {
                if(q.run!=run.id || q.id==p.tried || !q.Open || !q.OnLeg(p.Leg) || p.metres<q.along-6 || p.metres>=q.along-3)
                    continue;
                p.tried=q.id;
                if(p.tour!=null)
                {
                    var venue=Shop(p.tour.Current.stop);
                    if(venue==null || venue.plaza!=q.id) return false;
                    if(!venue.Open || Booked(venue.id)>=venue.Seats)
                    {
                        if(p.tour.player) Notify(venue.name+"    No seats available");
                        return false;
                    }
                    p.plaza=q.id;
                    Reserve(p,venue);
                    return true;
                }
                float lunch=Hosting("lunch")?1:Clamp01(1-Abs(Hours-4.5f)/2.3f),late=Clamp01((Hours-5.5f)/2.5f);
                Building best=null;
                float weight=0;
                foreach(var b in s.buildings)
                {
                    if(b.plaza!=q.id || !b.Open || Booked(b.id)>=b.Seats) continue;
                    float pull=b.type=="restaurant"?.51f+lunch*1.9f:b.type=="bar"?.42f+late*2.15f:1.04f-.45f*late;
                    float ticket=pull*map.tariffs[b.tariff].chance;
                    weight+=ticket;
                    if(Random01()*weight<ticket) best=b;
                }
                if(best==null || Random01()>=Min(.87f,map.tariffs[best.tariff].chance*(.50f+.32f*lunch+.25f*late+Min(.19f,weight*.12f))))
                    return false;
                p.plaza=q.id;
                Reserve(p,best);
                return true;
            }
            return false;
        }
        void Visit(Visitor p)
        {
            var b=Shop(p.service);
            if(p.mode==Activity.Break)
            {
                if(p.time>=p.recovery || s.tick>=LastDance) ContinueTrip(p);
                return;
            }
            if(b==null || !b.Open || s.tick>=LastDance) { ContinueTrip(p); return; }
            if(p.plaza!=0 && !p.returning)
            {
                if(!Walk(p,Shop(p.plaza).pos,5.25f,3.8f)) return;
                p.returning=true;
                p.detour=null;
            }
            var door=b.Local(0,b.spec.size*.88f+1.4f);
            if(Dist(p.pos,door)<4.2f || Abs(map.Offset(p.pos))<39) p.onSnow=false;
            if(!Walk(p,door,p.onSnow?3.9f:2.55f,1.12f)) return;
            p.onSnow=false;
            p.seat=0;
            for(int i=0;i<b.Seats;i++)
            {
                bool empty=true;
                foreach(var other in s.people) if(other!=p && other.mode==Activity.Break && other.service==b.id && other.seat==i)
                    { empty=false; break; }
                if(empty) { p.seat=i; break; }
            }
            p.speed=0;
            p.Enter(Activity.Break);
            p.recovery=8+Random01()*13;
            if(b.spec.Food)
            {
                s.meals++; s.dayMeals++;
                Credit(0);
                if(p.plaza!=0) { p.meal=b.id; p.mealMood=map.tariffs[p.menu].mood; }
            }
            RememberVisit(p,b);
            if(b.type=="rental") p.rented=true;
            Sale(b,p.quote);
            p.quote=0;
        }
        void Rejoin(Visitor p)
        {
            var plaza=Shop(p.plaza);
            var r=Trail(p.Leg.run);
            if(!p.returning)
            {
                if(!Walk(p,plaza.pos,2.7f,4.55f)) return;
                p.onSnow=true;
                p.returning=true;
                p.detour=null;
            }
            float d=plaza.along+17;
            if(!Walk(p,r.path.Point(d,plaza.side*r.width*.29f),4.13f,1.9f)) return;
            p.plaza=0;
            BeginRun(p,d,true);
        }
    }
}
