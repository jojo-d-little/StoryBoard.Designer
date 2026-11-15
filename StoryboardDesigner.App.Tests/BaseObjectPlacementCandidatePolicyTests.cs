using System.Text.Json;
using System.Text.Json.Nodes;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.ViewModels;

namespace StoryboardDesigner.App.Tests;

public sealed class BaseObjectPlacementCandidatePolicyTests
{
    [Fact]
    public void AddInstanceFromBaseObject_PreservesRootPlacementAndKeepsChildrenOnBaseObject()
    {
        var root = new GameObject
        {
            Name = "Base Elevator",
            IsQuantifiable = true,
            PositionX = 640,
            PositionY = 120,
            ContainedObjects =
            [
                new GameObject
                {
                    Name = "Left Door",
                    PositionX = 668,
                    PositionY = 155,
                    IsPartOfParent = true,
                    HideContainedObjects = false,
                    Placement = new StructuralPartPlacement
                    {
                        Mode = StructuralPartPlacementKind.ParentRelative,
                        ParentRelativeOffsetX = 28,
                        ParentRelativeOffsetY = 35
                    },
                    InheritParentCueCategories = ["Movement", "Scale", "Shake"],
                    ContainedObjects = [new GameObject { Name = "Door Handle", PositionX = 680, PositionY = 160 }]
                },
                new GameObject { Name = "Right Door", PositionX = 599, PositionY = 85 }
            ]
        };
        var room = new Room { Name = "Destination", GameObjects = [] };
        var area = new Area { Name = "Area", BaseObjects = [root], Rooms = [room] };
        var country = new Country { Name = "Country", Areas = [area] };
        var planet = new Planet { Name = "Planet", Countries = [country] };
        var project = new ProjectModel { Name = "BaseObjectPlacement", Planets = [planet] };
        ScopeHierarchy.AttachParents(project);

        var treeContext = new TreeContextInteractionServiceStub
        {
            QuantifiablePlacementSelectionHandler = candidates => new QuantifiableObjectPlacementSelection(
                Assert.Single(candidates, candidate => candidate.SourceObject == root).SourceObject,
                1)
        };
        var viewModel = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());
        var roomNode = BuildRoomNode(project, room);

        Assert.True(viewModel.ExecuteTreeContextAction("add-existing-quantifiable-object", roomNode));

