Shader "Alpenglow/Snowlight"
{
    Properties { _Land ("Snowfield", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "AlpineLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Land;
            CBUFFER_END
            struct V { float4 position:POSITION; float3 normal:NORMAL; half4 color:COLOR; };
            struct P { float4 clip:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:COLOR; };
            P vert(V v)
            {
                P o;
                o.world=TransformObjectToWorld(v.position.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.color=v.color;
                return o;
            }
            half4 frag(P p):SV_Target
            {
                half3 n=normalize(p.normal);
                n=n.y<0 && _Land>0?-n:n;
                half3 base=p.color.rgb;
                if(_Land>0)
                {
                    float2 x=p.world.xz;
                    float pixel=max(length(ddx(x)),length(ddy(x)));
                    // Break exposed slate into shelves. Elevation keeps detail
                    // on steep faces where a top-down texture would stretch.
                    float block=alpineNoise(x*.048);
                    float2 shelf=x*float2(.14,.11)+float2(.08,-.24)*p.world.y+block*1.9;
                    float strata=alpineNoise(shelf);
                    float chips=lerp(alpineNoise(x*.56+float2(-.52,.38)*p.world.y+strata),.5,smoothstep(.52,1.75,pixel));
                    float face=1-n.y+.16*(block-.5)+.14*(strata-.5)+.115*(chips-.5);
                    float rock=smoothstep(.247,.292,face);
                    half3 slate=lerp(half3(.075,.11,.155),half3(.225,.26,.30),strata)*(.65+.67*chips);
                    // Wind scallops run obliquely across the fall line.
                    float2 wind=float2(dot(x,float2(.85,.53)),dot(x,float2(-.53,.85)));
                    float drift=(alpineNoise(wind*float2(.22,.51)+block*3)-.5)*(1-smoothstep(.46,1.75,pixel));
                    float ripple=(alpineNoise(wind*float2(1.05,3.8)+drift)-.5)*(1-smoothstep(.07,.35,pixel));
                    float loose=.102*(block-.5)+.122*drift+.063*ripple;
                    half3 powder=base*(half3(.84,.898,.98)+loose);
                    n=snowRelief(p.world,n,lerp(.12*drift+.02*ripple,.23*strata+.105*chips,rock));
                    base=lerp(powder,slate,rock);
                }
                // Keep the 32 cm stone courses continuous across stair risers.
                // Fade the joints when the tread is less than a few pixels high.
                if(p.color.a<.5 && abs(n.y)<.2)
                {
                    float2 uv=float2(dot(p.world.xz,float2(n.z,-n.x))/.83,p.world.y/.32);
                    float pixel=max(.002,fwidth(uv.y)*.32);
                    uv.x+=frac(floor(uv.y)*.5);
                    float2 edge=(.5-abs(frac(uv)-.5))*float2(.83,.32);
                    float joint=smoothstep(.004,.016+pixel,min(edge.x,edge.y));
                    float stone=.88+.18*hash22(floor(uv))+.12*(alpineNoise(uv*8)-.5);
                    float wall=lerp(.46,stone,joint);
                    base*=lerp(wall,.89,smoothstep(.026,.11,pixel));
                }
                half3 c=shadeSnow(base,p.world,n);
                c+=base*localLight(p.world);
                return half4(aerial(c,p.world),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
