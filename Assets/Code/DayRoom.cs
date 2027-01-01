using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace Alpenglow
{
    // LAN guests send intent for one seat. The host orders it
    // once per physics tick and streams that exact timeline to every guest.
    public sealed class DayRoom : IDisposable
    {
        // Bump when inputs, order or gameplay rules change. Six little-endian words.
        const int Size=24, Protocol=0x414C5002;
        public readonly SkiDay day;
        public readonly int seat;
        readonly SkiRelay relay;
        readonly string code;
        public string Code=>relay?.Code??code;
        public bool Online=>relay!=null;
        public int Checked=>relay?.Checked??0;
        public string Status=>relay?.Status??(day.Tick>0?$"Replaying the day   ·   {day.Tick/30} s":"Connecting…");
        public static DayRoom OpenOnline(SkiDay day,int seat,string invitation)=>
            new(day,seat,new SkiRelay(day,seat,invitation));

        DayRoom(SkiDay day,int seat,SkiRelay relay):this(day,seat)
        {
            Waiting=true;
            this.relay=relay;
        }
        public bool Host=>relay?.Host??(server==null);
        public bool Practice=>!Online && Host && listener==null;
        public bool Waiting;
        public bool Ready=>relay?.Ready??(day.Here(seat) && (Host || accepted && day.Tick>=joiningAt));
        readonly TcpListener listener;
        readonly List<Peer> guests=new();
        readonly Peer server;
        readonly Task connecting;
        readonly byte[] ticket;
        readonly int[] input=new int[3];
        readonly System.IO.MemoryStream history=new();
        int joiningAt;
        bool accepted;
        static double Now=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;

        sealed class Peer : IDisposable
        {
            public readonly TcpClient client;
            public readonly byte[] packet=new byte[Size];
            public int id=-1,offset,read;
            public double heard=Now;
            public Peer(TcpClient client) { this.client=client; client.NoDelay=true; }
            public void Dispose()=>client.Close();
            public bool Receive()
            {
                if(Now-heard>12) throw new TimeoutException("Connection timed out.");
                var s=client.Client;
                if(!s.Poll(0,SelectMode.SelectRead)) return false;
                int n=s.Receive(packet,read,Size-read,SocketFlags.None);
                if(n==0) throw new InvalidOperationException("Room closed, wrong code or seat already taken.");
                read+=n;
                if(read<Size) return false;
                read=0; heard=Now;
                return true;
            }
            public void Send(byte[] data,int length)
            {
                if(length<=offset || !client.Client.Poll(0,SelectMode.SelectWrite)) return;
                offset+=client.Client.Send(data,offset,Math.Min(8192,length-offset),SocketFlags.None);
            }
        }

        static bool Private(IPAddress ip)
        {
            if(ip.AddressFamily!=AddressFamily.InterNetwork) return false;
            var a=ip.GetAddressBytes();
            return a[0]==10 || a[0]==127 || a[0]==192 && a[1]==168 ||
                a[0]==172 && a[1]>=16 && a[1]<=31 || a[0]==100 && a[1]>=64 && a[1]<=127;
        }
        public static List<IPAddress> Addresses()
        {
            var ips=new List<IPAddress>();
            var interfaces=NetworkInterface.GetAllNetworkInterfaces();
            // The Apple Silicon Wi-Fi port generally precedes private bridges and VPNs.
            Array.Sort(interfaces,(a,b)=>string.CompareOrdinal(a.Name=="en0"?"":a.Name,b.Name=="en0"?"":b.Name));
            foreach(var nic in interfaces)
                if(nic.OperationalStatus is OperationalStatus.Up or OperationalStatus.Unknown)
                    foreach(var u in nic.GetIPProperties().UnicastAddresses)
                        if(Private(u.Address) && !IPAddress.IsLoopback(u.Address) && !ips.Contains(u.Address)) ips.Add(u.Address);
            ips.Add(IPAddress.Loopback);
            return ips;
        }
        public DayRoom(SkiDay day,int seat)
        {
            this.day=day; this.seat=seat;
        }
        int Guide(int i)
        {
            var p=day.team[i];
            if(p.run==null) return 0;
            if(day.Invite>=0) return (int)DayKey.Race<<11;
            if(p.run.ride!=null) return (int)DayKey.Go<<11;
            if(p.AtBase)
            {
                var leader=day.team[seat];
                if(leader.stop!=null && p.stop==null) return (int)(leader.stop.Dancing?DayKey.Party:DayKey.Hut)<<11;
                if(leader.stop==null && p.stop!=null) return (int)DayKey.Go<<11;
                if(!leader.AtBase && leader.run.ride==null)
                    return p.waiting?0:(int)DayKey.Wait<<11;
                if(leader.next!=p.next) return (int)DayKey.Right<<11;
                if(leader.waiting!=p.waiting) return (int)DayKey.Wait<<11;
                if(leader.queue!=null && p.queue==null) return (int)DayKey.Meet<<11;
                if(leader.run.ride!=null) return (int)DayKey.Go<<11;
                return 0;
            }
            return DayFrame.Pack(new Control(-1,UnityEngine.Mathf.Sin(day.Tick*.057f+i)*.32f,i==0,false,false));
        }
        public DayRoom(SkiDay day,int seat,IPAddress ip)
        {
            if(!Private(ip)) throw new ArgumentException("Choose a private network.");
            this.day=day; this.seat=seat;
            ticket=Guid.NewGuid().ToByteArray();
            listener=new TcpListener(ip,0);
            listener.Start(6);
            code=listener.LocalEndpoint+"/"+new Guid(ticket).ToString("N");
        }
        public DayRoom(SkiDay day,int seat,string code)
        {
            var parts=code.Trim().Split(':','/');
            if(parts.Length!=3 || !IPAddress.TryParse(parts[0],out var ip) || !Private(ip) ||
                !ushort.TryParse(parts[1],out var port) || port==0 || !Guid.TryParseExact(parts[2],"N",out var token))
                throw new ArgumentException("Copy the full invitation from the host.");
            this.day=day; this.seat=seat;
            ticket=token.ToByteArray();
            server=new Peer(new TcpClient(AddressFamily.InterNetwork));
            connecting=server.client.ConnectAsync(ip,port);
        }
        static void Put(byte[] bytes,int index,int value)=>BitConverter.TryWriteBytes(bytes.AsSpan(index*4,4),value);
        static int Get(byte[] bytes,int index)=>BitConverter.ToInt32(bytes,index*4);
        void Record(int id,int command)
        {
            if((uint)command>=1<<20 || (command&255)==128) throw new InvalidOperationException("Unsupported input.");
            input[id]=(input[id]&~2047)|command;
        }
        void Read(Peer p)
        {
            for(int n=0;n<32 && p.Receive();n++)
            {
                if(Get(p.packet,0)!=Protocol) throw new InvalidOperationException();
                if(p.id<0)
                {
                    int id=Get(p.packet,1);
                    if(id<0 || id>=3 || id==seat || guests.Exists(g=>g.id==id) ||
                        !p.packet.AsSpan(8).SequenceEqual(ticket)) throw new InvalidOperationException();
                    p.id=id;
                    Put(p.packet,0,Protocol); Put(p.packet,1,day.Tick+1);
                    Array.Clear(p.packet,8,16);
                    p.Send(p.packet,Size);
                    if(p.offset!=Size) throw new InvalidOperationException();
                    p.offset=0;
                }
                else Record(p.id,Get(p.packet,1));
            }
        }
        readonly byte[] frame=new byte[Size];
        public void Step(int command)
        {
            if(Practice)
            {
                for(int i=0;i<3;i++) input[i]=i==seat?command:Guide(i);
                day.Step(new DayFrame(7,input[0],input[1],input[2]));
                return;
            }
            if(listener.Pending())
            {
                var socket=listener.AcceptTcpClient();
                if(guests.Count>=6 || !Private(((IPEndPoint)socket.Client.RemoteEndPoint).Address)) socket.Close();
                else guests.Add(new Peer(socket));
            }
            Record(seat,command);
            int mask=(1<<seat)|(Waiting?8:0);
            for(int i=guests.Count-1;i>=0;i--)
            {
                var p=guests[i];
                try
                {
                    Read(p);
                    if(p.id>=0) mask|=1<<p.id;
                }
                catch(Exception e) when(e is SocketException or InvalidOperationException or TimeoutException)
                {
                    if(p.id>=0) input[p.id]=0;
                    p.Dispose(); guests.RemoveAt(i);
                }
            }
            day.Step(new DayFrame(mask,input[0],input[1],input[2]));
            Put(frame,0,day.Tick); Put(frame,1,mask);
            for(int i=0;i<3;i++) { Put(frame,2+i,input[i]); input[i]&=2047; }
            Put(frame,5,day.Digest());
            history.Write(frame,0,Size);
            foreach(var p in guests) if(p.id>=0)
                try { p.Send(history.GetBuffer(),(int)history.Length); }
                catch(SocketException) { p.heard=0; }
        }

        double nextWrite;
        int previous=-1;
        readonly byte[] outgoing=new byte[Size];
        public void Pump(int command)
        {
            if(Online) { relay.Pump(command,Waiting); return; }
            if(!connecting.IsCompleted)
            {
                if(Now-server.heard>8) throw new TimeoutException("Host unreachable. Check the network and code.");
                return;
            }
            connecting.GetAwaiter().GetResult();
            Record(seat,command);
            if(server.id<0)
            {
                Put(outgoing,0,Protocol); Put(outgoing,1,seat); ticket.CopyTo(outgoing,8);
                server.id=seat;
            }
            else if(server.offset==Size && (Now>=nextWrite || previous!=input[seat]))
            {
                server.offset=0;
                Put(outgoing,1,input[seat]); Array.Clear(outgoing,8,16);
                input[seat]&=2047; previous=input[seat]; nextWrite=Now+.5;
            }
            server.Send(outgoing,Size);
            double until=Now+.008;
            for(int n=0;n<240 && Now<until && server.Receive();n++)
            {
                var f=server.packet;
                if(!accepted && Get(f,0)==Protocol)
                {
                    accepted=true; joiningAt=Get(f,1); continue;
                }
                if(!accepted || Get(f,0)!=day.Tick+1 || Get(f,1)<1 || Get(f,1)>15)
                    throw new InvalidOperationException("Incompatible ski day. Use the same build.");
                day.Step(new DayFrame(Get(f,1),Get(f,2),Get(f,3),Get(f,4)));
                if(day.Digest()!=Get(f,5)) throw new InvalidOperationException("Runs diverged at tick "+day.Tick+". Rejoin with the same build.");
            }
        }
        public void Dispose()
        {
            relay?.Dispose();
            listener?.Stop(); server?.Dispose();
            foreach(var p in guests) p.Dispose();
            history.Dispose();
        }
    }
}
