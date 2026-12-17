using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    [Serializable] public sealed class GuestStory
    {
        public int profile,jacket,skill,visits,lessons,lastDay,grades,laps,falls;
        public int companion,ambition,reached,favorite;
        public string Wish=>ambition switch {
            1=>"Graduate to intermediate",2=>"Complete a red run",3=>"Conquer a black run",
            4=>"Share a meal with a friend",5=>"Come back for another visit",_=>"Finish a descent"
        };
        public GuestKind segment;
        public string name;
        public bool board;
        public List<string> entries=new();
        public void Update(Visitor p)
        {
            skill=p.skill; visits=p.visits; lessons=p.lessons;
            lastDay=p.arrived; segment=p.segment; favorite=p.favorite;
        }
    }

    public sealed partial class ResortData
    {
        public List<GuestStory> favourites=new();
        public int classDay,classFinishes;
    }

    public sealed partial class Season
    {
        public const int StoryLimit=8,InviteFee=80,ClassFee=280;
        void RestoreStories()
        {
            s.favourites??=new();
            if(s.favourites.Count>StoryLimit || s.classDay<0 || s.classDay>s.day || (uint)s.classFinishes>3)
                throw new InvalidDataException("Guest journal");
            var ids=new HashSet<int>();
            foreach(var story in s.favourites)
                if(story==null || story.profile<=0 || story.profile>s.visitorId || !ids.Add(story.profile) ||
                   string.IsNullOrEmpty(story.name) || story.name.Length>64 || story.visits<1 ||
                   story.companion<0 || story.companion>s.visitorId || story.companion==story.profile ||
                   (uint)story.ambition>5 || story.reached<0 || story.reached>s.day || (uint)story.skill>2 || (uint)story.segment>(uint)GuestKind.Day || story.lessons<0 ||
                   story.entries==null || story.entries.Count>12 || story.entries.Exists(e=>e==null || e.Length>256))
                    throw new InvalidDataException("Guest story");
        }
        public GuestStory Story(Visitor p)
        {
            foreach(var entry in s.favourites) if(p.profile==entry.profile) return entry;
            return null;
        }
        public Visitor FindGuest(GuestStory story)=>s.people.Find(p=>p.profile==story.profile);
        public bool Pin(Visitor p)
        {
            if(p==null || p.Instructor || p.tour?.player==true || p.profile<1 || !s.people.Contains(p) ||
                s.favourites.Count>=StoryLimit || Story(p)!=null) return false;
            var entry=new GuestStory {profile=p.profile,name=p.name,board=p.board,jacket=p.jacket};
            entry.ambition=p.skill==0?1:p.segment==GuestKind.Enthusiast && p.skill==2?3:
                p.group!=0 && (p.segment==GuestKind.Family || p.segment==GuestKind.Friends)?4:p.skill==1?2:5;
            s.favourites.Insert(0,entry);
            if(Companion(p) is Visitor other && !other.Instructor && p.school==0 && Story(other) is GuestStory mate && mate.companion==0)
            {
                entry.companion=mate.profile; mate.companion=entry.profile;
                NoteStory(mate,other,"Travelling with "+p.name+".");
                NoteStory(entry,p,"Travelling with "+other.name+".");
            }
            NoteStory(entry,p,p.school>0?"Joined the ski class.":p.Ability+" · "+p.Gear+" · Visit "+p.visits);
            Revision++;
            return true;
        }
        public bool Unpin(GuestStory story)
        {
            if(!s.favourites.Remove(story)) return false;
            foreach(var item in s.favourites) if(item.companion==story.profile) item.companion=0;
            Revision++;
            return true;
        }
        void NoteStory(GuestStory story,Visitor p,string words)
        {
            story.Update(p);
            story.entries.Insert(0,$"Day {s.day}   {Clock}    {words}");
            if(story.entries.Count>12) story.entries.RemoveAt(12);
        }
        void Reach(GuestStory story,Visitor p,int goal)
        {
            if(story.ambition!=goal || story.reached!=0) return;
            story.reached=s.day;
            NoteStory(story,p,"Goal reached · "+story.Wish);
            Notify(p.name+"    "+story.Wish);
        }
        void Returned(Visitor p)
        {
            if(Story(p) is not GuestStory log) return;
            string message=p.skill>log.skill?"Graduated to "+p.Ability+".":"Back for visit "+p.visits+".";
            NoteStory(log,p,message);
            Notify(p.name+"    "+message);
            Reach(log,p,5);
            if(p.skill>=1) Reach(log,p,1);
        }
        void RememberRun(Visitor p,Piste run)
        {
            if(Story(p) is not GuestStory log) return;
            int grade=1<<run.Grade;
            log.laps++;
            if(run.Grade>0) Reach(log,p,run.Grade+1);
            if((log.grades&grade)==0)
            {
                log.grades|=grade;
                NoteStory(log,p,$"First {run.spec.name.ToLowerInvariant()} in journal · {run.name}");
            }
            else if(p.laps==1 || p.mood<60)
                NoteStory(log,p,run.name+" · "+s.reviews[0].cause+" · "+p.mood+"%");
        }
        public string ReturnStatus(GuestStory story)
        {
            if(s.stays.next.Exists(t=>t.profile==story.profile)) return "Booked tomorrow";
            if(FindGuest(story)!=null) return "Here today";
            if(s.stays.due.Exists(t=>t.profile==story.profile)) return "Due today";
            if(s.stays.next.Count>=BookingLimit) return "Fully booked";
            return null;
        }
        public GuestStory TravelMate(GuestStory story)=>story.companion==0?null:
            s.favourites.Find(a=>a.profile==story.companion && a.companion==story.profile);
        public bool InviteBack(GuestStory story,bool together=false)
        {
            if(story==null || !s.favourites.Contains(story) || ReturnStatus(story)!=null) return false;
            var mate=together?TravelMate(story):null;
            if(together && (mate==null || ReturnStatus(mate)!=null || s.stays.next.Count+2>BookingLimit)) return false;
            if(!Spend(together?2*InviteFee:InviteFee,true)) return false;
            void Book(GuestStory who)=>s.stays.next.Add(new Booking {profile=who.profile,group=story.profile,name=who.name,
                visits=who.visits,skill=who.skill,lessons=who.lessons,pass=s.fare,board=who.board,
                favorite=who.favorite,segment=who.segment,jacket=who.jacket});
            Book(story);
            if(together) Book(mate);
            Revision++;
            Notify(story.name+"    Booked tomorrow");
            return true;
        }

        // A class pays for one instructor. All four use the ordinary queue, moving
        // chairs, slope and patrol. Credit a lesson only when the pupil completes it.
        public string ClassIssue(out Building school,out Journey route)
        {
            school=null; route=null;
            if(s.classDay==s.day) return "Today's class has left";
            if(s.tick>=6*Hour) return "Classes depart before 14:00";
            if(s.people.Count+4>220) return "Wait for room on the mountain";
            if(Count("school")==0) return "Build a ski school first";
            float closest=95;
            foreach(var t in net.trips)
            {
                if(t.skill!=0 || t.legs.Length!=2) continue;
                var end=Trail(t.Last).Finish;
                foreach(var b in s.buildings)
                {
                    if(!b.Open || b.type!="school" || map.Bank(b.pos)!=map.Bank(end)) continue;
                    float gap=Dist(end,b.pos);
                    if(gap>=closest) continue;
                    school=b; route=t; closest=gap;
                }
            }
            if(route==null) return "Open a direct easy run finishing within 95 m of the school";
            return s.cash<ClassFee?"Instructor fee    €"+ClassFee:null;
        }
        public Visitor BeginClass()
        {
            if(ClassIssue(out var school,out var route)!=null || !Spend(ClassFee,true)) return null;
            s.classDay=s.day;
            s.classFinishes=0;
            var teacher=Admit(2,route,true,null,school.id);
            for(int i=0;i<3;i++) Admit(0,route,true,null,school.id,teacher.id);
            Revision++;
            Notify("Ski school    Meet "+teacher.name+" on "+Trail(route.Last).name);
            return teacher;
        }
        void CompleteClass(Visitor p,Piste run)
        {
            var b=Shop(p.school);
            p.school=0;
            if(p.Instructor || b==null || !b.Open || run.Grade!=0 || Dist(run.Finish,b.pos)>=95) return;
            s.classFinishes++;
            Sale(b,b.Price(map));
            RememberVisit(p,b);
            p.reaction="First run together!";
            p.reactUntil=s.elapsed+4*Hz;
            Notify($"Ski school    {p.name} finished    {s.classFinishes} / 3");
        }
        float LessonPace(Visitor p,float cruise)
        {
            float target=p.Instructor?4.7f:5.7f;
            foreach(var other in s.people)
            {
                if(p==other || other.group!=p.group || other.school==0) continue;
                if(other.mode==Activity.Lift || other.mode==Activity.Unload)
                {
                    if(p.metres>18 && p.time<14) target=Min(target,2.4f);
                }
                else if(other.Leg.run==p.Leg.run && other.Skiing)
                {
                    float gap=p.metres-other.metres;
                    if(gap>16) target=Min(target,3);
                    if(other.Instructor && gap>-5) target=Min(target,3.8f);
                }
            }
            return Min(cruise,target);
        }
    }
}
