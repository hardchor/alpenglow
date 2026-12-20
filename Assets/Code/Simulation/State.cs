using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Alpenglow
{
    // Save stable object IDs and player decisions. Resolve runtime geometry and links after loading.
    [Serializable]
    public abstract class Facility
    {
        public int id, plan=-1, level=1, cost, visits, sales, soldToday, visitsToday;
        public string name, type;
        public bool closed, blocked, hasOpened;
        [NonSerialized] public Product spec;
        public virtual bool Open => !closed && !blocked;
        public int Refund => Valley.RoundCash(cost*.45f);
        public int UpgradeFee => Valley.RoundCash(cost*(.26f+level*.115f));
        public float Daily => spec.daily*(closed?.24f:1)*(1+(level-1)*.3f);
        public abstract Vector2 Point { get; }
    }

    [Serializable]
    public sealed class Lift : Facility
    {
        public Vector2 bottom, top;
        public double rope, surfaceTravel;
        public int boardedToday,wear;
        [NonSerialized] public List<Visitor>[] lines;
        [NonSerialized] public Route cable;
        [NonSerialized] public int waiting;
        [NonSerialized] public float longest;
        [NonSerialized] public bool spinning, admitting, returning, windHold;
        public override bool Open => base.Open && !windHold;
        public float NextChair => (float)((cable.spacing-rope%cable.spacing)/Speed);
        public override Vector2 Point => bottom;
        public float Speed => cable.speed*(1+.12f*(level-1))*(1-.0035f*wear);
        public string Model => type == "gondola" ? "Gondola" : type == "quad" ? "Quad" : "Double";
    }

    public enum DispatchMode { Night, Automatic, KeepOpen, Manual }

    [Serializable]
    public sealed class Piste : Facility
    {
        public Vector2[] pins;
        public List<RunRecord> records;
        public float width, quality=96;
        public double snow=88;
        public double[] bands;
        public bool priority,park;
        public int parkVisits;
        public int groomedOn,packed;
        public long retryAt;
        [NonSerialized] public Route path;
        [NonSerialized] public double minimum, maximum;
        [NonSerialized] public bool grooming;
        [NonSerialized] public bool[] served;
        [NonSerialized] public int[] cooling,gunCooling;
        [NonSerialized] public float[] aspect;
        [NonSerialized] public int coverage;
        public override Vector2 Point => path.Centre(path.distance*.5f);
        public Vector2 Start => path.line[0];
        public Vector2 Finish => path.line[^1];
        public override bool Open => base.Open && minimum >= 16 && !grooming;
        public int Grade => Valley.Skill(type);
        public string Condition => minimum<16 ? "Bare" : quality<36 ? "Icy" : quality<56 ? "Rutted" :
            quality<75 ? "Tracked" : quality<90 ? "Packed" : "Corduroy";
        public int Sections => CeilToInt(path.distance/2);
        public float Depth(float metres) => (float)(bands==null || bands.Length==0 ? snow :
            bands[Clamp((int)(metres*bands.Length/path.distance),0,bands.Length-1)]);
        public void ReadDepth()
        {
            minimum=maximum=snow;
            if (bands==null || bands.Length==0) return;
            minimum=125; maximum=0;
            double sum=0;
            foreach(double cm in bands) { minimum=Math.Min(minimum,cm); maximum=Math.Max(maximum,cm); sum+=cm; }
            snow=sum/bands.Length;
        }
    }

    [Serializable]
    public sealed class Building : Facility
    {
        public Vector2 pos;
        public float yaw, along, inset;
        public int run, plaza, plot, side, tariff=1;
        public override Vector2 Point => pos;
        public Vector2 Forward => Valley.Forward(yaw);
        public Vector2 Local(float x,float z) => Valley.Local(pos,Forward,x,z);
        public Vector2 Lot(int i) => i==1 ? Local(0,-19.5f) : Local(i==0?17.9f:-17.9f,-4.7f);
        public bool OnLeg(Leg leg) => run>0 && leg.run==run && leg.start<=along-6 && leg.end>=along+18;
        public int Price(Valley map) => spec.Price(level,map.tariffs[tariff]);
        public int occupied;
        public int Beds => type=="lodge"?10+5*level:0;
        public int Seats => spec.Capacity(level);
        public Vector2 Table(int index)
            => type=="bench"?pos:Local(index%2==0?Terraces.HalfRow:-Terraces.HalfRow,spec.size*.72f+3);
        public int SeatSide(int index) => (index&2)==0?1:-1;
        public Vector2 Seat(int index)
        {
            float across=type=="bench"?(index%2==0?.65f:-.65f):(index<4?.65f:-.65f);
            return Valley.Local(Table(index),Forward,across,SeatSide(index)*.95f);
        }
    }

    [Serializable]
    public struct Leg
    {
        public int lift, run;
        public float start, end;
        public int Id => lift+run;
        public bool IsLift => lift>0;
    }

    public sealed class Journey
    {
        public Leg[] legs;
        public string key;
        public static string Signature(Leg[] legs)
        {
            static string Code(Leg e)=>e.IsLift?"l"+e.lift:$"{e.run}@{FloorToInt(e.start+.5f)}-{FloorToInt(e.end+.5f)}";
            return string.Join(",",Array.ConvertAll(legs,Code));
        }
        public int skill;
        public float distance;
        public int First => legs[0].lift;
        public int Last => legs[^1].run;
        public bool Includes(int id)
        {
            foreach(var leg in legs) if(leg.Id==id) return true;
            return false;
        }
    }

    [Serializable]
    public sealed partial class ResortData
    {
        public const int CurrentSchema=3;
        public Winter winter;
        public int schema=CurrentSchema, next=1, tick, day=1, week=1;
        public long elapsed;
        public uint slipSeed=87530987;
        public int smiles,slips;
        public uint seed=3323;
        public int fare=52, goals, guests, laps, meals, lessons, beginner, happy, tumbles, rescues;
        public int bestLifts, bestBanks, bestVillages, dayGuests, dayLaps;
        public float reputation=76;
        public double naturalSnow=88, powder;
        public bool opening;
        public double cash=32500;
        public List<Lift> lifts=new();
        public List<Piste> runs=new();
        public List<Building> buildings=new();
    }
}
