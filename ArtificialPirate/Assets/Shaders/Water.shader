// Water surface for URP, mobile-minded. See docs/systems/water.md.
// Waves, colours and the clock are globals set by Game.Gameplay.Water.WaterSurface every frame;
// GerstnerSum below must stay the same sum as WaveField.Displacement in C#, so floating
// things sit on the surface drawn here.
Shader "artificial-pirate/Water"
{
    Properties
    {
        [NoScaleOffset] _NormalMap ("Detail normal map (tiling)", 2D) = "bump" {}
        _RippleStrength ("Ripple normal strength", Float) = 0.6
        _RippleFoam ("Ripple foam", Float) = 4
        _WakeFoam ("Wake foam", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sky.hlsl"

            TEXTURE2D(_NormalMap);      SAMPLER(sampler_NormalMap);
            TEXTURE2D(_WaterDepthMap);  SAMPLER(sampler_WaterDepthMap);
            TEXTURE2D(_WaterRipples);   SAMPLER(sampler_WaterRipples);

            CBUFFER_START(UnityPerMaterial)
                float _RippleStrength;
                float _RippleFoam;
                float _WakeFoam;
            CBUFFER_END

            // Globals from WaterSurface (and WaterRipples).
            float4 _WaterWaveA, _WaterWaveB, _WaterWaveC, _WaterWaveD; // dir x, dir z, steepness, wavelength
            float  _WaterTime;
            float  _WaterSeaLevel;
            half4  _WaterShallow, _WaterDeep, _WaterFoam;
            float4 _WaterDetail;      // normal tiling, normal strength, normal scroll, deep at
            float4 _WaterFoamParams;  // shore foam depth, shore band speed, crest foam, calm depth
            float4 _WaterDepthRect;   // x min, z min, size, depth range
            float4 _WaterFarCalm;     // grid centre x, z; the waves calm from this distance to this one
            float4 _WaterRippleRect;  // x min, z min, size (0 when no ripples), texel size in uv

            static const float Gravity = 9.81;
            static const float AmbientShare = 1.9;     // of the ambient, in the water's own colour
            static const float SunShare = 0.55;        // of the sun's light, in the water's own colour
            static const float SkyShare = 0.75;        // the most of the sky it reflects, at a grazing angle
            static const float CrestLight = 1.1;       // light through a crest, looking toward the sun
            // The sun's reflection: a broad faint sheen, the path, and the sparks in it.
            static const float3 GlitterPower = float3(12.0, 90.0, 700.0);
            static const float3 GlitterStrength = float3(0.10, 0.9, 5.0);
            static const float PixelsPerWave = 4.0;    // a wave fades out from twice this many pixels a wavelength to this
            // Far out, the detail map again at a tenth of its tiling: broad patches across the long waves.
            static const float PatchTiling = 0.1;
            static const float PatchScroll = 0.3;      // of the detail's drift, in metres a second
            static const float PatchStrength = 4.0;    // of the detail's strength
            static const float PatchesFrom = 60.0;     // m from the camera, fading in
            static const float PatchesFull = 200.0;    // m from the camera, at full strength
            static const float2x2 PatchTurn = float2x2(0.799, -0.602, 0.602, 0.799); // 37 degrees, off the near layers' grain
            // Far out only the long waves are resolved and two plane waves draw straight lines to the horizon:
            // each wave's strength comes and goes in broad patches there, read from the detail map at a large scale.
            static const float SwellTiling = 0.06;     // of the detail's tiling: about 140 m a repeat
            static const float SwellVary = 1.2;        // how far a wave's strength swings either way
            static const float2x2 SwellTurn = float2x2(0.259, -0.966, 0.966, 0.259); // 75 degrees, for the second pair of waves
            static const float2 SwellShift = float2(0.37, 0.61); // of a repeat, for the second pair

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 restXZ     : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
            };

            // One Gerstner wave: adds its displacement and its tangent and binormal terms.
            void Gerstner(float4 wave, float2 p, inout float3 offset, inout float3 tangent, inout float3 binormal)
            {
                float k = 2.0 * PI / wave.w;
                float speed = sqrt(Gravity / k);
                float a = wave.z / k;
                float2 d = wave.xy;
                float f = k * (dot(d, p) - speed * _WaterTime);
                float s = sin(f);
                float c = cos(f);
                offset += float3(d.x * a * c, a * s, d.y * a * c);
                tangent += float3(-d.x * d.x * wave.z * s, d.x * wave.z * c, -d.x * d.y * wave.z * s);
                binormal += float3(-d.x * d.y * wave.z * s, d.y * wave.z * c, -d.y * d.y * wave.z * s);
            }

            void GerstnerSum(float2 p, float4 waveA, float4 waveB, float4 waveC, float4 waveD, out float3 offset, out float3 normal)
            {
                offset = 0;
                float3 tangent = float3(1, 0, 0);
                float3 binormal = float3(0, 0, 1);
                Gerstner(waveA, p, offset, tangent, binormal);
                Gerstner(waveB, p, offset, tangent, binormal);
                Gerstner(waveC, p, offset, tangent, binormal);
                Gerstner(waveD, p, offset, tangent, binormal);
                normal = normalize(cross(binormal, tangent));
            }

            // A wave flattened as its wavelength nears a few pixels of water, where it would shimmer.
            float4 Resolved(float4 wave, float metresPerPixel)
            {
                wave.z *= saturate(wave.w / (metresPerPixel * PixelsPerWave) - 1.0);
                return wave;
            }

            // A wave with its strength scaled.
            float4 Varied(float4 wave, float strength)
            {
                wave.z *= strength;
                return wave;
            }

            // How much the waves calm over seabed this deep, so they do not climb onto the land.
            float ShallowCalm(float depth)
            {
                return saturate(depth / max(_WaterFoamParams.w, 1e-3));
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 rest = TransformObjectToWorld(input.positionOS.xyz);
                float3 offset, normal;
                GerstnerSum(rest.xz, _WaterWaveA, _WaterWaveB, _WaterWaveC, _WaterWaveD, offset, normal);

                float2 depthUV = (rest.xz - _WaterDepthRect.xy) / _WaterDepthRect.z;
                float depth = SAMPLE_TEXTURE2D_LOD(_WaterDepthMap, sampler_WaterDepthMap, depthUV, 0).r * _WaterDepthRect.w;
                float calm = ShallowCalm(depth);
                // The height also calms far from the grid's centre, so its coarse outer quads meet a
                // flat edge. The light keeps the waves: the fragment works out their normal itself.
                float far = distance(rest.xz, _WaterFarCalm.xy);
                calm *= 1.0 - saturate((far - _WaterFarCalm.z) / max(_WaterFarCalm.w - _WaterFarCalm.z, 1e-3));
                offset *= calm;
                float3 positionWS = float3(rest.x + offset.x, _WaterSeaLevel + offset.y, rest.z + offset.z);

                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.restXZ = rest.xz;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Seabed depth under this point, metres below the still surface.
                float2 depthUV = (i.restXZ - _WaterDepthRect.xy) / _WaterDepthRect.z;
                float depth = SAMPLE_TEXTURE2D(_WaterDepthMap, sampler_WaterDepthMap, depthUV).r * _WaterDepthRect.w;

                // The waves' normal and height at this pixel, the waves too short to show here left out.
                float2 footprint = fwidth(i.restXZ);
                float metresPerPixel = max(max(footprint.x, footprint.y), 1e-4);
                float patches = saturate((distance(i.positionWS, _WorldSpaceCameraPos) - PatchesFrom) / (PatchesFull - PatchesFrom));
                float2 swellUV = i.restXZ * _WaterDetail.x * SwellTiling;
                half2 swellAB = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, swellUV)).xy;
                half2 swellCD = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, mul(SwellTurn, swellUV) + SwellShift)).xy;
                float4 strength = max(1.0 + SwellVary * patches * float4(swellAB, swellCD), 0.0);
                float3 offset, waveNormal;
                GerstnerSum(i.restXZ,
                    Varied(Resolved(_WaterWaveA, metresPerPixel), strength.x), Varied(Resolved(_WaterWaveB, metresPerPixel), strength.y),
                    Varied(Resolved(_WaterWaveC, metresPerPixel), strength.z), Varied(Resolved(_WaterWaveD, metresPerPixel), strength.w),
                    offset, waveNormal);
                float calm = ShallowCalm(depth);
                waveNormal = normalize(lerp(float3(0, 1, 0), waveNormal, calm));

                // How high this point rides relative to the waves' total amplitude: crest foam.
                float amplitude = _WaterWaveA.z * _WaterWaveA.w + _WaterWaveB.z * _WaterWaveB.w
                                + _WaterWaveC.z * _WaterWaveC.w + _WaterWaveD.z * _WaterWaveD.w;
                amplitude = max(amplitude / (2.0 * PI), 1e-3);
                float crest = saturate(offset.y * calm / amplitude);

                // Detail normals: two scrolls of one tiling map, crossing.
                float tiling = _WaterDetail.x;
                float scroll = _WaterDetail.z * _WaterTime;
                float2 uv1 = i.positionWS.xz * tiling + float2(scroll, scroll * 0.4);
                float2 uv2 = i.positionWS.xz * tiling * 1.7 + float2(-scroll * 0.6, scroll * 0.9);
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv2));
                float2 bend = (n1.xy + n2.xy) * _WaterDetail.y;
                float2 uv3 = mul(PatchTurn, i.positionWS.xz) * tiling * PatchTiling + float2(-scroll, scroll * 0.7) * PatchTiling * PatchScroll;
                half3 n3 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uv3));
                bend += n3.xy * _WaterDetail.y * PatchStrength * patches;

                // Ripples: a height field around the action; its slope bends the normal, its height foams.
                // Its foam channel is the wake a ship leaves.
                float ripple = 0;
                float wake = 0;
                if (_WaterRippleRect.z > 0)
                {
                    float2 rippleUV = (i.positionWS.xz - _WaterRippleRect.xy) / _WaterRippleRect.z;
                    float t = _WaterRippleRect.w;
                    float3 field = SAMPLE_TEXTURE2D(_WaterRipples, sampler_WaterRipples, rippleUV).rgb;
                    float h = field.r;
                    float hx = SAMPLE_TEXTURE2D(_WaterRipples, sampler_WaterRipples, rippleUV + float2(t, 0)).r;
                    float hz = SAMPLE_TEXTURE2D(_WaterRipples, sampler_WaterRipples, rippleUV + float2(0, t)).r;
                    float edge = saturate(min(min(rippleUV.x, rippleUV.y), min(1 - rippleUV.x, 1 - rippleUV.y)) * 10);
                    float texelWorld = t * _WaterRippleRect.z;
                    bend -= float2(hx - h, hz - h) / texelWorld * _RippleStrength * edge;
                    ripple = abs(h) * _RippleFoam * edge;
                    wake = saturate(field.b * _WakeFoam) * edge;
                }
                float3 n = normalize(float3(waveNormal.x + bend.x, waveNormal.y, waveNormal.z + bend.y));

                // Colour: shallow over sand, deep further out.
                half3 water = lerp(_WaterShallow.rgb, _WaterDeep.rgb, saturate(depth / _WaterDetail.w));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float nl = saturate(dot(n, sun.direction));
                // In shadow the water loses the sun's light and its glitter, not the sky's.
                half3 sunlight = sun.color * sun.shadowAttenuation;
                half3 colour = water * (SampleSH(n) * AmbientShare + sunlight * (SunShare * nl));

                // Light through the crests: where a wave is high and steep, looking toward the sun.
                float towardSun = saturate(dot(-v, _SkyBody.xyz));
                colour += _WaterShallow.rgb * sunlight
                        * (CrestLight * towardSun * towardSun * crest * (0.35 + 4.0 * (1.0 - waveNormal.y)));

                // The sky at grazing angles (Schlick, F0 of water), read where the surface reflects to.
                // On a mostly geometric normal: the detail would sparkle sky everywhere at a low angle.
                float3 nf = normalize(lerp(waveNormal, n, 0.35));
                float fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(nf, v)), 5.0);
                float3 mirrored = reflect(-v, nf);
                mirrored.y = abs(mirrored.y); // the back of a wave would reflect what is under the horizon
                colour = lerp(colour, SkyColour(mirrored), fresnel * SkyShare);

                // The sun or moon itself, on the detail normal.
                float sparkle = saturate(dot(reflect(-v, n), _SkyBody.xyz));
                colour += sunlight * dot(pow(sparkle, GlitterPower), GlitterStrength);

                // Foam: a line at the waterline, bands running up the beach, crests, ripples.
                float shoreDepth = _WaterFoamParams.x;
                float t = saturate(depth / shoreDepth);
                float breakup = n1.x * 0.5 + 0.5;
                float band = frac(t * 2.5 + _WaterTime * _WaterFoamParams.y);
                float bands = smoothstep(0.75, 0.95, band) * (1.0 - t) * smoothstep(0.25, 0.75, breakup);
                // The waterline swashes up and down the beach, out of step along the shore.
                float swash = 0.5 + 0.5 * sin(_WaterTime * 1.1 + i.restXZ.x * 0.15 + i.restXZ.y * 0.11);
                float waterline = 1.0 - smoothstep(0.0, 0.08 + 0.14 * swash, depth);
                float crestFoam = smoothstep(0.85, 1.0, crest) * _WaterFoamParams.z * smoothstep(0.55, 0.9, breakup);
                // The wake's foam breaks up where it thins out, solid where it is fresh.
                float wakeFoam = wake * smoothstep(0.2, 0.6, breakup + wake * 0.6 - 0.2);
                float foam = saturate(max(max(bands, waterline), max(max(crestFoam, wakeFoam), saturate(ripple))));
                colour = lerp(colour, _WaterFoam.rgb * (0.6 + 0.4 * nl), foam);

                // Shallow water is see-through to the sand; deep is nearly opaque; none over land.
                float alpha = lerp(0.25, 0.94, saturate(depth / 1.2));
                alpha = max(alpha, foam);
                clip(depth - 0.02);

                colour = MixSky(colour, i.positionWS, i.fogFactor);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
