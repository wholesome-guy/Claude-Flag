// Unlit vertex-coloured line for aim previews. Drawn normally where visible, and drawn again
// faded where something (sails, hull) is in front, so trajectories are always readable.
Shader "Naval/AimLine"
{
    Properties
    {
        _HiddenAlpha ("Alpha When Occluded", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _HiddenAlpha;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; half4 color : COLOR; };
        struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; };
        V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.color = i.color; return o; }
        ENDHLSL

        Pass
        {
            Name "Occluded"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { return half4(i.color.rgb, i.color.a * _HiddenAlpha); }
            ENDHLSL
        }

        Pass
        {
            Name "Visible"
            Tags { "LightMode" = "UniversalForwardOnly" }
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(V i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
