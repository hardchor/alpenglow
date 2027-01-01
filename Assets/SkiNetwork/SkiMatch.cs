using PurrNet;
using PurrNet.Cheetah;

namespace Alpenglow
{
    public struct SkiInputs : IEvent
    {
        public int tick,mask,a,b,c;
        public PlayerID josh,paul,burkhard;
    }

    public struct SkiCheck : IEvent
    {
        public int tick,digest;
    }

    // Cheetah supplies the sender and orders the three riders'
    // commands. Only confirmed frames may advance the local resort and scoring.
    public partial class SkiMatch : SimulatedIdentity
    {
        PlayerID leader,josh,paul,burkhard;
        int mask,a,b,c,tick;
        bool started,hosting;

        [On<Events.PlayerJoined>]
        void Joined(Events.PlayerJoined e)
        {
            if(hosting) return;
            leader=e.player;
            hosting=true;
        }

        [On<Events.PlayerLeft>]
        void Left(Events.PlayerLeft e)
        {
            if(josh==e.player) { mask&=6; a=0; josh=default(PlayerID); }
            if(paul==e.player) { mask&=5; b=0; paul=default(PlayerID); }
            if(burkhard==e.player) { mask&=3; c=0; burkhard=default(PlayerID); }
        }

        [Command]
        public void Reserve(int seat,[Sender] PlayerID sender=default)
        {
            if(started || sender==josh || sender==paul || sender==burkhard) return;
            if(seat==0 && (mask&1)==0) { josh=sender; mask|=1; }
            if(seat==1 && (mask&2)==0) { paul=sender; mask|=2; }
            if(seat==2 && (mask&4)==0) { burkhard=sender; mask|=4; }
        }

        [Command]
        public void Depart([Sender] PlayerID sender=default)
        {
            if(sender==leader && (sender==josh || sender==paul || sender==burkhard)) started=true;
        }

        [Command]
        public void Steer(int packed,[Sender] PlayerID sender=default)
        {
            if(!started || packed<0 || packed>=1048576 || (packed&255)==128) return;
            if(sender==josh) a=(a&~2047)|packed;
            if(sender==paul) b=(b&~2047)|packed;
            if(sender==burkhard) c=(c&~2047)|packed;
        }

        [Command]
        public void CompareRun(int step,int hash,[Sender] PlayerID sender=default)
        {
            if(sender==leader && step>0 && step<=tick)
                Match.Send(new SkiCheck{tick=step,digest=hash});
        }

        [Simulate]
        void Advance()
        {
            if(mask==0) return;
            if(started) tick++;
            Match.Send(new SkiInputs{ tick=tick,mask=mask,a=a,b=b,c=c,josh=josh,paul=paul,burkhard=burkhard });
            a&=2047; b&=2047; c&=2047;
        }
    }
}
