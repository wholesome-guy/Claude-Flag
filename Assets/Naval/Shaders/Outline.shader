// Stylised ink outlines as a full-screen pass (URP Full Screen Pass Renderer Feature).
// Edges come from the scene depth (silhouettes) and normals (creases, waterlines). Depth edges use the
// Laplacian of 1/depth, which is zero across flat surfaces, so the sea and decks stay clean.
Shader "Naval/Outline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (0.06, 0.045, 0.035, 1)
        _Thickness ("Thickness (px)", Range(0.5, 4)) = 1.2
        _DepthThreshold ("Depth Threshold", Range(0.001, 1)) = 0.06
        _NormalThreshold ("Normal Threshold", Range(0, 1)) = 0.45
        _Strength ("Strength", Range(0, 1)) = 0.85
        _FadeStart ("Fade Start (m)", Float) = 140
        _FadeEnd ("Fade End (m)", Float) = 520
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "Outline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _OutlineColor;
            float _Thickness, _DepthThreshold, _NormalThreshold, _Strength, _FadeStart, _FadeEnd;

            float EyeDepth(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float2 px = _ScreenSize.zw * _Thickness;
                float2 uvL = uv - float2(px.x, 0), uvR = uv + float2(px.x, 0);
                float2 uvD = uv - float2(0, px.y), uvU = uv + float2(0, px.y);

                float d0 = EyeDepth(uv);
                float dL = EyeDepth(uvL), dR = EyeDepth(uvR), dD = EyeDepth(uvD), dU = EyeDepth(uvU);

                // Silhouettes: the Laplacian of 1/depth is ~0 on any plane, large at a depth jump.
                float i0 = 1.0 / d0;
                float lap = abs((1.0 / dL) + (1.0 / dR) + (1.0 / dD) + (1.0 / dU) - 4.0 * i0) / max(i0, 1e-6);
                float depthEdge = saturate((lap - _DepthThreshold) / _DepthThreshold);

                // Creases and waterlines: sharp changes in surface direction.
                float3 n0 = SampleSceneNormals(uv);
                float nd = min(min(dot(n0, SampleSceneNormals(uvL)), dot(n0, SampleSceneNormals(uvR))),
                               min(dot(n0, SampleSceneNormals(uvD)), dot(n0, SampleSceneNormals(uvU))));
                float normalEdge = saturate(((1.0 - nd) - _NormalThreshold) * 4.0);

                // Fade with the nearest depth around the pixel, so silhouettes against the sky still draw.
                float dMin = min(d0, min(min(dL, dR), min(dD, dU)));
                float fade = 1.0 - saturate((dMin - _FadeStart) / max(1.0, _FadeEnd - _FadeStart));

                float edge = saturate(max(depthEdge, normalEdge)) * fade * _Strength;
                col.rgb = lerp(col.rgb, _OutlineColor.rgb, edge);
                return col;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
