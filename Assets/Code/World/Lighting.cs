using UnityEngine;
using static UnityEngine.Mathf;
using static Alpenglow.Valley;

namespace Alpenglow
{
    public sealed partial class Valley
    {
        public const int LampSpacing=24, LampSlots=100;
        public bool RoadLamp(int slot,out Vector2 pole,out Vector3 pool)
        {
            pole=Vector2.zero; pool=Vector3.zero;
            if(slot<0 || slot>=LampSlots) return false;
            float x=slot*LampSpacing-halfX;
            foreach(var village in towns)
                if(Abs(village.x-x)<=19 || Abs(village.x+43-x)<=7) return false;
            pole=Beside(x,-5.7f);
            pool=Ground(Beside(x,-3.3f),1.55f);
            return true;
        }
    }

    internal sealed partial class AlpineWorld
    {
        readonly Vector4[] pools=new Vector4[40];
        readonly float[] distances=new float[40];
        Season lightSource;
        int lightSample,lightMode,lightDay,lightPrecip;

        void StreetLamps()
        {
            // Fixed spacing means a fragment can only see one lamp. Keep this
            // table separate from the moving lights, even in an overhead view.
            var street=new Vector4[LampSlots];
            for(int i=0;i<street.Length;i++)
            {
                if(!map.RoadLamp(i,out var pole,out var light)) continue;
                At(town,"StreetLamp",pole,Yaw(Right(map.AlongRoad(pole.x))),1,.14f);
                street[i]=new Vector4(light.x,light.y,light.z,1/(10.6f*10.6f));
            }
            Shader.SetGlobalVectorArray("_Street",street);
        }

        void Lights(Season game,bool night)
        {
            // Moving light positions follow the simulation. Sky and shadows only
            // need to advance when the season clock changes appreciably.
            float time=game.Seconds+(match==null?0:Max(match.Elapsed,match.partner?.Elapsed??0));
            Shader.SetGlobalFloat("_AlpTime",time);
            Shader.SetGlobalFloat("_RecentSnow",game.snow.PracticePowder?1:Max(Clamp01((float)game.s.winter.cap/20f),Clamp01(game.Weather.cm/26f)));
            Shader.SetGlobalFloat("_AlpWind",Clamp01(game.Weather.Wind/55f));
            Shader.SetGlobalFloat("_DeepSnow",game.snow.PracticePowder?1:0);
            bool timed=match!=null && !match.free;
            PoolLights(game,timed?(night?1:0):game.Dusk);
            int sample=game.s.tick/6,mode=!timed?0:night?2:1;
            if(lightSource==game && lightSample==sample && lightMode==mode && game.s.day==lightDay && game.Weather.cm==lightPrecip) return;
            lightPrecip=game.Weather.cm;
            lightSource=game; lightSample=sample; lightMode=mode; lightDay=game.s.day;
            float hour=sample*6f/Season.Hour;
            float dusk=timed?(night?1:0):Season.DuskAt(hour);
            float snowing=Clamp01(game.Weather.cm/26f);
            float golden=SmoothStep(0,1,1-Abs(dusk-.46f)*1.78f)*(1-snowing);
            Shader.SetGlobalFloat("_AlpGold",golden);
            float arc=mode==1?4:hour<16?hour:hour-24;
            float elevation=Clamp(28+27*Sin((arc+.4f)*PI/9),12,57);
            sun.transform.rotation=Quaternion.Euler(Lerp(Lerp(elevation,37,dusk),11,golden),42+Clamp(arc,-1,10)*11,0);
            sun.color=Color.Lerp(Color.Lerp(new Color(1,.928f,.83f),new Color(1,.57f,.31f),golden),new Color(.44f,.60f,1),dusk*(1-.84f*golden));
            sun.intensity=Lerp(1.02f,.13f,dusk)*(1-.66f*snowing);
            sun.shadowStrength=Lerp(.81f,.23f,snowing);
            var ambient=Color.Lerp(new Color(.41f,.53f,.7f),new Color(.053f,.082f,.165f),dusk);
            var top=Color.Lerp(Color.Lerp(new Color(.066f,.32f,.71f),new Color(.37f,.54f,.69f),snowing),new Color(.006f,.014f,.043f),dusk);
            var haze=Color.Lerp(Color.Lerp(new Color(.62f,.81f,.99f),new Color(1,.48f,.25f),golden),new Color(.061f,.097f,.188f),dusk);
            ambient=Color.Lerp(ambient,new Color(.38f,.37f,.55f),golden*.71f);
            haze=Color.Lerp(haze,new Color(.97f,.43f,.27f),golden*.68f);
            top=Color.Lerp(top,new Color(.12f,.135f,.39f),golden*.65f);
            RenderSettings.ambientSkyColor=ambient.gamma;
            RenderSettings.ambientEquatorColor=(ambient*.88f).gamma;
            RenderSettings.ambientGroundColor=(ambient*.73f).gamma;
            RenderSettings.fogDensity=.00058f+snowing*.00055f;
            RenderSettings.fogColor=haze.gamma;
            Shader.SetGlobalVector("_AlpAmbient",ambient);
            Shader.SetGlobalVector("_AlpHaze",haze);
            Shader.SetGlobalVector("_AlpSky",top);
            Shader.SetGlobalVector("_AlpSun",-sun.transform.forward);
            Shader.SetGlobalFloat("_AlpDusk",dusk);
            Shader.SetGlobalFloat("_AlpPrecip",snowing);
        }

        void PoolLights(Season game,float dusk)
        {
            int count=0;
            if(dusk>.01f)
            {
                var eye=camera.transform.position;
                void Offer(Vector2 pos,float reach,float height=1.55f)
                {
                    var p=map.Ground(pos,height);
                    float dist=(eye-p).sqrMagnitude;
                    if(PartnerCamera!=null) dist=Min(dist,(PartnerCamera.transform.position-p).sqrMagnitude);
                    int at=count;
                    if(at<pools.Length) count++;
                    else
                    {
                        float far=dist;
                        for(int i=0;i<pools.Length;i++)
                            if(distances[i]>far) { at=i; far=distances[i]; }
                        if(at==pools.Length) return;
                    }
                    pools[at]=new Vector4(p.x,p.y,p.z,Sign(reach)/(reach*reach));
                    distances[at]=dist;
                }
                foreach(var (pos,range) in lamps)
                    if(range>0 || match!=null || game.s.tick<Season.NightSki) Offer(pos,range);
                if(game.s.tick<Season.LastDance)
                {
                    if(marketState==2)
                        for(int i=0;i<4;i++)
                        {
                            var at=stalls[i].Node("StreetLight").position;
                            var pos=new Vector2(at.x,at.z);
                            Offer(pos,6.8f,at.y-map.Height(pos));
                        }
                    Offer(game.StageCentre,10,3.8f);
                    foreach(var b in game.clubs) Offer(Local(b.at,Forward(b.yaw),0,b.scale*8.6f),11);
                }
                foreach(var cat in game.s.jobs)
                    if(cat.Visible) { Offer(cat.pos+cat.heading*9,-15); Offer(cat.Comb,8); }
                foreach(var o in game.s.road) Offer(o.Position(map)+map.AlongRoad(o.x)*o.dir*(o.Bus?9:5.7f),8);
            }
            if(count>0) Shader.SetGlobalVectorArray("_AlpLight",pools);
            Shader.SetGlobalFloat("_AlpLightCount",count);
        }
    }
}
