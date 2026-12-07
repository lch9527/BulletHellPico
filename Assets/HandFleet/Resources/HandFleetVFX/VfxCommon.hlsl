// Shared helpers for the Hand Fleet "soap bubble in sunlight" effects.
#ifndef HANDFLEET_VFX_COMMON
#define HANDFLEET_VFX_COMMON
// Thin-film interference colour for a film thickness (any range; it repeats): magenta, gold, teal bands.
half3 ThinFilm(float thickness)
{
    return 0.5h + 0.5h * cos(6.2831853 * (thickness + float3(0.0, 0.33, 0.67)));
}
#endif
