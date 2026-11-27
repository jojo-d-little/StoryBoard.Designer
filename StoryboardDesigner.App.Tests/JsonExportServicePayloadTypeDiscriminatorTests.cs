using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;

namespace StoryboardDesigner.App.Tests;

public sealed class JsonExportServicePayloadTypeDiscriminatorTests
{
    [Fact]
    public void CarryMarkerCoordinates_SaveReopenAndExport_PreservesAuthoredSouthPointPixels()
    {
        var root = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var objectId = Guid.NewGuid();
            var project = new ProjectModel
            {
                Name = "CarryMarkerCoordinates",
                GameObjects =
                [
                    new GameObject
                    {
                        ObjectId = objectId,
                        Name = "South carrier",
                        CarryAttachmentPoints = [new CarryAttachmentPoint { Name = "Right", OffsetXPx = 84, OffsetYPx = 9.62 }]
                    }
                ]
            };
            var projectPath = Path.Combine(root, "CarryMarkerCoordinates.sbe.json");
            var service = new JsonExportService();
            service.SaveProjectModel(projectPath, project);

            var reopened = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectPath));
            var reopenedPoint = Assert.Single(reopened.GameObjects.Single().CarryAttachmentPoints);
            Assert.Equal(84, reopenedPoint.OffsetXPx);
            Assert.Equal(9.62, reopenedPoint.OffsetYPx);

            service.ExportCleanProjectV1(projectPath, reopened);
            var authoringObjectPath = Path.Combine(root, "GameObject", $"{objectId:N}.object.json");
            using (var authoring = JsonDocument.Parse(File.ReadAllText(authoringObjectPath, Encoding.UTF8)))
            {
                AssertCarryPointCoordinates(authoring.RootElement.GetProperty("appearance"), 84, 9.62);
            }

            var runtimeObjectPath = Path.Combine(root, "GameRuntimeJson", "GameObject", objectId.ToString("D").ToUpperInvariant() + ".runtime.json");
            using (var runtime = JsonDocument.Parse(File.ReadAllText(runtimeObjectPath, Encoding.UTF8)))
            {
                AssertCarryPointCoordinates(runtime.RootElement.GetProperty("appearance"), 84, 9.62);
            }
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CarryObject_SaveReopenCloneAndExport_PreservesGenericDefaultsOrderingAndFixtureFlows()
    {
        var service = new JsonExportService();
        var retainedFixtureRoot = Environment.GetEnvironmentVariable("STORYBOARD_CARRY_FIXTURE_OUT");
        var tempRoot = string.IsNullOrWhiteSpace(retainedFixtureRoot)
            ? Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"))
            : Path.GetFullPath(retainedFixtureRoot);
        Directory.CreateDirectory(tempRoot);
        try
        {
            var pointId = Guid.Parse("70000000-0000-4000-8000-000000000008");
            var directionId = Guid.Parse("70000000-0000-4000-8000-000000000009");
            var reach = new CommandAction { Id = Guid.Parse("70000000-0000-4000-8000-000000000003"), Name = "Check reach before pickup", ActionType = CommandActionType.CheckReach, Payload = new CheckReachPayload("CurrentPlayer", "ThisObject") };
            var stack = new CommandAction { Id = Guid.Parse("70000000-0000-4000-8000-000000000004"), Name = "Stack luggage", ActionType = CommandActionType.StackRoomObjectOnAnother, Payload = new StackRoomObjectOnAnotherPayload() };
            var carry = new CommandAction
            {
                Id = Guid.Parse("70000000-0000-4000-8000-000000000001"),
                Name = "Carry selected item",
                Verbs = ["carry", "pick up"],
                ActionType = CommandActionType.CarryObject,
                Payload = new CarryObjectPayload(null, null, null)
            };
            var drop = new CommandAction { Id = Guid.Parse("70000000-0000-4000-8000-000000000002"), Name = "Drop carried item", Verbs = ["drop"], ActionType = CommandActionType.DropCarriedObject, Payload = new DropCarriedObjectPayload() };
            var room = new Room { Id = Guid.Parse("70000000-0000-4000-8000-000000000005"), Name = "Room", AvailableActions = [reach, stack] };
            var luggage = new GameObject
            {
                ObjectId = Guid.Parse("70000000-0000-4000-8000-000000000007"),
                Name = "Leather Suitcase",
                IsInventoriable = true,
                ImageVariants =
                [
                    new ObjectImageVariant { VariantName = "normal", IsDefault = true },
                    new ObjectImageVariant { VariantName = "carried" }
                ],
                ImageVariantChooserScript = "IF {self.isCurrentlyBeingCarried}\r\n\"carried\"\r\nELSE\r\n\"normal\"\r\nENDIF",
                CarryGripPoints =
                [
                    new CarryGripPoint { Id = Guid.Parse("70000000-0000-4000-8000-00000000000a"), Name = "Top handle", OffsetXPx = 20, OffsetYPx = 0, ElevationPx = 8 },
                    new CarryGripPoint { Id = Guid.Parse("70000000-0000-4000-8000-00000000000b"), Name = "Side handle", OffsetXPx = 40, OffsetYPx = 20, ElevationPx = 8, RotationDegrees = 90 }
                ]
            };
            var project = new ProjectModel
            {
                Name = "CarryRoundTrip",
                PlayerCharacterObjectName = "Carrier",
                GameObjects =
                [
                    new GameObject
                    {
                        ObjectId = Guid.Parse("70000000-0000-4000-8000-000000000006"),
                        Name = "Carrier",
                        Variables = [new GamePropertyDefinition { Name = "isPlayer", DefaultValue = "true" }],
                        IsContainer = true,
                        ContainerPointsDefaultValue = 10,
                        CarryAttachmentPoints =
                        [
                            new CarryAttachmentPoint { Id = pointId, Name = "Right hand", OffsetXPx = 0, OffsetYPx = 0, ElevationPx = 30, DefaultAttachmentDirectionId = directionId },
                            new CarryAttachmentPoint { Id = Guid.Parse("70000000-0000-4000-8000-00000000000c"), Name = "Left hand", OffsetXPx = 20, OffsetYPx = 20, ElevationPx = 30 },
                            new CarryAttachmentPoint { Id = Guid.Parse("70000000-0000-4000-8000-00000000000d"), Name = "Back", OffsetXPx = 0, OffsetYPx = -8, ElevationPx = 30 }
                        ],
                        CarryAttachmentDirections =
                        [
                            new CarryAttachmentDirection { Id = directionId, Name = "Forward", RotationDegrees = 0 },
                            new CarryAttachmentDirection { Id = Guid.Parse("70000000-0000-4000-8000-00000000000e"), Name = "Down", RotationDegrees = 90 },
                            new CarryAttachmentDirection { Id = Guid.Parse("70000000-0000-4000-8000-00000000000f"), Name = "Up", RotationDegrees = -90 }
                        ],
                    }
                ],
                GlobalScope = { AvailableActions = [carry, drop] },
                Planets = [new Planet { Id = Guid.Parse("70000000-0000-4000-8000-000000000010"), Name = "Planet", Countries = [new Country { Id = Guid.Parse("70000000-0000-4000-8000-000000000011"), Name = "Country", Areas = [new Area { Id = Guid.Parse("70000000-0000-4000-8000-000000000012"), Name = "Area", Rooms = [room] }] }] }]
            };
            project.GameObjects.Add(luggage);
            var projectPath = Path.Combine(tempRoot, "CarryRoundTrip.sbe.json");

            service.SaveProjectModel(projectPath, project);
            using (var saved = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(projectPath, ".globals.json"), Encoding.UTF8)))
            {
                var payload = saved.RootElement.GetProperty("availableGameActions").EnumerateArray().Single(action => action.GetProperty("name").GetString() == carry.Name).GetProperty("payload");
                Assert.False(payload.TryGetProperty("actor", out _));
                Assert.False(payload.TryGetProperty("item", out _));
                Assert.False(payload.TryGetProperty("carryAttachment", out _));
            }

            var reopened = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectPath));
            var reopenedAction = Assert.Single(reopened.GlobalScope.AvailableActions.Where(action => action.Name == carry.Name));
            var reopenedPayload = Assert.IsType<CarryObjectPayload>(reopenedAction.Payload);
            Assert.Null(reopenedPayload.Actor);
            Assert.Null(reopenedPayload.Item);
            Assert.Null(reopenedPayload.CarryAttachment);
            var reopenedCarrier = reopened.GameObjects.Single(obj => obj.Name == "Carrier");
            Assert.Equal(new[] { "Right hand", "Left hand", "Back" }, reopenedCarrier.CarryAttachmentPoints.Select(point => point.Name));
            Assert.Equal(0, reopenedCarrier.CarryAttachmentPoints[0].OffsetXPx);
            Assert.Equal(0, reopenedCarrier.CarryAttachmentPoints[0].OffsetYPx);
            Assert.Equal(20, reopenedCarrier.CarryAttachmentPoints[1].OffsetXPx);
            Assert.Equal(20, reopenedCarrier.CarryAttachmentPoints[1].OffsetYPx);
            Assert.Equal(0, reopenedCarrier.CarryAttachmentPoints[2].OffsetXPx);
            Assert.Equal(-8, reopenedCarrier.CarryAttachmentPoints[2].OffsetYPx);
            Assert.Equal(30, reopenedCarrier.CarryAttachmentPoints[0].ElevationPx);
            Assert.Equal(directionId, reopenedCarrier.CarryAttachmentPoints[0].DefaultAttachmentDirectionId);
            Assert.Equal(new[] { "Forward", "Down", "Up" }, reopenedCarrier.CarryAttachmentDirections.Select(direction => direction.Name));
            Assert.Equal(new[] { 0d, 90d, -90d }, reopenedCarrier.CarryAttachmentDirections.Select(direction => direction.RotationDegrees));
            var reopenedLuggage = reopened.GameObjects.Single(obj => obj.Name == "Leather Suitcase");
            Assert.Equal(new[] { "Top handle", "Side handle" }, reopenedLuggage.CarryGripPoints.Select(grip => grip.Name));
            Assert.Equal(20, reopenedLuggage.CarryGripPoints[0].OffsetXPx);
            Assert.Equal(0, reopenedLuggage.CarryGripPoints[0].OffsetYPx);
            Assert.Equal(40, reopenedLuggage.CarryGripPoints[1].OffsetXPx);
            Assert.Equal(20, reopenedLuggage.CarryGripPoints[1].OffsetYPx);
            Assert.Equal(0, reopenedLuggage.CarryGripPoints[0].RotationDegrees);
            Assert.Equal(90, reopenedLuggage.CarryGripPoints[1].RotationDegrees);
            Assert.Equal(8, reopenedLuggage.CarryGripPoints[0].ElevationPx);
            Assert.Equal(new[] { "normal", "carried" }, reopenedLuggage.ImageVariants.Select(variant => variant.VariantName));
            Assert.Contains("isCurrentlyBeingCarried", reopenedLuggage.ImageVariantChooserScript, StringComparison.Ordinal);
            Assert.Equal(40, reopened.RoomDesignerGridCellSize);

            var clonedAction = new CommandAction { ActionType = reopenedAction.ActionType, Payload = reopenedAction.CreatePayloadSnapshot() };
            var clonedPayload = Assert.IsType<CarryObjectPayload>(clonedAction.Payload);
            Assert.Null(clonedPayload.Actor);
            Assert.Null(clonedPayload.Item);
            Assert.Null(clonedPayload.CarryAttachment);

            service.ExportCleanProjectV1(projectPath, reopened);
            var runtimeFile = Path.Combine(tempRoot, "GameRuntimeJson", "CarryRoundTrip.sbr.runtime.json");
            using var runtime = JsonDocument.Parse(File.ReadAllText(runtimeFile, Encoding.UTF8));
            var runtimeActionArray = runtime.RootElement.GetProperty("availableGameActions");
            var runtimePayload = runtimeActionArray.EnumerateArray().Single(action => action.GetProperty("name").GetString() == carry.Name).GetProperty("payload");
            Assert.False(runtimePayload.TryGetProperty("actor", out _));
            Assert.False(runtimePayload.TryGetProperty("item", out _));
            Assert.False(runtimePayload.TryGetProperty("carryAttachment", out _));

            var authoringObjectPath = Path.Combine(tempRoot, "GameObject", $"{reopenedCarrier.ObjectId:N}.object.json");
            using (var authoringObject = JsonDocument.Parse(File.ReadAllText(authoringObjectPath, Encoding.UTF8)))
            {
                AssertActorCarryCoordinatesUnchanged(authoringObject.RootElement.GetProperty("appearance"), directionId);
            }

            var runtimeObjectPath = Path.Combine(tempRoot, "GameRuntimeJson", "GameObject", reopenedCarrier.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json");
            using (var runtimeObject = JsonDocument.Parse(File.ReadAllText(runtimeObjectPath, Encoding.UTF8)))
            {
                AssertActorCarryCoordinatesUnchanged(runtimeObject.RootElement.GetProperty("appearance"), directionId);
            }
            var luggageAuthoringPath = Path.Combine(tempRoot, "GameObject", $"{reopenedLuggage.ObjectId:N}.object.json");
            using (var luggageAuthoring = JsonDocument.Parse(File.ReadAllText(luggageAuthoringPath, Encoding.UTF8)))
            {
                AssertGripCoordinatesUnchanged(luggageAuthoring.RootElement.GetProperty("appearance"));
            }
            var luggageRuntimePath = Path.Combine(tempRoot, "GameRuntimeJson", "GameObject", reopenedLuggage.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json");
            using (var luggageRuntime = JsonDocument.Parse(File.ReadAllText(luggageRuntimePath, Encoding.UTF8)))
            {
                AssertGripCoordinatesUnchanged(luggageRuntime.RootElement.GetProperty("appearance"));
            }
        }
        finally
        {
            if (string.IsNullOrWhiteSpace(retainedFixtureRoot) && Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void AssertActorCarryCoordinatesUnchanged(JsonElement appearance, Guid defaultDirectionId)
    {
        var points = appearance.GetProperty("carryAttachmentPoints");
        Assert.Equal(new[] { "Right hand", "Left hand", "Back" }, points.EnumerateArray().Select(point => point.GetProperty("name").GetString()));
        Assert.Equal(defaultDirectionId, points[0].GetProperty("defaultAttachmentDirectionId").GetGuid());
        Assert.Equal(0, points[0].GetProperty("offsetXPx").GetDouble());
        Assert.Equal(0, points[0].GetProperty("offsetYPx").GetDouble());
        Assert.Equal(20, points[1].GetProperty("offsetXPx").GetDouble());
        Assert.Equal(20, points[1].GetProperty("offsetYPx").GetDouble());
        Assert.Equal(0, points[2].GetProperty("offsetXPx").GetDouble());
        Assert.Equal(-8, points[2].GetProperty("offsetYPx").GetDouble());
        var directions = appearance.GetProperty("carryAttachmentDirections");
        Assert.Equal(new[] { 0d, 90d, -90d }, directions.EnumerateArray().Select(direction => direction.GetProperty("rotationDegrees").GetDouble()));

    }

    private static void AssertCarryPointCoordinates(JsonElement appearance, double expectedX, double expectedY)
    {
        var point = Assert.Single(appearance.GetProperty("carryAttachmentPoints").EnumerateArray());
        Assert.Equal(expectedX, point.GetProperty("offsetXPx").GetDouble());
        Assert.Equal(expectedY, point.GetProperty("offsetYPx").GetDouble());
    }

    private static void AssertGripCoordinatesUnchanged(JsonElement appearance)
    {
        var grips = appearance.GetProperty("carryGripPoints");
        Assert.Equal(new[] { "Top handle", "Side handle" }, grips.EnumerateArray().Select(grip => grip.GetProperty("name").GetString()));
        Assert.Equal(20, grips[0].GetProperty("offsetXPx").GetDouble());
        Assert.Equal(0, grips[0].GetProperty("offsetYPx").GetDouble());
        Assert.Equal(40, grips[1].GetProperty("offsetXPx").GetDouble());
        Assert.Equal(20, grips[1].GetProperty("offsetYPx").GetDouble());
        Assert.Equal(0, grips[0].GetProperty("rotationDegrees").GetDouble());
        Assert.Equal(90, grips[1].GetProperty("rotationDegrees").GetDouble());
    }

    [Fact]
    public void CarryObject_SaveReopenCloneAndExport_PreservesEachOptionalAttachmentOverrideShape()
    {
        var service = new JsonExportService();
        var root = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var point = Guid.NewGuid();
            var direction = Guid.NewGuid();
            var actions = new[]
            {
                Carry("Automatic", null),
                Carry("Point only", new CarryAttachmentSelection(point, null)),
                Carry("Direction only", new CarryAttachmentSelection(null, direction)),
                Carry("Fully specified", new CarryAttachmentSelection(point, direction))
            };
            var project = new ProjectModel { Name = "CarryOverrideShapes", GlobalScope = { AvailableActions = actions.ToList() } };
            var path = Path.Combine(root, "CarryOverrideShapes.sbe.json");
            service.SaveProjectModel(path, project);
            var reopened = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(path));
            var loaded = actions.Select(action => reopened.GlobalScope.AvailableActions.Single(candidate => candidate.Name == action.Name).CreatePayloadSnapshot()).Cast<CarryObjectPayload>().ToList();
            foreach (var action in reopened.GlobalScope.AvailableActions.Where(candidate => candidate.ActionType == CommandActionType.CarryObject))
            {
                var source = Assert.IsType<CarryObjectPayload>(action.Payload);
                var clone = Assert.IsType<CarryObjectPayload>(action.CreatePayloadSnapshot());
                Assert.Equal(source.CarryAttachment, clone.CarryAttachment);
            }
            Assert.Null(loaded[0].CarryAttachment);
            Assert.Equal(point, loaded[1].CarryAttachment?.AttachmentPointId);
            Assert.Null(loaded[1].CarryAttachment?.AttachmentDirectionId);
            Assert.Null(loaded[2].CarryAttachment?.AttachmentPointId);
            Assert.Equal(direction, loaded[2].CarryAttachment?.AttachmentDirectionId);
            Assert.Equal(new CarryAttachmentSelection(point, direction), loaded[3].CarryAttachment);

            service.ExportCleanProjectV1(path, reopened);
            var globals = JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(path, ".globals.json"), Encoding.UTF8));
            var runtimePath = Path.Combine(root, "GameRuntimeJson", "CarryOverrideShapes.sbr.runtime.json");
            using var runtime = JsonDocument.Parse(File.ReadAllText(runtimePath, Encoding.UTF8));
            foreach (var document in new[] { globals, runtime })
            {
                var exported = document.RootElement.GetProperty("availableGameActions").EnumerateArray()
                    .Where(action => action.GetProperty("actionType").GetString() == "CarryObject").ToList();
                Assert.False(exported[0].GetProperty("payload").TryGetProperty("carryAttachment", out _));
                var pointOnly = exported.Single(action => action.GetProperty("name").GetString() == "Point only").GetProperty("payload").GetProperty("carryAttachment");
                Assert.Equal(point, pointOnly.GetProperty("attachmentPointId").GetGuid());
                Assert.False(pointOnly.TryGetProperty("attachmentDirectionId", out _));
                var directionOnly = exported.Single(action => action.GetProperty("name").GetString() == "Direction only").GetProperty("payload").GetProperty("carryAttachment");
                Assert.False(directionOnly.TryGetProperty("attachmentPointId", out _));
                Assert.Equal(direction, directionOnly.GetProperty("attachmentDirectionId").GetGuid());
                var full = exported.Single(action => action.GetProperty("name").GetString() == "Fully specified").GetProperty("payload").GetProperty("carryAttachment");
                Assert.Equal(point, full.GetProperty("attachmentPointId").GetGuid());
                Assert.Equal(direction, full.GetProperty("attachmentDirectionId").GetGuid());
            }
            globals.Dispose();
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }

        static CommandAction Carry(string name, CarryAttachmentSelection? selection) => new()
        {
            Name = name,
            ActionType = CommandActionType.CarryObject,
            Payload = new CarryObjectPayload(null, null, selection)
        };
    }

    [Fact]
    public void DropCarriedObject_SaveReopenCloneAndExport_PreservesOptionalOverridesAndStackPayload()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var drop = new CommandAction
            {
                Name = "Drop carried item",
                ActionType = CommandActionType.DropCarriedObject,
                Payload = new DropCarriedObjectPayload()
            };
            var stack = new CommandAction
            {
                Name = "Stack onto target",
                ActionType = CommandActionType.StackRoomObjectOnAnother,
                Payload = new StackRoomObjectOnAnotherPayload("movement.speed.slow")
            };
            var room = new Room { Name = "Room", AvailableActions = [drop, stack] };
            var project = new ProjectModel
            {
                Name = "DropRoundTrip",
                Planets = [new Planet { Name = "Planet", Countries = [new Country { Name = "Country", Areas = [new Area { Name = "Area", Rooms = [room] }] }] }]
            };
            var projectPath = Path.Combine(tempRoot, "DropRoundTrip.sbe.json");

            service.SaveProjectModel(projectPath, project);
            var roomPath = Path.Combine(BuildRoomsFolderPath(projectPath), $"{room.Id:N}.room.json");
            using (var saved = JsonDocument.Parse(File.ReadAllText(roomPath, Encoding.UTF8)))
            {
                var actions = saved.RootElement.GetProperty("availableGameActions").EnumerateArray().ToList();
                var dropPayload = actions.Single(action => action.GetProperty("actionType").GetString() == "DropCarriedObject").GetProperty("payload");
                Assert.False(dropPayload.TryGetProperty("actor", out _));
                Assert.False(dropPayload.TryGetProperty("item", out _));
                Assert.False(dropPayload.TryGetProperty("directionToken", out _));
                var stackPayload = actions.Single(action => action.GetProperty("actionType").GetString() == "StackRoomObjectOnAnother").GetProperty("payload");
                Assert.Equal("movement.speed.slow", stackPayload.GetProperty("movementEffectKey").GetString());
            }

            var reopened = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectPath));
            var reopenedActions = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().AvailableActions;
            var reopenedDrop = reopenedActions.Single(action => action.ActionType == CommandActionType.DropCarriedObject);
            var dropPayloadModel = Assert.IsType<DropCarriedObjectPayload>(reopenedDrop.Payload);
            Assert.Null(dropPayloadModel.Actor);
            Assert.Null(dropPayloadModel.Item);
            Assert.Null(dropPayloadModel.DirectionToken);
            var clonedDrop = new CommandAction { ActionType = reopenedDrop.ActionType, Payload = reopenedDrop.CreatePayloadSnapshot() };
            var clonedDropPayload = Assert.IsType<DropCarriedObjectPayload>(clonedDrop.Payload);
            Assert.Null(clonedDropPayload.Actor);
            Assert.Null(clonedDropPayload.Item);
            Assert.Null(clonedDropPayload.DirectionToken);
            Assert.Equal("movement.speed.slow", Assert.IsType<StackRoomObjectOnAnotherPayload>(
                reopenedActions.Single(action => action.ActionType == CommandActionType.StackRoomObjectOnAnother).Payload).MovementEffectKey);

            service.ExportCleanProjectV1(projectPath, reopened);
            var runtimeRoomPath = Path.Combine(tempRoot, "GameRuntimeJson", "Room", room.Id.ToString("D").ToUpperInvariant() + ".runtime.json");
            using var runtime = JsonDocument.Parse(File.ReadAllText(runtimeRoomPath, Encoding.UTF8));
            var runtimeActions = runtime.RootElement.GetProperty("availableGameActions").EnumerateArray().ToList();
            var runtimeDropPayload = runtimeActions.Single(action => action.GetProperty("actionType").GetString() == "DropCarriedObject").GetProperty("payload");
            Assert.False(runtimeDropPayload.TryGetProperty("actor", out _));
            Assert.False(runtimeDropPayload.TryGetProperty("item", out _));
            Assert.False(runtimeDropPayload.TryGetProperty("directionToken", out _));
            var runtimeStackPayload = runtimeActions.Single(action => action.GetProperty("actionType").GetString() == "StackRoomObjectOnAnother").GetProperty("payload");
            Assert.Equal("movement.speed.slow", runtimeStackPayload.GetProperty("movementEffectKey").GetString());
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void ClearActiveRoomObjects_ImportsBothAlias_AndExportsCanonicalAll()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var action = new CommandAction
            {
                Name = "ClearActive",
                ActionType = CommandActionType.ClearActiveRoomObjects,
                ClearActiveRoomObjectsScope = ClearRoomObjectSelectionsScope.All,
                Payload = new ClearActiveRoomObjectsPayload(ClearRoomObjectSelectionsScope.All)
            };
            var room = new Room { Name = "Room", AvailableActions = [action] };
            var area = new Area { Name = "Area", Rooms = [room] };
            var country = new Country { Name = "Country", Areas = [area] };
            var planet = new Planet { Name = "Planet", Countries = [country] };
            var project = new ProjectModel { Name = "ClearActiveScope", Planets = [planet] };
            var projectFilePath = Path.Combine(tempRoot, "ClearActiveScope.sbe.json");

            service.SaveProjectModel(projectFilePath, project);

            var roomFilePath = Path.Combine(BuildRoomsFolderPath(projectFilePath), $"{room.Id:N}.room.json");
            var roomNode = JsonNode.Parse(File.ReadAllText(roomFilePath, Encoding.UTF8))!.AsObject();
            var actionNode = roomNode["availableGameActions"]!.AsArray().OfType<JsonObject>().Single();
            Assert.Equal("All", actionNode["payload"]!["clearScope"]!.GetValue<string>());

            actionNode["payload"]!["clearScope"] = "Both";
            File.WriteAllText(roomFilePath, roomNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);

            var loaded = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectFilePath));
            var loadedAction = Assert.Single(loaded.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().AvailableActions);
            Assert.Equal(ClearRoomObjectSelectionsScope.All, loadedAction.ClearActiveRoomObjectsScope);

            service.ExportCleanProjectV1(projectFilePath, loaded);
            var runtimeRoomPath = Path.Combine(tempRoot, "GameRuntimeJson", "Room", room.Id.ToString("D").ToUpperInvariant() + ".runtime.json");
            using var runtimeRoomDoc = JsonDocument.Parse(File.ReadAllText(runtimeRoomPath, Encoding.UTF8));
            var runtimeAction = runtimeRoomDoc.RootElement.GetProperty("availableGameActions").EnumerateArray().Single();
            Assert.Equal("All", runtimeAction.GetProperty("payload").GetProperty("clearScope").GetString());
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void SaveAndLoadProjectModel_UsesPayloadTypeDiscriminator_ForEchoOpenCloseUnlockLockSetFlagCheckGamePropertySetGamePropertySetActiveClearActiveNavigateAndNavigateAdjacentMovePutRemoveContainerInvokeProcedureMaterializeStartTimerCancelTimerSynonymAndLinkedActions()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var targetAction = new CommandAction
            {
                Name = "Target",
                ActionType = CommandActionType.EchoMessage,
                Payload = new EchoPayload()
            };
            targetAction.EchoMessage = "target";

            var synonymTargetId = Guid.NewGuid();
            var setFlagAction = new CommandAction
            {
                Name = "SetFlag",
                ActionType = CommandActionType.SetFlag,
                FlagName = "questStarted",
                FlagValue = true,
                Payload = new SetFlagPayload("questStarted", true)
            };

            var openAction = new CommandAction
            {
                Name = "Open",
                ActionType = CommandActionType.OpenObject,
                Payload = new EchoPayload()
            };
            openAction.EchoMessage = "opened";

            var closeAction = new CommandAction
            {
                Name = "Close",
                ActionType = CommandActionType.CloseObject,
                Payload = new EchoPayload()
            };
            closeAction.EchoMessage = "closed";

            var unlockAction = new CommandAction
            {
                Name = "Unlock",
                ActionType = CommandActionType.UnlockObject,
                Payload = new EchoPayload()
            };
            unlockAction.EchoMessage = "unlocked";

            var lockAction = new CommandAction
            {
                Name = "Lock",
                ActionType = CommandActionType.LockObject,
                Payload = new EchoPayload()
            };
            lockAction.EchoMessage = "locked";

            var checkGamePropertyAction = new CommandAction
            {
                Name = "CheckGameProperty",
                ActionType = CommandActionType.CheckGameProperty,
                FlagName = "hasKey",
                FlagValue = true,
                Payload = new CheckGamePropertyPayload("hasKey", true)
            };

            var setGamePropertyAction = new CommandAction
            {
                Name = "SetGameProperty",
                ActionType = CommandActionType.SetGameProperty,
                GamePropertyName = "playerTitle",
                GamePropertyValue = "Ranger",
                Payload = new SetGamePropertyPayload("playerTitle", "Ranger")
            };

            var setActiveAction = new CommandAction
            {
                Name = "SetActive",
                ActionType = CommandActionType.SetActiveRoomObject,
                SelectionCueEffectKey = "selection-outline-blue",
                Payload = new SetActiveRoomObjectPayload("selection-outline-blue")
            };

            var clearActiveAction = new CommandAction
            {
                Name = "ClearActive",
                ActionType = CommandActionType.ClearActiveRoomObjects,
                ClearActiveRoomObjectsScope = ClearRoomObjectSelectionsScope.SecondaryOnly,
                Payload = new ClearActiveRoomObjectsPayload(ClearRoomObjectSelectionsScope.SecondaryOnly)
            };

            var putInContainerAction = new CommandAction
            {
                Name = "PutInContainer",
                ActionType = CommandActionType.PutObjectInContainer,
                TargetContainerId = "bag-1",
                Payload = new ContainerTransferPayload("bag-1")
            };

            var removeFromContainerAction = new CommandAction
            {
                Name = "RemoveFromContainer",
                ActionType = CommandActionType.RemoveObjectFromContainer,
                TargetContainerId = "bag-1",
                Payload = new ContainerTransferPayload("bag-1")
            };

            var navigateAction = new CommandAction
            {
                Name = "Navigate",
                ActionType = CommandActionType.NavigateDirection,
                DirectionQualifierText = "N",
                Payload = new NavigatePayload()
            };

            var navigateAdjacentAction = new CommandAction
            {
                Name = "NavigateAdjacent",
                ActionType = CommandActionType.NavigateToAdjacent,
                Payload = new NavigatePayload()
            };

            var moveAction = new CommandAction
            {
                Name = "Move",
                ActionType = CommandActionType.MoveRoomObjectOnGrid,
                DirectionQualifierText = "E",
                MoveDistanceInCells = 2,
                MoveAllowPartialMove = true,
                MoveAllowJumpOver = true,
                MoveMovementEffectKey = "movement.speed.fast",
                MoveTravelVisualizationMode = MovementTravelVisualizationMode.Direct,
                Payload = new MoveRoomObjectOnGridPayload(
                    directionToken: "E",
                    distanceInCells: 2,
                    allowPartialMove: true,
                    allowJumpOver: true,
                    movementEffectKey: "movement.speed.fast",
                    travelVisualizationMode: MovementTravelVisualizationMode.Direct)
            };

            var rotateAction = new CommandAction
            {
                Name = "Rotate",
                ActionType = CommandActionType.RotateRoomObjectOnGrid,
                RotateMode = RoomObjectRotationMode.Face,
                RotateFacingDirectionToken = "SE",
                RotateMovementEffectKey = "movement.speed.fast",
                Payload = new RotateRoomObjectOnGridPayload(
                    mode: RoomObjectRotationMode.Face,
                    turnDegrees: null,
                    facingDirectionToken: "SE",
                    movementEffectKey: "movement.speed.fast")
            };

            var stackAction = new CommandAction
            {
                Name = "Stack",
                ActionType = CommandActionType.StackRoomObjectOnAnother,
                StackMovementEffectKey = "movement.speed.slow",
                Payload = new StackRoomObjectOnAnotherPayload("movement.speed.slow")
            };

            var compositeTargetObjectId = Guid.NewGuid();
            var compositeRecipeId = Guid.NewGuid();
            var compositePartA = Guid.NewGuid();
            var compositePartB = Guid.NewGuid();
            var buildCompositeByTargetAction = new CommandAction
            {
                Name = "BuildByTarget",
                ActionType = CommandActionType.BuildCompositeByTarget,
                Payload = new CompositeByTargetPayload(
                    CompositeTargetObjectId: compositeTargetObjectId,
                    CompositeRecipeId: compositeRecipeId,
                    CompositeRequiredPartObjectIds: new List<Guid> { compositePartA },
                    CompositeStrictPartCountEnforcement: true,
                    CompositeMinimumRequiredPartCount: 1,
                    CompositePartConsumptionMode: "ContainedInComposite")
            };

            var buildCompositeByPartsAction = new CommandAction
            {
                Name = "BuildByParts",
                ActionType = CommandActionType.BuildCompositeByParts,
                Payload = new CompositeByPartsPayload(
                    CompositeTargetObjectId: compositeTargetObjectId,
                    CompositeRecipeId: compositeRecipeId,
                    CompositeRequiredPartObjectIds: new List<Guid> { compositePartA, compositePartB },
                    CompositeStrictPartCountEnforcement: true,
                    CompositeMinimumRequiredPartCount: 2,
                    CompositeMatchMode: "AllRequired",
                    CompositeAmbiguityPolicy: "FailWithHint",
                    CompositePartConsumptionMode: "ContainedInComposite",
                    CompositeResolvedTargetOutputTemplate: string.Empty)
            };

            var breakCompositeAction = new CommandAction
            {
                Name = "BreakComposite",
                ActionType = CommandActionType.BreakCompositeItem,
                Payload = new BreakCompositePayload(
                    CompositeTargetObjectId: compositeTargetObjectId,
                    CompositeRecipeId: null,
                    CompositeRequiredPartObjectIds: new List<Guid>(),
                    CompositeStrictPartCountEnforcement: null,
                    CompositeMinimumRequiredPartCount: null,
                    CompositePartConsumptionMode: "ContainedInComposite")
            };

            var materializeSourceObjectId = Guid.NewGuid();
            var materializeAction = new CommandAction
            {
                Name = "Materialize",
                ActionType = CommandActionType.MaterializeObjectCopy,
                MaterializeSourceObjectId = materializeSourceObjectId,
                Payload = new MaterializeObjectCopyPayload(materializeSourceObjectId)
            };

            var procedureId = Guid.NewGuid();
            var invokeProcedureAction = new CommandAction
            {
                Name = "InvokeProcedure",
                ActionType = CommandActionType.InvokeProcedure,
                ProcedureId = procedureId,
                Payload = new InvokeProcedurePayload(procedureId)
            };

            var startTimerAction = new CommandAction
            {
                Name = "StartTimer",
                ActionType = CommandActionType.StartTimer,
                Payload = new StartTimerPayload("door-close", TimerOwnerType.Room)
            };

            var cancelTimerOwnerId = Guid.NewGuid();
            var cancelTimerAction = new CommandAction
            {
                Name = "CancelTimer",
                ActionType = CommandActionType.CancelTimer,
                Payload = new CancelTimerPayload("door-close", TimerOwnerType.Room, cancelTimerOwnerId)
            };

            var synonymAction = new CommandAction
            {
                Name = "Synonym",
                ActionType = CommandActionType.Synonym,
                SynonymTargetActionId = Guid.NewGuid(),
                Payload = new SynonymPayload(synonymTargetId)
            };

            var linkedDefinition = new LinkedActionFlowDefinition
            {
                EntryNodeId = 1,
                Nodes =
                {
                    new LinkedActionFlowNode
                    {
                        NodeId = 1,
                        ActionId = targetAction.Id
                    }
                }
            };

            var linkedFlowAction = new CommandAction
            {
                Name = "LinkedFlow",
                ActionType = CommandActionType.LinkedActions,
                LinkedFlowDefinition = linkedDefinition
            };

            var room = new Room
            {
                Name = "Room A",
                AvailableActions = [targetAction, openAction, closeAction, unlockAction, lockAction, setFlagAction, checkGamePropertyAction, setGamePropertyAction, setActiveAction, clearActiveAction, navigateAction, navigateAdjacentAction, moveAction, rotateAction, stackAction, buildCompositeByTargetAction, buildCompositeByPartsAction, breakCompositeAction, putInContainerAction, removeFromContainerAction, invokeProcedureAction, materializeAction, startTimerAction, cancelTimerAction, synonymAction, linkedFlowAction]
            };

            var area = new Area { Name = "Area A", Rooms = [room] };
            var country = new Country { Name = "Country A", Areas = [area] };
            var planet = new Planet { Name = "Planet A", Countries = [country] };
            var project = new ProjectModel
            {
                Name = "PayloadTypeDiscriminator",
                Planets = [planet],
                StartingPlanetName = planet.Name
            };

            var projectFilePath = Path.Combine(tempRoot, "PayloadTypeDiscriminator.sbe.json");
            service.SaveProjectModel(projectFilePath, project);

            var roomFilePath = Path.Combine(BuildRoomsFolderPath(projectFilePath), $"{room.Id:N}.room.json");
            using var roomDoc = JsonDocument.Parse(File.ReadAllText(roomFilePath, Encoding.UTF8));
            var actions = roomDoc.RootElement.GetProperty("availableGameActions").EnumerateArray().ToList();

            var synonymJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Synonym", StringComparison.Ordinal));
            var linkedJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "LinkedFlow", StringComparison.Ordinal));
            var echoJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Target", StringComparison.Ordinal));
            var openJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Open", StringComparison.Ordinal));
            var closeJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Close", StringComparison.Ordinal));
            var unlockJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Unlock", StringComparison.Ordinal));
            var lockJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Lock", StringComparison.Ordinal));
            var setFlagJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "SetFlag", StringComparison.Ordinal));
            var checkJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "CheckGameProperty", StringComparison.Ordinal));
            var setGamePropertyJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "SetGameProperty", StringComparison.Ordinal));
            var setActiveJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "SetActive", StringComparison.Ordinal));
            var clearActiveJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "ClearActive", StringComparison.Ordinal));
            var navigateJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Navigate", StringComparison.Ordinal));
            var navigateAdjacentJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "NavigateAdjacent", StringComparison.Ordinal));
            var moveJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Move", StringComparison.Ordinal));
            var rotateJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Rotate", StringComparison.Ordinal));
            var stackJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Stack", StringComparison.Ordinal));
            var buildByTargetJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "BuildByTarget", StringComparison.Ordinal));
            var buildByPartsJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "BuildByParts", StringComparison.Ordinal));
            var breakCompositeJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "BreakComposite", StringComparison.Ordinal));
            var putInContainerJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "PutInContainer", StringComparison.Ordinal));
            var removeFromContainerJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "RemoveFromContainer", StringComparison.Ordinal));
            var invokeProcedureJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "InvokeProcedure", StringComparison.Ordinal));
            var materializeJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "Materialize", StringComparison.Ordinal));
            var startTimerJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "StartTimer", StringComparison.Ordinal));
            var cancelTimerJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "CancelTimer", StringComparison.Ordinal));

            Assert.Equal("echoMessage", echoJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("openObject", openJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("closeObject", closeJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("unlockObject", unlockJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("lockObject", lockJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("setFlag", setFlagJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("checkGameProperty", checkJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("setGameProperty", setGamePropertyJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("setActiveRoomObject", setActiveJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("clearActiveRoomObjects", clearActiveJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("navigateDirection", navigateJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("navigateToAdjacent", navigateAdjacentJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("moveRoomObjectOnGrid", moveJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("rotateRoomObjectOnGrid", rotateJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("stackRoomObjectOnAnother", stackJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("buildCompositeByTarget", buildByTargetJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("buildCompositeByParts", buildByPartsJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("breakCompositeItem", breakCompositeJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("putObjectInContainer", putInContainerJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("removeObjectFromContainer", removeFromContainerJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("invokeProcedure", invokeProcedureJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("materializeObjectCopy", materializeJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("startTimer", startTimerJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("cancelTimer", cancelTimerJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("synonym", synonymJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.Equal("linkedFlow", linkedJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.False(linkedJson.TryGetProperty("linkedActions", out _));

            var roomNode = JsonNode.Parse(File.ReadAllText(roomFilePath, Encoding.UTF8))!.AsObject();
            var actionArray = roomNode["availableGameActions"]!.AsArray();
            foreach (var actionNode in actionArray.OfType<JsonObject>())
            {
                var actionName = actionNode["name"]?.GetValue<string>();
                if (string.Equals(actionName, "Synonym", StringComparison.Ordinal))
                {
                    actionNode.Remove("synonymTargetActionId");
                }

                if (string.Equals(actionName, "SetFlag", StringComparison.Ordinal))
                {
                    actionNode.Remove("flagName");
                    actionNode.Remove("flagValue");
                }

                if (string.Equals(actionName, "CheckGameProperty", StringComparison.Ordinal))
                {
                    actionNode.Remove("flagName");
                    actionNode.Remove("flagValue");
                }

                if (string.Equals(actionName, "SetGameProperty", StringComparison.Ordinal))
                {
                    actionNode.Remove("gamePropertyName");
                    actionNode.Remove("gamePropertyValue");
                }

                if (string.Equals(actionName, "SetActive", StringComparison.Ordinal))
                {
                    actionNode.Remove("selectionCueEffectKey");
                }

                if (string.Equals(actionName, "ClearActive", StringComparison.Ordinal))
                {
                    actionNode.Remove("clearActiveSelectionScope");
                }

                if (string.Equals(actionName, "PutInContainer", StringComparison.Ordinal)
                    || string.Equals(actionName, "RemoveFromContainer", StringComparison.Ordinal))
                {
                    actionNode.Remove("targetContainerId");
                }

                if (string.Equals(actionName, "Move", StringComparison.Ordinal))
                {
                    actionNode.Remove("moveDirectionToken");
                    actionNode.Remove("moveDistanceInCells");
                    actionNode.Remove("moveAllowPartialMove");
                    actionNode.Remove("moveAllowJumpOver");
                    actionNode.Remove("moveMovementEffectKey");
                    actionNode.Remove("moveTravelVisualizationMode");
                }

                if (string.Equals(actionName, "Rotate", StringComparison.Ordinal))
                {
                    actionNode.Remove("rotateMode");
                    actionNode.Remove("rotateTurnDegrees");
                    actionNode.Remove("rotateFacingDirectionToken");
                    actionNode.Remove("rotateMovementEffectKey");
                }

                if (string.Equals(actionName, "Stack", StringComparison.Ordinal))
                {
                    actionNode.Remove("stackMovementEffectKey");
                }

                if (string.Equals(actionName, "BuildByTarget", StringComparison.Ordinal)
                    || string.Equals(actionName, "BuildByParts", StringComparison.Ordinal)
                    || string.Equals(actionName, "BreakComposite", StringComparison.Ordinal))
                {
                    actionNode.Remove("compositeTargetObjectId");
                    actionNode.Remove("compositeRecipeId");
                    actionNode.Remove("compositeRequiredPartObjectIds");
                    actionNode.Remove("compositeStrictPartCountEnforcement");
                    actionNode.Remove("compositeMinimumRequiredPartCount");
                    actionNode.Remove("compositeMatchMode");
                    actionNode.Remove("compositeAmbiguityPolicy");
                    actionNode.Remove("compositePartConsumptionMode");
                    actionNode.Remove("compositeResolvedTargetOutputTemplate");
                }

                if (string.Equals(actionName, "Materialize", StringComparison.Ordinal))
                {
                    actionNode.Remove("materializeSourceObjectId");
                }

                if (string.Equals(actionName, "InvokeProcedure", StringComparison.Ordinal))
                {
                    actionNode.Remove("procedureId");
                }

                if (string.Equals(actionName, "LinkedFlow", StringComparison.Ordinal))
                {
                    actionNode.Remove("linkedActions");
                }
            }

            File.WriteAllText(roomFilePath, roomNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);

            var loaded = service.TryLoadProjectModel(projectFilePath);
            var loadedRoom = Assert.Single(Assert.Single(Assert.Single(Assert.Single(loaded!.Planets).Countries).Areas).Rooms);
            var loadedSetFlag = loadedRoom.AvailableActions.Single(action => action.Name == "SetFlag");
            var loadedCheckGameProperty = loadedRoom.AvailableActions.Single(action => action.Name == "CheckGameProperty");
            var loadedSetGameProperty = loadedRoom.AvailableActions.Single(action => action.Name == "SetGameProperty");
            var loadedSetActive = loadedRoom.AvailableActions.Single(action => action.Name == "SetActive");
            var loadedClearActive = loadedRoom.AvailableActions.Single(action => action.Name == "ClearActive");
            var loadedNavigate = loadedRoom.AvailableActions.Single(action => action.Name == "Navigate");
            var loadedNavigateAdjacent = loadedRoom.AvailableActions.Single(action => action.Name == "NavigateAdjacent");
            var loadedMove = loadedRoom.AvailableActions.Single(action => action.Name == "Move");
            var loadedRotate = loadedRoom.AvailableActions.Single(action => action.Name == "Rotate");
            var loadedStack = loadedRoom.AvailableActions.Single(action => action.Name == "Stack");
            var loadedBuildByTarget = loadedRoom.AvailableActions.Single(action => action.Name == "BuildByTarget");
            var loadedBuildByParts = loadedRoom.AvailableActions.Single(action => action.Name == "BuildByParts");
            var loadedBreakComposite = loadedRoom.AvailableActions.Single(action => action.Name == "BreakComposite");
            var loadedOpen = loadedRoom.AvailableActions.Single(action => action.Name == "Open");
            var loadedClose = loadedRoom.AvailableActions.Single(action => action.Name == "Close");
            var loadedUnlock = loadedRoom.AvailableActions.Single(action => action.Name == "Unlock");
            var loadedLock = loadedRoom.AvailableActions.Single(action => action.Name == "Lock");
            var loadedPutInContainer = loadedRoom.AvailableActions.Single(action => action.Name == "PutInContainer");
            var loadedRemoveFromContainer = loadedRoom.AvailableActions.Single(action => action.Name == "RemoveFromContainer");
            var loadedInvokeProcedure = loadedRoom.AvailableActions.Single(action => action.Name == "InvokeProcedure");
            var loadedMaterialize = loadedRoom.AvailableActions.Single(action => action.Name == "Materialize");
            var loadedStartTimer = loadedRoom.AvailableActions.Single(action => action.Name == "StartTimer");
            var loadedCancelTimer = loadedRoom.AvailableActions.Single(action => action.Name == "CancelTimer");
            var loadedSynonym = loadedRoom.AvailableActions.Single(action => action.Name == "Synonym");
            var loadedLinked = loadedRoom.AvailableActions.Single(action => action.Name == "LinkedFlow");
            var loadedEcho = loadedRoom.AvailableActions.Single(action => action.Name == "Target");

            Assert.Equal("target", loadedEcho.EchoMessage);
            Assert.IsType<EchoPayload>(loadedEcho.Payload);

            // Open/Close/Unlock/Lock own an InteractionActionPayload (approach + reach settings)
            // since the interaction-reach work; unset settings load as omitted (null).
            Assert.Equal("opened", loadedOpen.EchoMessage);
            Assert.Equal(new InteractionActionPayload(CommandActionType.OpenObject), Assert.IsType<InteractionActionPayload>(loadedOpen.Payload));

            Assert.Equal("closed", loadedClose.EchoMessage);
            Assert.Equal(new InteractionActionPayload(CommandActionType.CloseObject), Assert.IsType<InteractionActionPayload>(loadedClose.Payload));

            Assert.Equal("unlocked", loadedUnlock.EchoMessage);
            Assert.Equal(new InteractionActionPayload(CommandActionType.UnlockObject), Assert.IsType<InteractionActionPayload>(loadedUnlock.Payload));

            Assert.Equal("locked", loadedLock.EchoMessage);
            Assert.Equal(new InteractionActionPayload(CommandActionType.LockObject), Assert.IsType<InteractionActionPayload>(loadedLock.Payload));

            Assert.Equal("questStarted", loadedSetFlag.FlagName);
            Assert.True(loadedSetFlag.FlagValue);
            Assert.IsType<SetFlagPayload>(loadedSetFlag.Payload);

            Assert.Equal("hasKey", loadedCheckGameProperty.FlagName);
            Assert.True(loadedCheckGameProperty.FlagValue);
            Assert.IsType<CheckGamePropertyPayload>(loadedCheckGameProperty.Payload);

            Assert.Equal("playerTitle", loadedSetGameProperty.GamePropertyName);
            Assert.Equal("Ranger", loadedSetGameProperty.GamePropertyValue);
            Assert.IsType<SetGamePropertyPayload>(loadedSetGameProperty.Payload);

            Assert.Equal("selection-outline-blue", loadedSetActive.SelectionCueEffectKey);
            Assert.IsType<SetActiveRoomObjectPayload>(loadedSetActive.Payload);

            Assert.Equal(ClearRoomObjectSelectionsScope.SecondaryOnly, loadedClearActive.ClearActiveRoomObjectsScope);
            Assert.IsType<ClearActiveRoomObjectsPayload>(loadedClearActive.Payload);

            Assert.IsType<NavigatePayload>(loadedNavigate.Payload);
            Assert.IsType<NavigatePayload>(loadedNavigateAdjacent.Payload);

            var loadedMovePayload = ActionPayloadAccessors.GetMoveRoomObjectOnGridPayload(loadedMove);
            Assert.IsType<MoveRoomObjectOnGridPayload>(loadedMove.Payload);
            Assert.Equal("east", loadedMovePayload.DirectionToken);
            Assert.Equal(2, loadedMovePayload.DistanceInCells);
            Assert.True(loadedMovePayload.AllowPartialMove);
            Assert.True(loadedMovePayload.AllowJumpOver);
            Assert.Equal("movement.speed.fast", loadedMovePayload.MovementEffectKey);
            Assert.Equal(MovementTravelVisualizationMode.Direct, loadedMovePayload.TravelVisualizationMode);

            var loadedRotatePayload = ActionPayloadAccessors.GetRotateRoomObjectOnGridPayload(loadedRotate);
            Assert.IsType<RotateRoomObjectOnGridPayload>(loadedRotate.Payload);
            Assert.Equal(RoomObjectRotationMode.Face, loadedRotatePayload.Mode);
            Assert.Equal("SE", loadedRotatePayload.FacingDirectionToken);
            Assert.Equal("movement.speed.fast", loadedRotatePayload.MovementEffectKey);

            var loadedStackPayload = ActionPayloadAccessors.GetStackRoomObjectOnAnotherPayload(loadedStack);
            Assert.IsType<StackRoomObjectOnAnotherPayload>(loadedStack.Payload);
            Assert.Equal("movement.speed.slow", loadedStackPayload.MovementEffectKey);

            var loadedBuildByTargetPayload = ActionPayloadAccessors.GetCompositeByTargetPayload(loadedBuildByTarget);
            Assert.IsType<CompositeByTargetPayload>(loadedBuildByTarget.Payload);
            Assert.Equal(compositeTargetObjectId, loadedBuildByTargetPayload.CompositeTargetObjectId);
            Assert.Equal(compositeRecipeId, loadedBuildByTargetPayload.CompositeRecipeId);
            Assert.Equal(new[] { compositePartA }, loadedBuildByTargetPayload.CompositeRequiredPartObjectIds);
            Assert.True(loadedBuildByTargetPayload.CompositeStrictPartCountEnforcement.GetValueOrDefault());
            Assert.Equal(1, loadedBuildByTargetPayload.CompositeMinimumRequiredPartCount.GetValueOrDefault());
            Assert.Equal("ContainedInComposite", loadedBuildByTargetPayload.CompositePartConsumptionMode);

            var loadedBuildByPartsPayload = ActionPayloadAccessors.GetCompositeByPartsPayload(loadedBuildByParts);
            Assert.IsType<CompositeByPartsPayload>(loadedBuildByParts.Payload);
            Assert.Equal(compositeTargetObjectId, loadedBuildByPartsPayload.CompositeTargetObjectId);
            Assert.Equal(compositeRecipeId, loadedBuildByPartsPayload.CompositeRecipeId);
            Assert.Equal(new[] { compositePartA, compositePartB }, loadedBuildByPartsPayload.CompositeRequiredPartObjectIds);
            Assert.True(loadedBuildByPartsPayload.CompositeStrictPartCountEnforcement.GetValueOrDefault());
            Assert.Equal(2, loadedBuildByPartsPayload.CompositeMinimumRequiredPartCount.GetValueOrDefault());
            Assert.Equal("AllRequired", loadedBuildByPartsPayload.CompositeMatchMode);
            Assert.Equal("FailWithHint", loadedBuildByPartsPayload.CompositeAmbiguityPolicy);
            Assert.Equal("ContainedInComposite", loadedBuildByPartsPayload.CompositePartConsumptionMode);
            Assert.Equal(string.Empty, loadedBuildByPartsPayload.CompositeResolvedTargetOutputTemplate);

            var loadedBreakPayload = ActionPayloadAccessors.GetBreakCompositePayload(loadedBreakComposite);
            Assert.IsType<BreakCompositePayload>(loadedBreakComposite.Payload);
            Assert.Equal(compositeTargetObjectId, loadedBreakPayload.CompositeTargetObjectId);
            Assert.Equal("ContainedInComposite", loadedBreakPayload.CompositePartConsumptionMode);
            Assert.Null(loadedBreakPayload.CompositeRecipeId);
            Assert.Empty(loadedBreakPayload.CompositeRequiredPartObjectIds);
            Assert.Null(loadedBreakPayload.CompositeStrictPartCountEnforcement);
            Assert.Null(loadedBreakPayload.CompositeMinimumRequiredPartCount);

            Assert.Equal("bag-1", loadedPutInContainer.TargetContainerId);
            Assert.IsType<ContainerTransferPayload>(loadedPutInContainer.Payload);

            Assert.Equal("bag-1", loadedRemoveFromContainer.TargetContainerId);
            Assert.IsType<ContainerTransferPayload>(loadedRemoveFromContainer.Payload);

            Assert.Equal(procedureId, loadedInvokeProcedure.ProcedureId);
            Assert.IsType<InvokeProcedurePayload>(loadedInvokeProcedure.Payload);

            Assert.Equal(materializeSourceObjectId, loadedMaterialize.MaterializeSourceObjectId);
            Assert.IsType<MaterializeObjectCopyPayload>(loadedMaterialize.Payload);

            var loadedStartTimerPayload = Assert.IsType<StartTimerPayload>(loadedStartTimer.Payload);
            Assert.Equal("door-close", loadedStartTimerPayload.TimerKey);
            Assert.Equal(TimerOwnerType.Room, loadedStartTimerPayload.OwnerScopeKindOverride);

            var loadedCancelTimerPayload = Assert.IsType<CancelTimerPayload>(loadedCancelTimer.Payload);
            Assert.Equal("door-close", loadedCancelTimerPayload.TimerKey);
            Assert.Equal(TimerOwnerType.Room, loadedCancelTimerPayload.ScopeQualifierKind);
            Assert.Equal(cancelTimerOwnerId, loadedCancelTimerPayload.ScopeQualifierId);

            Assert.Equal(synonymTargetId, loadedSynonym.SynonymTargetActionId);
            Assert.IsType<SynonymPayload>(loadedSynonym.Payload);

            var linkedPayload = Assert.IsType<LinkedFlowPayload>(loadedLinked.Payload);
            var linkedAction = Assert.Single(loadedLinked.GetLinkedActions());
            Assert.Equal(targetAction.Id, linkedAction.ActionId);
            Assert.Equal(LinkedActionRunWhen.Always, linkedAction.RunWhen);
            var loadedEntry = Assert.Single(linkedPayload.Definition.Nodes);
            Assert.Equal(1, linkedPayload.Definition.EntryNodeId);
            Assert.Equal(targetAction.Id, loadedEntry.ActionId);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void TryLoadProjectModel_WhenPayloadTypeIsUnknown_ThrowsInvalidOperationExceptionWithRoomPath()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var action = new CommandAction
            {
                Name = "Synonym",
                ActionType = CommandActionType.Synonym,
                Payload = new SynonymPayload(Guid.NewGuid())
            };

            var room = new Room
            {
                Name = "Room A",
                AvailableActions = [action]
            };

            var area = new Area { Name = "Area A", Rooms = [room] };
            var country = new Country { Name = "Country A", Areas = [area] };
            var planet = new Planet { Name = "Planet A", Countries = [country] };
            var project = new ProjectModel
            {
                Name = "PayloadTypeUnknown",
                Planets = [planet],
                StartingPlanetName = planet.Name
            };

            var projectFilePath = Path.Combine(tempRoot, "PayloadTypeUnknown.sbe.json");
            service.SaveProjectModel(projectFilePath, project);

            var roomFilePath = Path.Combine(BuildRoomsFolderPath(projectFilePath), $"{room.Id:N}.room.json");
            var roomNode = JsonNode.Parse(File.ReadAllText(roomFilePath, Encoding.UTF8))!.AsObject();
            var actionNode = roomNode["availableGameActions"]!.AsArray().OfType<JsonObject>().Single();
            actionNode["payload"]!["$payloadType"] = "unknownType";
            File.WriteAllText(roomFilePath, roomNode.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);

            var ex = Assert.Throws<InvalidOperationException>(() => service.TryLoadProjectModel(projectFilePath));
            Assert.Contains(roomFilePath, ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void SaveAndLoadProjectModel_DoesNotPersistConditionalLinkedActions_OnNonLinkedActionTypes()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var followUp = new CommandAction
            {
                Name = "FollowUp",
                ActionType = CommandActionType.EchoMessage,
                Payload = new EchoPayload()
            };
            ActionPayloadAccessors.SetEchoMessage(followUp, "follow up");

            var first = new CommandAction
            {
                Name = "First",
                ActionType = CommandActionType.OpenObject,
                Payload = new EchoPayload()
            };
            ActionPayloadAccessors.SetEchoMessage(first, "opened");

            var room = new Room
            {
                Name = "Room A",
                AvailableActions = [first, followUp]
            };

            var area = new Area { Name = "Area A", Rooms = [room] };
            var country = new Country { Name = "Country A", Areas = [area] };
            var planet = new Planet { Name = "Planet A", Countries = [country] };
            var project = new ProjectModel
            {
                Name = "NonLinkedConditionalFlow",
                Planets = [planet],
                StartingPlanetName = planet.Name
            };

            var projectFilePath = Path.Combine(tempRoot, "NonLinkedConditionalFlow.sbe.json");
            service.SaveProjectModel(projectFilePath, project);

            var roomFilePath = Path.Combine(BuildRoomsFolderPath(projectFilePath), $"{room.Id:N}.room.json");
            using var roomDoc = JsonDocument.Parse(File.ReadAllText(roomFilePath, Encoding.UTF8));
            var actions = roomDoc.RootElement.GetProperty("availableGameActions").EnumerateArray().ToList();
            var firstJson = actions.Single(action => string.Equals(action.GetProperty("name").GetString(), "First", StringComparison.Ordinal));

            Assert.Equal("openObject", firstJson.GetProperty("payload").GetProperty("$payloadType").GetString());
            Assert.False(firstJson.TryGetProperty("linkedActions", out _));

            var loaded = service.TryLoadProjectModel(projectFilePath);
            var loadedRoom = Assert.Single(Assert.Single(Assert.Single(Assert.Single(loaded!.Planets).Countries).Areas).Rooms);
            var loadedFirst = loadedRoom.AvailableActions.Single(action => action.Name == "First");

            Assert.Empty(loadedFirst.GetLinkedActions());
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    [Fact]
    public void SaveAndLoadProjectModel_PreservesConditionalSecondStep_ForLinkedFlowGraph()
    {
        var service = new JsonExportService();
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var second = new CommandAction
            {
                Name = "Second",
                ActionType = CommandActionType.EchoMessage,
                Payload = new EchoPayload()
            };
            ActionPayloadAccessors.SetEchoMessage(second, "second");

            var first = new CommandAction
            {
                Name = "First",
                ActionType = CommandActionType.OpenObject,
                Payload = new EchoPayload(),
            };
            ActionPayloadAccessors.SetEchoMessage(first, "first");

            var flowRoot = new CommandAction
            {
                Name = "Root",
                ActionType = CommandActionType.LinkedActions,
                LinkedFlowDefinition = new LinkedActionFlowDefinition
                {
                    EntryNodeId = 1,
                    Nodes =
                    {
                        new LinkedActionFlowNode
                        {
                            NodeId = 1,
                            ActionId = first.Id,
                            Links =
                            [
                                new LinkedActionFlowLink
                                {
                                    TargetNodeId = 2,
                                    RunWhen = LinkedActionRunWhen.OnFailure,
                                    Order = 0
                                }
                            ]
                        },
                        new LinkedActionFlowNode { NodeId = 2, ActionId = second.Id }
                    }
                }
            };

            var room = new Room
            {
                Name = "Room A",
                AvailableActions = [flowRoot, first, second]
            };

            var area = new Area { Name = "Area A", Rooms = [room] };
            var country = new Country { Name = "Country A", Areas = [area] };
            var planet = new Planet { Name = "Planet A", Countries = [country] };
            var project = new ProjectModel
            {
                Name = "LinkedFlowConditionalGraph",
                Planets = [planet],
                StartingPlanetName = planet.Name
            };

            var projectFilePath = Path.Combine(tempRoot, "LinkedFlowConditionalGraph.sbe.json");
            service.SaveProjectModel(projectFilePath, project);

            var loaded = service.TryLoadProjectModel(projectFilePath);
            var loadedRoom = Assert.Single(Assert.Single(Assert.Single(Assert.Single(loaded!.Planets).Countries).Areas).Rooms);

            var loadedRoot = loadedRoom.AvailableActions.Single(action => action.Name == "Root");
            var loadedFirst = loadedRoom.AvailableActions.Single(action => action.Name == "First");
            var loadedSecond = loadedRoom.AvailableActions.Single(action => action.Name == "Second");

            var rootLink = Assert.Single(loadedRoot.GetLinkedActions());
            Assert.Equal(loadedFirst.Id, rootLink.ActionId);
            Assert.Equal(LinkedActionRunWhen.Always, rootLink.RunWhen);

            var rootFlow = loadedRoot.LinkedFlowDefinition;
            var firstStep = Assert.Single(rootFlow.Nodes, node => node.ActionId == loadedFirst.Id);
            var secondStepLink = Assert.Single(firstStep.Links);
            Assert.Equal(2, secondStepLink.TargetNodeId);
            Assert.Equal(LinkedActionRunWhen.OnFailure, secondStepLink.RunWhen);
            Assert.Equal(loadedSecond.Id, Assert.Single(rootFlow.Nodes, node => node.NodeId == secondStepLink.TargetNodeId).ActionId);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }

    private static string BuildRoomsFolderPath(string projectFilePath)
    {
        var folder = Path.GetDirectoryName(projectFilePath) ?? string.Empty;
        return Path.Combine(folder, "Room");
    }
}
