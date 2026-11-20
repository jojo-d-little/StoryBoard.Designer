using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Views;
using Point = System.Windows.Point;

namespace StoryboardDesigner.App.Tests;

public sealed class CarryPreviewGeometryTests
{
    [Fact]
    public void SquareFootprint_UsesTopLeftOriginAndCenterCoordinates()
    {
        var center = new Point(100, 100);
        AssertPoint(new Point(80, 80), CarryPreviewGeometry.ResolveAttachmentPoint(center, 0, 0, 40, 40, 0, 1));
        AssertPoint(center, CarryPreviewGeometry.ResolveAttachmentPoint(center, 20, 20, 40, 40, 0, 1));
    }

    [Fact]
    public void NonSquareFootprint_RotatesAndInverseMapsTopLeftOriginCoordinates()
    {
        var center = new Point(100, 100);
        var topLeftOnScreen = CarryPreviewGeometry.ResolveAttachmentPoint(center, 0, 0, 80, 40, 90, 1);
        AssertPoint(new Point(120, 60), topLeftOnScreen);
        AssertPoint(new Point(0, 0), CarryPreviewGeometry.ResolveUnrotatedFootprintPoint(center, topLeftOnScreen, 80, 40, 90));
        var rotatedBounds = CarryPreviewGeometry.ResolveRotatedFootprintBounds(80, 40, 90);
        Assert.Equal(40, rotatedBounds.Width, 6);
        Assert.Equal(80, rotatedBounds.Height, 6);
        AssertPoint(center, CarryPreviewGeometry.ResolveAttachmentPoint(center, 40, 20, 80, 40, 90, 1));
    }

    [Fact]
    public void ItemGripUsesSameOriginAndActorDirectionComposesWithGripRotation()
    {
        var attachment = new Point(120, 60);
        var itemPivot = CarryPreviewGeometry.ResolveItemPivotForGrip(attachment, 0, 0, 40, 20, 90, 1);
        var resolvedGrip = CarryPreviewGeometry.ResolveAttachmentPoint(itemPivot, 0, 0, 40, 20, 90, 1);
        AssertPoint(attachment, resolvedGrip);
        Assert.Equal(155, CarryPreviewGeometry.ResolveItemRotationDegrees(90, 75, 10));
        Assert.Equal(20, CarryPreviewGeometry.ResolveRelativeElevationPx(30, 10));
    }

    [Fact]
    public void LargeVisualGuide_PlacesSelectedActorAndItemPointsByClickCoordinates()
    {
        RunOnSta(() =>
        {
            ShowAndValidateLargeGuide();
        });
    }

