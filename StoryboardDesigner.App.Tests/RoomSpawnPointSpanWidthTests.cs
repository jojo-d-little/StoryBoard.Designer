using System.Reflection;
using System.Text.Json;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.ViewModels;

namespace StoryboardDesigner.App.Tests;

/// <summary>Navigation exit span (NE02/NE05): Designer authoring, canvas visual and producer round-trip of <c>spanWidth</c>.</summary>
public sealed class RoomSpawnPointSpanWidthTests
{
    [Fact]
    public void Editor_AcceptsEmptyZeroAndPositive_AndRejectsInvalidWithoutChangingTheAuthoredValue()
    {
        var (_, area, _, destination, connection) = MakeArea(Direction10.North);
        var edits = 0;
        var tab = new RoomDesignerTabViewModel(destination, 800, 600, area: area, onEdited: () => edits++);
        Select(tab, connection.TraversalConnectionId);
        Assert.Equal(string.Empty, tab.SelectedSpawnPointSpanWidthText);

        tab.SelectedSpawnPointSpanWidthText = "120.5";
        Assert.Equal(120.5, Arrival(destination, connection).SpanWidth);
        Assert.Equal("120.5", tab.SelectedSpawnPointSpanWidthText);
        Assert.Contains("horizontal", tab.SelectedSpawnPointSpanStatusText);

        foreach (var invalid in new[] { "-1", "abc", "NaN", "Infinity", "-Infinity" })
        {
            tab.SelectedSpawnPointSpanWidthText = invalid;
            Assert.True(tab.HasSelectedSpawnPointSpanWidthError, invalid);
            Assert.Equal(120.5, Arrival(destination, connection).SpanWidth);
        }

        tab.SelectedSpawnPointSpanWidthText = "0";
        Assert.False(tab.HasSelectedSpawnPointSpanWidthError);
        Assert.Equal(0, Arrival(destination, connection).SpanWidth);

        tab.SelectedSpawnPointSpanWidthText = "  ";
        Assert.Null(Arrival(destination, connection).SpanWidth);
        Assert.Equal(3, edits);
    }

