// Gerstner-wave ocean for URP. Wave parameters come from OceanWaves.cs as globals so the
// CPU (buoyancy) and GPU agree on the surface.
Shader "Naval/Ocean"
{
    Properties
    {
        _DeepColor ("Deep Color", Color) = (0.010, 0.060, 0.110, 1)
        _ScatterColor ("Scatter Color", Color) = (0.030, 0.360, 0.380, 1)
        _FoamColor ("Foam Color", Color) = (0.92, 0.95, 0.97, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.93
        _ScatterStrength ("Scatter Strength", Range(0, 4)) = 1.3
        _FoamAmount ("Foam Amount", Range(0, 1.5)) = 0.6
        _FoamSharpness ("Foam Sharpness", Range(1, 20)) = 5
        _DetailStrength ("Detail Normal Strength", Range(0, 2)) = 0.3
        _DetailScale ("Detail Scale", Range(0.2, 4)) = 1
        _ReflectionStrength ("Reflection Strength", Range(0, 2)) = 1
        _SunSpecular ("Sun Specular", Range(0, 40)) = 12
        _HorizonColor ("Horizon Colour", Color) = (0.72, 0.86, 0.95, 1)
        _Bands ("Colour Bands", Range(2, 8)) = 4
        _LightLevel ("Light Level", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _DeepColor;
            half4 _ScatterColor;
            half4 _FoamColor;
            half _Smoothness;
            half _ScatterStrength;
            half _FoamAmount;
            half _FoamSharpness;
            half _DetailStrength;
            half _DetailScale;
            half _ReflectionStrength;
            half _SunSpecular;
            half4 _HorizonColor;
            half _Bands;
            half _LightLevel;
        CBUFFER_END

        float _NavalRealistic;   // ArtStyle: 0 toon, 1 realistic
        half4 _NavalSkyZenith;   // sky colour overhead (WeatherDirector), reflected by the realistic sea

        float4 _OceanWaves[8];   // dir.x, dir.z, steepness, wavelength
        float _OceanWaveCount;
        float _OceanTime;
        float4 _Whirlpools[4];   // x, z, radius, depth
        float _WhirlpoolCount;
        float4 _RogueA[4];       // origin x, origin z, dir x, dir z
        float4 _RogueB[4];       // crest distance along dir, height, front width, half length
        float _RogueCount;

        // Rogue waves: a lone steep-fronted wall of water with a trough ahead of it. Matches
        // OceanWaves.RogueHeight on the CPU. Returns the lift and adds the slope to n;
        // foam (0..1) is high along the crest.
        float Rogue(float2 p, inout float3 n, out float foam)
        {
            float y = 0;
            foam = 0;
            int rc = (int)_RogueCount;
            [unroll]
            for (int i = 0; i < 4; i++)
            {
                if (i < rc)
                {
                    float4 a = _RogueA[i];
                    float4 b = _RogueB[i];
                    if (b.y > 0)
                    {
                        float2 D = a.zw;
                        float2 P = float2(-D.y, D.x);
                        float2 r = p - a.xy;
                        float along = dot(r, D) - b.x;
                        float lat = dot(r, P);
                        float w = along > 0 ? b.z : b.z * 2.2;
                        float g = exp(-along * along / (w * w));
                        float u = (along - b.z * 2.2) / b.z;
                        float tr = -0.3 * exp(-u * u);
                        float side = exp(-lat * lat / (b.w * b.w));
                        y += b.y * side * (g + tr);
                        float dAlong = b.y * side * (g * (-2.0 * along / (w * w)) + tr * (-2.0 * u / b.z));
                        float dLat = b.y * (g + tr) * side * (-2.0 * lat / (b.w * b.w));
                        float2 grad = D * dAlong + P * dLat;
                        n += float3(-grad.x, 0, -grad.y);
                        // Foam spills down the steep front and caps the crest.
                        float cap = smoothstep(0.55, 0.9, g) * (along > -w * 0.25 ? 1.0 : 0.5);
                        foam = max(foam, cap * side * saturate(b.y / 4.0));
                    }
                }
            }
            return y;
        }

        // Whirlpools sink the surface into a funnel; returns the depression and adds the funnel's slope to n.
        float Whirl(float2 p, inout float3 n)
        {
            float y = 0;
            int wc = (int)_WhirlpoolCount;
            [unroll]
            for (int i = 0; i < 4; i++)
            {
                if (i < wc)
                {
                    float4 w = _Whirlpools[i];
                    float2 d = p - w.xy;
                    float r = length(d);
                    if (w.z > 0 && r < w.z)
                    {
                        float f = 1.0 - r / w.z;
                        y += w.w * f * f;
                        float slope = 2.0 * w.w * f / w.z;      // the surface rises outward
                        float2 u = d / max(r, 1e-3);
                        n += float3(-u.x * slope, 0, -u.y * slope);
                    }
                }
            }
            return y;
        }

        // Spiral foam streaks inside whirlpools (0..1).
        float WhirlFoam(float2 p)
        {
            float foam = 0;
            int wc = (int)_WhirlpoolCount;
            [unroll]
            for (int i = 0; i < 4; i++)
            {
                if (i < wc)
                {
                    float4 w = _Whirlpools[i];
                    float2 d = p - w.xy;
                    float r = length(d);
                    if (w.z > 0 && r < w.z * 1.15)
                    {
                        float f = saturate(1.0 - r / w.z);
                        float ang = atan2(d.y, d.x);
                        float spiral = sin(ang * 4.0 + log(r + 1.0) * 9.0 + _OceanTime * 3.5);
                        foam = max(foam, saturate(spiral * 2.2 - 0.6) * saturate(f * 3.0) * (0.45 + 0.55 * f));
                    }
                }
            }
            return foam;
        }

        struct WaveSample
        {
            float3 positionWS;
            float3 normalWS;
            float jacobian;
            float height;
            float rogueFoam;
        };

        WaveSample SampleWaves(float3 basePosWS)
        {
            float3 disp = 0;
            float3 tangent = float3(1, 0, 0);
            float3 binormal = float3(0, 0, 1);

            // Fade out waves the grid can no longer resolve (avoids far-away shimmer).
            float dist = distance(basePosWS.xz, _WorldSpaceCameraPos.xz);
            float spacing = max(0.6, dist * 0.03);
            int count = (int)_OceanWaveCount;

            [unroll]
            for (int i = 0; i < 8; i++)
            {
                if (i < count)
                {
                    float4 w = _OceanWaves[i];
                    float fade = saturate(w.w / (4.0 * spacing) - 1.0);
                    float steep = w.z * fade;
                    float k = 6.28318530718 / w.w;
                    float c = sqrt(9.81 / k);
                    float2 d = normalize(w.xy);
                    float f = k * (dot(d, basePosWS.xz) - c * _OceanTime);
                    float a = steep / k;
                    float s, co;
                    sincos(f, s, co);
                    disp += float3(d.x * a * co, a * s, d.y * a * co);
                    tangent += float3(-d.x * d.x * steep * s, d.x * steep * co, -d.x * d.y * steep * s);
                    binormal += float3(-d.x * d.y * steep * s, d.y * steep * co, -d.y * d.y * steep * s);
                }
            }

            float3 n = normalize(cross(binormal, tangent));
            disp.y -= Whirl(basePosWS.xz, n);
            float rogueFoam;
            disp.y += Rogue(basePosWS.xz, n, rogueFoam);

            WaveSample o;
            o.positionWS = basePosWS + disp;
            o.normalWS = normalize(n);
            o.jacobian = tangent.x * binormal.z - tangent.z * binormal.x;
            o.height = disp.y;
            o.rogueFoam = rogueFoam;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 waveData   : TEXCOORD2; // x = jacobian, y = height
                float  fogFactor  : TEXCOORD3;
                float  rogueFoam  : TEXCOORD4;
            };

            // Small capillary waves, evaluated per pixel for normals only.
            static const float4 kDetail[6] =
            {
                float4( 0.80,  0.60, 0.060, 2.30),
                float4(-0.50,  0.86, 0.040, 1.40),
                float4( 0.20, -0.98, 0.035, 1.10),
                float4(-0.90, -0.30, 0.012, 0.90),
                float4( 0.60, -0.70, 0.008, 0.75),
                float4( 0.95,  0.10, 0.006, 0.60)
            };

            float2 DetailWaves(float2 p, float t, out float noise)
            {
                float2 grad = 0;
                noise = 0;
                [unroll]
                for (int i = 0; i < 6; i++)
                {
                    float4 w = kDetail[i];
                    float len = w.w * _DetailScale;
                    float k = 6.28318530718 / len;
                    float c = sqrt(9.81 / k);
                    float2 d = normalize(w.xy);
                    float f = k * (dot(d, p) - c * t);
                    float s, co;
                    sincos(f, s, co);
                    grad += d * (w.z * k * co);
                    noise += s / 6.0;
                }
                return grad;
            }

            float OHash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ONoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(OHash(i), OHash(i + float2(1, 0)), u.x),
                            lerp(OHash(i + float2(0, 1)), OHash(i + float2(1, 1)), u.x), u.y);
            }

            // Slope of the value noise (finite differences), for normals that never repeat.
            float2 NoiseGrad(float2 p)
            {
                const float e = 0.2;
                float n0 = ONoise(p);
                return float2(ONoise(p + float2(e, 0)) - n0, ONoise(p + float2(0, e)) - n0) / e;
            }

            // Lacy foam: ridged value noise drifting slowly, so whitecaps break up into streaks and bubbles.
            float FoamLace(float2 p, float t)
            {
                float2 q = p * 0.45 + float2(t * 0.05, t * 0.03);
                float a = 1.0 - abs(ONoise(q) * 2.0 - 1.0);
                float b = ONoise(q * 2.7 + 13.1);
                float c = ONoise(q * 7.3 - 4.7);
                return saturate(a * a * 0.8 + b * 0.35 + c * 0.25);
            }

            // The realistic sea: Fresnel reflection of the sky, a dark body lit by the sun, light
            // scattering through the thin tops of the waves, a sharp sun highlight, and soft lacy foam.
            half3 RealisticSea(Varyings i, float3 V, float dist, float3 N, float2 grad, float noise, float detailFade,
                               float3 L, half shadow, half3 lightCol)
            {
                // Ripples: a little of the regular capillary set, broken up by two drifting noise layers so
                // no pattern repeats; all of it fades with distance, where it would only shimmer.
                float2 p0 = i.positionWS.xz;
                float2 g1 = NoiseGrad(p0 * 0.35 + float2(_OceanTime * 0.25, _OceanTime * 0.11));
                float2 g2 = NoiseGrad(p0 * 1.1 - float2(_OceanTime * 0.4, -_OceanTime * 0.32));
                float far = saturate(1.0 - dist / 260.0);
                float2 rip = grad * 0.18 * detailFade + (g1 * 0.22 + g2 * 0.12) * far * far;
                float3 Nr = normalize(N + float3(-rip.x, 0, -rip.y));
                float NdotV = saturate(dot(Nr, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);
                fresnel = saturate(fresnel * _ReflectionStrength);

                float3 R = reflect(-V, Nr);
                R.y = abs(R.y);
                half3 skyRefl = lerp(_HorizonColor.rgb, _NavalSkyZenith.rgb, pow(saturate(R.y), 0.45));
                // The sun's own reflection: a tight core and a wider glitter path.
                float3 H = normalize(L + V);
                float NdotH = saturate(dot(Nr, H));
                float spec = pow(NdotH, 1400.0) * 60.0 + pow(NdotH, 160.0) * 1.2;
                skyRefl += lightCol * spec * shadow * (_SunSpecular / 12.0);

                // Body: deep water, lit softly from above and darker in the troughs and in shadow.
                float wrap = saturate(dot(N, L) * 0.5 + 0.5);
                half3 body = _DeepColor.rgb * (0.45 + 0.75 * wrap * lerp(0.55, 1.0, shadow));
                // Light through the crests: strongest when looking toward the sun through a raised wave.
                float h = saturate(i.waveData.y * 0.12 + 0.25);
                float through = pow(saturate(dot(V, -L) * 0.6 + 0.4), 3.0);
                float facing = pow(saturate(dot(N, -V) * -1.0), 2.0);
                half3 sss = _ScatterColor.rgb * h * (0.35 + 1.4 * through) * (0.6 + 0.4 * facing) * _ScatterStrength * 0.55;
                half3 water = (body + sss) * _LightLevel;

                half3 color = lerp(water, skyRefl, fresnel);

                // Foam: whitecaps where the surface bunches up, broken into lace; crests and whirlpools add more.
                float lace = FoamLace(i.positionWS.xz, _OceanTime);
                float cover = saturate((_FoamAmount - i.waveData.x) * _FoamSharpness * 0.35);
                float foam = saturate(cover * (lace * 1.6 - 0.25));
                float crest = saturate(i.waveData.y * 0.14 + 0.45);
                foam = max(foam, smoothstep(0.93, 1.0, crest + noise * 0.15) * lace * detailFade * 0.6);
                foam = max(foam, WhirlFoam(i.positionWS.xz) * lace);
                foam = max(foam, saturate(i.rogueFoam * (0.4 + lace)));
                half3 foamCol = _FoamColor.rgb * (0.55 + 0.45 * wrap) * lerp(0.7, 1.0, shadow) * _LightLevel;
                color = lerp(color, foamCol, foam * 0.92);
                return color;
            }

            Varyings vert(Attributes v)
            {
                float3 baseWS = TransformObjectToWorld(v.positionOS.xyz);
                WaveSample w = SampleWaves(baseWS);
                Varyings o;
                o.positionWS = w.positionWS;
                o.normalWS = w.normalWS;
                o.positionCS = TransformWorldToHClip(w.positionWS);
                o.waveData = float2(w.jacobian, w.height);
                o.rogueFoam = w.rogueFoam;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Snap t into flat bands with a thin soft edge between them.
            float Band(float t, float n)
            {
                float x = t * (n - 1.0);
                float f = frac(x);
                return (floor(x) + smoothstep(0.42, 0.58, f)) / (n - 1.0);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 posWS = i.positionWS;
                float3 toCam = _WorldSpaceCameraPos - posWS;
                float dist = length(toCam);
                float3 V = toCam / max(dist, 1e-4);

                float noise;
                float2 grad = DetailWaves(posWS.xz, _OceanTime, noise);
                float detailFade = saturate(1.0 - dist / 90.0);
                float3 N = normalize(i.normalWS);
                float3 Nd = normalize(N + float3(-grad.x, 0, -grad.y) * (_DetailStrength * detailFade));

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(posWS));
                float3 L = mainLight.direction;
                half shadow = mainLight.shadowAttenuation;
                half3 lightCol = mainLight.color;

                if (_NavalRealistic > 0.5)
                {
                    half3 rc = RealisticSea(i, V, dist, N, grad, noise, detailFade, L, shadow, lightCol);
                    return half4(MixFog(rc, i.fogFactor), 1);
                }

                // Toon body: crest height and how much the slope faces the light pick a flat band
                // between the deep and the shallow colour.
                // Scaled for big swells (several metres), so their crests and troughs still read.
                float crest = saturate(i.waveData.y * 0.14 + 0.45);
                float facing = saturate(dot(N, L) * 0.5 + 0.5);
                float t = saturate(crest * 0.75 + facing * 0.45 - 0.3 + noise * 0.12 * detailFade);
                t = Band(t, _Bands);
                half3 color = lerp(_DeepColor.rgb, _ScatterColor.rgb, t);
                color *= lerp(0.72, 1.0, shadow);

                // Grazing angles fade to the sky's horizon colour so the sea meets the sky.
                float NdotV = saturate(dot(N, V));
                float rim = smoothstep(0.55, 0.9, 1.0 - NdotV) * _ReflectionStrength;
                color = lerp(color, _HorizonColor.rgb, rim * 0.55);

                // Cartoon sun sparkle: hard-edged glints on the detail ripples.
                float3 H = normalize(L + V);
                float NdotH = saturate(dot(Nd, H));
                float glint = smoothstep(0.6, 0.66, pow(NdotH, 900.0) * _SunSpecular * 0.08) * detailFade;
                float sheen = smoothstep(0.5, 0.55, pow(NdotH, 50.0)) * 0.12;
                color += lightCol * (glint + sheen) * shadow;

                // Whitecaps where the surface bunches up, as flat shapes with a crisp edge.
                float foamRaw = (_FoamAmount - i.waveData.x) * _FoamSharpness;
                foamRaw *= 0.6 + noise * 1.2;
                float foam = smoothstep(0.85, 0.92, foamRaw);
                // Thin foam lines along the tops of the crests, close to the camera.
                float crestLine = smoothstep(0.96, 0.99, crest + noise * 0.2) * detailFade;
                foam = max(foam, crestLine * 0.8);
                foam = max(foam, smoothstep(0.35, 0.45, WhirlFoam(posWS.xz)));
                foam = max(foam, smoothstep(0.35, 0.5, i.rogueFoam * (0.65 + noise * 0.8)));
                half3 foamCol = _FoamColor.rgb * lerp(0.8, 1.0, shadow);
                color = lerp(color, foamCol, foam);

                color *= _LightLevel;
                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth

            float4 vertDepth(float4 positionOS : POSITION) : SV_POSITION
            {
                WaveSample w = SampleWaves(TransformObjectToWorld(positionOS.xyz));
                return TransformWorldToHClip(w.positionWS);
            }

            half4 fragDepth(float4 positionCS : SV_POSITION) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN

            struct DNVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            DNVaryings vertDN(float4 positionOS : POSITION)
            {
                WaveSample w = SampleWaves(TransformObjectToWorld(positionOS.xyz));
                DNVaryings o;
                o.positionCS = TransformWorldToHClip(w.positionWS);
                o.normalWS = w.normalWS;
                return o;
            }

            half4 fragDN(DNVaryings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
