using System.Text.Json;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.Views;
using StoryboardDesigner.App.ViewModels;
using Storyboard.Shared.RuntimeContracts.Enums;

namespace StoryboardDesigner.App.Tests;

public sealed class PushRoomObjectOnGridAuthoringTests
{
    [Fact]
    public void PushEditor_AuthorsOptionalCommandOverridesAndSeparateDefaultDistance() => RunOnSta(() =>
    {
        var room = new Room { Name = "Editor test room" };
        var project = new ProjectModel
        {
            Planets = [new Planet { Countries = [new Country { Areas = [new Area { Rooms = [room] }] }] }]
        };
        var action = CreatePushAction("Push luggage", new PushRoomObjectOnGridPayload());
        var pickerContext = new GamePropertyPickerContext(project, room, PropertyResolutionScope.Room, _ => []);
        var dialog = new RoomActionEditorDialog(action, PropertyResolutionScope.Room, pickerContext, [], [], []);

        Show(dialog, () =>
        {
            ((TextBox)dialog.FindName("PushActorTextBox")).Text = "CurrentPlayer";
            ((TextBox)dialog.FindName("PushTargetTextBox")).Text = "ThisObject";
            ((TextBox)dialog.FindName("PushDirectionTextBox")).Text = "south";
            ((TextBox)dialog.FindName("PushDestinationTextBox")).Text = "Storeroom";
            ((TextBox)dialog.FindName("PushDistanceTextBox")).Text = "5";
            ((TextBox)dialog.FindName("PushDefaultDistanceTextBox")).Text = "3";
            ((ComboBox)dialog.FindName("PushTravelVisualizationModeComboBox")).SelectedItem = MovementTravelVisualizationMode.Direct;
            Click(dialog, "Save");
        });

        var payload = Assert.IsType<PushRoomObjectOnGridPayload>(action.Payload);
        Assert.Equal("CurrentPlayer", payload.Actor);
        Assert.Equal("ThisObject", payload.Target);
        Assert.Equal("south", payload.DirectionToken);
        Assert.Equal("Storeroom", payload.DestinationToken);
        Assert.Equal(5, payload.DistanceInCells);
        Assert.Equal(3, payload.DefaultDistanceInCells);
        Assert.Equal(MovementTravelVisualizationMode.Direct, payload.TravelVisualizationMode);
    });