        var placed = Assert.Single(room.GameObjects);
        Assert.Equal(0, placed.PositionX);
        Assert.Equal(0, placed.PositionY);
        Assert.NotEqual(root.ObjectId, placed.ObjectId);
        Assert.Equal(root.ObjectId, placed.LinkedBaseObjectId);
        Assert.Empty(placed.ContainedObjects);
        Assert.Equal(new[] { "Left Door", "Right Door" }, root.ContainedObjects.Select(static child => child.Name));
        Assert.Single(root.ContainedObjects[0].ContainedObjects);

        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var objectImagePath = Path.Combine(tempRoot, "inherited-child.png");
            File.WriteAllBytes(objectImagePath, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9f2NEAAAAASUVORK5CYII="));
            root.HideContainedObjects = false;
            foreach (var baseChild in EnumerateObjectTree(root.ContainedObjects))
            {
                baseChild.IncludeInPreview = true;
                baseChild.ImageVariants =
                [
                    new ObjectImageVariant
                    {
                        VariantName = "default",
                        FullImagePath = objectImagePath,
                        IsDefault = true
                    }
                ];
            }

            var projectPath = Path.Combine(tempRoot, "BaseObjectPlacement.sbe.json");
            var export = new JsonExportService();
            export.SaveProjectModel(projectPath, project);
            var reopened = Assert.IsType<ProjectModel>(export.TryLoadProjectModel(projectPath));
            var reopenedArea = reopened.Planets.Single().Countries.Single().Areas.Single();
            var reopenedRoom = Assert.Single(reopenedArea.Rooms);
            var reopenedPlacement = Assert.Single(reopenedRoom.GameObjects);
            Assert.Empty(reopenedPlacement.ContainedObjects);
            var reopenedBase = Assert.Single(reopened.Planets.Single().Countries.Single().Areas.Single().BaseObjects);
            Assert.Equal(2, reopenedBase.ContainedObjects.Count);
            Assert.True(reopenedBase.ContainedObjects[0].IsPartOfParent);
            Assert.Equal(StructuralPartPlacementKind.ParentRelative, reopenedBase.ContainedObjects[0].Placement.Mode);
            Assert.Equal(new[] { "Movement", "Scale", "Shake" }, reopenedBase.ContainedObjects[0].InheritParentCueCategories);
            Assert.Equal(placed.PositionX, reopenedPlacement.PositionX);
            Assert.Equal(placed.PositionY, reopenedPlacement.PositionY);

            var definitions = EffectiveGamePropertyResolver.EnumerateBaseObjects(reopened)
                .ToDictionary(static gameObject => gameObject.ObjectId);
            var roomDesigner = new RoomDesignerTabViewModel(
                reopenedRoom,
                800,
                600,
                definitionResolver: id => definitions.GetValueOrDefault(id));
            try
            {
                Assert.Empty(reopenedPlacement.ContainedObjects);
                Assert.Equal(
                    new[] { "Door Handle", "Left Door", "Right Door" },
                    roomDesigner.RenderableRoomChildObjects.Select(static preview => preview.DisplayName).OrderBy(static name => name).ToArray());
                Assert.All(roomDesigner.RenderableRoomChildObjects, static preview => Assert.NotNull(preview.ThumbnailSource));
                Assert.All(roomDesigner.RenderableRoomChildObjects, static preview => Assert.True(preview.IsDefinitionPreview));
                Assert.Equal(3, roomDesigner.RoomChildObjects.Count(preview => preview.IsDefinitionPreview));
                Assert.Single(roomDesigner.RoomRenderOrderItems);
            }
            finally
            {
                roomDesigner.Dispose();
            }

            export.ExportCleanProjectV1(projectPath, reopened);
            using var runtime = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                tempRoot,
                "GameRuntimeJson",
                "GameObject",
                placed.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            Assert.Equal("0", RuntimeDefault(runtime.RootElement, "positionX"));
            Assert.Equal("0", RuntimeDefault(runtime.RootElement, "positionY"));
            Assert.False(runtime.RootElement.TryGetProperty("containedObjects", out _));
            using var baseRuntime = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                tempRoot,
                "GameRuntimeJson",
                "GameObject",
                root.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            var runtimeFloor = baseRuntime.RootElement.GetProperty("containedObjects")[0];
            Assert.True(runtimeFloor.GetProperty("isPartOfParent").GetBoolean());
            Assert.Equal("ParentRelative", runtimeFloor.GetProperty("partPlacementMode").GetString());
            Assert.Equal(new[] { "Movement", "Scale", "Shake" }, runtimeFloor
                .GetProperty("inheritParentCueCategories").EnumerateArray().Select(static item => item.GetString()).ToArray());
            Assert.Equal("680", RuntimeDefault(runtimeFloor.GetProperty("containedObjects")[0], "positionX"));
            Assert.Equal("160", RuntimeDefault(runtimeFloor.GetProperty("containedObjects")[0], "positionY"));
            Assert.Equal(root.PositionX, Assert.Single(project.Planets.Single().Countries.Single().Areas.Single().BaseObjects).PositionX);
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }

        static string RuntimeDefault(JsonElement obj, string propertyName) => obj.GetProperty("gameProperties").EnumerateArray()
            .Single(property => string.Equals(property.GetProperty("name").GetString(), propertyName, StringComparison.OrdinalIgnoreCase))
            .GetProperty("defaultValue").GetString()!;

