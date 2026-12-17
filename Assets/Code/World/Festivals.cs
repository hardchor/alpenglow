using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    internal sealed partial class AlpineWorld
    {
        readonly Fixture[] stalls=new Fixture[4];
        readonly Light[] marketLights=new Light[4];
        readonly string[] stallNames={"MarketPunch","MarketBakery","MarketToys","MarketOrnaments"};
        Fixture deck,strings;
        float shutters,marketTime;
        readonly List<Vector3> lanterns=new();
        int marketState;
        Vector3 landing;
        Quaternion frontage;
        static readonly Color[] sparks={
            new(1,.48f,.093f),new(1,.052f,.13f),new(1,.8f,.3f),new(.09f,.69f,1)
        };
        Vector3 DeckPoint(float x,float y,float z)=>landing+frontage*new Vector3(x,y,z);

        // Timber stalls stand on a removable deck between the foot and ski crossings.
        // Visitors on the deck are scenery. Sales only happen at a real resort business.
        void Market(Season g)
        {
            int previous=marketState;
            marketState=g.EventIndex!=0?0:g.s.tick<Season.LastDance?2:1;
            landing=map.Ground(g.MarketSite,1.05f);
            frontage=Face(Right(map.AlongRoad(g.MarketSite.x)));
            if(marketState==0)
            {
                if(previous!=0)
                {
                    deck.Hide(); strings.Hide();
                    foreach(var stall in stalls) stall.Hide();
                    foreach(var light in marketLights) light.enabled=false;
                }
                return;
            }

            bool open=marketState==2;
            float dt=g.Seconds-marketTime;
            marketTime=g.Seconds;
            float target=open?0:1;
            if(previous==2 && !open) dt=Min(dt,(g.s.tick-Season.LastDance)*Season.Dt);
            shutters=previous==0 || dt<0?target:MoveTowards(shutters,target,dt/1.05f);
            float distance=Vector3.Distance(camera.transform.position,landing);
            float range=distance/32;
            deck??=new Fixture(this,"MarketDeck");
            strings??=new Fixture(this,"MarketLights");
            int level=deck.Set(landing,frontage,range);
            strings.Set(deck.Node("Lights").position,frontage,range,light:open);
#if UNITY_EDITOR
            models.Report?.Invoke("MarketDeck",level);
            models.Report?.Invoke("MarketLights",level);
#endif
            lanterns.Clear();
            for(int i=0;i<4;i++)
            {
                var id=stallNames[i];
                var stall=stalls[i]??=new Fixture(this,id,true);
                level=stall.Set(deck.Node(id).position,frontage,range,shutters,open);
#if UNITY_EDITOR
                models.Report?.Invoke(id,level);
#endif
                var at=stall.Node("CanopyLight").position;
                lanterns.Add(at);
                if(!marketLights[i])
                {
                    var light=new GameObject(id+" canopy").AddComponent<Light>();
                    light.transform.SetParent(root,false);
                    light.type=LightType.Point;
                    light.range=5.1f;
                    light.color=new Color(1,.61f,.27f);
                    light.shadows=LightShadows.None;
                    marketLights[i]=light;
                }
                marketLights[i].transform.position=at;
                marketLights[i].intensity=g.Dusk*2.7f;
                marketLights[i].enabled=open && g.Dusk>.025f && distance<115;
            }
        }

        void Festivities(Season g)
        {
            if(g.Fireworks && (eye-landing).sqrMagnitude<620*620 && models.Visible(landing+Vector3.up*44,90))
                FireworkDisplay(g.Seconds);
            if(marketState!=0) models.Put("ChristmasSpruce",deck.Node("Tree").position,frontage,.69f);
            if(marketState!=2 || (eye-landing).sqrMagnitude>360*360 || !models.Visible(landing,16)) return;
            float t=g.Seconds;
            for(int i=0;i<4;i++)
                for(int j=0;j<3;j++)
                {
                    int n=i*3+j;
                    bool child=j==2 && (i&1)!=0;
                    var point=stalls[i].Node(j==0?"Vendor":"Customer").position+Vector3.up*.016f;
                    if(j==2) point+=frontage*new Vector3(-1.87f,0,1.19f);
                    var rot=frontage*Quaternion.Euler(0,(j==0?0:j==1?166:218)-(child?83.5f:77)+10*Sin(t*1.43f+n),0);
                    var pose=new Vector4((child?0:1)+.09f*Sin(t*1.9f+n),0,0,Sin(t*1.34f+n)*.58f);
                    models.Put(child?"VillageChild":"Villager",point,rot,CrowdFit.Walker(child),
                        new ModelBank.Motion(pose:pose),jackets[(3*i+j+3)%jackets.Length]);
                }
            if(g.Dusk<.06f || (eye-landing).sqrMagnitude>165*165) return;
            foreach(var bulb in lanterns)
            {
                Particle(bulb,.36f,.42f*g.Dusk,sparks[0]);
                Particle(bulb,.132f,.98f*g.Dusk,sparks[2]);
            }
        }

        void FireworkDisplay(float time)
        {
            for(int j=0;j<4;j++)
            {
                float clock=time*.29f+j*.25f;
                int seed=FloorToInt(clock)*17+j;
                float phase=Frac(clock);
                float y=33+16*(1+Sin(seed*7));
                var pad=DeckPoint(34*Sin(seed*4.6f),2,18*Cos(seed*2.27f));
                var colour=sparks[(seed*3)%4];
                if(phase<.26f)
                {
                    float rise=phase/.26f;
                    var pos=pad+Vector3.up*(rise*(1.3f-.3f*rise)*y);
                    for(int i=0;i<10;i++) Particle(pos-Vector3.up*i*.46f,.49f,1-i*.1f,sparks[2]);
                    continue;
                }
                if(phase>.92f) continue;
                float age=(phase-.26f)/.66f;
                var origin=pad+Vector3.up*y;
                if(age<.16f) Particle(origin,6,.86f*(1-age/.16f),colour);
                for(int i=0;i<67;i++)
                {
                    float a=2.399963f*i+seed,h=i/33f-1;
                    float radius=Sqrt(Max(0,1-h*h));
                    var direction=new Vector3(radius*Cos(a),h,radius*Sin(a))*(16+3*Sin(11*i));
                    var tint=i%5==0?sparks[2]:colour;
                    float strength=(1-age*age)*(.84f+.16f*Sin(time*18+i));
                    Vector3 Point(float u)=>origin+direction*(1-Pow(1-u,3))-Vector3.up*(13*u*u);
                    var point=Point(age);
                    Particle(point,1.49f,.4f*strength,tint);
                    Particle(point,.67f,1.6f*strength,tint);
                    for(int k=1;k<=5;k++)
                        Particle(Point(Max(0,age-k*.017f)),.47f,1.15f*strength*(1-k*.15f),tint);
                }
            }
        }
    }
}
