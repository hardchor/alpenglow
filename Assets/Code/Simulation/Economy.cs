using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable]
    public sealed class Ledger
    {
        public int passes, pool, venues, buses, prizes, works, events, resale, drawn, principal, fees;
        public double running;
        public double Profit => passes+pool+venues+buses-running-events;
        public double Net => Profit+prizes-works+resale+drawn-principal-fees;
    }

    [Serializable]
    public sealed class Report
    {
        public Ledger books;
        public int day, guests, laps, meals, grooms;
        public double cash;
        public float reputation;
    }
    [Serializable] public sealed class Trophy
    {
        public int week, laps, villages, banks, rating, prize;
        public double available;
        public string medal;
    }

    public sealed partial class ResortData
    {
        public Ledger books=new();
        public List<Report> history=new();
        public bool grant;
        public int loan, principal, borrowedWeek, nextPayment;
        public int fleet, crew, shuttles=2;
        public bool hosts,maintenance;
        public int[] service=new int[8];
        public int weekStart, dayMeals, dayGrooms;
        public List<Trophy> trophies=new();
        public int[] bridges={0,0,1,0};
    }

    public sealed partial class Season
    {
        public const int MachineCost=8400, BridgeCost=4950, BusUpkeep=295;
        public const int HostCost=135, GridCost=180;
        public int StaffCost => (s.hosts?HostCost:0)+(s.maintenance?GridCost:0);
        public bool Hire(bool hosts)
        {
            if(hosts?s.hosts:s.maintenance) return false;
            if(hosts) s.hosts=true; else s.maintenance=true;
            Revision++;
            return true;
        }
        public float Daily
        {
            get {
                float cost=Overhead+StaffCost+s.fleet*395+s.crew*365+BusUpkeep*(s.shuttles-2);
                foreach(var f in index.Values) cost+=f.Daily;
                foreach(var r in s.runs) if(r.park) cost+=ParkDaily;
                return cost;
            }
        }
        public int Teams => Min(s.crew,s.fleet);
        public int Busy => s.jobs.Count;
        public double Available => s.cash-s.principal;
        public int Payment => Valley.RoundCash(s.loan*.18f);
        public int FirstDue => s.day+(s.tick>=LastLift/2 ? 1:0);
        public double AtClosing(int quote=0,float upkeep=0) => s.cash-quote-
            (s.nextPayment==s.day?Payment:0)-(Daily+upkeep)*Clamp01(1-s.tick/(float)LastLift);
        public bool CanBorrow => s.principal==0 && s.borrowedWeek!=s.week;

        bool Spend(int n, bool special=false)
        {
            if(n<0 || s.cash<n) { Notify("Not enough cash"); return false; }
            s.cash-=n;
            if (special) s.books.events+=n; else s.books.works+=n;
            return true;
        }
        void Prize(int n) { s.cash+=n; s.books.prizes+=n; }
        void Sell(int n) { s.cash+=n; s.books.resale+=n; }
        void PayTrip()
        {
            int amount=Max(0,Min(map.tripShare,map.poolLimit-s.books.pool));
            s.cash+=amount;
            s.books.pool+=amount;
        }
        public bool TakeGrant()
        {
            if(s.grant || s.cash>=6000) return false;
            s.grant=true;
            Prize(10000);
            Notify("Valley grant    +€10,000");
            return true;
        }

        public bool Borrow(int euros)
        {
            if(!CanBorrow || euros!=6000 && euros!=12000 && euros!=18000) return false;
            s.borrowedWeek=s.week;
            s.principal=s.loan=euros;
            s.nextPayment=FirstDue;
            s.cash+=euros;
            s.books.drawn+=euros;
            Notify("Expansion loan received");
            return true;
        }
        public bool Repay(bool early=true)
        {
            if(s.principal==0 || (early ? s.cash<s.principal : s.nextPayment!=s.day || !AfterHours)) return false;
            int principal=early?s.principal:s.loan/6;
            int fee=early?0:Payment-principal;
            s.cash-=principal+fee;
            s.books.fees+=fee;
            s.books.principal+=principal;
            s.principal-=principal;
            s.nextPayment++;
            if(s.principal==0) { s.loan=s.nextPayment=0; Notify("Loan repaid"); }
            return true;
        }

        public bool AdjustFleet(int amount)
        {
            if(Abs(amount)!=1) return false;
            if(amount==1)
            {
                if(s.fleet>=8 || !Spend(MachineCost)) return false;
            }
            else
            {
                if(s.fleet<=Busy) return false;
                Sell(4620);
            }
            s.fleet+=amount;
            return true;
        }
        public bool Staff(int amount)
        {
            if(Abs(amount)!=1 || s.crew+amount<Busy || s.crew+amount>8) return false;
            s.crew+=amount;
            return true;
        }

        public int Progress(int goal) => goal switch {
            0 => s.bestLifts, 1 => s.laps, 2 => s.meals, 3 => s.bestLifts, 4 => Teams,
            5 => s.bestBanks, 6 => s.bestVillages, 7 => s.lessons, 8 => s.laps, 9 => s.bestVillages, _=>0
        };
        void RewardGoals()
        {
            int rewards=0;
            while(s.goals<map.goals.Length && Progress(s.goals)>=map.goals[s.goals].target)
                rewards+=map.goals[s.goals++].prize;
            if(rewards==0) return;
            Prize(rewards);
            Notify($"Goal complete    +€{rewards:N0}");
        }
        public int Stars
        {
            get {
                int n=0, l=0;
                foreach(var id in net.active)
                    if(Trail(id)!=null) n++; else l++;
                if(n<2 || s.reputation<60) return 1;
                if(n<4 || Count("cafe")==0 || s.reputation<72 || l<2) return 2;
                if(n<6 || Count("school")==0 || s.guests<180 || s.reputation<77) return 3;
                return n>=8 && l>=4 && Count("lodge")>=2 && s.guests>=450 && s.reputation>=84 ? 5 : 4;
            }
        }
        public Trophy Target(int tier)
        {
            int growth=Min(3,s.week-1);
            return tier switch {
                1=>new Trophy{medal="Bronze",laps=150+65*growth,villages=1,banks=1,rating=55,prize=2200},
                2=>new Trophy{medal="Silver",laps=375+95*growth,villages=2,banks=2,rating=66,prize=4900},
                _=>new Trophy{medal="Gold",laps=650+160*growth,villages=3,banks=2,rating=76,prize=9200}
            };
        }
        public Trophy Cup()
        {
            int villages=0,north=0,south=0;
            for(int i=0;i<8;i+=2)
            {
                if(s.service[i]+s.service[i+1]>=5) villages++;
                north+=s.service[i]; south+=s.service[i+1];
            }
            var cup=new Trophy {week=s.week,laps=s.laps-s.weekStart,villages=villages,banks=(north>=5?1:0)+(south>=5?1:0),
                rating=Valley.RoundCash(s.reputation),available=Available,medal="Unplaced"};
            for(int i=1;i<=3;i++)
            {
                var t=Target(i);
                if(cup.laps<t.laps || cup.villages<t.villages || cup.banks<t.banks || cup.rating<t.rating || Available<0) break;
                cup.medal=t.medal;
                cup.prize=t.prize;
            }
            return cup;
        }
        void StartDay()
        {
            SettleCareer();
            s.history.Insert(0,new Report { day=s.day,books=s.books,cash=s.cash,guests=s.dayGuests,laps=s.dayLaps,
                meals=s.dayMeals,grooms=s.dayGrooms,reputation=s.reputation });
            if(s.history.Count>14) s.history.RemoveAt(14);
            s.books=new Ledger();
            s.tick=0;
            s.day++;
            if(WinterDay(s.day)==1) s.hosts=s.maintenance=false;
            NewArrivals();
            HourlyWind();
            s.dayGuests=s.dayLaps=s.dayMeals=s.dayGrooms=0;
            foreach(var f in index.Values) f.soldToday=f.visitsToday=0;
            foreach(var l in s.lifts) l.boardedToday=0;
            if(WeekDay==1)
            {
                var cup=Cup();
                s.trophies.Insert(0,cup);
                if(s.trophies.Count>12) s.trophies.RemoveAt(12);
                s.weekStart=s.laps;
                s.week++;
                Array.Clear(s.service,0,s.service.Length);
                Prize(cup.prize);
                Notify($"Glemmtal Cup    {cup.medal}    +€{cup.prize:N0}");
            }
            else Notify($"Day {s.day}    {Weather.name}");
        }
    }
}
