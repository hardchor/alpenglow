using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    public sealed partial class Season
    {
        // A separate stream keeps seat assignments, reservations and payouts
        // independent of how often the downhill solver needs to roll for an edge.
        float EdgeRoll()
        {
            s.slipSeed=unchecked(s.slipSeed*1664525u+1013904223u);
            return (s.slipSeed>>8)*(1f/16777216);
        }

        bool Stumble(Visitor p,Piste run,float caution,int controlled)
        {
            if(p.id==controlled || p.speed<3.6f || p.metres-p.Leg.start<16 || p.Leg.end-p.metres<16 ||
                p.detour!=null || p.steadyUntil>s.elapsed) return false;
            float risk=(.00029f+Max(0,run.Grade-p.skill)*.00032f+.00073f*caution+Max(0,65-run.quality)*.000008f)
                *(p.skill==0?2.16f:p.skill==1?1.08f:.43f)*(p.trained?.48f:1)*(p.rented?.8f:1);
            risk*=(p.board?1.45f:1)*(1+Abs(p.bank)*(.27f+caution*.6f));
            if(EdgeRoll()>=Dt*p.speed*risk*.49f) return false;
            p.steadyUntil=s.elapsed+85*Hz;
            p.recovery=2.6f+EdgeRoll()*2.2f;
            p.speed=p.bank=p.tuck=p.push=0;
            p.sore=true;
            p.Enter(Activity.Fall);
            s.tumbles++; s.slips++;
            p.reaction=caution>.5f?"Slipped!":p.board?"Caught an edge!":"Oops!";
            if(p.group!=0)
            {
                foreach(var other in s.people)
                {
                    if(other.mode!=Activity.Ski || other.id==controlled || other.group!=p.group ||
                        other.arrived!=p.arrived || other.Leg.run!=run.id || (other.pos-p.pos).sqrMagnitude>=64) continue;
                    other.reaction="Need a hand?";
                    other.reactUntil=other.assistUntil=s.elapsed+RoundToInt(1.6f*Hz);
                    p.reaction="Thanks!";
                    p.recovery*=.56f;
                    p.sore=false;
                    break;
                }
            }
            if(Story(p) is GuestStory story)
            {
                story.falls++;
                NoteStory(story,p,"Slipped on "+run.name+(p.sore?"":" · A friend helped"));
            }
            p.reactUntil=s.elapsed+CeilToInt(p.recovery*Hz);
            return true;
        }

        void Celebrate(Visitor p)
        {
            if(!p.sore && p.mood>=76 && (p.id==1 || EdgeRoll()<.29f))
            {
                p.reaction=p.laps==1?"First run!":p.mood>90?"Perfect snow!":p.board?"Nice carve!":"Again!";
                p.reactUntil=s.elapsed+RoundToInt(3.6f*Hz);
                s.smiles++;
            }
            p.sore=false;
        }
    }
}
