using System;
using System.Threading.Tasks;
using PurrNet.Cheetah;
using PurrNet.Cheetah.Unity;
using UnityEngine;

namespace Alpenglow
{
    // Commands go through Cheetah. Keep Unity physics, audio, cameras and saves
    // outside rollback. Never apply a prediction to SkiDay, even for the host.
    sealed class SkiRelay : IDisposable
    {
        readonly SkiDay day;
        readonly int seat;
        SkiMatch match;
        readonly Task<SessionResult> connection;
        public readonly bool Host;
        public static bool Linked=>PurrRunner.current &&
            PurrRunner.current.effectiveProjectKey.StartsWith("pk_pub_",StringComparison.Ordinal);
        public string Code { get; private set; }
        public bool Ready { get; private set; }
        public string Status=>connected?"Reserving your rider…":Host?"Opening online room…":"Joining online room…";
        bool connected,disposed;
        string failure;
        int previous=-1;
        double last,claim,send;
        // Store one digest per second, long enough for the room timeout.
        readonly int[] history=new int[16];
        int recorded,sent;
        public int Checked { get; private set; }
        static double Now=>Time.realtimeSinceStartupAsDouble;

        public SkiRelay(SkiDay day,int seat,string invitation)
        {
            if(!PurrRunner.current) throw new InvalidOperationException("Online skiing unavailable in this build.");
            this.day=day; this.seat=seat;
            Host=invitation==null;
            if(!Host)
            {
                invitation=invitation.Trim();
                if(invitation.Length==0 || invitation.Length>48 || invitation.IndexOfAny(new[]{'/',':','.',' '})>=0)
                    throw new ArgumentException("Enter the online room code. For an address, select LAN.");
            }
            last=Now;
            connection=Host?Session.OpenAsync():Session.JoinAsync(invitation);
            PurrEvents.Subscribe<SkiInputs>(Frame,verified:true);
            PurrEvents.Subscribe<SkiCheck>(Compare,verified:true);
            Session.Disconnected+=Disconnected;
        }

        void Disconnected(DisconnectReason reason,string message)
        {
            failure=string.IsNullOrEmpty(message)?"Online room closed.":message;
        }

        void Compare(SkiCheck sample)
        {
            if(disposed || !Ready || sample.tick<=Checked || failure!=null) return;
            if(sample.tick>day.Tick || day.Tick-sample.tick>=history.Length*Season.Hz ||
                history[sample.tick/Season.Hz%history.Length]!=sample.digest)
            {
                failure="Runs diverged at tick "+sample.tick+". Start a new room with the same build.";
                return;
            }
            Checked=sample.tick;
        }

        void Frame(SkiInputs frame)
        {
            if(disposed || failure!=null || !connected) return;
            var mine=PurrRunner.current.PlayerOf(PurrRunner.current.status.player);
            var owner=seat==0?frame.josh:seat==1?frame.paul:frame.burkhard;
            if(owner==default || owner!=mine)
            {
                if(frame.tick>0) failure="Already skiing. Join before the host starts.";
                else if(owner!=default) failure="That rider is taken. Choose another.";
                return;
            }
            if(frame.tick==0)
            {
                day.SetLobby(frame.mask);
                Ready=true;
            }
            else
            {
                if(!Ready || frame.tick!=day.Tick+1)
                {
                    failure="Missed part of the run. Start a new room.";
                    return;
                }
                day.Step(new DayFrame(frame.mask,frame.a,frame.b,frame.c));
                if(day.Tick%Season.Hz==0)
                {
                    recorded=day.Tick;
                    history[recorded/Season.Hz%history.Length]=day.Digest();
                }
            }
            last=Now;
        }

        public void Pump(int packed,bool waiting)
        {
            if(failure!=null) throw new InvalidOperationException(failure);
            if(Now-last>(Ready?12:25)) throw new TimeoutException("Online room timed out. Check the connection and try again.");
            if(!connected)
            {
                if(!connection.IsCompleted) return;
                if(connection.IsFaulted || connection.IsCanceled) throw new InvalidOperationException("Couldn’t reach the online room.");
                var result=connection.Result;
                if(!result.ok) throw new InvalidOperationException(result.message);
                Code=result.room;
                connected=true;
            }
            // A match object is hidden between sessions. Resolve the active
            // instance only after the new connection has entered the scene.
            if(!match)
            {
                match=UnityEngine.Object.FindAnyObjectByType<SkiMatch>();
                if(!match) return;
            }
            if(Host && sent<recorded)
            {
                sent=recorded;
                match.CompareRun(sent,history[sent/Season.Hz%history.Length]);
            }
            if(!Ready)
            {
                if(Now>=claim) { match.Reserve(seat); claim=Now+.5; }
            }
            else if(day.Lobby)
            {
                if(Host && !waiting && Now>=send) { match.Depart(); send=Now+.3; }
            }
            else if(packed!=previous || Now>=send)
            {
                match.Steer(packed);
                previous=packed&2047;
                send=Now+.5;
            }
        }

        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            PurrEvents.Unsubscribe<SkiInputs>(Frame,verified:true);
            PurrEvents.Unsubscribe<SkiCheck>(Compare,verified:true);
            Session.Disconnected-=Disconnected;
            if(PurrRunner.current) Session.Leave();
        }
    }
}