    private static void ShowAndValidateLargeGuide()
    {
        var actorTopLeft = new CarryAttachmentPoint { Name = "Top left", OffsetXPx = 0, OffsetYPx = 0 };
        var actorCenter = new CarryAttachmentPoint { Name = "Center", OffsetXPx = 20, OffsetYPx = 20 };
        var actorDialog = new LargeObjectVisualGuideDialog(
            new ObjectImageVariant { VariantName = "default", ImageScale = 1 },
            footprintWidthCells: 1,
            footprintHeightCells: 1,
            footprintOrientation: "N",
            headingDirection: "N",
            cellSize: 40,
            projectCanvasWidth: 800,
            projectCanvasHeight: 600,
            projectFilePath: string.Empty,
            preferredImageSourceBucket: "objects",
            carryAttachmentPoints: [actorTopLeft, actorCenter],
            carryAttachmentDirections: [new CarryAttachmentDirection { Name = "Forward", RotationDegrees = 0 }]);

        ShowDialogAndRun(actorDialog, dialog =>
        {
            var guideTabs = GetPrivateField<TabControl>(dialog, "GuideEditorTabs");
            var kindTabs = GetPrivateField<TabControl>(dialog, "GripKindTabs");
            var actorGrid = GetPrivateField<DataGrid>(dialog, "ActorAttachmentPointsGrid");
            var actorMarker = GetPrivateField<Ellipse>(dialog, "CarryAttachmentMarker");
            var authoredTopLeft = (CarryAttachmentPoint)actorGrid.Items[0];
            var authoredCenter = (CarryAttachmentPoint)actorGrid.Items[1];
            guideTabs.SelectedIndex = 1;
            kindTabs.SelectedIndex = 0;
            Assert.Equal(System.Windows.Input.Cursors.Cross, GetPrivateField<Grid>(dialog, "GuideSurfaceGrid").Cursor);
            actorGrid.SelectedItem = authoredTopLeft;
            var click = typeof(LargeObjectVisualGuideDialog).GetMethod("HandleCarryPreviewClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            click.Invoke(dialog, [new Point(380, 280), 380d, 280d, 40d, 40d]);
            Assert.Equal(0, authoredTopLeft.OffsetXPx);
            Assert.Equal(0, authoredTopLeft.OffsetYPx);
            AssertPoint(new Point(380, 280), GetMarkerCenter(actorMarker));

            actorGrid.SelectedItem = authoredCenter;
            click.Invoke(dialog, [new Point(400, 300), 380d, 280d, 40d, 40d]);
            Assert.Equal(20, authoredCenter.OffsetXPx);
            Assert.Equal(20, authoredCenter.OffsetYPx);
            AssertPoint(new Point(400, 300), GetMarkerCenter(actorMarker));

            // Out-of-footprint points retain signed logical coordinates and follow the click.
            click.Invoke(dialog, [new Point(375, 300), 380d, 280d, 40d, 40d]);
            Assert.Equal(-5, authoredCenter.OffsetXPx);
            Assert.Equal(20, authoredCenter.OffsetYPx);
            AssertPoint(new Point(375, 300), GetMarkerCenter(actorMarker));

        });

        // A 2×1 logical footprint displayed with its E orientation occupies 40×80
        // screen pixels. The clicked top-left maps back to raw coordinates (0,0).
        var rotatedActorTopLeft = new CarryAttachmentPoint { Name = "Rotated top left", OffsetXPx = 0, OffsetYPx = 0 };
        var gripTopLeft = new CarryGripPoint { Name = "Handle", OffsetXPx = 0, OffsetYPx = 0 };
        var gripDialog = new LargeObjectVisualGuideDialog(
            new ObjectImageVariant { VariantName = "default", ImageScale = 1 },
            footprintWidthCells: 2,
            footprintHeightCells: 1,
            footprintOrientation: "E",
            headingDirection: "E",
            cellSize: 40,
            projectCanvasWidth: 800,
            projectCanvasHeight: 600,
            projectFilePath: string.Empty,
            preferredImageSourceBucket: "objects",
            carryAttachmentPoints: [rotatedActorTopLeft],
            carryGripPoints: [gripTopLeft]);
        ShowDialogAndRun(gripDialog, dialog =>
        {
            var guideTabs = GetPrivateField<TabControl>(dialog, "GuideEditorTabs");
            var kindTabs = GetPrivateField<TabControl>(dialog, "GripKindTabs");
            var actorGrid = GetPrivateField<DataGrid>(dialog, "ActorAttachmentPointsGrid");
            var itemGrid = GetPrivateField<DataGrid>(dialog, "ItemGripPointsGrid");
            var actorMarker = GetPrivateField<Ellipse>(dialog, "CarryAttachmentMarker");
            var itemMarker = GetPrivateField<Ellipse>(dialog, "ItemGripMarker");
            var authoredGrip = (CarryGripPoint)itemGrid.Items[0];
            var click = typeof(LargeObjectVisualGuideDialog).GetMethod("HandleCarryPreviewClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            guideTabs.SelectedIndex = 1;
            kindTabs.SelectedIndex = 0;
            var rotatedActorPoint = (CarryAttachmentPoint)actorGrid.Items[0];
            actorGrid.SelectedItem = rotatedActorPoint;
            click.Invoke(dialog, [new Point(420, 260), 380d, 260d, 40d, 80d]);
            Assert.Equal(0, rotatedActorPoint.OffsetXPx, 10);
            Assert.Equal(0, rotatedActorPoint.OffsetYPx, 10);
            AssertPoint(new Point(420, 260), GetMarkerCenter(actorMarker));

            kindTabs.SelectedIndex = 1;
            itemGrid.SelectedItem = authoredGrip;
            click.Invoke(dialog, [new Point(420, 260), 380d, 260d, 40d, 80d]);
            Assert.Equal(0, authoredGrip.OffsetXPx, 10);
            Assert.Equal(0, authoredGrip.OffsetYPx, 10);
            AssertPoint(new Point(420, 260), GetMarkerCenter(itemMarker));
        });
    }

    private static void ShowDialogAndRun(LargeObjectVisualGuideDialog dialog, Action<LargeObjectVisualGuideDialog> validate)
    {
        Exception? failure = null;
        dialog.Loaded += (_, _) => dialog.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            try { validate(dialog); }
            catch (Exception exception) { failure = exception; }
            finally { dialog.Close(); }
        }));
        dialog.ShowDialog();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static Point GetMarkerCenter(FrameworkElement marker)
    {
        var margin = marker.Margin;
        return new Point(margin.Left + marker.Width / 2, margin.Top + marker.Height / 2);
    }

    private static T GetPrivateField<T>(object instance, string name) where T : class =>
        (T)instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(instance)!;

    private static void AssertPoint(Point expected, Point actual)
    {
        Assert.Equal(expected.X, actual.X, 10);
        Assert.Equal(expected.Y, actual.Y, 10);
    }

    private static void RunOnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
