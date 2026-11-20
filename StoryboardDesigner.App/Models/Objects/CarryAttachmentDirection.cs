namespace StoryboardDesigner.App.Models;

public sealed class CarryAttachmentDirection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public double RotationDegrees { get; set; }
}
