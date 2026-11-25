namespace StoryboardDesigner.App.Models;

/// <summary>
/// Optional lighting-specific occlusion authored for an object.
/// </summary>
public sealed class LightOcclusion
{
    /// <summary>
    /// Gets or sets the occlusion strength from 0 (none) to 1 (full).
    /// </summary>
    public double? Strength { get; set; }

    /// <summary>
    /// Gets or sets the room-pixel distance before the shadow starts. Valid range is 0 through 200.
    /// </summary>
    public double? ShadowStartDistancePx { get; set; } = 0;

    /// <summary>
    /// Gets or sets the normalized onset softness. Valid range is 0 (hard) through 1 (soft).
    /// </summary>
    public double? ShadowStartSoftness { get; set; } = 0;
}