        static IEnumerable<GameObject> EnumerateObjectTree(IEnumerable<GameObject> roots)
        {
            foreach (var gameObject in roots)
            {
                yield return gameObject;
                foreach (var nested in EnumerateObjectTree(gameObject.ContainedObjects))
                {
                    yield return nested;
                }
            }
        }
    }

    [Fact]
    public void LegacyLinkedChildCopies_AreRemovedWhileBaseChildrenAndRootOverridesSurvive()
    {
        var floor = new GameObject
        {
            Name = "TheFloor",
            IsPartOfParent = true,
            Placement = new StructuralPartPlacement
            {
                Mode = StructuralPartPlacementKind.ParentRelative,
                ParentRelativeOffsetX = 14,
                ParentRelativeOffsetY = 22
            },
            InheritParentCueCategories = ["Movement", "Scale", "Shake"]
        };
        var elevator = new GameObject
        {
            Name = "Elevator",
            IsQuantifiable = true,
            ContainedObjects = [floor]
        };
        var placedFloor = new GameObject
        {
            Name = "TheFloor",
            LinkedBaseObjectId = floor.ObjectId,
            LinkActionsToBaseObject = true,
            IsPartOfParent = false,
            InheritParentCueCategories = null,
            Placement = new StructuralPartPlacement
            {
                Mode = StructuralPartPlacementKind.RoomCoordinates,
                ParentRelativeOffsetX = 7,
                ParentRelativeOffsetY = 9,
                RoomCoordinateX = 100,
                RoomCoordinateY = 200
            }
        };
        var placedElevator = new GameObject
        {
            Name = "Elevator",
            LinkedBaseObjectId = elevator.ObjectId,
            LinkActionsToBaseObject = true,
            IsQuantifiable = true,
            PositionX = 46,
            PositionY = -12,
            Variables = [new GamePropertyDefinition { Name = "placementSignal", DefaultValue = "true" }],
            ContainedObjects = [placedFloor]
        };
        var room = new Room { Name = "Foyer", GameObjects = [placedElevator] };
        var area = new Area { Name = "Area", BaseObjects = [elevator], Rooms = [room] };
        var project = new ProjectModel
        {
            Name = "LinkedStructuralPart",
            Planets = [new Planet { Name = "Planet", Countries = [new Country { Name = "Country", Areas = [area] }] }]
        };
        var tempRoot = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var projectPath = Path.Combine(tempRoot, "LinkedStructuralPart.sbe.json");
            var service = new JsonExportService();
            service.SaveProjectModel(projectPath, project);

            var authoredElevatorPath = Directory.GetFiles(tempRoot, $"{placedElevator.ObjectId:N}.object.json", SearchOption.AllDirectories).Single();
            var savedAuthoredElevator = JsonNode.Parse(File.ReadAllText(authoredElevatorPath))!.AsObject();
            Assert.True(!savedAuthoredElevator.ContainsKey("containedObjects")
                || savedAuthoredElevator["containedObjects"]!.AsArray().Count == 0);
            Assert.Equal(46, savedAuthoredElevator["positionX"]!.GetValue<double>());
            Assert.Equal(-12, savedAuthoredElevator["positionY"]!.GetValue<double>());
            Assert.Equal("true", savedAuthoredElevator["gameProperties"]!.AsArray()
                .Single(property => property!["name"]!.GetValue<string>() == "placementSignal")!["defaultValue"]!.GetValue<string>());

            var authoredBasePath = Directory.GetFiles(tempRoot, $"{elevator.ObjectId:N}.object.json", SearchOption.AllDirectories).Single();
            var savedAuthoredBase = JsonNode.Parse(File.ReadAllText(authoredBasePath))!.AsObject();
            var savedBaseFloor = savedAuthoredBase["containedObjects"]!.AsArray()[0]!.AsObject();
            Assert.True(savedBaseFloor["isPartOfParent"]!.GetValue<bool>());
            Assert.Equal("ParentRelative", savedBaseFloor["partPlacementMode"]!.GetValue<string>());
            Assert.Equal(14, savedBaseFloor["parentRelativeOffsetX"]!.GetValue<double>());
            Assert.Equal(22, savedBaseFloor["parentRelativeOffsetY"]!.GetValue<double>());
            Assert.Equal(new[] { "Movement", "Scale", "Shake" }, savedBaseFloor["inheritParentCueCategories"]!.AsArray()
                .Select(static item => item!.GetValue<string>()).ToArray());

            service.ExportCleanProjectV1(projectPath, project);
            using (var authoredRuntime = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                       tempRoot,
                       "GameRuntimeJson",
                       "GameObject",
                       placedElevator.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json"))))
            {
                Assert.False(authoredRuntime.RootElement.TryGetProperty("containedObjects", out _));
                Assert.Equal("46", authoredRuntime.RootElement.GetProperty("gameProperties").EnumerateArray()
                    .Single(property => property.GetProperty("name").GetString() == "positionX")
                    .GetProperty("defaultValue").GetString());
                Assert.Equal("-12", authoredRuntime.RootElement.GetProperty("gameProperties").EnumerateArray()
                    .Single(property => property.GetProperty("name").GetString() == "positionY")
                    .GetProperty("defaultValue").GetString());
                Assert.Equal("true", authoredRuntime.RootElement.GetProperty("gameProperties").EnumerateArray()
                    .Single(property => property.GetProperty("name").GetString() == "placementSignal")
                    .GetProperty("defaultValue").GetString());
            }

            // Reinsert a copied child in the legacy placed-object sidecar and load it.
            var legacyChild = JsonNode.Parse(savedBaseFloor.ToJsonString())!.AsObject();
            legacyChild["id"] = placedFloor.ObjectId;
            legacyChild["linkedBaseObjectId"] = floor.ObjectId;
            legacyChild["isPartOfParent"] = false;
            legacyChild["partPlacementMode"] = "RoomCoordinates";
            legacyChild["parentRelativeOffsetX"] = null;
            legacyChild["parentRelativeOffsetY"] = null;
            legacyChild.Remove("inheritParentCueCategories");
            savedAuthoredElevator["containedObjects"] = new JsonArray(legacyChild);
            File.WriteAllText(authoredElevatorPath, savedAuthoredElevator.ToJsonString());

            var loaded = Assert.IsType<ProjectModel>(service.TryLoadProjectModel(projectPath));
            var loadedPlacement = Assert.Single(loaded.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects);
            Assert.Empty(loadedPlacement.ContainedObjects);
            Assert.Equal(46, loadedPlacement.PositionX);
            Assert.Equal(-12, loadedPlacement.PositionY);
            Assert.Contains(loadedPlacement.Variables, variable => variable.Name == "placementSignal" && variable.DefaultValue == "true");
            var loadedBase = Assert.Single(loaded.Planets.Single().Countries.Single().Areas.Single().BaseObjects);
            var loadedFloor = Assert.Single(loadedBase.ContainedObjects);
            Assert.True(loadedFloor.IsPartOfParent);
            Assert.Equal(StructuralPartPlacementKind.ParentRelative, loadedFloor.Placement.Mode);
            Assert.Equal(new[] { "Movement", "Scale", "Shake" }, loadedFloor.InheritParentCueCategories);
            Assert.Equal(14, loadedFloor.Placement.ParentRelativeOffsetX);
            Assert.Equal(22, loadedFloor.Placement.ParentRelativeOffsetY);

            service.SaveProjectModel(projectPath, loaded);
            var normalizedRoot = JsonNode.Parse(File.ReadAllText(authoredElevatorPath))!.AsObject();
            Assert.True(!normalizedRoot.ContainsKey("containedObjects")
                || normalizedRoot["containedObjects"]!.AsArray().Count == 0);

            service.ExportCleanProjectV1(projectPath, loaded);
            using var runtime = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                tempRoot,
                "GameRuntimeJson",
                "GameObject",
                placedElevator.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            Assert.False(runtime.RootElement.TryGetProperty("containedObjects", out _));
            using var baseRuntime = JsonDocument.Parse(File.ReadAllText(Path.Combine(
                tempRoot,
                "GameRuntimeJson",
                "GameObject",
                elevator.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            var runtimeFloor = Assert.Single(baseRuntime.RootElement.GetProperty("containedObjects").EnumerateArray().ToArray());
            Assert.True(runtimeFloor.GetProperty("isPartOfParent").GetBoolean());
            Assert.Equal("ParentRelative", runtimeFloor.GetProperty("partPlacementMode").GetString());
            Assert.Equal(new[] { "Movement", "Scale", "Shake" }, runtimeFloor.GetProperty("inheritParentCueCategories")
                .EnumerateArray().Select(static item => item.GetString()).ToArray());
            Assert.Equal(14, runtimeFloor.GetProperty("parentRelativeOffsetX").GetDouble());
            Assert.Equal(22, runtimeFloor.GetProperty("parentRelativeOffsetY").GetDouble());
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void AddInstanceCandidates_UseBaseObjectsOnly()
    {
        var project = BuildProjectWithScopedBaseObjects(
            out var room,
            out var globalBase,
            out var planetBase,
            out var countryBase,
            out var areaBase,
            out var templateObject,
            out var playerObject,
            out var roomObject);

        var treeContext = new TreeContextInteractionServiceStub();
        var viewModel = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());

        var roomNode = BuildRoomNode(project, room);
        var handled = viewModel.ExecuteTreeContextAction("add-existing-quantifiable-object", roomNode);

        Assert.False(handled);
        var candidateObjects = treeContext.LastQuantifiablePlacementCandidates
            .Select(candidate => candidate.SourceObject)
            .ToList();

        Assert.Contains(globalBase, candidateObjects);
        Assert.Contains(planetBase, candidateObjects);
        Assert.Contains(countryBase, candidateObjects);
        Assert.Contains(areaBase, candidateObjects);

        Assert.DoesNotContain(templateObject, candidateObjects);
        Assert.DoesNotContain(playerObject, candidateObjects);
        Assert.DoesNotContain(roomObject, candidateObjects);
    }

    [Fact]
    public void AddInstanceCandidates_RespectScopePrecedence_AreaCountryPlanetGlobal()
    {
        var project = BuildProjectWithScopedBaseObjects(
            out var room,
            out var globalBase,
            out var planetBase,
            out var countryBase,
            out var areaBase,
            out _,
            out _,
            out _);

        var treeContext = new TreeContextInteractionServiceStub();
        var viewModel = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());

        var roomNode = BuildRoomNode(project, room);
        _ = viewModel.ExecuteTreeContextAction("add-existing-quantifiable-object", roomNode);

        var candidates = treeContext.LastQuantifiablePlacementCandidates;
        Assert.NotEmpty(candidates);

        Assert.Equal(areaBase.ObjectId, candidates[0].SourceObject.ObjectId);
        Assert.Equal(0, candidates[0].ScopePriority);
        Assert.Equal("Area: Area A", candidates[0].SourceScopePath);

        Assert.Equal(countryBase.ObjectId, candidates[1].SourceObject.ObjectId);
        Assert.Equal(1, candidates[1].ScopePriority);
        Assert.Equal("Country: Country A", candidates[1].SourceScopePath);

        Assert.Equal(planetBase.ObjectId, candidates[2].SourceObject.ObjectId);
        Assert.Equal(2, candidates[2].ScopePriority);
        Assert.Equal("Planet: Planet A", candidates[2].SourceScopePath);

        Assert.Equal(globalBase.ObjectId, candidates[3].SourceObject.ObjectId);
        Assert.Equal(3, candidates[3].ScopePriority);
        Assert.Equal("Global", candidates[3].SourceScopePath);
    }

    private static ProjectModel BuildProjectWithScopedBaseObjects(
        out Room room,
        out GameObject globalBase,
        out GameObject planetBase,
        out GameObject countryBase,
        out GameObject areaBase,
        out GameObject templateObject,
        out GameObject playerObject,
        out GameObject roomObject)
    {
        globalBase = CreateQuantifiableBaseObject("Global Base Coin");
        planetBase = CreateQuantifiableBaseObject("Planet Base Coin");
        countryBase = CreateQuantifiableBaseObject("Country Base Coin");
        areaBase = CreateQuantifiableBaseObject("Area Base Coin");

        templateObject = CreateQuantifiableBaseObject("Template Coin");
        playerObject = CreateQuantifiableBaseObject("Player Coin");
        roomObject = CreateQuantifiableBaseObject("Room Coin");

        room = new Room
        {
            Name = "Room A",
            GameObjects = [roomObject]
        };

        var area = new Area
        {
            Name = "Area A",
            BaseObjects = [areaBase],
            Rooms = [room]
        };

        var country = new Country
        {
            Name = "Country A",
            BaseObjects = [countryBase],
            Areas = [area]
        };

        var planet = new Planet
        {
            Name = "Planet A",
            BaseObjects = [planetBase],
            Countries = [country]
        };

        return new ProjectModel
        {
            Name = "PlacementPolicyFixture",
            ObjectTemplates = [templateObject],
            BaseObjects = [globalBase],
            GlobalObjectScopeName = "Global Objects",
            GameObjects = [playerObject],
            Planets = [planet]
        };
    }

    private static GameObject CreateQuantifiableBaseObject(string name)
    {
        return new GameObject
        {
            Name = name,
            IsQuantifiable = true,
            QuantifiablePlacementDistributionMode = "GroupedStack",
            Quantity = 1
        };
    }

    private static RoomNodeViewModel BuildRoomNode(ProjectModel project, Room room)
    {
        var planet = Assert.Single(project.Planets);
        var country = Assert.Single(planet.Countries);
        var area = Assert.Single(country.Areas);

        var rootNode = new ProjectRootNodeViewModel(project);
        var planetNode = new PlanetNodeViewModel(project, planet, rootNode);
        var countryNode = new CountryNodeViewModel(country, planetNode);
        var areaNode = new AreaNodeViewModel(area, countryNode);
        return new RoomNodeViewModel(room, area, areaNode);
    }
}
