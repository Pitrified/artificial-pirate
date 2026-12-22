// The skybox: SkyColour (Sky.hlsl), then stars, the sun or moon, and two layers of clouds drifting
// with the wind on a flat sheet overhead. Colours are globals set by Game.Gameplay.Sky.TimeOfDay.
// See docs/systems/sky.md.
Shader "artificial-pirate/Sky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Clouds (thickness, streaks, stars)", 2D) = "black" {}
        _CloudTiling ("Clouds: repeats over the sheet", Float) = 0.16
        _StreakTiling ("Streaks: repeats over the sheet", Float) = 0.07
        _CloudAmount ("Clouds: how much of the sheet, 0 to 1", Range(0, 1)) = 0.6
        _StreakAmount ("Streaks: how strong", Range(0, 1)) = 0.35
        _BodyRadiusDeg ("Sun's and moon's radius (degrees)", Float) = 1.6
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Sky.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);

            CBUFFER_START(UnityPerMaterial)
                float _CloudTiling;
                float _StreakTiling;
                float _CloudAmount;
                float _StreakAmount;
                float _BodyRadiusDeg;
            CBUFFER_END

            half4  _SkyBodyColour;  // the sun's or moon's disc
            half4  _SkyCloudLit, _SkyCloudShade;
            float4 _SkyCloudDrift;  // how far the wind has carried the clouds (x, z), in the sheet's units; z: the stars' strength

            static const float SheetCurve = 0.14;    // keeps the sheet of clouds from running to infinity at the horizon
            static const float ReliefStep = 0.012;   // how far toward the sun the clouds are read again, in repeats, for their lit side
            static const float StarTiling = 0.9;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction  : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.direction = positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                half3 colour = SkyColour(d);
                float2 sheet = d.xz / (max(d.y, 0.0) + SheetCurve);

                half stars = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, sheet * StarTiling).b;
                colour += stars * _SkyCloudDrift.z * smoothstep(0.03, 0.3, d.y);

                float radius = radians(_BodyRadiusDeg);
                float off = length(d - _SkyBody.xyz); // the angle, near enough this small
                half body = (1.0 - smoothstep(radius * 0.9, radius, off)) * step(0.0, d.y);
                colour = lerp(colour, _SkyBodyColour.rgb, body);

                half streaks = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, sheet * _StreakTiling + _SkyCloudDrift.xy * 0.4).g;
                colour = lerp(colour, _SkyCloudLit.rgb, streaks * _StreakAmount * smoothstep(0.04, 0.3, d.y));

                float2 uv = sheet * _CloudTiling + _SkyCloudDrift.xy;
                half thickness = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, uv).r;
                half2 toBody = _SkyBody.xz / max(length(_SkyBody.xz), 1e-3);
                half beside = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, uv + toBody * ReliefStep).r;
                half edge = 1.0 - _CloudAmount;
                half cover = smoothstep(edge, edge + 0.16, thickness) * smoothstep(0.02, 0.14, d.y);
                half lit = saturate(0.62 + (thickness - beside) * 3.0 - (thickness - edge) * 0.35);
                half3 cloud = lerp(_SkyCloudShade.rgb, _SkyCloudLit.rgb, lit);
                // Low clouds sink into the sky behind them.
                cloud = lerp(SkyColour(d), cloud, smoothstep(0.0, 0.3, d.y) * 0.6 + 0.4);
                colour = lerp(colour, cloud, cover * 0.95);

                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
