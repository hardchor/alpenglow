Shader "Alpenglow/Flurries"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "AlpineLight.hlsl"
            struct V { float4 position:POSITION; float4 uv:TEXCOORD0; half4 color:COLOR; };
            struct P { float4 clip:SV_POSITION; float4 uv:TEXCOORD0; half4 color:COLOR; };
            P vert(V v)
            {
                P o; o.clip=TransformObjectToHClip(v.position.xyz); o.uv=v.uv; o.color=v.color; return o;
            }
            half4 frag(P p):SV_Target
            {
                float v=saturate(1-dot(p.uv.xy,p.uv.xy));
                // Ordinary flakes and close ski spray use the simple falloff.
                // Each avalanche curl carries its own seed and simulation age.
                if(p.uv.z>0)
                {
                    float2 xy=p.uv.xy;
                    float2 q=xy*3.2+p.uv.z*float2(7.5,31.7)-float2(.7,3.8)*p.uv.w;
                    float noise=.53*alpineNoise(q)+.26*alpineNoise(q*2.36)+
                                .14*alpineNoise(q*5.7)+.07*alpineNoise(q*15.3);
                    float fluff=smoothstep(.04,.77,v+.98*(noise-.56))*saturate(v*4);
                    half3 sun=TransformWorldToViewDir(_AlpSun.xyz);
                    half light=saturate(dot(half3(xy,sqrt(v)),sun)*.32+.41+xy.y*.25+(noise-.5)*.8);
                    half3 tint=lerp(half3(.47,.59,.76),half3(1,.99,.97),light);
                    return half4(p.color.rgb*tint,p.color.a*fluff);
                }
                return half4(p.color.rgb,p.color.a*v*v);
            }
            ENDHLSL
        }
    }
}
