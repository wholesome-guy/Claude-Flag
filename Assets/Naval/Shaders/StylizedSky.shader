// Painted, toon-style skybox: flat colour gradient, a hard-edged sun with a halo ring,
// two-tone cartoon clouds, and a moon and stars at night. WeatherDirector drives every value.
Shader "Naval/StylizedSky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.22, 0.48, 0.85, 1)
        _HorizonColor ("Horizon", Color) = (0.72, 0.86, 0.95, 1)
        _GroundColor ("Below Horizon", Color) = (0.42, 0.6, 0.74, 1)
        _HorizonHeight ("Horizon Band Height", Range(0.02, 1)) = 0.35
        _GradientSteps ("Gradient Steps (0 = smooth)", Range(0, 12)) = 5

        _SunDir ("Sun Direction", Vector) = (0.3, 0.6, 0.7, 0)
        _SunColor ("Sun Colour", Color) = (1, 0.96, 0.82, 1)
        _SunSize ("Sun Size", Range(0.01, 0.2)) = 0.055
        _SunGlow ("Sun Glow", Range(0, 2)) = 0.5

        _MoonDir ("Moon Direction", Vector) = (-0.3, 0.5, -0.7, 0)
        _MoonColor ("Moon Colour", Color) = (0.9, 0.93, 1, 1)
        _MoonSize ("Moon Size", Range(0.01, 0.2)) = 0.045
        _Night ("Night (moon and stars)", Range(0, 1)) = 0

        _CloudLit ("Cloud Lit", Color) = (1, 1, 1, 1)
        _CloudShade ("Cloud Shade", Color) = (0.66, 0.74, 0.86, 1)
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.4
        _CloudScale ("Cloud Scale", Range(0.1, 4)) = 1.1
        _CloudSpeed ("Cloud Speed", Range(0, 0.2)) = 0.012

        _Exposure ("Exposure", Range(0, 4)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _GroundColor;
                half _HorizonHeight, _GradientSteps;
                float4 _SunDir; half4 _SunColor; half _SunSize, _SunGlow;
                float4 _MoonDir; half4 _MoonColor; half _MoonSize, _Night;
                half4 _CloudLit, _CloudShade;
                half _CloudCover, _CloudScale, _CloudSpeed;
                half _Exposure;
            CBUFFER_END

            float _NavalRealistic;   // ArtStyle: 0 toon, 1 realistic

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0, a = 0.5;
                [unroll] for (int i = 0; i < 4; i++) { v += a * Noise(p); p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            // Hard-edged disc of angular radius size around dir.
            float Disc(float3 d, float3 dir, float size, float soft)
            {
                float a = acos(clamp(dot(d, dir), -1.0, 1.0));
                return 1.0 - smoothstep(size - soft, size, a);
            }

            float Fbm6(float2 p)
            {
                float v = 0, a = 0.5;
                [unroll] for (int i = 0; i < 6; i++) { v += a * Noise(p); p = p * 2.07 + 17.1; a *= 0.5; }
                return v;
            }

            // The realistic sky: a smooth scattering gradient with a bright hazy horizon, a small HDR sun
            // with a soft forward-scattering glow, and soft, self-shadowed clouds with silver linings.
            half3 RealisticSky(float3 d, float3 sunDir, float3 moonDir)
            {
                float y = d.y;
                float yy = max(y, 0.0);
                float t = 1.0 - exp(-yy * 3.2);
                half3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, t);
                col += _HorizonColor.rgb * 0.18 * exp(-yy * 22.0);                   // bright haze band
                col = lerp(col, _GroundColor.rgb, saturate(-y * 5.0));

                float mu = dot(d, sunDir);
                float day = 1.0 - _Night;
                // Forward scattering around the sun, widest near the horizon.
                float mie = pow(saturate(mu), 6.0) * 0.22 + pow(saturate(mu), 48.0) * 0.5 + pow(saturate(mu), 600.0) * 2.0;
                col += _SunColor.rgb * mie * (0.4 + _SunGlow) * day * (1.0 - saturate(y * 0.8) * 0.5);
                // Sun disc, limb-darkened, HDR so bloom picks it up.
                float ang = acos(clamp(mu, -1.0, 1.0));
                float size = _SunSize * 0.35;
                float disc = 1.0 - smoothstep(size * 0.85, size, ang);
                float limb = sqrt(saturate(1.0 - ang / size));
                col += _SunColor.rgb * disc * (6.0 + 6.0 * limb) * day * saturate(y * 20.0 + 1.0);

                if (_Night > 0.01)
                {
                    float2 sp = float2(atan2(d.z, d.x), asin(y)) * 140.0;
                    float2 cell = floor(sp);
                    float h = Hash(cell);
                    float2 off = float2(Hash(cell + 7.1), Hash(cell + 3.3)) - 0.5;
                    float star = step(0.992, h) * (1.0 - smoothstep(0.02, 0.12, length(frac(sp) - 0.5 - off * 0.6)));
                    star *= 0.75 + 0.25 * sin(_Time.y * (1.0 + h * 3.0) + h * 40.0);
                    col += star * _Night * smoothstep(0.03, 0.3, y) * (0.5 + h);
                    float moon = 1.0 - smoothstep(_MoonSize * 0.4, _MoonSize * 0.46, acos(clamp(dot(d, moonDir), -1.0, 1.0)));
                    float mglow = pow(saturate(dot(d, moonDir)), 200.0) * 0.25;
                    col += _MoonColor.rgb * (moon * 1.6 + mglow) * _Night;
                }

                if (y > -0.02)
                {
                    float2 uv = d.xz / (y + 0.12) * _CloudScale * 0.8;
                    float2 drift = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.4);
                    float c = Fbm6(uv + drift);
                    float thresh = lerp(0.72, 0.28, _CloudCover);
                    float density = smoothstep(thresh - 0.06, thresh + 0.28, c);
                    // Self-shadowing: how much more cloud lies toward the sun.
                    float2 towardSun = normalize(sunDir.xz + 1e-4) * 0.12;
                    float c2 = Fbm6(uv + drift + towardSun);
                    float lightAmt = exp(-max(c2 - c + 0.04, 0.0) * 9.0);
                    half3 cloud = lerp(_CloudShade.rgb * 0.85, _CloudLit.rgb, lightAmt);
                    // Thick cores darken; thin edges near the sun glow.
                    cloud *= lerp(1.0, 0.72, smoothstep(thresh + 0.1, thresh + 0.45, c));
                    cloud += _SunColor.rgb * pow(saturate(mu), 12.0) * (1.0 - density) * 1.2 * day;
                    // Distant clouds melt into the horizon haze.
                    float haze = exp(-yy * 7.0);
                    cloud = lerp(cloud, _HorizonColor.rgb, haze * 0.65);
                    density *= smoothstep(-0.02, 0.1, y);
                    col = lerp(col, cloud, density * 0.95);
                }
                return col;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                if (_NavalRealistic > 0.5)
                    return half4(RealisticSky(d, normalize(_SunDir.xyz), normalize(_MoonDir.xyz)) * _Exposure, 1);
                float y = d.y;
                float3 sunDir = normalize(_SunDir.xyz);
                float3 moonDir = normalize(_MoonDir.xyz);

                // Gradient, stepped into flat bands for a painted look.
                float t = saturate(y / _HorizonHeight);
                t = pow(t, 0.75);
                if (_GradientSteps >= 1) t = floor(t * _GradientSteps + 0.5) / _GradientSteps;
                half3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb, t);
                col = lerp(col, _GroundColor.rgb, saturate(-y * 6.0));

                // Warm glow around the sun, mostly near the horizon.
                float sd = saturate(dot(d, sunDir));
                float glow = pow(sd, 6.0) * _SunGlow * (1.0 - saturate(y * 1.5));
                col += _SunColor.rgb * floor(glow * 4.0) / 4.0 * 0.5;

                // Stars at night, only above the horizon.
                if (_Night > 0.01)
                {
                    float2 sp = float2(atan2(d.z, d.x), asin(y)) * 90.0;
                    float2 cell = floor(sp);
                    float h = Hash(cell);
                    float2 off = float2(Hash(cell + 7.1), Hash(cell + 3.3)) - 0.5;
                    float star = step(0.985, h) * (1.0 - smoothstep(0.05, 0.16, length(frac(sp) - 0.5 - off * 0.6)));
                    star *= 0.6 + 0.4 * sin(_Time.y * (2.0 + h * 5.0) + h * 40.0);
                    col += star * _Night * smoothstep(0.02, 0.2, y);
                }

                // Sun: flat disc plus a pale halo ring.
                float sun = Disc(d, sunDir, _SunSize, 0.004);
                float ring = Disc(d, sunDir, _SunSize * 1.9, 0.004) - Disc(d, sunDir, _SunSize * 1.45, 0.004);
                col = lerp(col, lerp(col, _SunColor.rgb, 0.35), saturate(ring) * (1.0 - _Night));
                col = lerp(col, _SunColor.rgb * 1.6, sun * (1.0 - _Night * 0.95));

                // Moon: a crescent cut out by a slightly offset disc.
                float moon = Disc(d, moonDir, _MoonSize, 0.003);
                float3 cut = normalize(moonDir + float3(0.03, 0.012, 0));
                moon *= 1.0 - Disc(d, cut, _MoonSize * 0.92, 0.003) * 0.85;
                col = lerp(col, _MoonColor.rgb, moon * _Night);

                // Clouds on a plane overhead: two-tone (lit and shade) with a crisp edge.
                if (y > -0.02)
                {
                    float2 uv = d.xz / (y + 0.18) * _CloudScale;
                    float2 drift = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.4);
                    float c = Fbm(uv + drift);
                    float thresh = lerp(0.78, 0.3, _CloudCover);
                    float mask = smoothstep(thresh, thresh + 0.015, c);
                    // Shade where the cloud is thicker away from the sun.
                    float2 towardSun = normalize(sunDir.xz + 1e-4) * 0.09;
                    float c2 = Fbm(uv + drift + towardSun);
                    float lit = step(c, c2 + 0.02);
                    float edge = smoothstep(thresh + 0.05, thresh + 0.015, c) * mask; // bright rim
                    half3 cloud = lerp(_CloudShade.rgb, _CloudLit.rgb, lit);
                    cloud = lerp(cloud, _CloudLit.rgb * 1.08, edge * 0.6);
                    mask *= smoothstep(-0.02, 0.12, y);
                    col = lerp(col, cloud, mask);
                }

                return half4(col * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
