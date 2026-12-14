namespace Jellyfin.Plugin.NetworkAccess.Configuration;

// The choices offered to a rule, coarser than the core's VideoRangeType. Each version falls in at most one; SDR and
// unknown ranges fall in none.
public enum VideoRangeCategory
{
    // Profile 5 (10.0 in AV1): no base layer another screen can show, colors come out wrong without Dolby Vision.
    DolbyVision,

    // Every other Dolby Vision, including invalid configurations: usually playable as HDR10, HLG or SDR.
    DolbyVisionWithFallback,

    // HDR10 and HDR10+.
    Hdr10,

    Hlg,
}
