using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void BroadcastCard()
        {
            var g=Game; var c=g.s.career;
            if(c.bid==0 && !g.CanBid) return;
            Section("Live broadcast    /    "+g.RivalName);
            if(g.WeekDay<3)
            {
                if(c.bid!=0) Stat("Your bid",Money(c.bid),"gold");
                else
                {
                    Note("Contribute to the broadcast by the end of day two. The higher offer wins. You can also keep the event local.");
                    int lo=Valley.RoundCash(g.Fixture.prize*.28f),hi=Valley.RoundCash(g.Fixture.prize*.72f);
                    Stat("Rival estimate",Money(lo)+" – "+Money(hi));
                    foreach(bool high in new[]{false,true})
                    {
                        int price=g.BroadcastPrice(high);
                        Line(high?"Guarantee coverage":"Bid low",Money(price),()=>Done(g.Bid(high),"Check the bid deadline and balance"),
                            high?"positive":"",high?"bid-high":"bid-low").SetEnabled(g.s.cash>=price);
                    }
                }
                Note("Results at dawn on day three. Losing bids are returned. The winner pays even if the event falls short.");
            }
            else
            {
                Stat("Your offer   /   Rival",Money(c.bid)+"   /   "+Money(g.RivalBid));
                if(c.bid<=g.RivalBid) { Note(g.RivalName+" won. Your contribution was returned."); return; }
                if(c.sponsored) { Stat("Broadcast bonus",Money(g.BroadcastPrize)+"   +6 pts","gold"); return; }
                if(g.WeekDay>5) { Note("The broadcast deadline passed. The ordinary prize still applies."); return; }
            }
            Note("Coverage raises demand by 18% until you win or day five ends. Win by then for an extra "+Money(g.BroadcastPrize)+" and six league points.");
        }

        void Firsts()
        {
            var g=Game; var c=g.s.career;
            Section("First summit");
            if(c.summitDay>0)
                Note(c.pioneer+" took the first ride up "+c.summit+" on day "+c.summitDay+". You earned five league points.");
            else
            {
                var lift=g.s.lifts.Find(l=>g.PeakLine(l));
                if(lift==null)
                    Line("Build above 120 m gain","Land rights",()=>ShowCareer(1),"positive","to-ridge");
                else Act("Watch "+lift.name,()=>Track(Watch.Lift,lift.id),"positive","first-ascent");
                Note("Earn five points when the first guest reaches the top of a high lift.");
            }
            Stat("Broadcasts delivered",()=>c.broadcasts.ToString());
            Section("Village celebrations");
            Note("Every guest who reaches a lift summit counts towards the celebrations in the village below.");
            for(int i=0;i<4;i++)
            {
                int town=i;
                int level=g.VillageLevel(town);
                Line(map.towns[town].name,Season.VillageStage(level),()=>{
                    SeeTown(town); range=91; pitch=27; Open(null);
                },"","village-view-"+town);
                if(level<3)
                {
                    Stat(Season.VillageStage(level+1),()=>c.village[town]+" / "+Season.VillageNext(level));
                    Meter(()=>c.village[town]/(float)Season.VillageNext(level));
                }
            }
        }
    }
}
