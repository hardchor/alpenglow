Shader "Alpenglow/Saalach"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "AlpineLight.hlsl"
            struct V { float4 p:POSITION; half4 color:COLOR; };
            struct P { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 c:TEXCOORD1; };
            P vert(V v)
            {
                P o;
                o.world=TransformObjectToWorld(v.p.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.c=v.color.rgb;
                return o;
            }
            half4 frag(P p):SV_Target
            {
                float2 v=p.world.xz*float2(.42,1.3);
                float wave=alpineNoise(v-float2(_AlpTime*.85,0))*.72+alpineNoise(2.4*v-float2(_AlpTime,0))*.28;
                half3 c=p.c*(.62+wave*.72);
                c+=half3(.54,.87,.96)*smoothstep(.67,.92,wave);
                return half4(aerial(shadeSnow(c,p.world,half3(0,1,0))+c*localLight(p.world)*.37,p.world),1);
            }
            ENDHLSL
        }
    }
}