    [Fact]
    public void ProjectEditRebuild_KeepsTheSelectedSpawnAndDoesNotOverwriteSpawnEditorText()
    {
        var (_, area, _, destination, connection) = MakeArea(Direction10.West);
        destination.SpawnPoints = [new RoomSpawnPoint(400, 300, 9, IsDefault: true), .. destination.SpawnPoints];
        var tab = new RoomDesignerTabViewModel(destination, 800, 600, area: area);
        Select(tab, connection.TraversalConnectionId);
        var spawnEditorNotifications = new List<string?>();
        tab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName?.StartsWith("SelectedSpawnPoint", StringComparison.Ordinal) == true)
                spawnEditorNotifications.Add(e.PropertyName);
        };

        // MainWindow notifies a project edit on every keystroke, which rebuilds open room editors.
        tab.BuildRoomChildObjects();

        Assert.Equal(connection.TraversalConnectionId, tab.SelectedRoomRenderOrderItem?.SpawnPoint?.TraversalConnectionId);
        Assert.Empty(spawnEditorNotifications);
    }

    [Theory]
    [InlineData(Direction10.North, true)]
    [InlineData(Direction10.South, true)]
    [InlineData(Direction10.East, false)]
    [InlineData(Direction10.West, false)]
    public void Canvas_DrawsSegmentAcrossTravelAndSweptPlayerFootprint(Direction10 direction, bool horizontal)
    {
        var (_, area, _, destination, connection) = MakeArea(direction, spanWidth: 120);
        var player = new GameObject { Name = "Hero", FootprintWidthCells = 1, FootprintHeightCells = 2 };
        var tab = new RoomDesignerTabViewModel(destination, 800, 600, 40, area: area, playerObjectResolver: () => player);

        var marker = Marker(tab, connection.TraversalConnectionId);
        Assert.True(marker.HasSpawnSpan);
        Assert.True(marker.HasSpawnSpanFootprint);
        if (horizontal)
        {
            Assert.Equal((-60d, 0d, 60d, 0d), (marker.SpawnSpanX1, marker.SpawnSpanY1, marker.SpawnSpanX2, marker.SpawnSpanY2));
            // Anchor is the footprint origin: anchors -60..60 sweep a 40x80 footprint over -60..100.
            Assert.Equal((-60d, 0d, 160d, 80d), (marker.SpawnSpanFootprintLeft, marker.SpawnSpanFootprintTop,
                marker.SpawnSpanFootprintWidth, marker.SpawnSpanFootprintHeight));
        }
        else
        {
            Assert.Equal((0d, -60d, 0d, 60d), (marker.SpawnSpanX1, marker.SpawnSpanY1, marker.SpawnSpanX2, marker.SpawnSpanY2));
            Assert.Equal((0d, -60d, 40d, 200d), (marker.SpawnSpanFootprintLeft, marker.SpawnSpanFootprintTop,
                marker.SpawnSpanFootprintWidth, marker.SpawnSpanFootprintHeight));
        }
    }

    [Fact]
    public void Canvas_DrawsSegmentOnlyWhenPlayerIsUnknown()
    {
        var (_, area, _, destination, connection) = MakeArea(Direction10.North, spanWidth: 80);
        var tab = new RoomDesignerTabViewModel(destination, 800, 600, area: area);
        var marker = Marker(tab, connection.TraversalConnectionId);
        Assert.True(marker.HasSpawnSpan);
        Assert.False(marker.HasSpawnSpanFootprint);
    }

    [Theory]
    [InlineData(Direction10.North, null)]
    [InlineData(Direction10.North, 0d)]
    [InlineData(Direction10.NorthEast, 120d)]
    [InlineData(Direction10.Up, 120d)]
    public void Canvas_DrawsNothingForOmittedZeroOrNonCardinal(Direction10 direction, double? spanWidth)
    {
        var (_, area, _, destination, connection) = MakeArea(direction, spanWidth);
        var player = new GameObject { Name = "Hero" };
        var tab = new RoomDesignerTabViewModel(destination, 800, 600, area: area, playerObjectResolver: () => player);
        var marker = Marker(tab, connection.TraversalConnectionId);
        Assert.False(marker.HasSpawnSpan);
        Assert.False(marker.HasSpawnSpanFootprint);

        tab.SelectedRoomRenderOrderItem = marker;
        if (direction is Direction10.NorthEast or Direction10.Up)
            Assert.Contains("ignored", tab.SelectedSpawnPointSpanStatusText);
        // The authored value is kept even where it does not apply.
        Assert.Equal(spanWidth, Arrival(destination, connection).SpanWidth);
    }

    [Fact]
    public void DragAndOtherSpawnEdits_PreserveSpanFacingExactAndZOrder()
    {
        var (_, area, _, destination, connection) = MakeArea(Direction10.East, spanWidth: 96);
        destination.SpawnPoints = destination.SpawnPoints
            .Select(point => point with { FacingOverride = Direction10.West, UseExactPosition = true, RenderZOrder = 7 })
            .ToList();
        var tab = new RoomDesignerTabViewModel(destination, 800, 600, area: area) { IsSnapToGridEnabled = false };

        Assert.True(tab.TryMoveRoomSpawnPoint(Marker(tab, connection.TraversalConnectionId), 50, 250));
        Select(tab, connection.TraversalConnectionId);
        tab.SelectedSpawnPointY = 260;
        tab.SelectedSpawnPointFacingOverride = Direction10.North;

        var point = Arrival(destination, connection);
        Assert.Equal((50d, 260d, 96d, Direction10.North, true, 7), (point.X, point.Y, point.SpanWidth, point.FacingOverride, point.UseExactPosition, point.RenderZOrder));
        Assert.True(Marker(tab, connection.TraversalConnectionId).HasSpawnSpan);
    }

    [Fact]
    public void AutoGeneratedPositionRefresh_NeverResetsAnAuthoredSpan()
    {
        var root = NewTempRoot();
        try
        {
            var (project, area, _, destination, connection) = MakeArea(Direction10.East, spanWidth: null, generated: true);
            var path = Path.Combine(root, "Span.sbe.json");
            var service = new JsonExportService();
            service.SaveProjectModel(path, project);

            var reloaded = service.TryLoadProjectModel(path)!;
            var loadedArea = reloaded.Planets.Single().Countries.Single().Areas.Single();
            var loadedDestination = loadedArea.Rooms.Single(room => room.Id == destination.Id);
            Assert.True(Arrival(loadedDestination, connection).IsAutoGeneratedPosition);

            var tab = new RoomDesignerTabViewModel(loadedDestination, 800, 600, area: loadedArea);
            Select(tab, connection.TraversalConnectionId);
            tab.SelectedSpawnPointSpanWidthText = "140";
            Assert.True(Arrival(loadedDestination, connection).IsAutoGeneratedPosition);

            // Geometry change regenerates the position; span stays.
            loadedDestination.RoomImageCanvasHeight = 1000;
            RoomSpawnPointAuthoringService.EnsureAreaSpawnPoints(loadedArea);
            var regenerated = Arrival(loadedDestination, connection);
            Assert.Equal((764d, 500d, 140d, true), (regenerated.X, regenerated.Y, regenerated.SpanWidth, regenerated.IsAutoGeneratedPosition));

            service.SaveProjectModel(path, reloaded);
            var reopened = service.TryLoadProjectModel(path)!;
            var reopenedArea = reopened.Planets.Single().Countries.Single().Areas.Single();
            var reopenedDestination = reopenedArea.Rooms.Single(room => room.Id == destination.Id);
            reopenedDestination.RoomImageCanvasHeight = 1200;
            RoomSpawnPointAuthoringService.EnsureAreaSpawnPoints(reopenedArea);
            var refreshedAgain = Arrival(reopenedDestination, connection);
            Assert.Equal((600d, 140d, true), (refreshedAgain.Y, refreshedAgain.SpanWidth, refreshedAgain.IsAutoGeneratedPosition));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SelectEditSaveReopenExport_RoundTripsOmittedZeroAndPositiveToRuntimeJson()
    {
        var root = NewTempRoot();
        try
        {
            var (project, area, _, destination, connection) = MakeArea(Direction10.North);
            var otherSource = new Room { Name = "Other Source" };
            area.Rooms.Add(otherSource);
            var zeroConnection = new TraversalConnection
            {
                RoomAId = otherSource.Id,
                RoomBId = destination.Id,
                BaseTraversalDirectionFromA = Direction10.East,
                TraversalAccessMode = TraversalAccessMode.OneWayAtoB
            };
            area.TraversalConnections.Add(zeroConnection);
            destination.SpawnPoints =
            [
                new RoomSpawnPoint(400, 300, 3, IsDefault: true),
                .. destination.SpawnPoints,
                new RoomSpawnPoint(36, 300, 4, TraversalConnectionId: zeroConnection.TraversalConnectionId)
            ];

            var tab = new RoomDesignerTabViewModel(destination, 800, 600, area: area);
            Select(tab, connection.TraversalConnectionId);
            tab.SelectedSpawnPointSpanWidthText = "180";
            Select(tab, zeroConnection.TraversalConnectionId);
            tab.SelectedSpawnPointSpanWidthText = "0";

            var path = Path.Combine(root, "Span.sbe.json");
            var service = new JsonExportService();
            service.SaveProjectModel(path, project);

            var designerRoomPath = Path.Combine(root, "Room", destination.Id.ToString("N") + ".room.json");
            AssertSpanWidths(designerRoomPath, connection.TraversalConnectionId, zeroConnection.TraversalConnectionId);

            var reloaded = service.TryLoadProjectModel(path)!;
            var loadedDestination = reloaded.Planets.Single().Countries.Single().Areas.Single().Rooms.Single(room => room.Id == destination.Id);
            Assert.Null(Assert.Single(loadedDestination.SpawnPoints, point => point.IsDefault).SpanWidth);
            Assert.Equal(180, Arrival(loadedDestination, connection).SpanWidth);
            Assert.Equal(0, Arrival(loadedDestination, zeroConnection).SpanWidth);

            service.ExportCleanProjectV1(path, reloaded);
            var runtimeRoomPath = Path.Combine(root, "GameRuntimeJson", "Room", destination.Id.ToString("D").ToUpperInvariant() + ".runtime.json");
            AssertSpanWidths(runtimeRoomPath, connection.TraversalConnectionId, zeroConnection.TraversalConnectionId);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ImportNormalizesOnlyInvalidSpanValues()
    {
        Assert.Null(RoomSpawnPoint.NormalizeSpanWidth(null));
        Assert.Null(RoomSpawnPoint.NormalizeSpanWidth(-1));
        Assert.Null(RoomSpawnPoint.NormalizeSpanWidth(double.NaN));
        Assert.Null(RoomSpawnPoint.NormalizeSpanWidth(double.PositiveInfinity));
        Assert.Equal(0, RoomSpawnPoint.NormalizeSpanWidth(0));
        Assert.Equal(12.5, RoomSpawnPoint.NormalizeSpanWidth(12.5));
    }

    [Fact]
    public void TemplateRoomClone_PreservesSpan()
    {
        var room = new Room
        {
            Name = "Template",
            SpawnPoints = [new RoomSpawnPoint(10, 20, IsDefault: true, SpanWidth: 64), new RoomSpawnPoint(30, 40)]
        };
        var clone = (Room)typeof(MainWindowViewModel)
            .GetMethod("CloneTemplateRoom", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, [room])!;
        Assert.Equal(new double?[] { 64, null }, clone.SpawnPoints.Select(point => point.SpanWidth));
    }

    [Fact]
    public void DefaultSpawnSettingsUpdate_PreservesSpanCarriedThroughTheDialog()
    {
        var room = new Room { SpawnPoints = [new RoomSpawnPoint(10, 20, IsDefault: true, SpanWidth: 64)] };
        // RoomSettingsDialog rebuilds the default point and carries the authored span through unchanged.
        room.SetDefaultSpawnPoint(new RoomSpawnPoint(15, 25, UseExactPosition: true, SpanWidth: room.SpawnPoint.SpanWidth));
        Assert.Equal((15d, 25d, 64d), (room.SpawnPoint.X, room.SpawnPoint.Y, room.SpawnPoint.SpanWidth));
    }

    private static void AssertSpanWidths(string roomJsonPath, Guid positiveTraversalId, Guid zeroTraversalId)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(roomJsonPath));
        var points = document.RootElement.GetProperty("spawnPoints").EnumerateArray().ToList();
        Assert.Equal(3, points.Count);
        var byTraversal = points.ToDictionary(point =>
            point.TryGetProperty("traversalConnectionId", out var id) && id.ValueKind == JsonValueKind.String ? id.GetGuid() : Guid.Empty);
        Assert.False(byTraversal[Guid.Empty].TryGetProperty("spanWidth", out _), "Omitted span must not be written.");
        Assert.Equal(180, byTraversal[positiveTraversalId].GetProperty("spanWidth").GetDouble());
        Assert.Equal(0, byTraversal[zeroTraversalId].GetProperty("spanWidth").GetDouble());
    }

    private static (ProjectModel Project, Area Area, Room Source, Room Destination, TraversalConnection Connection) MakeArea(
        Direction10 direction, double? spanWidth = null, bool generated = false)
    {
        var source = new Room { Name = "Source" };
        var destination = new Room { Name = "Destination", RoomImageCanvasWidth = 800, RoomImageCanvasHeight = 600 };
        // Spawns are authored in the room the connection enters; travel direction is from that room toward the other.
        var connection = new TraversalConnection
        {
            RoomAId = destination.Id,
            RoomBId = source.Id,
            BaseTraversalDirectionFromA = direction,
            TraversalAccessMode = TraversalAccessMode.TwoWay
        };
        var area = new Area { Name = "Area", Rooms = [source, destination], TraversalConnections = [connection] };
        if (generated)
        {
            RoomSpawnPointAuthoringService.EnsureAreaSpawnPoints(area);
        }
        else
        {
            destination.SpawnPoints = [new RoomSpawnPoint(400, 36, 5, TraversalConnectionId: connection.TraversalConnectionId, SpanWidth: spanWidth)];
        }

        var project = new ProjectModel { Name = "Span", Planets = [new Planet { Countries = [new Country { Areas = [area] }] }] };
        return (project, area, source, destination, connection);
    }

    private static RoomSpawnPoint Arrival(Room room, TraversalConnection connection) =>
        Assert.Single(room.SpawnPoints, point => point.TraversalConnectionId == connection.TraversalConnectionId);

    private static RoomDesignerRenderOrderItemViewModel Marker(RoomDesignerTabViewModel tab, Guid traversalId) =>
        Assert.Single(tab.RoomRenderOrderItems, item => item.SpawnPoint?.TraversalConnectionId == traversalId);

    private static void Select(RoomDesignerTabViewModel tab, Guid traversalId) =>
        tab.SelectedRoomRenderOrderItem = Marker(tab, traversalId);

    private static string NewTempRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
