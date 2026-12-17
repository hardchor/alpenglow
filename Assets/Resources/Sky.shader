Shader "Alpenglow/WinterSky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "AlpineLight.hlsl"
            struct P { float4 clip:SV_POSITION; float3 ray:TEXCOORD0; };
            P vert(float4 vertex:POSITION)
            {
                P o;
                o.clip=TransformObjectToHClip(vertex.xyz);
                o.ray=vertex.xyz;
                return o;
            }
            half4 frag(P i):SV_Target
            {
                float3 d=normalize(i.ray);
                float y=saturate(d.y);
                half3 sky=lerp(_AlpHaze.rgb,_AlpSky.rgb,pow(saturate(y*1.52),.61));
                float disk=saturate(dot(d,_AlpSun.xyz));
                float dark=_AlpDusk;
                half3 sun=lerp(half3(1,.69,.34),half3(.4,.63,1),dark);
                sun=lerp(sun,half3(1,.52,.19),_AlpGold);
                sky+=half3(.74,.26,.09)*_AlpGold*pow(disk,4)*(1-smoothstep(.09,.55,y));
                sky+=sun*(1-.91*_AlpPrecip)*(pow(disk,38)*.17+pow(disk,590)*.35+smoothstep(.99965,.99987,disk)*2.1);
                float2 st=d.xz/max(.055,y);
                float2 uv=st*.84+float2(_AlpTime*.002,0);
                float n=alpineNoise(uv)*.56+.25*alpineNoise(uv*2.35)+.12*alpineNoise(uv*5.6)+.07*alpineNoise(uv*17);
                float clouds=smoothstep(.525-.34*_AlpPrecip,.81-.12*_AlpPrecip,n)*smoothstep(.02,.21,y);
                half3 tint=lerp(half3(.96,.97,1),half3(.065,.086,.16),dark);
                float rim=saturate(.49+3.1*(n-alpineNoise(uv+_AlpSun.xz*.19)));
                tint=lerp(tint,lerp(half3(.31,.22,.33),half3(1,.46,.24),rim),_AlpGold);
                sky=lerp(sky,tint*(.66+.23*n+.21*rim),clouds*.91);
                sky=lerp(sky,half3(.67,.75,.84)*(1-.83*dark),_AlpPrecip*_AlpPrecip*.68);
                float2 star=st*134;
                float sparkle=smoothstep(.993,1,hash22(floor(star)))*(1-smoothstep(.05,.4,length(frac(star)-.5)));
                sky+=sparkle*dark*dark*(1-clouds)*smoothstep(.18,.55,y);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