    [Fact]
    public void PayloadSnapshotAndSequenceMapping_PreserveOmittedGenericInputsAndExplicitScenarioOverrides()
    {
        var generic = CreatePushAction("Push luggage", new PushRoomObjectOnGridPayload());
        generic.SetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance), "continue after full push");
        generic.SetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance), "report partial progress");
        var genericRoundTrip = JsonExportService.ToCommandActionModel(
            JsonExportService.ToCommandActionDtoForSequence(generic, []));
        var genericPayload = Assert.IsType<PushRoomObjectOnGridPayload>(genericRoundTrip.Payload);

        Assert.Null(genericPayload.Actor);
        Assert.Null(genericPayload.Target);
        Assert.Null(genericPayload.DirectionToken);
        Assert.Null(genericPayload.DestinationToken);
        Assert.Null(genericPayload.DistanceInCells);
        Assert.Equal(1, genericPayload.DefaultDistanceInCells);
        Assert.Equal("continue after full push", genericRoundTrip.GetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance)));
        Assert.Equal("report partial progress", genericRoundTrip.GetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance)));

        var targetId = Guid.NewGuid();
        var configured = CreatePushAction("Push a named scenario", new PushRoomObjectOnGridPayload(
            actor: "CurrentPlayer",
            target: targetId.ToString("D"),
            directionToken: "south",
            destinationToken: "Storeroom",
            distanceInCells: 5,
            defaultDistanceInCells: 3,
            movementEffectKey: "movement.speed.fast",
            travelVisualizationMode: MovementTravelVisualizationMode.Direct));
        var configuredClone = CreatePushAction("Clone", Assert.IsType<PushRoomObjectOnGridPayload>(configured.CreatePayloadSnapshot()));
        var configuredRoundTrip = JsonExportService.ToCommandActionModel(
            JsonExportService.ToCommandActionDtoForSequence(configuredClone, []));
        var configuredPayload = Assert.IsType<PushRoomObjectOnGridPayload>(configuredRoundTrip.Payload);

        Assert.Equal("CurrentPlayer", configuredPayload.Actor);
        Assert.Equal(targetId.ToString("D"), configuredPayload.Target);
        Assert.Equal("south", configuredPayload.DirectionToken);
        Assert.Equal("Storeroom", configuredPayload.DestinationToken);
        Assert.Equal(5, configuredPayload.DistanceInCells);
        Assert.Equal(3, configuredPayload.DefaultDistanceInCells);
        Assert.Equal("movement.speed.fast", configuredPayload.MovementEffectKey);
        Assert.Equal(MovementTravelVisualizationMode.Direct, configuredPayload.TravelVisualizationMode);
    }

    [Fact]
    public void PersistentFixture_SaveReopenCloneAndCleanExport_PreservesGenericAndConfiguredPushPayloads()
    {
        var fixtureRoot = Path.Combine(FindRepositoryRoot(), "StoryboardDesigner.App.Tests", "TestData", "CarryPush");
        Directory.CreateDirectory(fixtureRoot);
            var generic = CreatePushAction("Push luggage", new PushRoomObjectOnGridPayload());
            generic.Id = Guid.Parse("50000000-0000-0000-0000-000000000001");
            generic.Verbs = ["push"];
            generic.SetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance), "continue after full push");
            generic.SetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance), "report partial progress");
            var trunkBase = new GameObject
            {
                ObjectId = Guid.Parse("10000000-0000-0000-0000-000000000001"),
                Name = "Trunk",
                NameInGame = "trunk",
                IsMovable = true,
                IsMovableDefaultValue = true,
                IsQuantifiable = true,
                QuantifiablePlacementDistributionMode = "GroupedStack",
                StackGroup = 1,
                Quantity = 1,
                PositionX = 80,
                PositionY = 80
            };
            var suitcase = new GameObject
            {
                ObjectId = Guid.Parse("10000000-0000-0000-0000-000000000003"),
                Name = "Suitcase",
                NameInGame = "suitcase",
                IsMovable = true,
                IsMovableDefaultValue = true,
                StackGroup = 1,
                PositionX = 160,
                PositionY = 80
            };
            var support = new GameObject
            {
                ObjectId = Guid.Parse("10000000-0000-0000-0000-000000000004"),
                Name = "Stack support",
                IsMovable = true,
                IsMovableDefaultValue = true,
                StackGroup = 1,
                PositionX = 240,
                PositionY = 80
            };
            var manualApproach = new CommandAction
            {
                Id = Guid.Parse("50000000-0000-0000-0000-000000000002"),
                Name = "Manual approach",
                ActionType = CommandActionType.MoveRoomObjectOnGrid,
                Payload = new MoveRoomObjectOnGridPayload("south", 1)
            };
            var pushToStack = new CommandAction
            {
                Id = Guid.Parse("50000000-0000-0000-0000-000000000003"),
                Name = "Push onto support",
                ActionType = CommandActionType.StackRoomObjectOnAnother,
                Payload = new StackRoomObjectOnAnotherPayload()
            };

            var player = new GameObject
            {
                ObjectId = Guid.Parse("10000000-0000-0000-0000-000000000002"),
                Name = "Player",
                IsMovable = true,
                IsMovableDefaultValue = true,
                PositionX = 80,
                PositionY = 40,
                Variables = [new GamePropertyDefinition
                {
                    Name = "isPlayer",
                    DefaultValue = "true",
                    Lifetime = GamePropertyLifetime.Singleton,
                    ValueRestriction = GamePropertyValueRestriction.TrueFalse
                }]
            };
            var pushSuitcaseToStack = CreatePushAction("Push suitcase onto support", new PushRoomObjectOnGridPayload(
                target: suitcase.ObjectId.ToString("D"),
                directionToken: "east",
                distanceInCells: 2,
                defaultDistanceInCells: 2));
            pushSuitcaseToStack.Id = Guid.Parse("50000000-0000-0000-0000-000000000005");
            pushSuitcaseToStack.Verbs = ["push"];
            var storeroom = new Room { Id = Guid.Parse("20000000-0000-0000-0000-000000000002"), Name = "Storeroom" };
            var kitchen = new Room { Id = Guid.Parse("20000000-0000-0000-0000-000000000003"), Name = "Kitchen" };
            var room = new Room
            {
                Id = Guid.Parse("20000000-0000-0000-0000-000000000001"),
                Name = "Luggage room",
                AdditionalDirectionals = ["north", "east", "south", "west"],
                AdditionalDirectionalTraversalMappings =
                [
                    new DirectionalTraversalMapping { Token = "north", TraversalDirection = Direction10.North },
                    new DirectionalTraversalMapping { Token = "east", TraversalDirection = Direction10.East },
                    new DirectionalTraversalMapping { Token = "south", TraversalDirection = Direction10.South },
                    new DirectionalTraversalMapping { Token = "west", TraversalDirection = Direction10.West }
                ],
                AvailableActions = [manualApproach, generic, pushToStack, pushSuitcaseToStack],
                GameObjects = [player, suitcase, support]
            };
            var area = new Area
            {
                Id = Guid.Parse("30000000-0000-0000-0000-000000000001"),
                Name = "Fixture area",
                BaseObjects = [trunkBase],
                Rooms = [room, storeroom, kitchen],
                TraversalConnections =
                [
                    new TraversalConnection { TraversalConnectionId = Guid.Parse("40000000-0000-0000-0000-000000000001"), RoomAId = room.Id, RoomBId = storeroom.Id, BaseTraversalDirectionFromA = Direction10.South },
                    new TraversalConnection { TraversalConnectionId = Guid.Parse("40000000-0000-0000-0000-000000000002"), RoomAId = room.Id, RoomBId = kitchen.Id, BaseTraversalDirectionFromA = Direction10.South }
                ]
            };
            var project = new ProjectModel
            {
                Name = "Carry Push Designer Fixture",
                CommandVerbs = ["push"],
                PlayerCharacterObjectName = player.Name,
                Planets =
                [
                    new Planet
                    {
                        Id = Guid.Parse("60000000-0000-0000-0000-000000000001"),
                        Name = "Fixture planet",
                        Countries =
                        [
                            new Country
                            {
                                Id = Guid.Parse("70000000-0000-0000-0000-000000000001"),
                                Name = "Fixture country",
                                Areas = [area]
                            }
                        ]
                    }
                ]
            };

            ScopeHierarchy.AttachParents(project);
            var treeContext = new TreeContextInteractionServiceStub
            {
                QuantifiablePlacementSelectionHandler = candidates => new QuantifiableObjectPlacementSelection(
                    Assert.Single(candidates, candidate => candidate.SourceObject.ObjectId == trunkBase.ObjectId).SourceObject,
                    1)
            };
            var authoringViewModel = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());
            var rootNode = new ProjectRootNodeViewModel(project);
            var planetNode = new PlanetNodeViewModel(project, project.Planets.Single(), rootNode);
            var countryNode = new CountryNodeViewModel(project.Planets.Single().Countries.Single(), planetNode);
            var areaNode = new AreaNodeViewModel(area, countryNode);
            var roomNode = new RoomNodeViewModel(room, area, areaNode);
            Assert.True(authoringViewModel.ExecuteTreeContextAction("add-existing-quantifiable-object", roomNode));
            var trunk = Assert.Single(room.GameObjects, item => item.LinkedBaseObjectId == trunkBase.ObjectId);
            trunk.ObjectId = Guid.Parse("10000000-0000-0000-0000-000000000005");
            trunk.PositionX = 80;
            trunk.PositionY = 80;
            Assert.True(trunk.IsRoomInstance);
            Assert.Empty(trunk.ContainedObjects);
            Assert.Equal(trunkBase.IsMovable, trunk.IsMovable);
            var effectiveTrunk = trunk.ResolveEffectiveDefinitionOwnedSource(id => id == trunkBase.ObjectId ? trunkBase : null);
            Assert.Same(trunkBase, effectiveTrunk);
            var configured = CreatePushAction("Push trunk to storeroom", new PushRoomObjectOnGridPayload(
                actor: "CurrentPlayer",
                target: trunk.ObjectId.ToString("D"),
                directionToken: "south",
                destinationToken: "Storeroom",
                distanceInCells: 5,
                defaultDistanceInCells: 4,
                travelVisualizationMode: MovementTravelVisualizationMode.Direct));
            configured.Id = Guid.Parse("50000000-0000-0000-0000-000000000004");
            configured.Verbs = ["push"];
            room.AvailableActions.Insert(2, configured);

            var projectPath = Path.Combine(fixtureRoot, "CarryPushFixture.sbe.json");
            var exportService = new JsonExportService();
            exportService.SaveProjectModel(projectPath, project);

            var savedRoomPath = Path.Combine(Path.GetDirectoryName(projectPath)!, "Room", $"{room.Id:N}.room.json");
            using (var savedRoom = JsonDocument.Parse(File.ReadAllText(savedRoomPath)))
            {
                var actions = savedRoom.RootElement.GetProperty("availableGameActions").EnumerateArray().ToArray();
                var genericJson = actions.Single(action => action.GetProperty("name").GetString() == "Push luggage");
                var genericPayloadJson = genericJson.GetProperty("payload");
                Assert.Equal("pushRoomObjectOnGrid", genericPayloadJson.GetProperty("$payloadType").GetString());
                Assert.False(genericPayloadJson.TryGetProperty("actor", out _));
                Assert.False(genericPayloadJson.TryGetProperty("target", out _));
                Assert.False(genericPayloadJson.TryGetProperty("directionToken", out _));
                Assert.False(genericPayloadJson.TryGetProperty("destinationToken", out _));
                Assert.False(genericPayloadJson.TryGetProperty("distanceInCells", out _));
                Assert.Equal(1, genericPayloadJson.GetProperty("defaultDistanceInCells").GetInt32());
            }

            // Reopening the project models closing and reopening the Designer project through its real persistence service.
            var reopened = Assert.IsType<ProjectModel>(exportService.TryLoadProjectModel(projectPath));
            var reopenedArea = Assert.Single(reopened.Planets).Countries.Single().Areas.Single();
            var reopenedRoom = reopenedArea.Rooms.Single(candidate => candidate.Name == "Luggage room");
            Assert.Equal(2, reopenedArea.TraversalConnections.Count(connection =>
                connection.RoomAId == reopenedRoom.Id && connection.BaseTraversalDirectionFromA == Direction10.South));
            var reopenedActions = reopenedRoom.AvailableActions;
            Assert.IsType<MoveRoomObjectOnGridPayload>(reopenedActions.Single(action => action.Name == "Manual approach").Payload);
            Assert.IsType<StackRoomObjectOnAnotherPayload>(reopenedActions.Single(action => action.Name == "Push onto support").Payload);
            var reopenedStackPush = reopenedActions.Single(action => action.Name == "Push suitcase onto support");
            var reopenedStackPayload = Assert.IsType<PushRoomObjectOnGridPayload>(reopenedStackPush.Payload);
            Assert.Equal(suitcase.ObjectId.ToString("D"), reopenedStackPayload.Target);
            Assert.Equal("east", reopenedStackPayload.DirectionToken);
            Assert.Equal(2, reopenedStackPayload.DistanceInCells);
            var reopenedGeneric = reopenedActions.Single(action => action.Name == "Push luggage");
            var reopenedGenericPayload = Assert.IsType<PushRoomObjectOnGridPayload>(reopenedGeneric.Payload);
            Assert.Null(reopenedGenericPayload.Target);
            Assert.Null(reopenedGenericPayload.DistanceInCells);
            Assert.Equal(1, reopenedGenericPayload.DefaultDistanceInCells);
            Assert.Equal("continue after full push", reopenedGeneric.GetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance)));
            Assert.Equal("report partial progress", reopenedGeneric.GetOutcomeScript(nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance)));

            var cloned = CreatePushAction("Push luggage clone", Assert.IsType<PushRoomObjectOnGridPayload>(reopenedGeneric.CreatePayloadSnapshot()));
            cloned.Id = Guid.Parse("50000000-0000-0000-0000-000000000006");
            cloned.OutcomeMessageMap = reopenedGeneric.OutcomeMessageMap;
            cloned.Verbs = reopenedGeneric.Verbs.ToList();
            Assert.NotEqual(reopenedGeneric.Id, cloned.Id);
            Assert.Equal(reopenedGenericPayload, cloned.Payload);
            Assert.Equal(reopenedGeneric.OutcomeMessageMap, cloned.OutcomeMessageMap);
            Assert.Equal(reopenedGeneric.Verbs, cloned.Verbs);
            reopenedActions.Add(cloned);

            var reopenedTrunkBase = reopenedArea.BaseObjects.Single(item => item.ObjectId == trunkBase.ObjectId);
            ScopeHierarchy.AttachParents(reopened);
            var cloneTreeContext = new TreeContextInteractionServiceStub
            {
                QuantifiablePlacementSelectionHandler = candidates => new QuantifiableObjectPlacementSelection(
                    Assert.Single(candidates, candidate => candidate.SourceObject.ObjectId == reopenedTrunkBase.ObjectId).SourceObject,
                    1)
            };
            var cloneViewModel = MainWindowViewModelTestHarness.CreateViewModel(reopened, cloneTreeContext, new ProjectUiServiceStub());
            var reopenedRootNode = new ProjectRootNodeViewModel(reopened);
            var reopenedPlanetNode = new PlanetNodeViewModel(reopened, reopened.Planets.Single(), reopenedRootNode);
            var reopenedCountryNode = new CountryNodeViewModel(reopened.Planets.Single().Countries.Single(), reopenedPlanetNode);
            var reopenedAreaNode = new AreaNodeViewModel(reopenedArea, reopenedCountryNode);
            var reopenedRoomNode = new RoomNodeViewModel(reopenedRoom, reopenedArea, reopenedAreaNode);
            Assert.True(cloneViewModel.ExecuteTreeContextAction("add-existing-quantifiable-object", reopenedRoomNode));
            var clonedTrunk = Assert.Single(reopenedRoom.GameObjects, item =>
                item.LinkedBaseObjectId == reopenedTrunkBase.ObjectId && item.ObjectId != trunk.ObjectId);
            clonedTrunk.ObjectId = Guid.Parse("10000000-0000-0000-0000-000000000006");
            clonedTrunk.Name = "Trunk clone";
            Assert.True(clonedTrunk.IsRoomInstance);
            Assert.Empty(clonedTrunk.ContainedObjects);
            Assert.Equal(reopenedTrunkBase.IsMovable, clonedTrunk.IsMovable);

            var reopenedConfigured = reopenedActions.Single(action => action.Name == "Push trunk to storeroom");
            RunOnSta(() =>
            {
                var pickerContext = new GamePropertyPickerContext(reopened, reopenedRoom, PropertyResolutionScope.Room, _ => []);
                var dialog = new RoomActionEditorDialog(reopenedConfigured, PropertyResolutionScope.Room, pickerContext, [], [], []);
                Show(dialog, () => Click(dialog, "Save"));
            });
            var configuredPayload = Assert.IsType<PushRoomObjectOnGridPayload>(reopenedConfigured.Payload);
            Assert.Equal(trunk.ObjectId.ToString("D"), configuredPayload.Target);
            Assert.Equal("Storeroom", configuredPayload.DestinationToken);
            Assert.Equal(5, configuredPayload.DistanceInCells);
            Assert.Equal(4, configuredPayload.DefaultDistanceInCells);
            Assert.Equal(MovementTravelVisualizationMode.Direct, configuredPayload.TravelVisualizationMode);
            var configuredClone = CreatePushAction(
                "Push trunk scenario clone",
                Assert.IsType<PushRoomObjectOnGridPayload>(reopenedConfigured.CreatePayloadSnapshot()));
            configuredClone.Id = Guid.Parse("50000000-0000-0000-0000-000000000007");
            configuredClone.Verbs = reopenedConfigured.Verbs.ToList();
            reopenedActions.Add(configuredClone);
            Assert.Equal(MovementTravelVisualizationMode.Direct,
                Assert.IsType<PushRoomObjectOnGridPayload>(configuredClone.Payload).TravelVisualizationMode);

            exportService.SaveProjectModel(projectPath, reopened);
            exportService.ExportCleanProjectV1(projectPath, reopened);
            var runtimeRoomPath = Path.Combine(fixtureRoot, "GameRuntimeJson", "Room", $"{room.Id:D}".ToUpperInvariant() + ".runtime.json");
            using var runtimeRoom = JsonDocument.Parse(File.ReadAllText(runtimeRoomPath));
            var runtimeActions = runtimeRoom.RootElement.GetProperty("availableGameActions").EnumerateArray().ToArray();
            var runtimeGenericPayload = runtimeActions.Single(action => action.GetProperty("name").GetString() == "Push luggage")
                .GetProperty("payload");
            Assert.Equal("pushRoomObjectOnGrid", runtimeGenericPayload.GetProperty("$payloadType").GetString());
            Assert.False(runtimeGenericPayload.TryGetProperty("target", out _));
            Assert.False(runtimeGenericPayload.TryGetProperty("distanceInCells", out _));
            Assert.Equal(1, runtimeGenericPayload.GetProperty("defaultDistanceInCells").GetInt32());
            var runtimeConfiguredPayload = runtimeActions.Single(action => action.GetProperty("name").GetString() == "Push trunk to storeroom")
                .GetProperty("payload");
            Assert.Equal("Direct", runtimeConfiguredPayload.GetProperty("travelVisualizationMode").GetString());
            var runtimeConfiguredClonePayload = runtimeActions.Single(action => action.GetProperty("name").GetString() == "Push trunk scenario clone")
                .GetProperty("payload");
            Assert.Equal("Direct", runtimeConfiguredClonePayload.GetProperty("travelVisualizationMode").GetString());
            Assert.Contains(runtimeActions, action => action.GetProperty("name").GetString() == "Push luggage clone");
            Assert.Contains(runtimeActions, action => action.GetProperty("name").GetString() == "Push suitcase onto support");
            var runtimeOutcomeMap = runtimeActions.Single(action => action.GetProperty("name").GetString() == "Push luggage")
                .GetProperty("outcomeMessageMap");
            Assert.Equal("continue after full push", runtimeOutcomeMap.GetProperty(nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance)).GetString());
            Assert.Equal("report partial progress", runtimeOutcomeMap.GetProperty(nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance)).GetString());
            var runtimeCloneOutcomeMap = runtimeActions.Single(action => action.GetProperty("name").GetString() == "Push luggage clone")
                .GetProperty("outcomeMessageMap");
            Assert.Equal("continue after full push", runtimeCloneOutcomeMap.GetProperty(nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance)).GetString());
            Assert.Equal("report partial progress", runtimeCloneOutcomeMap.GetProperty(nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance)).GetString());
            var reopenedTrunkInstance = Assert.Single(reopenedRoom.GameObjects, item => item.Name == "Trunk");
            Assert.Equal(trunkBase.ObjectId, reopenedTrunkInstance.LinkedBaseObjectId);
            Assert.True(reopenedTrunkInstance.IsRoomInstance);
            Assert.Contains(reopenedRoom.GameObjects, item => item.Name == "Suitcase");
            Assert.Contains(reopenedRoom.GameObjects, item => item.Name == "Stack support");
            var exportedTrunkClone = Assert.Single(reopenedRoom.GameObjects, item => item.Name == "Trunk clone");
            Assert.Equal(reopenedTrunkBase.ObjectId, exportedTrunkClone.LinkedBaseObjectId);
            Assert.True(exportedTrunkClone.IsMovable);
    }

    [Fact]
    public void DeliveredCatalog_EnablesPushPickersSuccessBranchesAndProgressOutputSuggestions()
    {
        var fullCode = nameof(PushRoomObjectOnGridActionResultCode.MovedFullDistance);
        var partialCode = nameof(PushRoomObjectOnGridActionResultCode.MovedPartialDistance);
        var action = CreatePushAction("Push with branches", new PushRoomObjectOnGridPayload());
        action.SetOutcomeScript(fullCode, "only on full distance");
        action.SetOutcomeScript(partialCode, "handle partial distance");

        Assert.Contains(CommandActionType.PushRoomObjectOnGrid, CommandActionTypeValues.All);
        Assert.Contains(CommandActionType.PushRoomObjectOnGrid, CommandActionTypeValues.LinkedFlowAllowed);
        var supportedCodes = ActionManifestCatalog.GetSupportedResultCodes(CommandActionType.PushRoomObjectOnGrid);
        Assert.Equal("Success", Assert.Single(supportedCodes, code => code.Token == fullCode).Outcome.ToString());
        Assert.Equal("Success", Assert.Single(supportedCodes, code => code.Token == partialCode).Outcome.ToString());
        var entries = ActionEchoEditorEntryBuilder.BuildEntries(CommandActionType.PushRoomObjectOnGrid, action.OutcomeMessageMap);
        Assert.Contains(entries, entry => entry.Token == fullCode && entry.IsSupported && entry.OutcomeLabel == "Success" && entry.Script == "only on full distance");
        Assert.Contains(entries, entry => entry.Token == partialCode && entry.IsSupported && entry.OutcomeLabel == "Success" && entry.Script == "handle partial distance");
        Assert.Equal("only on full distance", action.GetOutcomeScript(fullCode));
        Assert.Equal("handle partial distance", action.GetOutcomeScript(partialCode));

        var outputTokens = ActionManifestCatalog.GetOutputVariableTokens(CommandActionType.PushRoomObjectOnGrid);
        Assert.Contains("currentAction.pushDistance", outputTokens);
        Assert.Contains("currentAction.requestedDistance", outputTokens);
        Assert.Contains("currentAction.stopReason", outputTokens);
        var suggestions = ActionManifestCatalog.GetOutputVariableSuggestions([nameof(CommandActionType.PushRoomObjectOnGrid)]);
        Assert.Contains(suggestions, suggestion => suggestion.Key == "pushDistance");
        Assert.Contains(suggestions, suggestion => suggestion.Key == "requestedDistance");
        Assert.Contains(suggestions, suggestion => suggestion.Key == "stopReason");
    }

    private static CommandAction CreatePushAction(string name, PushRoomObjectOnGridPayload payload) => new()
    {
        Name = name,
        ActionType = CommandActionType.PushRoomObjectOnGrid,
        Payload = payload
    };

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "StoryboardDesigner.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate StoryBoard.Designer.slnx from the test assembly directory.");
    }

    private static void Show(Window dialog, Action edit)
    {
        Exception? failure = null;
        dialog.Loaded += (_, _) =>
        {
            try { edit(); }
            catch (Exception exception) { failure = exception; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        };
        dialog.ShowDialog();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static void Click(Window dialog, string text) => Descendants(dialog).OfType<Button>()
        .Single(button => button.Content as string == text)
        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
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
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
