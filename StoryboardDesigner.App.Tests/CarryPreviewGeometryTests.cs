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
    public void ItemGripUsesSameOriginAndKeepsElevationSeparate()
    {
        var attachment = new Point(120, 60);
        var itemPivot = CarryPreviewGeometry.ResolveItemPivotForGrip(attachment, 0, 0, 40, 20, 90, 1);
        var resolvedGrip = CarryPreviewGeometry.ResolveAttachmentPoint(itemPivot, 0, 0, 40, 20, 90, 1);
        AssertPoint(attachment, resolvedGrip);
        Assert.Equal(20, CarryPreviewGeometry.ResolveRelativeElevationPx(30, 10));
    }

    [Fact]
    public void LargeVisualGuide_UsesAbsoluteBasePhysicalFootprintCoordinatesForSouthEastAndWest()
    {
        RunOnSta(() =>
        {
            var cases = new[]
            {
                (Orientation: "S", Heading: "S", FootprintWidth: 80d, FootprintHeight: 40d, Left: 360d, Top: 280d, X: 84d, Y: 9.62d),
                (Orientation: "E", Heading: "N", FootprintWidth: 40d, FootprintHeight: 80d, Left: 380d, Top: 260d, X: 20d, Y: 30d),
                (Orientation: "W", Heading: "S", FootprintWidth: 40d, FootprintHeight: 80d, Left: 380d, Top: 260d, X: 20d, Y: 30d)
            };
            foreach (var testCase in cases)
            {
                var point = new CarryAttachmentPoint { Name = "Handle", OffsetXPx = testCase.X, OffsetYPx = testCase.Y };
                var variant = new ObjectImageVariant
                {
                    VariantName = "default",
                    ImageScale = 1.25,
                    ImageLocalAlignmentRotationDegrees = 17,
                    ImageLocalAlignmentOffsetX = 13,
                    ImageLocalAlignmentOffsetY = -7
                };
                var dialog = new LargeObjectVisualGuideDialog(
                    variant, 2, 1, testCase.Orientation, testCase.Heading, 40, 800, 600, string.Empty, "objects",
                    carryAttachmentPoints: [point]);
                ShowDialogAndRun(dialog, window =>
                {
                    GetPrivateField<TabControl>(window, "GuideEditorTabs").SelectedIndex = 1;
                    GetPrivateField<TabControl>(window, "GripKindTabs").SelectedIndex = 0;
                    var grid = GetPrivateField<DataGrid>(window, "ActorAttachmentPointsGrid");
                    var authoredPoint = (CarryAttachmentPoint)grid.Items[0];
                    grid.SelectedItem = authoredPoint;
                    var marker = GetMarkerCenter(GetPrivateField<Ellipse>(window, "CarryAttachmentMarker"));
                    var footprint = GetPrivateField<Border>(window, "FootprintOverlay");
                    Assert.Equal(testCase.FootprintWidth, footprint.Width);
                    Assert.Equal(testCase.FootprintHeight, footprint.Height);
                    Assert.Equal(testCase.Left, footprint.Margin.Left);
                    Assert.Equal(testCase.Top, footprint.Margin.Top);
                    var expected = new Point(testCase.Left + testCase.X, testCase.Top + testCase.Y);
                    AssertPoint(expected, marker);

                    var click = typeof(LargeObjectVisualGuideDialog).GetMethod("HandleCarryPreviewClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
                    click.Invoke(window, [new Point(testCase.Left, testCase.Top), testCase.Left, testCase.Top, testCase.FootprintWidth, testCase.FootprintHeight]);
                    Assert.Equal(0, authoredPoint.OffsetXPx);
                    Assert.Equal(0, authoredPoint.OffsetYPx);
                    AssertPoint(new Point(testCase.Left, testCase.Top), GetMarkerCenter(GetPrivateField<Ellipse>(window, "CarryAttachmentMarker")));

                    var clicked = new Point(testCase.Left + 6.25, testCase.Top + 11.75);
                    click.Invoke(window, [clicked, testCase.Left, testCase.Top, testCase.FootprintWidth, testCase.FootprintHeight]);
                    Assert.Equal(6.25, authoredPoint.OffsetXPx, 10);
                    Assert.Equal(11.75, authoredPoint.OffsetYPx, 10);
                    AssertPoint(clicked, GetMarkerCenter(GetPrivateField<Ellipse>(window, "CarryAttachmentMarker")));
                });
            }
        });
    }

    [Fact]
    public void LargeVisualGuide_PlacesSelectedActorAndItemPointsByClickCoordinates()
    {
        RunOnSta(() =>
        {
            ShowAndValidateLargeGuide();
        });
    }

    [Fact]
    public void LargeVisualGuide_ReordersPreferencesAndAuthorsDefaultDirectionInTheDialog() => RunOnSta(() =>
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var directionId = Guid.NewGuid();
        var first = new CarryAttachmentPoint { Id = firstId, Name = "Left", OffsetXPx = 0, OffsetYPx = 0, DefaultAttachmentDirectionId = directionId };
        var second = new CarryAttachmentPoint { Id = secondId, Name = "Right", OffsetXPx = 20, OffsetYPx = 20 };
        var gripFirst = new CarryGripPoint { Name = "Top", OffsetXPx = 0, OffsetYPx = 0 };
        var gripSecond = new CarryGripPoint { Name = "Side", OffsetXPx = 40, OffsetYPx = 20 };
        var dialog = new LargeObjectVisualGuideDialog(
            new ObjectImageVariant { VariantName = "default", ImageScale = 1 }, 1, 1, "N", "N", 40, 800, 600, string.Empty, "objects",
            carryAttachmentPoints: [first, second],
            carryAttachmentDirections: [new CarryAttachmentDirection { Id = directionId, Name = "Forward", RotationDegrees = 0 }],
            carryGripPoints: [gripFirst, gripSecond]);

        ShowDialogAndRun(dialog, window =>
        {
            GetPrivateField<TabControl>(window, "GuideEditorTabs").SelectedIndex = 1;
            GetPrivateField<TabControl>(window, "GripKindTabs").SelectedIndex = 0;
            var actorGrid = GetPrivateField<DataGrid>(window, "ActorAttachmentPointsGrid");
            var gripGrid = GetPrivateField<DataGrid>(window, "ItemGripPointsGrid");
            var defaultDirectionInput = GetPrivateField<ComboBox>(window, "ActorPointDefaultDirectionComboBox");
            var firstRow = (CarryAttachmentPoint)actorGrid.Items[0];
            var firstGripRow = (CarryGripPoint)gripGrid.Items[0];
            actorGrid.SelectedItem = firstRow;
            Invoke(window, "MoveActorPointDown_OnClick");
            Assert.Same(firstRow, actorGrid.Items[1]);
            Assert.Equal(firstId, ((CarryAttachmentPoint)actorGrid.Items[1]).Id);

            actorGrid.SelectedItem = firstRow;
            Assert.Contains(defaultDirectionInput.Items.Cast<CarryAttachmentDirection>(), direction => direction.Id == directionId);
            defaultDirectionInput.SelectedValue = directionId;
            Assert.Equal(directionId, firstRow.DefaultAttachmentDirectionId);
            Invoke(window, "ClearActorPointDefaultDirection_OnClick");
            Assert.Null(firstRow.DefaultAttachmentDirectionId);
            defaultDirectionInput.SelectedValue = directionId;
            Assert.Equal(directionId, firstRow.DefaultAttachmentDirectionId);

            GetPrivateField<TabControl>(window, "GripKindTabs").SelectedIndex = 1;
            gripGrid.SelectedItem = firstGripRow;
            Invoke(window, "MoveItemGripDown_OnClick");
            var points = window.CarryAttachmentPoints;
            Assert.Equal(new[] { secondId, firstId }, points.Select(point => point.Id));
            Assert.Equal(directionId, points[1].DefaultAttachmentDirectionId);
            Assert.Equal(new[] { "Side", "Top" }, window.CarryGripPoints.Select(point => point.Name));
        });
    });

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
            headingDirection: "S",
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
            click.Invoke(dialog, [new Point(380, 260), 380d, 260d, 40d, 80d]);
            Assert.Equal(0, rotatedActorPoint.OffsetXPx, 10);
            Assert.Equal(0, rotatedActorPoint.OffsetYPx, 10);
            AssertPoint(new Point(380, 260), GetMarkerCenter(actorMarker));

            kindTabs.SelectedIndex = 1;
            itemGrid.SelectedItem = authoredGrip;
            click.Invoke(dialog, [new Point(380, 260), 380d, 260d, 40d, 80d]);
            Assert.Equal(0, authoredGrip.OffsetXPx, 10);
            Assert.Equal(0, authoredGrip.OffsetYPx, 10);
            AssertPoint(new Point(380, 260), GetMarkerCenter(itemMarker));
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

    private static void Invoke(object instance, string name) =>
        instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(instance, [instance, new RoutedEventArgs()]);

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
