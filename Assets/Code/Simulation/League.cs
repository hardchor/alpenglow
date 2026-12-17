using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // A broadcast is optional. The ordinary fixture, qualification and prize
    // are still available to a resort that keeps the event local.
    public sealed partial class Season
    {
        public int BroadcastPrice(bool high)=>Valley.RoundCash(Fixture.prize*(high?.8f:.44f));
        public int BroadcastPrize=>Valley.RoundCash(Fixture.prize*1.35f);
        public int RivalBid
        {
            get
            {
                uint roll=unchecked((s.winter.seed^0x9e3779b9u)*(uint)(s.week*197+19));
                roll^=roll>>13;
                return Valley.RoundCash(Fixture.prize*(.28f+.01f*(roll%45)));
            }
        }
        public bool CanBid=>InCareer && Entered && WeekDay<=2 && s.career.bid==0;
        public bool Broadcasting=>InCareer && s.career.bid>RivalBid && WeekDay>=3 && WeekDay<=5 && !Won;
        public bool Bid(bool high)
        {
            int amount=BroadcastPrice(high);
            if(!CanBid || !Spend(amount,true)) return false;
            s.career.bid=amount;
            Revision++;
            Notify("Broadcast bid submitted    Opened on day three of the week");
            return true;
        }

        void SettleBid()
        {
            var c=s.career;
            if(WeekDay==2 && c.bid!=0 && c.bid<=RivalBid)
            {
                Prize(c.bid);
                Notify(RivalName+" won the broadcast    Bid returned");
            }
            if(WeekDay==7) { c.bid=0; c.sponsored=false; }
        }
        void BroadcastResult()
        {
            if(!InCareer || s.career.bid<=RivalBid || WeekDay<3 || WeekDay>5 || s.career.sponsored) return;
            s.career.sponsored=true;
            s.career.broadcasts++;
            s.career.points+=6;
            Prize(BroadcastPrize);
        }
        void CheckLeague()
        {
            var c=s.career;
            if(c.bid!=0 && (!Entered || c.bid!=BroadcastPrice(false) && c.bid!=BroadcastPrice(true)) ||
                c.sponsored && (!Won || c.bid<=RivalBid) || c.broadcasts<0 || c.broadcasts>s.week ||
                c.summitDay<0 || c.summitDay>s.day || c.summitDay!=0 &&
                (string.IsNullOrEmpty(c.summit) || c.summit.Length>80 || string.IsNullOrEmpty(c.pioneer) || c.pioneer.Length>80) ||
                c.village==null || c.village.Length!=4 || Array.Exists(c.village,n=>n<0))
                throw new InvalidDataException("Career milestones");
        }

        public int VillageLevel(int i)
        {
            if(!InCareer) return 0;
            int n=s.career.village[i];
            return n>=500?3:n>=180?2:n>=40?1:0;
        }
        public static string VillageStage(int stage)=>stage switch
            { 1=>"Village flags",2=>"Festoon lights",3=>"Festival street",_=>"Village" };
        public static int VillageNext(int stage)=>stage switch {0=>40,1=>180,_=>500};
        public bool PeakLine(Lift line)=>map.Height(line.top)-map.Height(line.bottom)>HighLine;
        // Count actual arrivals, never a purchase, ticket sale, or stranded skier.
        void FirstAscent(Lift line,Visitor rider)
        {
            if(!InCareer || rider.Instructor) return;
            int id=map.District(line.bottom.x);
            var c=s.career;
            int n=++c.village[id];
            if(n==40 || n==180 || n==500)
            {
                Revision++;
                Notify(LandName(id)+"    "+VillageStage(VillageLevel(id)));
            }
            if(c.summitDay>0 || !PeakLine(line)) return;
            c.summitDay=s.day;
            c.summit=line.name;
            c.pioneer=rider.name;
            c.points+=5;
            Revision++;
            Notify(rider.name+" reached "+line.name+"    First summit    +5 pts");
        }
    }
}
