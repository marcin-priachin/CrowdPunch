// Fixed production shading; independent of Editor preview globals.
#define CROWD_PUNCH_FULL_CEL
#if defined(_PLAYER_RIM)
    #define CROWD_PUNCH_CHARACTER_SHADOW_FILL
#endif
#include "Assets/CrowdPunch/Shaders/ArtLabLighting.hlsl"

#if defined(_PLAYER_RIM)
    TEXTURE2D(_PunchFistMask);
    SAMPLER(sampler_PunchFistMask);
    half _PunchFistHeat;

    void InitializePunchSurfaceData(float2 uv, out SurfaceData surface)
    {
        InitializeStandardLitSurfaceData(uv, surface);
        UNITY_BRANCH if (_PunchFistHeat > .001h)
        {
            half fist = SAMPLE_TEXTURE2D(_PunchFistMask, sampler_PunchFistMask, uv).r;
            surface.albedo *= lerp(half3(1,1,1), half3(1.20,.31,.43), fist * _PunchFistHeat);
        }
    }
    #define InitializeStandardLitSurfaceData InitializePunchSurfaceData
#endif

#define UniversalFragmentPBR ArtLabFragment
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#undef UniversalFragmentPBR
#if defined(_PLAYER_RIM)
    #undef InitializeStandardLitSurfaceData
#endif
