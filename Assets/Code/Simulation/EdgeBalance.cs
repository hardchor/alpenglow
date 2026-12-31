using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Edge load is integrated on the ski clock. No dice rolls or frame-time inputs.
    public sealed partial class Slalom
    {
        public float Instability { get; private set; }
        public int Falls { get; private set; }
        public float CleanMetres { get; private set; }
        public float Longest { get; private set; }
        public string BalanceHint=>rider.mode==Activity.Fall?"Getting up…":
            Instability>.6f?"Ease off  ·  Release tuck":"";

        void LoseEdge(string reason)
        {
            Falls++;
            CleanMetres=Instability=0;
            rider.Enter(Activity.Fall);
            rider.recovery=rider.board?1.8f:1.55f;
            rider.speed=rider.bank=rider.tuck=rider.braking=rider.push=rider.skid=rider.plume=0;
            Form.spin=Form.lastSpin=Form.edge=Form.boost=Form.turnTime=Form.turnLoad=Form.glade=0;
            Form.chain=0;
            Flash(reason);
        }

        bool Balance(Control input)
        {
            if(rider.jump.flying) return true;
            var cell=game.snow.At(rider.pos);
            float rough=cell?.rough??0,ice=cell?.icy??0;
            float fast=InverseLerp(10,18,rider.speed);
            float turn=Abs(input.turn);
            float pressure=rough*(.68f*rider.tuck+.83f*turn)+ice*turn*(.67f+.6f*rider.tuck);
            float change=fast*pressure*(rider.board?1.13f:1)-.37f;
            if(input.brake || !input.tuck && turn<.35f) change=-1.24f;
            Instability=Clamp01(Instability+change*Season.Dt);
            if(rider.lastJump.flying)
            {
                float air=rider.lastJump.seconds+Season.Dt;
                // Relative to the local slope. A long jump onto a matching downslope can be soft.
                float grade=(game.snow.Top(rider.pos+rider.heading)-game.snow.Top(rider.pos-rider.heading))*.5f;
                float impact=Max(0,grade*rider.speed-rider.jump.vertical);
                float skid=Form.boost!=0 && air<.53f?Abs(Sin(Form.spin*Deg2Rad*.5f)):0;
                if(Form.boost!=0 && air>=.16f && air<.44f && skid>.64f)
                {
                    LoseEdge("Caught an edge  ·  Skip short spins");
                    return false;
                }
                Instability=Clamp01(Instability+InverseLerp(3,8,impact)*(.18f+.65f*turn+.45f*rider.tuck)+skid*.37f);
            }
            if(Instability<1) return true;
            LoseEdge(rider.lastJump.flying?"Hard landing  ·  Straighten up":"Lost grip  ·  Slow down before turning");
            return false;
        }
    }
}
