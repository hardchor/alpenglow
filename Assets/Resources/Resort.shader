Shader "Alpenglow/Resort"
{
    Properties
    {
        _BaseMap("Base colour",2D)="white" {}
        _EmissionMap("Emission",2D)="black" {}
        _MetallicGlossMap("Metallic and smoothness",2D)="black" {}
        _OcclusionMap("Occlusion",2D)="white" {}
        [Normal] _BumpMap("Normal",2D)="bump" {}
        _Cull("Cull",Float)=2
        _KitMode("Model group",Float)=0
        [HideInInspector] _WriteDepth("Depth",Float)=1
        [HideInInspector] _Src("Source blend",Float)=1
        [HideInInspector] _Dst("Destination blend",Float)=0
        _Style1("Clothes 1",2D)="white" {}
        _Style2("Clothes 2",2D)="white" {}
        _Style3("Clothes 3",2D)="white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull]
        HLSLINCLUDE
        #include "AlpineLight.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Style1);
        TEXTURE2D(_Style2);
        TEXTURE2D(_Style3);
        TEXTURE2D(_EmissionMap);
        TEXTURE2D(_MetallicGlossMap);
        TEXTURE2D(_OcclusionMap);
        TEXTURE2D(_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float _Cull;
            float _KitMode;
            float4x4 _KitToVehicle;
        CBUFFER_END
        float _RecentSnow;
        // Match ModelBank.Surface. Snow cover is shared with rigid scenery.
        #define SPRUCE_MODE 9
        float3 PineWind(float3 world)
        {
            if(_KitMode!=SPRUCE_MODE) return world;
            float3 root=TransformObjectToWorld(float3(0,0,0));
            float3 offset=world-root;
            float tip=saturate(offset.y*.082);
            float gust=sin(dot(root.xz,float2(.098,.071))-_AlpTime*1.65);
            float breeze=_AlpWind*(.22+.43*gust+.16*sin(_AlpTime*3.1+root.x));
            world.xz+=float2(.86,.43)*breeze*tip*tip;
            if(_Cull==0) world.y-=saturate(length(offset.xz)*.48)*(.16*_RecentSnow+.041*abs(breeze));
            return world;
        }
        float4 _AlpRider;
        UNITY_INSTANCING_BUFFER_START(Scenery)
            UNITY_DEFINE_INSTANCED_PROP(float,_Cover)
            UNITY_DEFINE_INSTANCED_PROP(float4,_Coat)
        UNITY_INSTANCING_BUFFER_END(Scenery)
        struct V
        {
            float4 p:POSITION;
            float3 n:NORMAL;
            float4 t:TANGENT;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct P
        {
            float4 clip:SV_POSITION;
            float3 world:TEXCOORD0;
            half3 n:TEXCOORD1;
            half4 tangent:TEXCOORD2;
            float2 uv:TEXCOORD3;
            nointerpolation float cover:TEXCOORD4;
            nointerpolation half4 coat:TEXCOORD5;
            float3 vehicle:TEXCOORD6;
        };
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite [_WriteDepth]
            Blend [_Src] [_Dst]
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
                o.world=PineWind(TransformObjectToWorld(v.p.xyz));
                o.clip=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.n);
                o.tangent=half4(TransformObjectToWorldDir(v.t.xyz),v.t.w*GetOddNegativeScale());
                o.uv=v.uv;
                o.coat=UNITY_ACCESS_INSTANCED_PROP(Scenery,_Coat);
                o.vehicle=mul(_KitToVehicle,v.p).xyz;
                // Two-sided spruce boughs share the same world-space root at
                // every detail level. Keep the snow and needles in one batch.
                if(_KitMode==SPRUCE_MODE && _Cull==0)
                {
                    float3 root=TransformObjectToWorld(float3(0,0,0));
                    float seed=hash22(floor(root.xz*4+.5));
                    float crown=saturate((o.world.y-root.y)*.083);
                    o.coat=half4(.74+.24*seed,.9+.2*seed,1.05-.23*seed,.72+.45*crown);
                }
                o.cover=UNITY_ACCESS_INSTANCED_PROP(Scenery,_Cover);
                return o;
            }
            half4 frag(P i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                coverage(i.cover,i.clip.xy);
                // Fade the section of a terminal post in front of the guest.
                // Keep its shadow and the platform under their skis.
                if(_KitMode==7 && _AlpRider.w>0 && i.world.y>_AlpRider.y-1.22)
                {
                    float2 ray=_AlpRider.xz-_WorldSpaceCameraPos.xz;
                    float2 delta=i.world.xz-_WorldSpaceCameraPos.xz;
                    float length2=max(.01,dot(ray,ray));
                    float t=dot(delta,ray)/length2;
                    if(t>0 && t<1)
                    {
                        float depth=(1-t)*sqrt(length2);
                        float gap=length(delta-t*ray);
                        float visibility=max(1-smoothstep(.15,.55,depth),smoothstep(.76,1.43,gap));
                        if(visibility<.01) discard;
                        coverage(visibility,i.clip.xy);
                    }
                }
                // Keep pillars, seals and mullions. Restore the original glazing in the distance.
                if(_KitMode==2 || _KitMode==3 || _KitMode==8)
                {
                    float3 p=i.vehicle;
                    float dist=distance(_WorldSpaceCameraPos,i.world);
                    if(_KitMode==2)
                    {
                        float bay=round((p.z+3.868)/1.902);
                        bool onSide=abs(p.x)>1.39 && abs(p.x)<1.449 && abs(p.z+3.868-1.902*bay)<.884;
                        if(onSide && bay>=0 && bay<=(p.x>0?3:4) && p.y>1.536 && p.y<2.782)
                        {
                            if(dist<=69) discard;
                            coverage(smoothstep(69,104,dist),i.clip.xy);
                        }
                    }
                    else
                    {
                        bool pane=(abs(p.x)>1.33 && abs(p.x)<1.413 && abs(p.z)>.072 && abs(p.z)<.855) ||
                            (abs(p.z)>1.36 && abs(p.z)<1.439 && abs(p.x)<.859);
                        pane=pane && p.y> -3.064 && p.y< -1.87;
                        if(_KitMode==8)
                        {
                            if(!pane || dist>61) discard;
                            // One coloured reflection on the outer face of each door.
                            // The distant opaque shell replaces it as occupants fade.
                            if(abs(p.x)>1.33 && abs(p.x)<1.38) discard;
                            float3 sight=normalize(_WorldSpaceCameraPos-i.world);
                            float3 normal=normalize(i.n);
                            float grazing=pow(1-saturate(abs(dot(sight,normal))),3);
                            float sky=smoothstep(-.19,.25,reflect(-sight,normal).y);
                            float rim=1-smoothstep(0,.15,min(-1.87-p.y,p.y+3.064));
                            float stripe=abs(p.y+2.32+.36*(abs(p.x)>1.33?p.z:p.x));
                            float sheen=1-smoothstep(.04,.20,stripe);
                            half3 tint=lerp(half3(.028,.115,.18),half3(.17,.37,.53),sky);
                            tint+=half3(.24,.34,.39)*(sheen*.54+grazing);
                            tint*=lerp(1,.32,_AlpDusk);
                            float opacity=(.39+.29*grazing+.12*rim+.09*sheen)*(1-smoothstep(36,61,dist));
                            return half4(aerial(tint,i.world),opacity);
                        }
                        if(pane)
                        {
                            if(dist<=36) discard;
                            coverage(smoothstep(36,61,dist),i.clip.xy);
                        }
                    }
                }
                half3 rgb=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                if((_KitMode==4 || _KitMode==5) && i.coat.a>.5)
                {
                    half3 hue=rgb/max(.001,max(rgb.r,max(rgb.g,rgb.b)));
                    half mask=_KitMode==4?1-smoothstep(.06,.22,distance(hue,half3(.014,.97,1))):
                        1-smoothstep(.035,.12,distance(hue,half3(1,.068,.022)));
                    half grain=clamp(max(rgb.r,max(rgb.g,rgb.b))/(_KitMode==4?.188:.815),.34,1.08);
                    if(i.coat.a>3.5) rgb=SAMPLE_TEXTURE2D(_Style3,sampler_BaseMap,i.uv).rgb;
                    else if(i.coat.a>2.5) rgb=SAMPLE_TEXTURE2D(_Style2,sampler_BaseMap,i.uv).rgb;
                    else if(i.coat.a>1.5) rgb=SAMPLE_TEXTURE2D(_Style1,sampler_BaseMap,i.uv).rgb;
                    rgb=lerp(rgb,i.coat.rgb*grain,mask*.94);
                }
                half3 light=SAMPLE_TEXTURE2D(_EmissionMap,sampler_BaseMap,i.uv).rgb;
                half2 metal=SAMPLE_TEXTURE2D(_MetallicGlossMap,sampler_BaseMap,i.uv).ra;
                half ao=SAMPLE_TEXTURE2D(_OcclusionMap,sampler_BaseMap,i.uv).g;
                half3 normal=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BaseMap,i.uv));
                half3 side=i.tangent.w*cross(i.n,i.tangent.xyz);
                half3 n=normalize(i.n*normal.z+i.tangent.xyz*normal.x+side*normal.y)*IS_FRONT_VFACE(face,1,-1);
                if(_KitMode==SPRUCE_MODE && _Cull==0)
                {
                    half needles=smoothstep(.002,.026,rgb.g-rgb.r)*(1-smoothstep(.11,.38,rgb.g));
                    half exposed=saturate(n.y*.6+.56);
                    half3 bough=lerp(half3(.81,.9,1),half3(1,.995,.98),exposed);
                    rgb*=lerp(bough,i.coat.rgb*1.23,needles)*i.coat.a;
                }
                if(_RecentSnow>0 && (_KitMode==1 || _KitMode==SPRUCE_MODE || (_KitMode==6 && i.coat.a>.5)))
                {
                    float drift=.12*sin(i.world.x*2.7+sin(i.world.z*3.1))+.09*cos(i.world.z*2);
                    half cover=smoothstep(.57-.32*_RecentSnow,.97-.31*_RecentSnow,n.y+drift)*smoothstep(0,.78,_RecentSnow);
                    half glaze=smoothstep(.006,.19,max(light.r,max(light.g,light.b)));
                    half frost=.92*cover*(1-glaze);
                    rgb=lerp(rgb,max(rgb,half3(.79,.88,.97)+.09*saturate(n.y)),frost);
                    metal=lerp(metal,half2(0,.12),frost);
                }
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                BRDFData brdf=InitializeBRDFData(rgb,metal.x,half3(0,0,0),min(.91,metal.y),1,false,false);
                half3 direct=LightingPhysicallyBased(brdf,sun,n,eye,true,false);
                half3 sky=lerp(_AlpHaze.rgb,_AlpSky.rgb,saturate(reflect(-eye,n).y));
                half3 reflected=sky*brdf.specular*(.32+.41*metal.y);
                half3 ambient=_AlpAmbient.rgb*(.76+.24*saturate(n.y));
                half3 c=direct+(ambient*brdf.diffuse+reflected+rgb*localLight(i.world))*ao;
                // Keep the artist's window and sign colours when the sun is low.
                half glow=smoothstep(.006,.19,max(light.r,max(light.g,light.b)));
                c=lerp(c,c*.34+light*(.74+.76*_AlpDusk+.17*_AlpGold)+rgb*.21,glow);
                return half4(aerial(c,i.world),1);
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
                float3 world=PineWind(TransformObjectToWorld(v.p.xyz));
                float3 n=TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir=normalize(_LightPosition-world);
                #else
                    float3 dir=_LightDirection;
                #endif
                Silhouette o;
                o.clip=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,n,dir)));
                o.cover=UNITY_ACCESS_INSTANCED_PROP(Scenery,_Cover);
                return o;
            }
            half4 depth(Silhouette i):SV_TARGET
            {
                coverage(i.cover,i.clip.xy);
                return 0;
            }
            ENDHLSL
        }
    }
}
