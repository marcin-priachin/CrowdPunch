// Fixed production shading; independent of Editor preview globals.
#define CROWD_PUNCH_FULL_CEL
#define CROWD_PUNCH_CHARACTER_SHADOW_FILL
#include "Assets/CrowdPunch/Shaders/ArtLabLighting.hlsl"
#define UniversalFragmentPBR ArtLabFragment
#include "Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/Includes/PBRForwardPass.hlsl"
#undef UniversalFragmentPBR
