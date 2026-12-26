#ifndef CROWD_PUNCH_COMBAT_HIGHLIGHTS
#define CROWD_PUNCH_COMBAT_HIGHLIGHTS

// GameplayGraphics sets this global only for active HDR display output with flashes enabled.
float _CrowdPunchHdrHighlights;

half CombatHighlight(half amount)
{
    return 1.0h + amount * _CrowdPunchHdrHighlights;
}

#endif
