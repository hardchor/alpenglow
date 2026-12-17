using UnityEngine;

namespace Alpenglow
{
    public static partial class SeasonChecks
    {
        public static void CheckFalls()
        {
            v=Valley.Read(); count=0;
            Falls();
            Debug.Log($"PASS falls {count} checks");
        }
        static void Falls()
        {
            const uint force=634785765u; // advances the independent distance roll to zero
            var g=Resort();
            var s=g.s;
            var p=Rider(g,"Fran",58,7);
            var mate=Rider(g,"Emil",62,6);
            p.arrived=mate.arrived=1;
            p.group=mate.group=1;
            s.slipSeed=force;
            var before=Season.Restore(v,g.Save());
            g.Step();
            Check(p.mode==Activity.Fall && s.tumbles==1 && p.speed==0 && !p.sore,"slip and recover with a companion");
            Check(mate.assistUntil>s.elapsed && mate.braking>=.72f && p.Reaction(s)=="Thanks!" &&
                mate.Reaction(s)=="Need a hand?","helper slows down");
            before.Step();
            Check(before.Person(p.id).recovery==p.recovery && before.s.slipSeed==s.slipSeed,"identical roll on reload");
            var copy=Season.Restore(v,g.Save());
            var clone=copy.Person(p.id);
            Check(clone.mode==Activity.Fall && clone.Reaction(copy.s)=="Thanks!" &&
                copy.Person(mate.id).assistUntil==mate.assistUntil,"reactions restored");
            copy.Advance(90);
            Check(clone.mode==Activity.Ski && clone.Reaction(copy.s)==null,"back on skis");
            clone.speed=7;
            copy.s.slipSeed=force;
            copy.Step(new Control(mate.id,0,false,false));
            Check(clone.mode==Activity.Ski && copy.s.tumbles==1 && copy.s.slipSeed==force,"cooldown prevents a second fall");

            g=Resort();
            p=Rider(g,"Steering",51,8);
            mate=Rider(g,"Friend",57,6);
            p.group=mate.group=3;
            p.arrived=mate.arrived=1;
            g.s.slipSeed=force;
            g.Step(new Control(p.id,0,false,false));
            Check(p.mode==Activity.Ski && p.assistUntil==0 && mate.mode==Activity.Fall && mate.sore,
                "manual controls take priority over slipping and helping");
            Check(mate.recovery>2.59f && mate.recovery<=4.8f && p.recovery==0,"normal recovery without help");
            g=Resort();
            p=Rider(g,"Starting",5,8);
            g.s.slipSeed=force;
            g.Step();
            Check(p.mode==Activity.Ski && g.s.slipSeed==force,"no fall near the lift");
            p.metres=p.Leg.end-.5f;
            p.pos=g.s.runs[0].path.Centre(p.metres);
            p.mood=97;
            g.Step();
            Check(g.s.smiles==1 && p.Reaction(g.s)=="First run!","first run celebration");
        }
    }
}
