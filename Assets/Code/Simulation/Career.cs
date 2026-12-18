using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable] public sealed class WinterRecord
    {
        public int winter,style,points,rival,days,events,rank,guests;
        public double net;
    }

    // Only the career slot opts in. Unity can materialise a null inline class on reload.
    [Serializable] public sealed class Career
    {
        public bool active;
        public int narrationHeard;
        public int style,rights,leased,rank,openDays,points,rivalPoints,styleCount;
        public int eventDay,eventToday,previousPoints,previousRival,previousStyle;
        public int initialGuests,styleDays,bid,broadcasts,summitDay;
        public int[] village=new int[4];
        public bool sponsored;
        public string summit,pioneer;
        public double initialNet;
        public List<WinterRecord> history=new();
    }

    public sealed partial class ResortData
    {
        public Career career;
    }

    public sealed partial class Season
    {
        public bool InCareer=>s.career?.active==true;
        public const int Ridge=4,Home=2;
        public const float HighLine=120;
        public static Season Found(Valley valley,uint? seed=null)
        {
            var g=new Season(valley,winterSeed:seed);
            if(!g.Build(0)) throw new InvalidDataException(g.Message);
            var s=g.s;
            // The previous operator paid for the line. The first grant is already spent.
            s.books=new Ledger();
            s.cash=11500;
            s.goals=1;
            s.lifts[0].wear=68;
            s.career=new Career {active=true,rights=1<<Home,initialNet=s.cash};
            return g;
        }
        void CheckCareerData()
        {
            if(!InCareer) return;
            var c=s.career;
            if((uint)c.style>4 || (uint)c.rank>4 || (c.rights&~31)!=0 || !HasRight(Home) ||
                (c.leased&~c.rights)!=0 || (c.leased&(1<<Home))!=0 || (uint)c.openDays>28 ||
                c.styleDays<0 || c.styleDays>c.openDays || c.styleCount<0 || c.points<0 || c.rivalPoints<0 ||
                !double.IsFinite(c.initialNet) || c.initialGuests<0 || c.initialGuests>s.guests ||
                c.eventDay<0 || c.eventDay>s.day || (uint)c.eventToday>15 ||
                c.history==null || c.history.Count>24) throw new InvalidDataException("Career record");
            CheckLeague();
            int next=WinterNumber;
            foreach(var y in c.history)
            {
                if(y==null || y.winter!=--next || (uint)y.style>4 || (uint)y.days>28 || (uint)y.rank>4 ||
                   (uint)y.events>4 || !double.IsFinite(y.net)) throw new InvalidDataException("Winter record");
            }
        }

        public static string StyleName(int style)=>style switch {
            1=>"Family mountain",2=>"Race valley",3=>"Grand hotels",4=>"After dark",_=>"Independent"
        };
        public static string StyleTask(int style)=>style switch {
            1=>"Lessons",2=>"Sport or expert descents",3=>"Room sales",4=>"Bar sales or late passes",_=>"Choose a specialty"
        };
        public int StyleGoal(int style)
        {
            int target=style switch { 1=>24,2=>55,3=>46,4=>80,_=>0 };
            return RoundToInt(target*(1+(InCareer?s.career.rank*.1f:0)));
        }
        public static string RankName(int rank)=>rank switch {
            1=>"Village favourite",2=>"Regional resort",3=>"International resort",4=>"Alpine capital",_=>"Local hill"
        };
        public bool ChooseStyle(int style)
        {
            if(!InCareer || s.career.style!=0 || style<1 || style>4) return false;
            s.career.style=style;
            Revision++;
            Notify(StyleName(style)+"    Winter "+WinterNumber);
            return true;
        }
        void StyleCredit(int style)
        {
            if(InCareer && s.career.style==style && ++s.career.styleCount==StyleGoal(style))
                Notify(StyleName(style)+"    Daily target met");
        }

        public bool HasRight(int id)=>!InCareer || (s.career.rights&(1<<id))!=0;
        public string LandName(int id)=>id==Ridge?"High ridge":map.towns[id].name;
        public int RequiredLaps(int id)=>id switch { 0=>250,1=>20,3=>80,Ridge=>100,_=>0 };
        public int LandPrice(int id)=>id switch { 0=>34000,1=>12500,3=>21000,Ridge=>28500,_=>0 };
        public int LeasePrice(int id)=>LandPrice(id)/5;
        public int Rent(int id)=>LandPrice(id)/25;
        public bool Acquire(int id,bool lease)
        {
            if(!InCareer || (uint)id>Ridge || HasRight(id) || s.laps<RequiredLaps(id) ||
               !Spend(lease?LeasePrice(id):LandPrice(id))) return false;
            s.career.rights|=1<<id;
            if(lease) s.career.leased|=1<<id;
            Revision++;
            Notify(LandName(id)+(lease?"    Lease signed":"    Rights secured"));
            return true;
        }
        public bool BuyOut(int id)
        {
            if(!InCareer || (uint)id>Ridge || (s.career.leased&(1<<id))==0 || !Spend(LandPrice(id)-LeasePrice(id))) return false;
            s.career.leased&=~(1<<id);
            Revision++;
            Notify(LandName(id)+"    Lease bought out");
            return true;
        }
        public int MissingRight(Route l)
        {
            if(!InCareer || l==null) return -1;
            int town=map.District(l.bottom.x);
            if(!HasRight(town)) return town;
            return !HasRight(Ridge) && map.Height(l.top)-map.Height(l.bottom)>HighLine?Ridge:-1;
        }
        public int ServicePrice(Lift l)=>Valley.RoundCash(l.cost*(.04f+.0035f*l.wear)*(1-.05f*(InCareer?s.career.rank:0)));
        public bool ServiceLift(Lift l)
        {
            if(!InCareer || l==null || Chair(l.id)!=l || l.wear==0 || !Spend(ServicePrice(l))) return false;
            l.wear=0;
            Revision++;
            Notify(l.name+"    Full speed restored");
            return true;
        }
        public int LandRent
        {
            get {
                if(!InCareer) return 0;
                int rent=0;
                for(int i=0;i<=Ridge;i++) if((s.career.leased&(1<<i))!=0) rent+=Rent(i);
                return rent;
            }
        }
        public int Overhead
        {
            get {
                if(!InCareer) return 0;
                int cost=1150+LandRent;
                foreach(var l in s.lifts) cost+=(l.closed?240:910)+l.wear*5;
                return cost;
            }
        }
        // A weekly advertised pass price, stable through reloads. No draws from the guest RNG.
        public string RivalName=>(WinterNumber%3) switch { 1=>"Hochalm West",2=>"Sonnenfels",_=>"Eisgrat" };
        public int RivalFare=>43+(int)(unchecked(s.winter.seed+19u*(uint)s.week)%19u);
        public float Competition=>!InCareer?1:Clamp(1+(RivalFare-s.fare)*.015f,.56f,1.14f)*(Broadcasting?1.18f:1);
        public int RivalToday=>10+Min(3,WinterNumber-1)+(RivalFare<49?2:0)+(ForecastFor(s.day).cm>=8?2:0);
        public int OperatingPoints
        {
            get {
                if(!InCareer || s.dayLaps==0) return 0;
                int points=1+Min(6,s.dayLaps/35)+(s.reputation>=78?3:s.reputation>=67?1:0);
                if(s.career.style!=0 && s.career.styleCount>=StyleGoal(s.career.style)) points+=4;
                if(s.books.Profit>=0) points+=2;
                return points;
            }
        }
        public int RankDays=>s.career.rank switch { 0=>6,1=>12,2=>18,_=>22 };
        public int RankVillages=>Min(4,s.career.rank+1);
        public int RankEvents=>Min(4,s.career.rank+1);
        public bool PromotionReady=>InCareer && s.career.rank<4 && s.career.openDays>=RankDays &&
            s.bestVillages>=RankVillages && WinterWins>=RankEvents && Available>=0 &&
            (s.career.rank<2 || s.career.points>s.career.rivalPoints);
        void SettleCareer()
        {
            if(!InCareer) return;
            var c=s.career;
            foreach(var lift in s.lifts)
                if(lift.boardedToday>0) lift.wear=Min(100,lift.wear+1+Min(8,lift.boardedToday/30));
            SettleBid();
            if(s.dayLaps>0) c.openDays++;
            c.points+=c.previousPoints=OperatingPoints;
            c.rivalPoints+=c.previousRival=RivalToday;
            c.previousStyle=c.styleCount;
            if(c.style!=0 && c.styleCount>=StyleGoal(c.style)) c.styleDays++;
            c.styleCount=0;
            if(WinterDay(s.day)!=28) return;
            if(PromotionReady) c.rank++;
            c.history.Insert(0,new WinterRecord { winter=WinterNumber,style=c.style,points=c.points,
                rival=c.rivalPoints,events=WinterWins,days=c.openDays,rank=c.rank,
                guests=s.guests-c.initialGuests,net=Available-c.initialNet });
            if(c.history.Count>24) c.history.RemoveAt(24);
            c.initialNet=Available;
            c.initialGuests=s.guests;
            c.style=c.styleDays=c.points=c.rivalPoints=c.openDays=0;
        }
    }
}
