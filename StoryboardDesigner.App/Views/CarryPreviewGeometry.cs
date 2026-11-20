using System.Windows;
using Point = System.Windows.Point;

namespace StoryboardDesigner.App.Views;

internal static class CarryPreviewGeometry
{
    public static Point ResolveAttachmentPoint(
        Point canvasCenter,
        double offsetXPx,
        double offsetYPx,
        double footprintWidthPx,
        double footprintHeightPx,
        double actorRotationDegrees,
        double previewZoom)
    {
        var rotated = RotateFootprintOffset(
            offsetXPx,
            offsetYPx,
            footprintWidthPx,
            footprintHeightPx,
            actorRotationDegrees);

        return new Point(
            canvasCenter.X + rotated.X * previewZoom,
            canvasCenter.Y + rotated.Y * previewZoom);
    }

    public static Point ResolveItemPivotForGrip(
        Point attachmentPoint,
        double gripOffsetXPx,
        double gripOffsetYPx,
        double footprintWidthPx,
        double footprintHeightPx,
        double itemRotationDegrees,
        double previewZoom)
    {
        var rotatedGrip = RotateFootprintOffset(
            gripOffsetXPx,
            gripOffsetYPx,
            footprintWidthPx,
            footprintHeightPx,
            itemRotationDegrees);

        return new Point(
            attachmentPoint.X - rotatedGrip.X * previewZoom,
            attachmentPoint.Y - rotatedGrip.Y * previewZoom);
    }

    public static double ResolveItemRotationDegrees(
        double actorRotationDegrees,
        double attachmentDirectionDegrees,
        double gripRotationDegrees) =>
        actorRotationDegrees + attachmentDirectionDegrees - gripRotationDegrees;

    public static double ResolveRelativeElevationPx(double attachmentElevationPx, double gripElevationPx) =>
        attachmentElevationPx - gripElevationPx;

    public static Point ResolveUnrotatedFootprintPoint(
        Point footprintCenter,
        Point screenPoint,
        double footprintWidthPx,
        double footprintHeightPx,
        double actorRotationDegrees)
    {
        var radians = actorRotationDegrees * Math.PI / 180;
        var screenX = screenPoint.X - footprintCenter.X;
        var screenY = screenPoint.Y - footprintCenter.Y;
        var localX = screenX * Math.Cos(radians) + screenY * Math.Sin(radians);
        var localY = -screenX * Math.Sin(radians) + screenY * Math.Cos(radians);
        return new Point(localX + footprintWidthPx / 2, localY + footprintHeightPx / 2);
    }

    public static System.Windows.Size ResolveRotatedFootprintBounds(
        double footprintWidthPx,
        double footprintHeightPx,
        double actorRotationDegrees)
    {
        var radians = actorRotationDegrees * Math.PI / 180;
        var cos = Math.Abs(Math.Cos(radians));
        var sin = Math.Abs(Math.Sin(radians));
        return new System.Windows.Size(
            footprintWidthPx * cos + footprintHeightPx * sin,
            footprintWidthPx * sin + footprintHeightPx * cos);
    }

    private static Point RotateFootprintOffset(
        double offsetXPx,
        double offsetYPx,
        double footprintWidthPx,
        double footprintHeightPx,
        double rotationDegrees)
    {
        var centeredX = offsetXPx - footprintWidthPx / 2;
        var centeredY = offsetYPx - footprintHeightPx / 2;
        var radians = rotationDegrees * Math.PI / 180;
        var rotatedX = centeredX * Math.Cos(radians) - centeredY * Math.Sin(radians);
        var rotatedY = centeredX * Math.Sin(radians) + centeredY * Math.Cos(radians);
        return new Point(rotatedX, rotatedY);
    }
}
