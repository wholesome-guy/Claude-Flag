// Screen-space light shafts for the realistic look: the bright sky around the sun is smeared
// toward it, so masts, sails, rigging and clouds cast visible beams of light. Drawn by SunShafts.cs.
Shader "Naval/SunShafts"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        float4 _SunScreen;   // xy: sun in viewport, z: strength
        float4 _ShaftColor;
        float4 _ShaftParams; // x: brightness threshold, y: decay per sample, z: length

        #define SAMPLES 40

        float SkyLight(float2 p)
        {
            if (any(p < 0.0) || any(p > 1.0)) return 0.0;
            float raw = SampleSceneDepth(p);
            #if UNITY_REVERSED_Z
                float sky = raw <= 1e-5 ? 1.0 : 0.0;
            #else
                float sky = raw >= 0.99999 ? 1.0 : 0.0;
            #endif
            float3 c = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, p, 0).rgb;
            float bright = saturate(max(c.r, max(c.g, c.b)) - _ShaftParams.x);
            float2 d = p - _SunScreen.xy;
            d.x *= _ScreenParams.x / _ScreenParams.y;
            float radial = saturate(1.0 - length(d) * 1.8);
            return sky * bright * radial * radial;
        }
        ENDHLSL

        Pass
        {
            Name "March"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.texcoord;
                float2 delta = (uv - _SunScreen.xy) * _ShaftParams.z / SAMPLES;
                // Interleaved gradient noise staggers the samples so the beams don't band.
                float n = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                float2 p = uv - delta * n;
                float illum = 1.0, acc = 0.0;
                [loop] for (int k = 0; k < SAMPLES; k++)
                {
                    acc += SkyLight(p) * illum;
                    illum *= _ShaftParams.y;
                    p -= delta;
                }
                return half4(_ShaftColor.rgb * (acc / SAMPLES), 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Add"
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings input) : SV_Target
            {
                half3 s = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, input.texcoord).rgb;
                return half4(s * _SunScreen.z, 0.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
