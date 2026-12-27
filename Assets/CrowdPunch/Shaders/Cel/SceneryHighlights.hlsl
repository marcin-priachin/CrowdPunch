#ifndef CROWD_PUNCH_SCENERY_HIGHLIGHTS_INCLUDED
#define CROWD_PUNCH_SCENERY_HIGHLIGHTS_INCLUDED

// Keep both variants in player builds. The chapter materials are created at runtime.
#pragma multi_compile_local_fragment _ CROWD_PUNCH_HDR_SCENERY

// Only scale the painted light source, before its existing mask, mist and occlusion.
// The SDR variant discards even the gain expression at preprocessing time.
#if defined(CROWD_PUNCH_HDR_SCENERY)
    #define SCENERY_LIGHT(rgb, gain) ((rgb) * (gain))
#else
    #define SCENERY_LIGHT(rgb, gain) rgb
#endif

#endif
