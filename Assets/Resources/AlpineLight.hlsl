#ifndef ALPINE_LIGHT
#define ALPINE_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
float4 _AlpAmbient, _AlpHaze, _AlpSky, _AlpSun;
float4 _AlpLight[40];
float4 _Street[100];
float _AlpLightCount;
float _AlpDusk;
float _AlpTime;
float _AlpPrecip;
float _AlpWind, _AlpGold, _DeepSnow;

// Two detail levels share one stable screen-space threshold during a
// transition. Zero is also the default for an ordinary, fully opaque draw.
void coverage(float amount,float2 pixel)
{
    if(amount==0 || amount>=1) return;
    float threshold=frac(52.9829189*frac(dot(floor(pixel),float2(.06711056,.00583715))));
    if(amount>0?threshold>=amount:threshold < -amount) discard;
}

float hash22(float2 p)
{
    float3 q = frac(p.xyx * float3(.1031,.103,.0973));
    q += dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float alpineNoise(float2 p)
{
    float2 f=frac(p);
    f=f*f*(3-2*f);
    float2 q=floor(p);
    return lerp(lerp(hash22(q),hash22(q+float2(1,0)),f.x),
        lerp(hash22(q+float2(0,1)),hash22(q+1),f.x),f.y);
}
// Convert a height in metres into a lighting normal, without displacing the
// survey mesh or changing where skis meet the snow. Fade grazing silhouettes.
half3 snowRelief(float3 p,half3 n,float height)
{
    float3 dx=ddx(p), dy=ddy(p);
    float3 a=cross(dy,n), b=cross(n,dx);
    float det=dot(dx,a);
    float3 gradient=(ddx(height)*a+ddy(height)*b)*sign(det)/max(abs(det),1e-6);
    return normalize(n-gradient*rsqrt(1+8*dot(gradient,gradient)));
}

half3 snowAmbient(half3 n)
{
    return _AlpAmbient.rgb*(.78+.22*saturate(n.y));
}
half3 snowSun(float3 world,half3 n)
{
    Light light=GetMainLight(TransformWorldToShadowCoord(world));
    return light.color*light.shadowAttenuation*saturate(dot(n,light.direction));
}
half3 shadeSnow(half3 color,float3 world,half3 n)
{
    return color*(snowAmbient(n)+snowSun(world,n));
}
half3 localLight(float3 world)
{
    half3 local=0;
    if(_AlpDusk>.01)
    {
        float glow=0,white=0;
        int slot=(int)floor((world.x+1200)/24+.5);
        if(slot>=0 && slot<100)
        {
            float4 a=_Street[slot];
            float3 d=world-a.xyz;
            float w=saturate(1-dot(d,d)*a.w);
            if(a.w>0) glow=w*w;
        }
        [loop] for(int k=0;k<(int)_AlpLightCount;k++)
        {
            float4 a=_AlpLight[k];
            float3 d=a.xyz-world;
            float w=saturate(1-dot(d,d)*abs(a.w));
            if(a.w>0) glow=max(glow,w*w);
            else white=max(white,w*w);
        }
        local=(glow*half3(1.05,.65,.3)+white*half3(.63,.81,1))*_AlpDusk;
    }
    return local;
}
half3 aerial(half3 c,float3 pos)
{
    // A sightline along the valley crosses more haze than one looking down
    // at a lift plan. Keep the high ridges legible above the cold air.
    float3 delta=pos-_WorldSpaceCameraPos;
    float d=max(.01,length(delta));
    float3 ray=delta/d;
    float low=1-smoothstep(35,365,.65*pos.y+.35*_WorldSpaceCameraPos.y);
    float depth=max(0,d-40)*(.00046+.00029*low+.00079*_AlpPrecip)*(1-.55*ray.y*ray.y);
    // Low clouds occupy a drifting band in valley space. Intersect the actual
    // line of sight so high peaks stay clear. Ease the effect in the map view.
    float across=1-smoothstep(.35,.91,abs(ray.y));
    float storm=_AlpPrecip*_AlpPrecip;
    depth+=max(0,d-23)*.0085*storm*across;
    float middle=clamp((131-_WorldSpaceCameraPos.y)/(abs(delta.y)>.1?delta.y:.1),.04,.96);
    float3 samplePoint=_WorldSpaceCameraPos+delta*middle;
    float band=(1-smoothstep(15,86,abs(samplePoint.y-131)))*smoothstep(80,400,d)*across;
    if(band>.001)
    {
        float2 uv=samplePoint.xz*float2(.0046,.0071)-_AlpTime*float2(.006,.0028);
        float cloud=alpineNoise(uv)*.72+alpineNoise(uv*3.23)*.28;
        depth+=smoothstep(.42,.77,cloud)*band*(.19+.52*storm+.31*_AlpGold);
    }
    float mist=1-exp2(-depth*(.21+.95*depth));
    half forward=saturate(dot(ray,_AlpSun.xyz));
    half3 air=lerp(_AlpSky.rgb,_AlpHaze.rgb,.64+.30*low);
    air+=half3(.19,.125,.065)*pow(forward,6)*(1-_AlpDusk)*(1-_AlpPrecip);
    air=lerp(air,half3(.66,.73,.81)*(1-.83*_AlpDusk),storm*.89);
    air+=half3(.5,.205,.055)*_AlpGold*pow(forward,8);
    return lerp(c,air,mist);
}
#endif
