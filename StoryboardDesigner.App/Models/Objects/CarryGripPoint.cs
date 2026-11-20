namespace StoryboardDesigner.App.Models;

public sealed class CarryGripPoint
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public double OffsetXPx { get; set; }
    public double OffsetYPx { get; set; }
    public double ElevationPx { get; set; }
    public double RotationDegrees { get; set; }
}
