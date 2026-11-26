namespace StoryboardDesigner.App.ViewModels;

/// <summary>
/// Room Designer geometry for a spawn point's span (NE05): the segment of allowed player anchor positions across the
/// connection's direction of travel, centred on the spawn, and the player footprint swept across that segment.
/// Coordinates are relative to the spawn anchor. The footprint follows the Designer convention that an object's
/// anchor is its footprint origin.
/// </summary>
/// <param name="IsHorizontal">True for north/south connections (span along X); false for east/west (span along Y).</param>
/// <param name="Width">Span width in room pixels; always greater than 0.</param>
/// <param name="PlayerFootprintWidth">Player footprint width in pixels, when the player object is known.</param>
/// <param name="PlayerFootprintHeight">Player footprint height in pixels, when the player object is known.</param>
public sealed record RoomSpawnSpanVisual(bool IsHorizontal, double Width, double? PlayerFootprintWidth, double? PlayerFootprintHeight)
{
    /// <summary>The swept player footprint rectangle relative to the spawn anchor, or <see langword="null"/> when the footprint is unknown.</summary>
    public (double Left, double Top, double Width, double Height)? SweptFootprint =>
        PlayerFootprintWidth is double footprintWidth && PlayerFootprintHeight is double footprintHeight
            ? IsHorizontal
                ? (-Width / 2, 0, Width + footprintWidth, footprintHeight)
                : (0, -Width / 2, footprintWidth, Width + footprintHeight)
            : null;
}
