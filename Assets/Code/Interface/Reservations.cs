using System.Linq;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        void BookingPanel()
        {
            var g=Game; var s=g.s; var book=s.stays;
            int day=s.day+1;
            Section($"{Season.Chapter(day)}    /    Day {day}");
            Live(body,()=>$"{book.next.Count} booked tomorrow","big bold");
            Stat("Booking limit",()=>g.BookingLimit.ToString());
            Stat("Arrived   /   Returning",()=>$"{book.arrivals}   /   {book.regulars}");
            Stat("Still to arrive",()=>book.due.Count.ToString());
            Stat("Lessons  /  Promotions",()=>$"{s.lessons}   /   {book.graduates}");
            Section("Hotels    /    Beds");
            foreach(var b in s.buildings)
            {
                if(b.type!="lodge") continue;
                var row=Act("",()=>Inspect(b.id),"spread row","hotel-"+b.id);
                Label(row,b.name,"bold");
                Live(row,()=>b.Open?$"{b.occupied} / {b.Beds} here":"Closed","teal mini");
                Live(body,()=>$"{g.ReservedBeds(b)} reserved for tomorrow","mini");
            }
            if(g.Count("lodge")==0) Act("Find a hotel site",()=>AllSites("lodge"),"positive","book-hotel");
            Section("Winter staff");
            Note("Pay during operating hours through day "+(s.day+28-Season.WinterDay(s.day))+".");
            Contract(true,"Guest hosts","Increase demand and accept eight more bookings.",Season.HostCost);
            Contract(false,"Grid crew","Raise the grid warning threshold by eight.",Season.GridCost);
            Section("Tomorrow’s visitors");
            Note("Share of interest from new visitors. Confirmed bookings come first.");
            string[] hints={"Gentle pistes, lessons and value rooms","Long descents, steep runs and powder",
                "Gondolas, restaurants and premium rooms","Bars, live music and more buses","Short queues and low fares"};
            var appeal=g.Appeal(day);
            reads.Add(()=>appeal=g.Appeal(day));
            for(int i=0;i<hints.Length;i++)
            {
                int n=i;
                Stat(Season.SegmentName((GuestKind)n),()=>$"{RoundToInt(100f*appeal[n]/appeal.Total)}%","teal");
                Meter(()=>appeal[n]/(float)appeal.Total);
                Label(body,hints[i],"mini");
            }
            Section("On the mountain");
            var visitors=s.people.Where(p=>p.visits>1 || p.group!=0 || p.lessons>0)
                .OrderByDescending(p=>p.visits).ThenByDescending(p=>p.lessons).Take(8).ToList();
            if(visitors.Count==0) Note("Follow families, friends and returning guests here.");
            foreach(var p in visitors)
            {
                var row=Act("",()=>Follow(p.id),"spread row","profile-"+p.id);
                Label(row,p.name,"bold");
                Label(row,Season.SegmentName(p.segment),"mini teal");
                Live(body,()=>(g.Companion(p) is Visitor other?"With "+other.name+"    ":"")+
                    $"{p.visits} visits   /   {p.lessons} lessons","mini");
            }
            Pair("All guests",()=>Open("Guests"),"Guest book",()=>Open("Reviews"));
        }
        void Contract(bool hosts,string name,string benefit,int cost)
        {
            bool hired=hosts?Game.s.hosts:Game.s.maintenance;
            if(hired) Stat(name+" on duty",Money(cost)+"/day","teal");
            else Act("Hire "+name.ToLowerInvariant()+"    "+Money(cost)+"/day",()=>Done(Game.Hire(hosts)),
                "","hire-"+(hosts?"hosts":"grid"));
            Label(body,benefit,"mini");
        }

        Visitor ReviewedBy(Review r)
            => Game.s.people.Find(p=>r.person==p.id || r.profile>0 && r.profile==p.profile);
    }
}
