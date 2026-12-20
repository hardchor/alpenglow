Shader "Hidden/Alpenglow/DownhillBlur"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Strength;

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 p = uv - 0.5;
                // Keep the rider and the line ahead sharp. Nearby snow moves
                // fastest, with little streaking across the distant skyline.
                float2 screen = uv;
                TransformNormalizedScreenUV(screen);
                float down = 0.5 - screen.y;
                float radius = length(float2(p.x, down * 0.9));
                float amount = smoothstep(0.17, 0.49, radius) * smoothstep(-0.51, 0.06, down) * _Strength;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (amount < 0.001) return color;

                // Symmetric samples along the fall line's optical flow.
                float2 stepUV = p * (amount * 0.004);
                // Stagger the taps at high resolutions to avoid repeated outlines.
                float jitter = frac(52.982 * frac(dot(input.positionCS.xy, float2(0.06711, 0.00584)))) - 0.5;
                UNITY_UNROLL
                for (int i = 1; i <= 6; i++)
                {
                    float2 offset = stepUV * (i + jitter);
                    color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + offset);
                    color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - offset);
                }
                return color / 13;
            }
            ENDHLSL
        }
    }
}
