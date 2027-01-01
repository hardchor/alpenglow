using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class OpeningDay
    {
        DayRoom room;
        SkiDay Day=>room.day;
        DayRider Local=>Day.team[room.seat];
        DayKey commands;
        bool lan,dayMenu,standings,exitDay,oldBackground,oldPair;
        int identity=2,address,oldView,displayState;
        string invite="";
        float copyUntil;
        readonly Label[] tags=new Label[3];

        void FriendsMenu()
        {
            if(room!=null)
            {
                Section("Joining ski day");
                Live(body,()=>room.Status);
                Act("Cancel",()=>LeaveDay());
                return;
            }
            Section("Ski day with friends");
            Tabs("rider",identity,i=>identity=i,"Josh","Paul","Burkhard");
            Note((identity==1?"Snowboard":"Skis")+"   ·   Helmet view   ·   C to switch");
            Tabs("connection",lan?1:0,i=>{ lan=i==1; invite=""; needsHud=true; },"Online","LAN");
            if(lan)
            {
                var ips=DayRoom.Addresses();
                address=Clamp(address,0,ips.Count-1);
                if(ips.Count>1)
                    Line("Host address",ips[address].ToString(),()=>{ address=(address+1)%ips.Count; needsHud=true; });
                Note(address==ips.Count-1?"This Mac only. Select Wi-Fi to invite friends.":
                    "Trusted network or VPN only. Keep the invitation private.");
                Act("Host a ski day",()=>JoinDay(ips[address]),"primary large","day-host");
            }
            else
            {
                Note((SkiRelay.Linked?"PurrNet":"PurrNet test relay")+"   ·   Three riders\nShare your code privately. Join before the host starts.");
                Act("Open online room",()=>JoinDay(null,online:true,host:true),"primary large","day-host");
            }
            Section("Join a friend");
            nameField=Add(body,new TextField{name="day-code",maxLength=85,value=invite},"tour-name");
            nameField.RegisterValueChangedCallback(e=>invite=e.newValue);
            Act("Join with code",()=>JoinDay(null,online:!lan),"positive","day-join");
            Section("Practice");
            Act("Ride with two computer riders",()=>JoinDay(null,true),"","day-guides");
            Note("Ski all eight pistes, chase a clean descent or race your friends. Stay as long as you like.");
            Note("WASD   Ride      Shift   Spin      G   Steering\nTab   Map and scores      Esc   Leave");
            Act("Back",()=>{ dayMenu=false; needsHud=true; });
        }
        void JoinDay(System.Net.IPAddress ip,bool guides=false,bool online=false,bool host=false)
        {
            if(room!=null) return;
            try
            {
                var day=new SkiDay(map);
                room=online?DayRoom.OpenOnline(day,identity,host?null:invite):
                    guides?new DayRoom(day,identity):ip!=null?new DayRoom(day,identity,ip){Waiting=true}:new DayRoom(day,identity,invite);
            }
            catch(Exception e) { Notify(e.Message); return; }
            oldView=freeView; oldPair=paired;
            oldBackground=Application.runInBackground;
            Application.runInBackground=true;
            commands=0; standings=exitDay=false;
            pending=0; displayState=-1;
            slot=null; dirty=false;
            needsHud=true;
        }
        void CloseDay()
        {
            dayMenu=false;
            if(room==null) return;
            room.Dispose(); room=null;
            Application.runInBackground=oldBackground;
            world.Day=null; paired=oldPair; freeView=oldView;
            ResetSkiCamera();
        }
        void LeaveDay(string reason=null)
        {
            CloseDay();
            OpenQuick();
            dayMenu=needsHud=true;
            if(reason!=null) Notify(reason);
        }

        void DayUpdate(float delta)
        {
            int packed=DayFrame.Pack(exitDay && Race!=null?new Control(-1,0,false,true,false):ReadControl(-1),commands);
            pending+=delta*Season.Hz;
            try
            {
                if(room.Host && !room.Online)
                {
                    while(pending>=1)
                    {
                        room.Step(packed);
                        commands=0; packed&=2047; pending--;
                    }
                }
                else
                {
                    int before=Day.Tick;
                    room.Pump(packed); commands=0;
                    pending=Clamp01((float)(pending-(Day.Tick-before)));
                }
            }
            catch(Exception e) when(e is System.Net.Sockets.SocketException or TimeoutException or InvalidOperationException)
            { LeaveDay(e.Message); return; }
            if(!room.Ready) return;
            if(Race==null)
            {
                Game=Day.game; world.Day=Day;
                paired=false; freeView=1;
                replay=-1; Paused=false; noticeId=Game.Notices;
                Open("RaceLive");
            }
            var p=Local;
            int state=Day.Active*64+(Day.Lobby?1:p.run.ride!=null?2:p.queue!=null?3:p.stop!=null?p.stop.Dancing?4:5:p.AtBase?6:7);
            if(Race!=p.run || state!=displayState)
            {
                snapView=Race!=p.run || state%64!=displayState%64;
                Race=p.run;
                displayState=state;
                needsHud=true;
            }
        }

        void DayInput(Keyboard k,Gamepad pad)
        {
            bool escape=k?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true;
            bool enter=k?.enterKey.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true;
            if(room==null) { if(escape) { dayMenu=false; needsHud=true; } return; }
            if(Race==null) { if(escape) LeaveDay(); return; }
            if(escape) { exitDay=!exitDay; needsHud=true; return; }
            if(exitDay) { if(enter) LeaveDay(); return; }
            if(k?.tabKey.wasPressedThisFrame==true) { standings=!standings; needsHud=true; }
            if(k?.vKey.wasPressedThisFrame==true) ToggleSound();
            if(Day.Lobby) { if(enter && room.Host) room.Waiting=false; return; }
            if(k?.cKey.wasPressedThisFrame==true || pad?.rightShoulder.wasPressedThisFrame==true) CycleCamera();
            if(k?.rKey.wasPressedThisFrame==true || pad?.buttonNorth.wasPressedThisFrame==true) commands|=DayKey.Race;
            if(k?.gKey.wasPressedThisFrame==true) commands|=DayKey.Assist;
            if(enter) commands|=DayKey.Go;
            if(!Local.AtBase || k==null) return;
            if(k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame) commands|=DayKey.Left;
            if(k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) commands|=DayKey.Right;
            if(k.spaceKey.wasPressedThisFrame) commands|=DayKey.Wait;
            if(k.hKey.wasPressedThisFrame) commands|=DayKey.Hut;
            if(k.pKey.wasPressedThisFrame) commands|=DayKey.Party;
            if(k.mKey.wasPressedThisFrame) commands|=DayKey.Meet;
        }
    }
}
