Shader "Alpenglow/Piste"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+4" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            // A slope bias pushes the piste over painted lines and ski edges.
            Offset 0,-1
            // Draw after the mountain. Keep depth writes for skis and tracks.
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "AlpineLight.hlsl"
            struct V { float4 position:POSITION; float3 normal:NORMAL; float2 lane:TEXCOORD0; half4 state:COLOR; };
            struct P { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 n:TEXCOORD1; float2 lane:TEXCOORD2; half4 state:COLOR; };
            P vert(V v)
            {
                P o;
                o.world=TransformObjectToWorld(v.position.xyz); o.clip=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.normal);
                o.lane=v.lane; o.state=v.state;
                return o;
            }
            half4 frag(P i):SV_Target
            {
                half3 n=normalize(i.n);
                float width=fwidth(i.lane.x);
                // Keep the existing ten grooves per metre, fading before the
                // camera can no longer resolve a pair of neighbouring grooves.
                float ridges=(1-smoothstep(.023,.055,width))*i.state.x*(1-_DeepSnow);
                float ripple=cos(i.lane.x*62.83185)*ridges;
                half3 powder=lerp(half3(.70,.825,.963),half3(.837,.932,1),i.state.x);
                half3 c=lerp(powder,half3(.31,.59,.79),i.state.y*.89);
                float pixel=max(length(ddx(i.world.xz)),length(ddy(i.world.xz)));
                float grain=lerp(alpineNoise(i.world.xz*4.2),.5,smoothstep(.07,.32,pixel));
                float pack=alpineNoise(i.world.xz*.87);
                float churn=(1-i.state.x)*(.4+.6*i.state.z);
                float relief=.0038*ripple+.008*(grain-.5)+.042*(pack-.5)*churn;
                relief+=_DeepSnow*(.05*(pack-.5)+.013*(grain-.5));
                n=snowRelief(i.world,n,relief*(1-i.state.w)*(1-.8*i.state.y));
                // Keep a wet edge at the snow line, with soil and turf fixed
                // to the ground as the depth changes under the camera.
                half edge=smoothstep(.22,.78,i.state.w+.19*(grain-.5)+.22*(pack-.5));
                if(edge>0)
                {
                    half grass=smoothstep(.24,.775,alpineNoise(i.world.xz*.26+float2(3,0)));
                    half3 dirt=lerp(half3(.10,.038,.018),half3(.305,.14,.065),grain);
                    half3 turf=lerp(half3(.133,.162,.045),half3(.381,.351,.10),grain);
                    half3 ground=lerp(dirt,turf,grass)*(.51+.49*i.state.w);
                    c=lerp(c,ground,edge);
                }
                c*=.906+.054*(grain-.5)+.097*ripple+.08*(pack-.5);
                c*=1-.15*i.state.z;
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half gloss=saturate(dot(n,SafeNormalize(v+_AlpSun.xyz)));
                half shine=.082*pow(gloss,16)+i.state.y*.52*pow(gloss,74);
                half3 direct=snowSun(i.world,n);
                c=c*(snowAmbient(n)+direct+localLight(i.world))+direct*shine*(1-edge);
                // Bring the actual wind-sculpted snow, shadows and rock back
                // through the grooming. Break up both margins in world space.
                float drift=alpineNoise(i.world.xz*.19);
                float shoulder=3.9+1.9*(drift-.5)+.72*(pack-.5)+.23*(grain-.5);
                // Clear the last triangle even on a diagonal (0.75 m grid
                // with a 0.45 m apron beyond the survey line).
                float cover=smoothstep(.62,shoulder,i.lane.y);
                return half4(aerial(c,i.world),cover*(1-.55*_DeepSnow));
            }
            ENDHLSL
        }
    }
}
