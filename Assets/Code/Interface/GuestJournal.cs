using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        int openProfile;
        void Journal(int profile=0)
        {
            openProfile=profile;
            resetScroll=true;
            Open("Stories");
        }
        void FollowFavourite(VisualElement bar,Visitor p)
        {
            if(p.tour?.player==true) return;
            Gap(bar);
            if(p.Instructor)
            {
                Button(bar,"Class",()=>Journal(),"positive","my-class");
                return;
            }
            if(Game.Story(p)!=null)
                Button(bar,"Journal",()=>Journal(p.profile),"positive","story");
            else
                Button(bar,"Favourite",()=>{
                    if(!Game.Pin(p)) { Notify("Guest list full. Remove a favourite in the guest journal."); return; }
                    Notify(p.name+"    Added to your guest journal");
                    Changed();
                },"invert","pin");
        }
        void Stories()
        {
            var g=Game; var s=g.s;
            var selected=s.favourites.Find(item=>item.profile==openProfile);
            if(selected!=null)
            {
                var log=selected;
                var card=Box(body,"block");
                Label(card,Season.SegmentName(log.segment).ToUpperInvariant()+"    /    "+(log.board?"BOARD":"SKIS"),"eyebrow gold");
                Label(card,log.name,"big bold");
                Label(card,(log.skill==0?"Beginner":log.skill==1?"Intermediate":"Expert")+$"    ·    {log.visits} visits    ·    {log.lessons} lessons","note");
                Label(card,log.reached==0?"Wish    "+log.Wish:"Day "+log.reached+"    "+log.Wish+"   ✓","mini gold");
                var current=g.FindGuest(log);
                if(current!=null)
                {
                    Live(card,()=>GuestStatus(current),"story mini mint");
                    Act("Follow "+current.name,()=>Follow(current.id),"primary","watch-favourite");
                    if(g.Companion(current) is Visitor mate)
                    {
                        Act("See companion    "+mate.name,()=>Follow(mate.id));
                        if(!mate.Instructor && current.school==0 && g.Story(mate)==null && log.companion==0)
                            Act("Favourite "+mate.name+" too",()=>Done(g.Pin(mate),"The journal is full"),"positive","pin-companion");
                    }
                }
                var partner=g.TravelMate(log);
                if(partner!=null) Line("Travelling with",partner.name,()=>Journal(partner.profile));
                var status=g.ReturnStatus(log);
                if(status!=null) Stat("Return",status);
                else
                {
                    Act("Invite tomorrow    "+Money(Season.InviteFee),()=>Done(g.InviteBack(log),"No room or not enough cash"),"positive","invite-back");
                    if(partner!=null && g.ReturnStatus(partner)==null)
                        Act("Invite both    "+Money(Season.InviteFee*2),()=>Done(g.InviteBack(log,true),"Need two places and enough cash"),"positive","invite-pair");
                    Note("Reserve at today's pass price. A lift must open before your guests can arrive.");
                }
                Stat("Descents since favouriting",log.laps.ToString());
                Stat("Falls",log.falls.ToString());
                Section("On the mountain");
                foreach(var entry in log.entries) Label(body,entry,"note");
                Act("All favourites",()=>Journal());
                Act("Remove from journal",()=>Ask("Remove "+log.name+"?","This erases their journal entries. Existing reservations stay in place.",()=>{
                    g.Unpin(log); Changed(); Journal();
                }),"danger");
                return;
            }
            Section("Favourites    /    "+s.favourites.Count+" of "+Season.StoryLimit);
            foreach(var log in s.favourites)
            {
                Line(log.name,g.ReturnStatus(log)??"Invite back",()=>Journal(log.profile),"positive","guest-"+log.profile);
                if(log.entries.Count>0) Label(body,log.entries[0],"story mini subtle");
            }
            if(s.favourites.Count==0)
            {
                Note("Follow someone and choose Favourite. See lessons, falls, first descents and visits across winters.");
                if(s.people.Count>0) Act("Find a guest",()=>Follow(),"primary");
            }
            Section("Ski school");
            string why=g.ClassIssue(out var school,out var route);
            if(s.classDay==s.day)
            {
                Stat("Lessons completed",()=>s.classFinishes+" / 3","teal");
                foreach(var p in s.people)
                    if(p.Instructor || p.school>0)
                    {
                        var b=Act("",()=>Follow(p.id),"spread row","pupil-"+p.id);
                        Label(b,p.name+(p.Instructor?"   /   Instructor":""),"bold");
                        Live(b,()=>p.Action,"mini teal");
                    }
                Note("Book another class tomorrow. A pupil earns the lesson at the finish.");
            }
            else if(why==null)
            {
                Note("Three pupils ride the lift with Leni and ski "+g.Trail(route.Last).name+". Pay one instructor fee. Each pupil buys a pass and pays for a completed lesson.");
                Act("Start the class    "+Money(Season.ClassFee),()=>{
                    var lead=g.BeginClass();
                    if(lead==null) { Notify("Class unavailable. Check your school and route."); return; }
                    Changed(); Speed(1); Follow(lead.id);
                },"primary large","start-class");
            }
            else
            {
                Note(why);
                if(g.Count("school")==0 && g.net.trips.Count>0) Act("Build a school",()=>AllSites("school"));
            }
            LinkPage("Bookings & staff","calendar","Bookings");
        }
    }
}
