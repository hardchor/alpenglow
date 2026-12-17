using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        sealed class HomeResort
        {
            public Season game;
            public SaveSlot slot;
            public bool title,sample,paused,board;
            public int rate,night,fast,selected,focused,course;
            public double pending;
            public Vector2 centre;
            public float range,yaw,pitch,height,menuTime;
        }

        HomeResort home;
        string invitationTitle,invitationResult;
        public string InvitationsFolder=>Path.Combine(Path.GetDirectoryName(regular.path),"Invitations");
        public bool Visiting=>Game?.Visiting!=null;

        void BeginVisit(Season guest)
        {
            if(Visiting || guest.Visiting==null || Race!=null) return;
            // Quitting during a visit drops the guest valley. Keep any unsaved
            // progress at home before detaching its slot.
            if(!Title && dirty && !Save(false)) return;
            home=new HomeResort {
                game=Game,slot=slot,title=Title,sample=tour,paused=Paused,
                rate=Rate,night=nightRate,fast=fastDay,pending=pending,
                selected=Selected,focused=Focused,course=racingRun,board=raceBoard,
                centre=centre,range=range,yaw=yaw,pitch=pitch,height=focusHeight,menuTime=menuTime
            };
            slot=null;
            Game=guest;
            Title=tour=continueFailed=false;
            ResetView();
            Paused=true;
            invitationResult=null;
            invitationTitle=guest.Visiting.title;
            Page="Visits";
            Frame(guest.Chair(guest.net.trips[0].First).cable,true,false);
            needsHud=true;
            CameraUpdate(true);
        }

        void ReturnHome()
        {
            var old=home;
            if(old==null) return;
            home=null;
            Game=old.game;
            slot=old.slot;
            tour=old.sample;
            Title=old.title;
            Page=Title?"Title":null;
            ResetView();
            Rate=old.rate; nightRate=old.night; fastDay=old.fast;
            Paused=old.paused; pending=old.pending;
            Selected=old.selected; Focused=old.focused;
            racingRun=old.course; raceBoard=old.board;
            centre=old.centre; range=old.range; yaw=old.yaw; pitch=old.pitch;
            focusHeight=old.height; menuTime=old.menuTime;
            invitationResult=invitationTitle=null;
            needsHud=true;
            CameraUpdate(true);
            if(!Title) Notify("Back home    "+Game.Clock);
        }

        void TryVisit(Action action)
        {
            try { action(); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
            {
                invitationResult=e is InvalidDataException?e.Message:"Could not read or write this file";
                Notify(invitationResult);
                needsHud=true;
            }
        }

        void SunriseTrip()
        {
            TryVisit(()=>BeginVisit(Season.OpenVisit(map,Resources.Load<TextAsset>("Sunrise").text)));
        }

        void OpenInvitation(string file)
        {
            TryVisit(()=>{
                using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
                if(input.Length>Invitation.Limit) throw new InvalidDataException("Invitations must fit in 1 MiB");
                using var reader=new StreamReader(input,new UTF8Encoding(false,true));
                var guest=Season.OpenVisit(map,reader.ReadToEnd());
                string description=$"{guest.s.lifts.Count} lifts, {guest.s.runs.Count} pistes, "+
                    $"{guest.s.tours.stages.Count} tour stages and {guest.Visiting.ghosts.Count} ghosts.";
                if(guest.Visiting.skipped>0) description+=$" {guest.Visiting.skipped} unmatched ghosts skipped.";
                Ask(guest.Visiting.title,description+" Your home clock stops during the visit.",()=>BeginVisit(guest));
            });
        }

        void ExportInvitation()
        {
            TryVisit(()=>{
                string text=Game.Share(invitationTitle);
                Directory.CreateDirectory(InvitationsFolder);
                string name="Alpenglow-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".json";
                using(var output=new FileStream(Path.Combine(InvitationsFolder,name),FileMode.CreateNew,FileAccess.Write))
                using(var writer=new StreamWriter(output,new UTF8Encoding(false)))
                    writer.Write(text);
                invitationResult="Saved "+name;
                Notify("Invitation saved    Open the folder to share it");
                needsHud=true;
            });
        }

        void VisitPanel()
        {
            if(Visiting)
            {
                var info=Game.Visiting;
                Label(body,info.title,"story bold");
                Stat("Lifts  /  Pistes",Game.s.lifts.Count+" / "+Game.s.runs.Count);
                Stat("Tour stages  /  Ghosts",Game.s.tours.stages.Count+" / "+info.ghosts.Count);
                if(info.skipped>0) Note(info.skipped+" ghosts skipped because the gates changed.");
                if(Game.CurrentTour!=null || Game.TourReady)
                    Act(Game.CurrentTour!=null?"Resume my tour":"Ski "+Game.s.tours.name,()=>Depart(false),"primary large","visit-tour");
                foreach(var run in Game.s.runs)
                {
                    var course=Game.SurveyCourse(run);
                    if(course==null) continue;
                    foreach(bool board in new[]{false,true})
                    {
                        var ghost=Game.RivalFor(course,board);
                        if(ghost==null) continue;
                        string kit=board?"Board":"Skis";
                        Act($"{run.name}    {kit}    {ghost.score:0.00} s",()=>StartRace(run,board),"positive","ghost-"+ghost.key);
                    }
                }
                Pair("Tour planner",()=>Open("Tours"),Paused?"Run resort":"Explore",()=>{ Speed(1); Open(null); });
                Note("Temporary valley. Export a reply before leaving to keep your layout and personal ghosts.");
                Act("Return home",ReturnHome,"","return-home");
            }
            else
            {
                Label(body,"The Sunrise Traverse","story bold");
                Note("Four villages, four gondolas and lunch above the valley. Race the ski and snowboard ghosts or ride the whole tour.");
                Act("Visit at 08:00",SunriseTrip,"primary large","sunrise");
            }
            Section(Visiting?"Share your reply":"Invite a friend");
            if(Game.net.trips.Count>0)
            {
                invitationTitle??=Game.s.tours.stages.Count>0?Game.s.tours.name:"My Glemmtal";
                nameField=Add(body,new TextField{name="invite-name",maxLength=64,value=invitationTitle},"tour-name");
                nameField.RegisterValueChangedCallback(e=>invitationTitle=e.newValue);
                Act("Save invitation",ExportInvitation,"positive","invite-write");
                Note("Includes the layout, tour and up to ten of your replays. Your visitors, photos and finances stay private.");
            }
            else Note("Build a lift and a return piste to invite someone to your valley.");
            if(invitationResult!=null) Label(body,invitationResult,"story bold");
            Section("Invitation files");
            Act("Open folder",()=>TryVisit(()=>{
                Directory.CreateDirectory(InvitationsFolder);
                Application.OpenURL(new Uri(InvitationsFolder+Path.DirectorySeparatorChar).AbsoluteUri);
            }),"","invite-folder");
            if(Visiting) return;
            Note("Put a friend’s JSON file in this folder, then refresh. Files stay on this Mac.");
            Act("Refresh files",()=>{ invitationResult=null; needsHud=true; },"","invite-refresh");
            try
            {
                var folder=new DirectoryInfo(InvitationsFolder);
                if(!folder.Exists) return;
                int index=0;
                foreach(var file in folder.EnumerateFiles("*.json").OrderByDescending(f=>f.LastWriteTimeUtc).Take(20))
                {
                    string label=Invitation.Label(Path.GetFileNameWithoutExtension(file.Name),"Invitation",34);
                    Act(label,()=>OpenInvitation(file.FullName),"","invite-file-"+index++);
                }
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException)
            {
                Note("Could not read the Invitations folder.");
            }
        }
    }
}
