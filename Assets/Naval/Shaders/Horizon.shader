// Far-away silhouettes (islands on the horizon). Simple sun + sky lighting, then blended into the
// fog colour by a capped amount instead of Unity's fog, so they stay visible as soft shapes beyond
// the fog line instead of vanishing. Driven by globals set by SeaAtmosphere.
Shader "Naval/Horizon"
{
    Properties
    {
        _BaseColor ("Color", Color) = (0.5, 0.5, 0.5, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 _HorizonFogColor;   // rgb = colour to fade into
            float4 _HorizonHaze;      // x = haze near, y = haze far, z = near distance, w = far distance
            float4 _HorizonFade;      // fully gone nearer than x, whole from y to z, gone again past w (by the island's centre)

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                Light sun = GetMainLight();
                half3 lit = _BaseColor.rgb * (sun.color * saturate(dot(n, sun.direction)) * 0.8 + SampleSH(n));
                float d = distance(i.positionWS.xz, _WorldSpaceCameraPos.xz);
                float t = saturate((d - _HorizonHaze.z) / max(1.0, _HorizonHaze.w - _HorizonHaze.z));
                float haze = lerp(_HorizonHaze.x, _HorizonHaze.y, t);
                // Thicker haze low down, so the shore melts into the sea and the peaks stand out.
                haze = saturate(haze + saturate(1.0 - i.positionWS.y / 60.0) * 0.12);
                // A shade darker than the fog, so the shapes read as land and not as cloud.
                half3 col = lerp(lit, _HorizonFogColor.rgb * 0.88, haze);
                // Islands appear and leave by melting into the fog, never by popping (playtest 11).
                float dc = distance(unity_ObjectToWorld._m03_m23, _WorldSpaceCameraPos.xz);
                float fade = 1.0 - smoothstep(_HorizonFade.x, _HorizonFade.y, dc) * (1.0 - smoothstep(_HorizonFade.z, _HorizonFade.w, dc));
                if (_HorizonFade.w <= 0.0) fade = 0.0;
                return half4(lerp(col, _HorizonFogColor.rgb, fade), 1);
            }
            ENDHLSL
        }
    }
}
