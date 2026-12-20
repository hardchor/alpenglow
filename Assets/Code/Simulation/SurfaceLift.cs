using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public sealed partial class Valley
    {
        // Keep the shared valley survey intact for older plans and saves.
        readonly Product[] surfaceProducts={
            new(){key="tbar",name="T-bar",size=2,rate=2.8f,cost=3400,daily=106},
            new(){key="platter",name="Platter",size=1,rate=2.35f,cost=2400,daily=76},
            new(){key="carpet",name="Magic carpet",size=1,rate=.85f,cost=1100,daily=36},
            new(){key="coveredCarpet",name="Covered carpet",size=1,rate=.85f,cost=1600,daily=49}
        };
        public IEnumerable<Product> Catalogue
        {
            get
            {
                foreach(var product in products) if(product.IsLift) yield return product;
                foreach(var product in surfaceProducts) yield return product;
                foreach(var product in products) if(!product.IsLift) yield return product;
            }
        }
        public Product FindProduct(string key)
        {
            foreach(var p in products) if(p.key==key) return p;
            foreach(var p in surfaceProducts) if(p.key==key) return p;
            return null;
        }
    }

    public sealed partial class Route
    {
        public static bool IsCarpet(string key)=>key is "carpet" or "coveredCarpet";
        public static bool IsSurface(string key)=>IsCarpet(key) || key is "tbar" or "platter";
        public bool SurfaceLift=>IsSurface(kind);
        public bool Carpet=>IsCarpet(kind);
        public const float TowLead=1.1f, LoadOffset=2.8f, TowHeight=3.62f;
        public float TrackLength=>Carpet?Vector3.Distance(Terminal(false),Terminal(true)):span;
        public float RideLength=>Carpet?TrackLength:SurfaceLift?span-2*LoadOffset:span;
        public int Sections=>Max(1,RoundToInt((TrackLength-2)/4));
        public const float ReturnWidth=14;
        public Vector2 ReturnPin(bool summit)=>(summit?top:bottom)-Right(Uphill)*10.5f;
        public float QueueX=>SurfaceLift?-radius:0;

        static Route SurfaceLine(Valley map,Vector2 start,Vector2 end,Product product,float span)
        {
            bool belt=IsCarpet(product.key);
            float radius=belt?0:1.65f;
            int bays=belt?1:Max(1,CeilToInt(span/22));
            int rate=product.MetrePrice;
            var q=new Route{kind=product.key,type=product.name,bottom=start,top=end,span=span,
                radius=radius,turn=PI*radius,speed=product.rate,seats=(int)product.size,
                liftPrice=product.cost+RoundCash(rate*span),liftDaily=product.daily,masts=new float[bays+1]};
            for(int i=0;i<=bays;i++) q.masts[i]=map.Height(q.Mast(i))+Snowpack.Skin+(belt?.06f:TowHeight);
            // The belt has no visible returning seats. Leave a spare interval so a
            // ticket cannot be reused until its rider has cleared the exit apron.
            q.count=belt?CeilToInt(q.TrackLength/2.6f)+1:Max(2,RoundToInt(2*(span+q.turn)/12));
            q.length=belt?q.count*2.6f:2*(span+q.turn);
            q.spacing=q.length/q.count;
            return q;
        }

        public float BedHeight(float z)
        {
            int bay=Clamp(FloorToInt(z/Bay),0,masts.Length-2);
            return LerpUnclamped(masts[bay],masts[bay+1],z/Bay-bay)-Snowpack.Skin-(Carpet?.06f:TowHeight);
        }
        public float TowRopeHeight(float z)
        {
            // Carry the rope level across the three wheels of each tower.
            int i=Clamp((int)(z/Bay),0,masts.Length-2);
            return Lerp(masts[i],masts[i+1],(z-i*Bay-.72f)/(Bay-1.44f));
        }

        public Vector3 SurfaceFoot(int slot,float metres)
        {
            if(Carpet) return Vector3.Lerp(Terminal(false),Terminal(true),metres/TrackLength);
            float z=LoadOffset+Clamp(metres,0,Max(0,RideLength));
            var pos=Local(bottom,Uphill,-radius+(seats==1?0:slot==0?-.35f:.35f),z);
            return Flat(pos)+Vector3.up*(BedHeight(z)+Snowpack.Skin);
        }
    }
}
