Shader "Alpenglow/Kit"
{
    Properties
    {
        _BaseMap("Palette",2D)="white" {}
        _Board("Board",Float)=0
        _Rig("Articulated",Float)=0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "AlpineLight.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float _Board;
            float _Rig;
            float4 _SkiUp, _SkiShape;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(Actors)
            UNITY_DEFINE_INSTANCED_PROP(float4,_Gesture)
            UNITY_DEFINE_INSTANCED_PROP(float4,_SkiEdges)
            UNITY_DEFINE_INSTANCED_PROP(float4,_Coat)
            UNITY_DEFINE_INSTANCED_PROP(float,_Cover)
        UNITY_INSTANCING_BUFFER_END(Actors)

        struct V
        {
            float4 p:POSITION;
            float3 n:NORMAL;
            float2 uv:TEXCOORD0;
            float4 anchor:TEXCOORD2;
            float4 spin:TEXCOORD3;
            float4 shift:TEXCOORD4;
            float4 flex:TEXCOORD5;
            float4 ski:TEXCOORD6;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct P
        {
            float4 clip:SV_POSITION;
            float3 world:TEXCOORD0;
            float2 uv:TEXCOORD1;
            half3 n:TEXCOORD2;
            half4 coat:TEXCOORD3;
            nointerpolation float cover:TEXCOORD4;
        };

        float3 hinge(float3 p,float3 axis,float s,float c)
        {
            return c*p+s*cross(axis,p)+(1-c)*axis*dot(axis,p);
        }

        void dressed(V v,out float3 position,out float3 normal)
        {
            float lift=0;
            if(_Rig>.5)
            {
                float4 pose=UNITY_ACCESS_INSTANCED_PROP(Actors,_Gesture);
                float s,c;
                // Metal can repeat the last UV channel when TEXCOORD5 is absent.
                // Applying that value as flex would double the hand and cup travel.
                if(_Rig>1.5) v.p.xyz+=v.flex.xyz*abs(pose[(uint)v.flex.w]);
                // The board and both bindings share a pivot. Each ski has its own.
                // Keep the artist's toe-in, then open the beginner's wedge.
                if(_SkiUp.w>0 && v.ski.w!=0)
                {
                    float4 edges=UNITY_ACCESS_INSTANCED_PROP(Actors,_SkiEdges);
                    float side=sign(v.ski.w), weight=abs(v.ski.w);
                    float3 up=normalize(_SkiUp.xyz);
                    float3 axis=v.spin.xyz;
                    float3 lateral=cross(_SkiUp.xyz,axis);
                    if(_SkiShape.x>0)
                    {
                        sincos(-side*_SkiShape.x,s,c);
                        axis=hinge(axis,up,s,c);
                    }
                    float3 r=v.p.xyz-v.ski.xyz;
                    sincos(side<0?edges.x:edges.y,s,c);
                    float3 turned=hinge(r,axis,s,c);
                    float3 normalOnEdge=hinge(v.n,axis,s,c);
                    if(_SkiShape.y>0)
                    {
                        sincos(-side*_SkiShape.y*pose.w,s,c);
                        turned=hinge(turned,up,s,c)+lateral*(side*_SkiShape.z*pose.w);
                        normalOnEdge=hinge(normalOnEdge,up,s,c);
                    }
                    v.p.xyz+=weight*(turned-r);
                    v.n=lerp(v.n,normalOnEdge,weight);
                    lift=weight*(side<0?edges.z:edges.w);
                }
                sincos(v.spin.w*pose[(uint)v.anchor.w],s,c);
                v.p.xyz=hinge(v.p.xyz-v.anchor.xyz,v.spin.xyz,s,c)+v.anchor.xyz+v.shift.xyz*pose[(uint)v.shift.w];
                v.n=hinge(v.n,v.spin.xyz,s,c);
            }
            position=TransformObjectToWorld(v.p.xyz);
            position.y+=lift;
            normal=TransformObjectToWorldNormal(v.n);
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            P vert(V v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                P o;
                float3 n;
                dressed(v,o.world,n);
                o.clip=TransformWorldToHClip(o.world);
                o.n=n;
                o.uv=v.uv;
                o.coat=UNITY_ACCESS_INSTANCED_PROP(Actors,_Coat);
                o.cover=UNITY_ACCESS_INSTANCED_PROP(Actors,_Cover);
                return o;
            }
            half4 frag(P i):SV_Target
            {
                coverage(i.cover,i.clip.xy);
                half3 a=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                bool coat=_Board>1.5?(a.g<.12*a.r && a.b>.13*a.r && a.b<.33*a.r && a.r>.06):
                    _Board>.5?(a.r<.15*a.b && a.g>.47*a.b && a.b>.04):(a.r>.11 && a.g<.12*a.r && a.b<.11*a.r);
                if(coat && i.coat.a>.5) a=i.coat.rgb*(_Board>1.5?a.r/.60:_Board>.5?a.b/.27:a.r/.77);
                a=shadeSnow(a,i.world,normalize(i.n))+a*(.08+_AlpDusk*.22+localLight(i.world));
                return half4(aerial(a,i.world),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex shadow
            #pragma fragment depth
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            struct Silhouette { float4 clip:SV_POSITION; nointerpolation float cover:TEXCOORD0; };
            Silhouette shadow(V v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 world,n;
                dressed(v,world,n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir=normalize(_LightPosition-world);
                #else
                    float3 dir=_LightDirection;
                #endif
                Silhouette o;
                o.clip=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,n,dir)));
                o.cover=UNITY_ACCESS_INSTANCED_PROP(Actors,_Cover);
                return o;
            }
            half4 depth(Silhouette i):SV_TARGET { coverage(i.cover,i.clip.xy); return 0; }
            ENDHLSL
        }
    }
}
