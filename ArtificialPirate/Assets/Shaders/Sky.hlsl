// The sky's colour in a direction, without its clouds, sun, moon or stars: one function read by the
// sky itself and by what fades into it far off (the water, the islands), so they meet at the horizon.
// The globals are set by Game.Gameplay.Sky.TimeOfDay. See docs/systems/sky.md.
#ifndef ARTIFICIAL_PIRATE_SKY
#define ARTIFICIAL_PIRATE_SKY

half4  _SkyZenith, _SkyMiddle, _SkyHorizon;
half4  _SkyGlow;     // round the sun or moon
float4 _SkyBody;     // toward the sun or moon as it is drawn: it sets, where the light only fades

// direction: from the eye, of length one. Under the horizon it is the horizon's colour.
half3 SkyColour(float3 direction)
{
    float up = saturate(direction.y);
    half3 colour = lerp(_SkyHorizon.rgb, _SkyMiddle.rgb, smoothstep(0.0, 0.22, up));
    colour = lerp(colour, _SkyZenith.rgb, smoothstep(0.1, 0.75, up));
    float toward = saturate(dot(direction, _SkyBody.xyz) * 0.5 + 0.5);
    float t2 = toward * toward;
    float t8 = t2 * t2 * t2 * t2;
    float t64 = t8 * t8; t64 *= t64; t64 *= t64;
    // Broad and low along the horizon, and narrow round the body itself.
    return colour + _SkyGlow.rgb * (t8 * (1.0 - smoothstep(0.0, 0.5, up)) * 0.6 + t64 * 0.3);
}

// The colour of something at positionWS once the fog has taken its share, faded into the sky behind it.
half3 MixSky(half3 colour, float3 positionWS, float fogFactor)
{
    return MixFogColor(colour, SkyColour(normalize(positionWS - _WorldSpaceCameraPos)), fogFactor);
}

#endif
