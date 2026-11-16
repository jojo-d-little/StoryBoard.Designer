using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.ViewModels;
using StoryboardDesigner.App.Views.Controls;

namespace StoryboardDesigner.App.Tests;

public sealed class RoomDesignerStructuralPlacementTests
{
    [Fact]
    public void BasePlacement_QuarterTurnsMoveSaveReopenExport_PreserveClosedDoorGeometry() => RunSta(() =>
    {
        var evidenceDirectory = Environment.GetEnvironmentVariable("STORYBOARD_PLACEMENT_EVIDENCE_DIRECTORY");
        var directory = evidenceDirectory ?? Path.Combine(Path.GetTempPath(), "DesignerStructuralPlacement", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var sourceProjectPath = Environment.GetEnvironmentVariable("STORYBOARD_PLACEMENT_DOCKS_PROJECT");
            var elevator = string.IsNullOrEmpty(sourceProjectPath)
                ? CreateElevator(directory)
                : EffectiveGamePropertyResolver.EnumerateBaseObjects(
                    Assert.IsType<ProjectModel>(new JsonExportService().TryLoadProjectModel(sourceProjectPath)))
                    .Single(item => item.ObjectId == Guid.Parse("39a297a1-ac6d-46e1-ad54-438907697f3c"));
            var originalDefinition = DefinitionSnapshot(elevator);
            var room = new Room { Name = "Rotated Elevator", GameObjects = [] };
            var area = new Area { Name = "Placement Evidence", BaseObjects = [elevator], Rooms = [room] };
            var country = new Country { Name = "Country", Areas = [area] };
            var planet = new Planet { Name = "Planet", Countries = [country] };
            var project = new ProjectModel { Name = "RotatedElevator", Planets = [planet] };
            ScopeHierarchy.AttachParents(project);
            var treeContext = new TreeContextInteractionServiceStub
            {
                QuantifiablePlacementSelectionHandler = candidates => new QuantifiableObjectPlacementSelection(
                    Assert.Single(candidates, item => item.SourceObject == elevator).SourceObject, 1)
            };
            var main = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());
            var projectNode = new ProjectRootNodeViewModel(project);
            var planetNode = new PlanetNodeViewModel(project, planet, projectNode);
            var countryNode = new CountryNodeViewModel(country, planetNode);
            var areaNode = new AreaNodeViewModel(area, countryNode);
            Assert.True(main.ExecuteTreeContextAction("add-existing-quantifiable-object", new RoomNodeViewModel(room, area, areaNode)));
            var placed = Assert.Single(room.GameObjects);
            Assert.Equal(elevator.ObjectId, placed.LinkedBaseObjectId);
            Assert.Empty(placed.ContainedObjects);

            var records = new List<object>();
            using (var designer = CreateDesigner(room, elevator))
            {
                Assert.True(designer.TryCommitRoomChildObjectMove(Root(designer), 0, 0, 80, 160));
                foreach (var turn in new[] { 0d, 90d, 180d, 270d })
                {
                    Root(designer).RoomRotationDegrees = turn;
                    CheckDoors(designer, turn, 80, 160, records);
                    if (evidenceDirectory is not null) Capture(designer, Path.Combine(directory, $"preview-{turn}.png"));
                }
                Assert.True(designer.TryCommitRoomChildObjectMove(Root(designer), 80, 160, 160, 240));
                CheckDoors(designer, 270, 160, 240, records);
                Assert.True(designer.TryCommitRoomChildObjectMove(Root(designer), 160, 240, 80, 160));
                designer.BuildRoomChildObjects();
                CheckDoors(designer, 270, 80, 160, records);
                Assert.Empty(placed.ContainedObjects);
            }

            // Normal source persistence and clean runtime export, using the actual placed instance.
            var path = Path.Combine(directory, "RotatedElevator.sbe.json");
            var export = new JsonExportService();
            export.SaveProjectModel(path, project);
            var reopened = Assert.IsType<ProjectModel>(export.TryLoadProjectModel(path));
            var reopenedArea = reopened.Planets.Single().Countries.Single().Areas.Single();
            var reopenedRoot = Assert.Single(Assert.Single(reopenedArea.Rooms).GameObjects);
            Assert.Empty(reopenedRoot.ContainedObjects);
            Assert.Equal(80, reopenedRoot.PositionX);
            Assert.Equal(160, reopenedRoot.PositionY);
            Assert.Equal(270, reopenedRoot.ImageRotationDegrees);
            using (var designer = CreateDesigner(reopenedArea.Rooms.Single(), reopenedArea.BaseObjects.Single()))
            {
                CheckDoors(designer, 270, 80, 160, records);
                if (evidenceDirectory is not null) Capture(designer, Path.Combine(directory, "preview-reopened.png"));
            }
            export.ExportCleanProjectV1(path, reopened);
            var runtimeDirectory = Path.Combine(directory, "GameRuntimeJson", "GameObject");
            using var runtime = JsonDocument.Parse(File.ReadAllText(Path.Combine(runtimeDirectory, reopenedRoot.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            Assert.False(runtime.RootElement.TryGetProperty("containedObjects", out _));
            Assert.Equal("80", RuntimeDefault(runtime.RootElement, "positionX"));
            Assert.Equal("160", RuntimeDefault(runtime.RootElement, "positionY"));
            Assert.Equal("270", RuntimeDefault(runtime.RootElement, "imageRotationDegrees"));
            using var baseRuntime = JsonDocument.Parse(File.ReadAllText(Path.Combine(runtimeDirectory, elevator.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            foreach (var (name, x, offset) in new[] { ("ElevDoorLeft", 120d, 11d), ("ElevDoorRight", 200d, 1d) })
            {
                var door = baseRuntime.RootElement.GetProperty("containedObjects").EnumerateArray().Single(item => item.GetProperty("name").GetString() == name);
                Assert.Equal("ParentRelative", door.GetProperty("partPlacementMode").GetString());
                Assert.Equal(x, door.GetProperty("parentRelativeOffsetX").GetDouble());
                Assert.Equal(320, door.GetProperty("parentRelativeOffsetY").GetDouble());
                Assert.Equal("0", RuntimeDefault(door, "imageRotationDegrees"));
                var image = door.GetProperty("imageVariants").EnumerateArray().Single(item => item.GetProperty("isDefault").GetBoolean());
                Assert.Equal(180, image.GetProperty("imageLocalAlignmentRotationDegrees").GetDouble());
                Assert.Equal(offset, image.GetProperty("imageLocalAlignmentOffsetX").GetDouble());
                Assert.Equal(-2, image.GetProperty("imageLocalAlignmentOffsetY").GetDouble());
                Assert.Equal(1, image.GetProperty("imageScale").GetDouble());
            }
            Assert.Equal(originalDefinition, DefinitionSnapshot(elevator));
            File.WriteAllText(Path.Combine(directory, "preview-geometry.json"), JsonSerializer.Serialize(new
            {
                sourceProjectPath,
                fixture = path,
                placed.ObjectId,
                Foundation = typeof(Storyboard.Foundation.Spatial.RenderablePlacementMath).Assembly.FullName,
                Designer = typeof(RoomDesignerTabViewModel).Assembly.FullName,
                records
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            if (evidenceDirectory is null) Directory.Delete(directory, recursive: true);
        }
    });

    [Theory]
    [InlineData(false, 1d)]
    [InlineData(true, 1d)]
    [InlineData(false, 1.5d)]
    [InlineData(true, 1.5d)]
    public void NestedParts_UseConcreteParentContextAndExistingScalePolicy(bool linked, double parentScale)
    {
        var grandchild = Part("Handle", 3, 1, -7.5, 13.25, 90);
        var child = Part("Door", 2, 4, 25.5, -11.25, 90);
        child.FootprintOrientation = "E";
        child.ImageVariants = [new ObjectImageVariant { IsDefault = true, ImageLocalAlignmentRotationDegrees = 180,
            ImageLocalAlignmentOffsetX = 11, ImageLocalAlignmentOffsetY = -2 }];
        child.ContainedObjects = [grandchild];
        var independent = Part("Independent", 1, 2, 0, 0, 180);
        independent.Placement = new StructuralPartPlacement { Mode = StructuralPartPlacementKind.RoomCoordinates, RoomCoordinateX = 700, RoomCoordinateY = 500 };
        var definition = new GameObject
        {
            Name = "Assembly", FootprintWidthCells = 9, FootprintHeightCells = 5,
            ImageVariants = [new ObjectImageVariant { IsDefault = true, ImageScale = parentScale }],
            ContainedObjects = [child, independent]
        };
        var root = linked ? new GameObject { Name = "Linked assembly", LinkedBaseObjectId = definition.ObjectId } : definition;
        root.PositionX = 80;
        root.PositionY = 160;
        var definitions = new[] { definition, child, grandchild, independent }.ToDictionary(item => item.ObjectId);
        using var designer = new RoomDesignerTabViewModel(new Room { GameObjects = [root] }, 1200, 1000,
            definitionResolver: id => definitions.GetValueOrDefault(id));
        foreach (var turn in new[] { 0d, 90d, 180d, 270d })
        {
            Root(designer).RoomRotationDegrees = turn;
            VerifyNested(40);
            designer.RoomGridCellSize = 20;
            VerifyNested(20);
            designer.RoomGridCellSize = 40;
            Assert.Equal(90, child.ImageRotationDegrees);
            Assert.Equal(90, grandchild.ImageRotationDegrees);
            if (linked) Assert.Empty(root.ContainedObjects);
        }

        void VerifyNested(int cell)
        {
            var door = Assert.Single(designer.RoomChildObjects, item => item.DisplayName == "Door");
            var handle = Assert.Single(designer.RoomChildObjects, item => item.DisplayName == "Handle");
            // Independent corner oracle: assemble each child's rotated rectangle in the
            // parent frame, then rotate every corner with the concrete parent.
            var expectedDoor = Oracle((80, 160, root.ImageRotationDegrees), (9 * cell, 5 * cell),
                (25.5 * parentScale, -11.25 * parentScale), 90, (4 * cell, 2 * cell));
            AssertPlacement(door, expectedDoor);
            AssertAssembledBitmap(door, child, (80, 160, root.ImageRotationDegrees),
                (9 * cell, 5 * cell), (25.5 * parentScale, -11.25 * parentScale), cell);
            var expectedHandle = Oracle(expectedDoor, (4 * cell, 2 * cell), (-7.5, 13.25), 90, (3 * cell, cell));
            AssertPlacement(handle, expectedHandle);
            AssertAssembledBitmap(handle, grandchild, expectedDoor, (4 * cell, 2 * cell), (-7.5, 13.25), cell);
            var roomPart = Assert.Single(designer.RoomChildObjects, item => item.DisplayName == "Independent");
            AssertPlacement(roomPart, (700, 500, 180));
            Assert.Equal(door.RoomRotationDegrees + 180, door.ImageRotationDegrees);
            Assert.Equal(door.RoomRotationDegrees % 180 == 90 ? 2 * cell : 4 * cell, door.FootprintWidthPixels);
            Assert.Equal(9 * cell, Root(designer).UnrotatedFootprintWidthPixels);
            Assert.Equal(5 * cell, Root(designer).UnrotatedFootprintHeightPixels);
        }
    }

    private static void AssertAssembledBitmap(RoomDesignerPreviewObjectViewModel preview, GameObject source,
        (double X, double Y, double Angle) parent, (double W, double H) parentSize,
        (double X, double Y) local, int cell)
    {
        using var localPreview = new RoomDesignerPreviewObjectViewModel(source);
        localPreview.UpdateGridCellSize(cell);
        var corners = Corners(parentSize).Select(p => Rotate(p, parent.Angle)).ToArray();
        var bitmapPoint = Rotate((local.X + localPreview.ImageLocalAlignmentOffsetX,
            local.Y + localPreview.ImageLocalAlignmentOffsetY), parent.Angle);
        Assert.Equal(parent.X + bitmapPoint.X - corners.Min(p => p.X), preview.PositionX + preview.ImageLocalAlignmentOffsetX, 6);
        Assert.Equal(parent.Y + bitmapPoint.Y - corners.Min(p => p.Y), preview.PositionY + preview.ImageLocalAlignmentOffsetY, 6);
    }

    private static (double X, double Y, double Angle) Oracle(
        (double X, double Y, double Angle) parent, (double W, double H) parentSize,
        (double X, double Y) local, double childAngle, (double W, double H) childSize)
    {
        var parentCorners = Corners(parentSize).Select(p => Rotate(p, parent.Angle)).ToArray();
        var childCorners = Corners(childSize).Select(p => Rotate(p, childAngle)).ToArray();
        var assembled = childCorners.Select(p => Rotate((p.X - childCorners.Min(c => c.X) + local.X,
            p.Y - childCorners.Min(c => c.Y) + local.Y), parent.Angle)).ToArray();
        return (parent.X + assembled.Min(p => p.X) - parentCorners.Min(p => p.X),
            parent.Y + assembled.Min(p => p.Y) - parentCorners.Min(p => p.Y), parent.Angle + childAngle);
    }

    private static (double X, double Y)[] Corners((double W, double H) size) => [(0, 0), (size.W, 0), (0, size.H), (size.W, size.H)];
    private static (double X, double Y) Rotate((double X, double Y) p, double angle)
    {
        var radians = angle * Math.PI / 180;
        return (p.X * Math.Cos(radians) - p.Y * Math.Sin(radians), p.X * Math.Sin(radians) + p.Y * Math.Cos(radians));
    }

    private static void AssertPlacement(RoomDesignerPreviewObjectViewModel preview, (double X, double Y, double Angle) expected)
    {
        Assert.Equal(expected.X, preview.PositionX, 6);
        Assert.Equal(expected.Y, preview.PositionY, 6);
        Assert.Equal(expected.Angle, preview.RoomRotationDegrees, 6);
    }

    private static void CheckDoors(RoomDesignerTabViewModel designer, double turn, double x, double y, List<object> records)
    {
        foreach (var (name, localX, localY, width) in new[] { ("ElevDoorLeft", 198d, 400d, 67), ("ElevDoorRight", 266d, 400d, 65) })
        {
            var preview = Assert.Single(designer.RenderableRoomChildObjects, item => item.DisplayName == name);
            Assert.NotNull(preview.ThumbnailSource);
            Assert.Equal(width, preview.ThumbnailSource.PixelWidth);
            Assert.Equal(82, preview.ThumbnailSource.PixelHeight);
            var expected = turn switch
            {
                0 => (X: x + localX, Y: y + localY),
                90 => (X: x + 400 - localY, Y: y + localX),
                180 => (X: x + 400 - localX, Y: y + 400 - localY),
                _ => (X: x + localY, Y: y + 400 - localX)
            };
            var drawX = preview.PositionX + preview.ImageLocalAlignmentOffsetX;
            var drawY = preview.PositionY + preview.ImageLocalAlignmentOffsetY;
            Assert.Equal(expected.X, drawX, 6);
            Assert.Equal(expected.Y, drawY, 6);
            Assert.Equal(turn + 180, preview.ImageRotationDegrees);
            Assert.True(preview.IsDefinitionPreview);
            records.Add(new { name, turn, parentX = x, parentY = y, preview.PositionX, preview.PositionY,
                drawX, drawY, preview.ImageRotationDegrees, preview.UnrotatedFootprintWidthPixels, preview.UnrotatedFootprintHeightPixels });
        }
    }

    private static RoomDesignerTabViewModel CreateDesigner(Room room, GameObject root)
    {
        var definitions = Walk(root).ToDictionary(item => item.ObjectId);
        return new RoomDesignerTabViewModel(room, 800, 800, definitionResolver: id => definitions.GetValueOrDefault(id));
    }
    private static IEnumerable<GameObject> Walk(GameObject root) => new[] { root }.Concat(root.ContainedObjects.SelectMany(Walk));
    private static string DefinitionSnapshot(GameObject root) => JsonSerializer.Serialize(Walk(root).Select(item => new
    {
        item.ObjectId, item.LinkedBaseObjectId, item.PositionX, item.PositionY, item.ImageRotationDegrees,
        item.FootprintWidthCells, item.FootprintHeightCells, item.FootprintOrientation, item.Placement,
        item.ImageVariants, item.IncludeInPreview, item.HideContainedObjects, item.IsPartOfParent,
        children = item.ContainedObjects.Select(child => child.ObjectId).ToArray()
    }));
    private static RoomDesignerPreviewObjectViewModel Root(RoomDesignerTabViewModel designer) => Assert.Single(designer.RoomChildObjects, item => !item.GameObject.IsPartOfParent);
    private static string RuntimeDefault(JsonElement obj, string name) => obj.GetProperty("gameProperties").EnumerateArray()
        .Single(item => item.GetProperty("name").GetString() == name).GetProperty("defaultValue").GetString()!;
    private static GameObject Part(string name, int width, int height, double x, double y, double angle = 0) => new()
    {
        Name = name, IsPartOfParent = true, IncludeInPreview = true, FootprintWidthCells = width, FootprintHeightCells = height,
        ImageRotationDegrees = angle,
        Placement = new StructuralPartPlacement { Mode = StructuralPartPlacementKind.ParentRelative, ParentRelativeOffsetX = x, ParentRelativeOffsetY = y }
    };

    private static GameObject CreateElevator(string directory)
    {
        var left = Part("ElevDoorLeft", 2, 2, 120, 320);
        var right = Part("ElevDoorRight", 2, 2, 200, 320);
        foreach (var (door, width, offset, color) in new[] { (left, 67, 11d, Colors.SteelBlue), (right, 65, 1d, Colors.DarkOrange) })
        {
            var imagePath = Path.Combine(directory, door.Name + ".png");
            var pixels = Enumerable.Range(0, width * 82).SelectMany(_ => new[] { color.B, color.G, color.R, (byte)255 }).ToArray();
            var image = BitmapSource.Create(width, 82, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var stream = File.Create(imagePath)) encoder.Save(stream);
            door.ImageVariants = [new ObjectImageVariant { VariantName = "default", IsDefault = true, FullImagePath = imagePath,
                ImageLocalAlignmentRotationDegrees = 180, ImageLocalAlignmentOffsetX = offset, ImageLocalAlignmentOffsetY = -2, ImageScale = 1 }];
        }
        return new GameObject { Name = "Base Elevator", IsQuantifiable = true, FootprintWidthCells = 10, FootprintHeightCells = 10,
            ContainedObjects = [left, right] };
    }

    private static void Capture(RoomDesignerTabViewModel designer, string path)
    {
        var control = new RoomDesignerOverlayPreviewControl { DataContext = designer, Width = 850, Height = 900 };
        control.Measure(new Size(850, 900));
        control.Arrange(new Rect(0, 0, 850, 900));
        control.UpdateLayout();
        control.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        var bitmap = new RenderTargetBitmap(850, 900, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(control);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        control.DataContext = null;
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
