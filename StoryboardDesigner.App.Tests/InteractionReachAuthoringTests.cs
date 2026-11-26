using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Storyboard.Shared.DesignerContracts;
using Storyboard.Shared.GameServices.Bootstrap;
using Storyboard.Shared.GameManager;
using Storyboard.Shared.GameStateData;
using Storyboard.Shared.RuntimeContracts.Enums;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.Validation.Contracts;
using StoryboardDesigner.App.Validation.Rules.Actions;
using StoryboardDesigner.App.Validation.Rules.Objects;
using StoryboardDesigner.App.ViewModels;
using StoryboardDesigner.App.Views;
using Xunit.Abstractions;

namespace StoryboardDesigner.App.Tests;

public sealed class InteractionReachAuthoringTests(ITestOutputHelper output)
{
    [Fact]
    public void InteractionActions_RealEditorPreservesOmittedFalseAndTrueThroughCloneSaveReopenAndRuntimeExport() => OnSta(() =>
    {
        var room = new Room { Name = "Interaction controls" };
        var project = Project(room);
        ScopeHierarchy.AttachParents(project);
        var configured = new (CommandActionType Type, bool? Approach, bool? Guard)[]
        {
            (CommandActionType.OpenObject, null, true),
            (CommandActionType.CloseObject, false, null),
            (CommandActionType.UnlockObject, true, false),
            (CommandActionType.LockObject, false, true)
        };

        foreach (var (type, approach, guard) in configured)
        {
            var action = new CommandAction { Name = type.ToString(), ActionType = type, NoVerbLinkage = true };
            var dialog = ActionDialog(project, room, action);
            Show(dialog, () =>
            {
                ((CheckBox)dialog.FindName("InteractionAutomaticApproachCheckBox")).IsChecked = approach;
                ((CheckBox)dialog.FindName("InteractionEnforceReachCheckBox")).IsChecked = guard;
                Click(dialog, "Save");
            });

            Assert.Equal(new InteractionActionPayload(type, approach, guard), action.Payload);
            var cloned = new CommandAction { ActionType = type };
            cloned.Payload = action.CreatePayloadSnapshot();
            Assert.Equal(action.Payload, cloned.Payload);
            room.AvailableActions.Add(action);
        }

        var folder = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "InteractionControls.sbe.json");
            var exporter = new JsonExportService();
            exporter.SaveProjectModel(path, project);
            var reopened = Assert.IsType<ProjectModel>(exporter.TryLoadProjectModel(path));
            var reopenedActions = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().AvailableActions;
            foreach (var (type, approach, guard) in configured)
            {
                Assert.Equal(new InteractionActionPayload(type, approach, guard), reopenedActions.Single(a => a.ActionType == type).Payload);
            }

            var runtimeProjectPath = exporter.ExportCleanProjectV1(path, reopened);
            var runtimePath = Path.Combine(folder, "GameRuntimeJson", "Room", room.Id.ToString("D").ToUpperInvariant() + ".runtime.json");
            using var runtime = JsonDocument.Parse(File.ReadAllText(runtimePath));
            foreach (var (type, approach, guard) in configured)
            {
                var payload = runtime.RootElement.GetProperty("availableGameActions").EnumerateArray()
                    .Single(action => action.GetProperty("actionType").GetString() == type.ToString())
                    .GetProperty("payload");
                Assert.Equal(approach.HasValue, payload.TryGetProperty("automaticApproach", out var approachElement));
                if (approach.HasValue) Assert.Equal(approach.Value, approachElement.GetBoolean());
                Assert.Equal(guard.HasValue, payload.TryGetProperty("enforceReach", out var guardElement));
                if (guard.HasValue) Assert.Equal(guard.Value, guardElement.GetBoolean());
            }

            var loaded = new CleanExportRuntimeLoadedGameLoader().TryLoad(runtimeProjectPath);
            Assert.NotNull(loaded);
            var bootstrappedActions = EnumerateScopes(loaded!.WorldSnapshot.Planets)
                .SelectMany(scope => scope.AvailableActions)
                .ToDictionary(action => action.ActionType);
            foreach (var (type, approach, guard) in configured)
            {
                var action = bootstrappedActions[type];
                Assert.Equal(approach, action.AutomaticApproach);
                Assert.Equal(guard.GetValueOrDefault(), action.EnforceReach);
            }
        }
        finally { Directory.Delete(folder, recursive: true); }
    });

    [Fact]
    public void StackAndPut_RealEditorsTreatUnsetAsDefaultOffAndPreserveIndependentOptionsThroughCloneSaveReopenAndCleanExport() => OnSta(() =>
    {
        var room = new Room { Name = "Stack and put options" };
        var project = Project(room);
        ScopeHierarchy.AttachParents(project);
        var settings = new (CommandActionType Type, bool? Approach, bool? Reach)[]
        {
            (CommandActionType.StackRoomObjectOnAnother, null, null),
            (CommandActionType.StackRoomObjectOnAnother, false, false),
            (CommandActionType.StackRoomObjectOnAnother, false, true),
            (CommandActionType.StackRoomObjectOnAnother, true, false),
            (CommandActionType.StackRoomObjectOnAnother, true, true),
            (CommandActionType.PutObjectInContainer, null, null),
            (CommandActionType.PutObjectInContainer, false, false),
            (CommandActionType.PutObjectInContainer, false, true),
            (CommandActionType.PutObjectInContainer, true, false),
            (CommandActionType.PutObjectInContainer, true, true)
        };

        for (var index = 0; index < settings.Length; index++)
        {
            var (type, approach, reach) = settings[index];
            var action = new CommandAction
            {
                Id = Guid.Parse($"00000000-0000-0000-0000-{index + 1:000000000000}"),
                Name = $"{type} {approach}/{reach}",
                ActionType = type,
                NoVerbLinkage = true
            };
            var dialog = ActionDialog(project, room, action);
            Show(dialog, () =>
            {
                var approachBoxName = type == CommandActionType.StackRoomObjectOnAnother
                    ? "StackAutomaticApproachCheckBox"
                    : "PutAutomaticApproachCheckBox";
                var reachBoxName = type == CommandActionType.StackRoomObjectOnAnother
                    ? "StackEnforceReachCheckBox"
                    : "PutEnforceReachCheckBox";
                if (approach.HasValue) ((CheckBox)dialog.FindName(approachBoxName)).IsChecked = approach;
                if (reach.HasValue) ((CheckBox)dialog.FindName(reachBoxName)).IsChecked = reach;
                Click(dialog, "Save");
            });

            var clone = new CommandAction { Id = action.Id, ActionType = type };
            clone.Payload = action.CreatePayloadSnapshot();
            Assert.Equal(Payload(type, Authored(approach), Authored(reach)), clone.Payload);
            room.AvailableActions.Add(action);
        }

        var folder = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "StackPutOptions.sbe.json");
            var exporter = new JsonExportService();
            exporter.SaveProjectModel(path, project);
            var reopened = Assert.IsType<ProjectModel>(exporter.TryLoadProjectModel(path));
            var reopenedActions = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().AvailableActions;
            foreach (var action in room.AvailableActions)
            {
                Assert.Equal(action.Id, reopenedActions.Single(a => a.Name == action.Name).Id);
                Assert.Equal(action.Payload, reopenedActions.Single(a => a.Name == action.Name).Payload);
            }

            var runtimeProjectPath = exporter.ExportCleanProjectV1(path, reopened);
            var runtimePath = Path.Combine(folder, "GameRuntimeJson", "Room", room.Id.ToString("D").ToUpperInvariant() + ".runtime.json");
            using var runtime = JsonDocument.Parse(File.ReadAllText(runtimePath));
            for (var index = 0; index < settings.Length; index++)
            {
                var (type, approach, reach) = settings[index];
                var authoredApproach = Authored(approach);
                var authoredReach = Authored(reach);
                var actionId = Guid.Parse($"00000000-0000-0000-0000-{index + 1:000000000000}");
                var payload = runtime.RootElement.GetProperty("availableGameActions").EnumerateArray()
                    .Single(item => item.GetProperty("id").GetGuid() == actionId)
                    .GetProperty("payload");
                Assert.Equal(authoredApproach.HasValue, payload.TryGetProperty("automaticApproach", out var approachElement));
                if (authoredApproach.HasValue) Assert.Equal(authoredApproach.Value, approachElement.GetBoolean());
                Assert.Equal(authoredReach.HasValue, payload.TryGetProperty("enforceReach", out var reachElement));
                if (authoredReach.HasValue) Assert.Equal(authoredReach.Value, reachElement.GetBoolean());
                Assert.False(payload.TryGetProperty("generatedPrerequisites", out _));
                Assert.False(payload.TryGetProperty("resolvedCommand", out _));
                Assert.False(payload.TryGetProperty("coordinatorProgress", out _));
            }

            output.WriteLine($"Real Stack/Put editor, clone, save/reopen and clean runtime export: {runtimeProjectPath}");
        }
        finally { Directory.Delete(folder, recursive: true); }
    });

    private static IActionPayload Payload(CommandActionType type, bool? approach, bool? reach) => type switch
    {
        CommandActionType.StackRoomObjectOnAnother => new StackRoomObjectOnAnotherPayload(
            MovementPresentationEffectKeys.DefaultMedium, approach, reach),
        CommandActionType.PutObjectInContainer => new ContainerTransferPayload(string.Empty, approach, reach),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static bool? Authored(bool? value) => value == true ? true : null;

    private static IEnumerable<RuntimeScopeNodeDescriptor> EnumerateScopes(IEnumerable<RuntimeScopeNodeDescriptor> roots)
    {
        foreach (var root in roots)
        {
            yield return root;
            foreach (var descendant in EnumerateScopes(root.Children)) yield return descendant;
        }
    }

    [Fact]
    public void InteractionReach_ActualDialogs_SaveReopenAndCleanExportPreserveDefaultsTargetsAndBranches() => OnSta(() =>
    {
        var actor = new GameObject { Name = "Reach actor" };
        var cover = new GameObject { Name = "Reach cover", IsOpenable = true };
        var linked = new GameObject { Name = "Linked cover", LinkedBaseObjectId = cover.ObjectId, LinkActionsToBaseObject = true, HeightInRoom = 9 };
        var room = new Room { Name = "Reach room", GameObjects = [actor, linked] };
        var project = Project(room);
        project.BaseObjects.Add(cover);
        project.PlayerCharacterObjectName = actor.Name;
        ScopeHierarchy.AttachParents(project);

        // Real Appearance controls author zero independently of an omitted setting.
        EditAppearance(actor, project, "0", "2.5", objectHeightUnits: 2);
        Assert.Equal(0d, actor.HorizontalReach);
        Assert.Equal(2.5d, actor.VerticalReach);
        Assert.Equal("0", actor.Variables.Single(v => v.Name == "horizontalReach").DefaultValue);
        EditAppearance(cover, project, "", "", objectHeightUnits: 1, heightInRoom: 6);
        Assert.Null(cover.HorizontalReach);
        Assert.Null(cover.VerticalReach);

        var check = EditNewCheck(project, cover);
        Assert.Equal(new CheckReachPayload("CurrentPlayer", "ThisObject"), check.Payload);
        cover.AvailableActions.Add(check);
        var linkedCheck = EditNewCheck(project, linked);
        Assert.Equal("ThisObject", Assert.IsType<CheckReachPayload>(linkedCheck.Payload).Target);
        // Linked actions are definition owned; the actual instance editor still initializes owner-relative defaults.
        var roomCheck = EditNewCheck(project, room, actor.ObjectId.ToString("D"), linked.ObjectId.ToString("D"));
        room.AvailableActions.Add(roomCheck);
        var success = new CommandAction { Name = "Remove cover", ActionType = CommandActionType.OpenObject, NoVerbLinkage = true };
        var failure = new CommandAction { Name = "Cannot reach", ActionType = CommandActionType.EchoMessage, NoVerbLinkage = true };
        failure.EchoMessage = "Move closer or gain height.";
        var flow = new CommandAction { Name = "Reach guarded interaction", ActionType = CommandActionType.LinkedActions, NoVerbLinkage = true };
        cover.AvailableActions.AddRange([success, failure, flow]);
        EditFlow(project, cover, flow, check, success, failure);
        var checkNode = flow.LinkedFlowDefinition.Nodes.Single(n => n.ActionId == check.Id);
        Assert.Contains(checkNode.Links, l => l.RunWhen == LinkedActionRunWhen.OnSuccess);
        Assert.Contains(checkNode.Links, l => l.RunWhen == LinkedActionRunWhen.OnFailure);

        var folder = Path.Combine(AppContext.BaseDirectory, "InteractionReachEvidence", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "InteractionReach.sbe.json");
        var exporter = new JsonExportService();
        exporter.SaveProjectModel(path, project);
        var reopened = Assert.IsType<ProjectModel>(exporter.TryLoadProjectModel(path));
        ScopeHierarchy.AttachParents(reopened);
        var reopenedRoom = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single();
        var reopenedActor = reopenedRoom.GameObjects.Single(o => o.ObjectId == actor.ObjectId);
        var reopenedCover = Assert.Single(reopened.BaseObjects);
        Assert.Equal(0d, reopenedActor.HorizontalReach);
        Assert.Equal(2.5d, reopenedActor.VerticalReach);
        Assert.Null(reopenedCover.HorizontalReach);
        Assert.Equal(6, reopenedCover.HeightInRoom);
        Assert.Equal(9, reopenedRoom.GameObjects.Single(o => o.ObjectId == linked.ObjectId).HeightInRoom);
        Assert.Equal(check.Payload, reopenedCover.AvailableActions.Single(a => a.Id == check.Id).Payload);
        Assert.Equal(roomCheck.Payload, reopenedRoom.AvailableActions.Single().Payload);
        var reopenedFlow = reopenedCover.AvailableActions.Single(a => a.Id == flow.Id).LinkedFlowDefinition;
        var reopenedCheckNode = reopenedFlow.Nodes.Single(n => n.ActionId == check.Id);
        Assert.Equal(success.Id, reopenedFlow.Nodes.Single(n => n.NodeId == reopenedCheckNode.Links.Single(l => l.RunWhen == LinkedActionRunWhen.OnSuccess).TargetNodeId).ActionId);
        Assert.Equal(failure.Id, reopenedFlow.Nodes.Single(n => n.NodeId == reopenedCheckNode.Links.Single(l => l.RunWhen == LinkedActionRunWhen.OnFailure).TargetNodeId).ActionId);
        ReopenCheck(reopened, reopenedCover, reopenedCover.AvailableActions.Single(a => a.Id == check.Id));
        EditAppearance(reopenedActor, reopened, "0", "2.5");
        exporter.SaveProjectModel(path, reopened);
        exporter.ExportCleanProjectV1(path, reopened);

        var runtimePath = Path.Combine(folder, "GameRuntimeJson", "Room", room.Id.ToString("D").ToUpperInvariant() + ".runtime.json");
        using var runtime = JsonDocument.Parse(File.ReadAllText(runtimePath));
        var runtimeCheck = runtime.RootElement.GetProperty("availableGameActions").EnumerateArray().Single(a => a.GetProperty("id").GetGuid() == roomCheck.Id);
        Assert.Equal("CheckReach", runtimeCheck.GetProperty("actionType").GetString());
        Assert.Equal("checkReach", runtimeCheck.GetProperty("payload").GetProperty("$payloadType").GetString());
        Assert.Equal(actor.ObjectId.ToString("D"), runtimeCheck.GetProperty("payload").GetProperty("actor").GetString());
        Assert.Equal(linked.ObjectId.ToString("D"), runtimeCheck.GetProperty("payload").GetProperty("target").GetString());
        using var runtimeActor = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "GameRuntimeJson", "GameObject", actor.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
        var appearance = runtimeActor.RootElement.GetProperty("appearance");
        Assert.Equal(0, appearance.GetProperty("horizontalReach").GetDouble());
        Assert.Equal(2.5, appearance.GetProperty("verticalReach").GetDouble());
        Assert.Equal(2, appearance.GetProperty("objectHeightUnits").GetInt32());
        using var runtimeCover = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "GameRuntimeJson", "GameObject", cover.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
        Assert.Equal(6, runtimeCover.RootElement.GetProperty("appearance").GetProperty("heightInRoom").GetInt32());
        Assert.Equal(1, runtimeCover.RootElement.GetProperty("appearance").GetProperty("objectHeightUnits").GetInt32());
        Assert.False(runtimeCover.RootElement.GetProperty("appearance").TryGetProperty("authoredBaseHeightInRoom", out _));
        using var runtimeLinked = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "GameRuntimeJson", "GameObject", linked.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
        Assert.Equal(9, runtimeLinked.RootElement.GetProperty("appearance").GetProperty("heightInRoom").GetInt32());
        Assert.False(runtimeCover.RootElement.GetProperty("appearance").TryGetProperty("horizontalReach", out _));
        Assert.False(runtimeCover.RootElement.GetProperty("appearance").TryGetProperty("verticalReach", out _));
        var runtimeNodes = runtimeCover.RootElement.GetProperty("availableGameActions").EnumerateArray()
            .Single(a => a.GetProperty("id").GetGuid() == flow.Id).GetProperty("payload").GetProperty("linkedActions").EnumerateArray().ToList();
        var runtimeCheckNode = runtimeNodes.Single(n => n.GetProperty("actionId").GetGuid() == check.Id);
        var successNodeId = runtimeCheckNode.GetProperty("onSuccessNodeIds").EnumerateArray().Single().GetInt32();
        var failureNodeId = runtimeCheckNode.GetProperty("onFailureNodeIds").EnumerateArray().Single().GetInt32();
        Assert.Equal(success.Id, runtimeNodes.Single(n => n.GetProperty("nodeId").GetInt32() == successNodeId).GetProperty("actionId").GetGuid());
        Assert.Equal(failure.Id, runtimeNodes.Single(n => n.GetProperty("nodeId").GetInt32() == failureNodeId).GetProperty("actionId").GetGuid());
        var runtimeFiles = Directory.GetFiles(Path.Combine(folder, "GameRuntimeJson"), "*.json", SearchOption.AllDirectories);
        Assert.DoesNotContain(runtimeFiles.Select(File.ReadAllText), text => text.Contains("reachableFlag", StringComparison.OrdinalIgnoreCase));
        output.WriteLine($"Actual Appearance/action/Linked Actions dialogs; saved, reopened and clean-exported: {path}");
    });

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData("0", true, 0d)]
    [InlineData("1.25", true, 1.25d)]
    [InlineData("-1", false, null)]
    [InlineData("NaN", false, null)]
    [InlineData("Infinity", false, null)]
    [InlineData("1e999", false, null)]
    [InlineData("bad", false, null)]
    public void InteractionReach_OptionalInputDistinguishesZeroMissingAndInvalid(string? text, bool valid, double? expected)
    {
        Assert.Equal(valid, InteractionReachSettings.TryParse(text, out var value));
        Assert.Equal(expected, value);
    }

    [Fact]
    public void CheckReach_NewLinkedActionUsesOwnerDefaultAndCloneRemapsOnlyInternalReferences() => OnSta(() =>
    {
        var owner = new GameObject
        {
            Name = "Cover",
            HeightInRoom = 6,
            ContainedObjects = [new GameObject { Name = "Handle", IsPartOfParent = true, HeightInRoom = 7 }]
        };
        var project = Project(new Room { Name = "Room" });
        project.BaseObjects.Add(owner);
        ScopeHierarchy.AttachParents(project);
        owner.ApplyReachDefaults(0, 2);
        var flow = new CommandAction { Name = "Interaction", ActionType = CommandActionType.LinkedActions };
        owner.AvailableActions.Add(flow);
        var dialog = new LinkedActionTreeEditorDialog(owner.Name, flow, owner.AvailableActions,
            new GamePropertyPickerContext(project, owner, PropertyResolutionScope.Object, _ => []));
        Show(dialog, () =>
        {
            var tree = (TreeView)dialog.FindName("FlowTree");
            var entry = Descendants(tree).OfType<TreeViewItem>().Single(i => i.DataContext is LinkedActionTreeEditorDialog.TreeNode { IsEntryLink: true });
            entry.IsSelected = true;
            Exception? nestedFailure = null;
            dialog.Dispatcher.BeginInvoke(new Action(() =>
            {
                var creator = dialog.OwnedWindows.OfType<NewLinkedActionDialog>().Single();
                try
                {
                    ((TextBox)creator.FindName("NameTextBox")).Text = "New reach check";
                    ((ComboBox)creator.FindName("TypeComboBox")).SelectedItem = CommandActionType.CheckReach;
                    Click(creator, "Add");
                }
                catch (Exception ex) { nestedFailure = ex; creator.Close(); }
            }));
            ((Button)dialog.FindName("AddNewButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (nestedFailure is not null) ExceptionDispatchInfo.Capture(nestedFailure).Throw();
            Click(dialog, "Save");
        });
        var created = owner.AvailableActions.Single(a => a.ActionType == CommandActionType.CheckReach);
        Assert.Equal(new CheckReachPayload("CurrentPlayer", "ThisObject"), created.Payload);
        var externalActor = Guid.NewGuid().ToString("D");
        owner.AvailableActions.Add(new CommandAction { Name = "Internal identities", ActionType = CommandActionType.CheckReach,
            Payload = new CheckReachPayload(owner.ObjectId.ToString("D"), owner.ContainedObjects[0].ObjectId.ToString("D")) });
        owner.AvailableActions.Add(new CommandAction { Name = "External actor", ActionType = CommandActionType.CheckReach,
            Payload = new CheckReachPayload(externalActor, "ThisObject") });
        var clone = Assert.IsType<GameObject>(typeof(MainWindowViewModel).GetMethod("CloneTemplateObject", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [owner]));
        var internalReach = Assert.IsType<CheckReachPayload>(clone.AvailableActions.Single(a => a.Name == "Internal identities").Payload);
        Assert.Equal(clone.ObjectId.ToString("D"), internalReach.Actor);
        Assert.Equal(clone.ContainedObjects[0].ObjectId.ToString("D"), internalReach.Target);
        Assert.Equal(new CheckReachPayload(externalActor, "ThisObject"), clone.AvailableActions.Single(a => a.Name == "External actor").Payload);
        Assert.Equal(0d, clone.HorizontalReach);
        Assert.Equal(2d, clone.VerticalReach);
        Assert.Equal(6, clone.HeightInRoom);
        Assert.Equal(7, Assert.Single(clone.ContainedObjects).HeightInRoom);
    });

    [Fact]
    public void CheckReach_ReopeningMissingAndUnresolvedReferencesDoesNotRetarget() => OnSta(() =>
    {
        var owner = new GameObject { Name = "Owner" };
        var project = Project(new Room { GameObjects = [owner] });
        ScopeHierarchy.AttachParents(project);
        foreach (var payload in new[] { new CheckReachPayload(), new CheckReachPayload("PrimarySelection", Guid.NewGuid().ToString("D")) })
        {
            var action = new CommandAction { Name = "Saved check", ActionType = CommandActionType.CheckReach, Payload = payload };
            var dialog = ActionDialog(project, owner, action);
            Show(dialog, () =>
            {
                Assert.Equal(payload.Actor, ((ComboBox)dialog.FindName("ReachActorComboBox")).SelectedValue);
                Assert.Equal(payload.Target, ((ComboBox)dialog.FindName("ReachTargetComboBox")).SelectedValue);
                Click(dialog, "Cancel");
            }, accepted: false);
            Assert.Equal(payload, action.Payload);
        }
    });

    [Fact]
    public void CheckReach_InlineSequenceMappingAndSnapshotPreserveExplicitIdentity()
    {
        var payload = new CheckReachPayload(Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"));
        var action = new CommandAction { Name = "Delayed recheck", ActionType = CommandActionType.CheckReach, Payload = payload };
        Assert.IsType<CheckReachPayload>(action.CreatePayloadSnapshot());
        var inline = JsonExportService.ToCommandActionDtoForSequence(action, []);
        Assert.IsType<ProjectCheckReachActionPayloadDto>(inline.Payload);
        Assert.Equal(payload, JsonExportService.ToCommandActionModel(inline).Payload);
        Assert.Contains("currentAction.horizontalDistance", action.GetReferenceTokens());
    }

    [Fact]
    public void InteractionReach_ZeroOnlyAppearanceRoundTripsWhileLegacyOmissionStaysAbsent()
    {
        var zero = new GameObject { Name = "Zero only", HorizontalReach = 0 };
        var legacy = new GameObject { Name = "Legacy" };
        var project = Project(new Room { Name = "Room", GameObjects = [zero, legacy] });
        var folder = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "ZeroReach.sbe.json");
            var exporter = new JsonExportService();
            exporter.SaveProjectModel(path, project);
            var reopened = Assert.IsType<ProjectModel>(exporter.TryLoadProjectModel(path));
            var objects = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects;
            Assert.Equal(0d, objects.Single(o => o.Name == zero.Name).HorizontalReach);
            Assert.Null(objects.Single(o => o.Name == zero.Name).VerticalReach);
            Assert.Null(objects.Single(o => o.Name == legacy.Name).HorizontalReach);
            Assert.Empty(objects.Single(o => o.Name == legacy.Name).Variables);
            exporter.ExportCleanProjectV1(path, reopened);
            using var runtimeZero = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "GameRuntimeJson", "GameObject", zero.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            var appearance = runtimeZero.RootElement.GetProperty("appearance");
            Assert.Equal(0, appearance.GetProperty("horizontalReach").GetDouble());
            Assert.False(appearance.TryGetProperty("verticalReach", out _));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void InteractionReach_InheritedFirstValueAndShareEditsKeepActorsIndependentAndSurviveExport()
    {
        var definition = new GameObject { Name = "Actor Base" };
        definition.ApplyReachDefaults(2, 3);
        var first = new GameObject { Name = "Actor A", LinkedBaseObjectId = definition.ObjectId };
        var second = new GameObject { Name = "Actor B", LinkedBaseObjectId = definition.ObjectId };
        var room = new Room { Name = "Reach inheritance", GameObjects = [first, second],
            Variables = [new GamePropertyDefinition { Name = "SharedReach", DefaultValue = "4", ValueRestriction = GamePropertyValueRestriction.Numeric }] };
        var project = Project(room);
        project.BaseObjects.Add(definition);
        ScopeHierarchy.AttachParents(project);
        var context = new TreeContextInteractionServiceStub
        {
            ChooseVariableHandler = (choices, _, _, _) => (true, choices.Single(c => c.OwnerVariable == "SharedReach").Value)
        };
        var vm = MainWindowViewModelTestHarness.CreateViewModel(project, context, new ProjectUiServiceStub());
        Assert.True(vm.SaveInstancePropertyValue(PropertyNode(project, first, "horizontalReach"), "0"));
        Assert.Empty(second.Variables);
        Assert.Equal("2", definition.Variables.Single(p => p.Name == "horizontalReach").DefaultValue);
        var shareNode = PropertyNode(project, first, "verticalReach");
        var root = Assert.IsType<ProjectRootNodeViewModel>(shareNode.VariablesContainer.Parent);
        root.Children.Add(shareNode.VariablesContainer);
        vm.HierarchyRoots.Add(root);
        Assert.True(vm.ExecuteTreeContextAction("share-game-property", shareNode));
        var localShared = first.Variables.Single(p => p.Name == "verticalReach");
        Assert.NotNull(localShared.SharedVariableId);
        Assert.Null(definition.Variables.Single(p => p.Name == "verticalReach").SharedVariableId);
        Assert.Empty(second.Variables);
        Assert.Empty(GamePropertySourceResolver.EnumerateCatalogNameCollisions(project));
        var source = GamePropertySourceResolver.Enumerate(project).Single(p => p.OwnerId == first.ObjectId && p.Property.Name == "horizontalReach");
        Assert.Equal("0", source.Property.DefaultValue);
        Assert.True(source.CanWrite);

        var folder = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "ReachInheritance.sbe.json");
            var exporter = new JsonExportService();
            exporter.SaveProjectModel(path, project);
            var loaded = Assert.IsType<ProjectModel>(exporter.TryLoadProjectModel(path));
            var objects = loaded.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects;
            Assert.Equal("0", objects[0].Variables.Single(p => p.Name == "horizontalReach").DefaultValue);
            Assert.Equal(localShared.SharedVariableId, objects[0].Variables.Single(p => p.Name == "verticalReach").SharedVariableId);
            Assert.Empty(objects[1].Variables);
            exporter.ExportCleanProjectV1(path, loaded);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void InteractionReach_AppearanceReopenPreservesOrdinaryComputedAndLiteralInputs() => OnSta(() =>
    {
        var obj = new GameObject { Name = "Actor" };
        obj.ApplyReachDefaults(1, 2);
        var horizontal = obj.Variables.Single(p => p.Name == "horizontalReach");
        horizontal.DefaultValue = "5";
        var vertical = obj.Variables.Single(p => p.Name == "verticalReach");
        var computation = new ProjectGamePropertyComputationDto
        {
            OutputType = "Numeric", Expression = new ProjectGamePropertyExpressionDto { Kind = "literal", Value = 2d }
        };
        vertical.Computation = computation;
        var room = new Room { Name = "Room", GameObjects = [obj] };
        var project = Project(room);
        ScopeHierarchy.AttachParents(project);
        EditAppearance(obj, project, "3", "4");
        Assert.Equal("5", horizontal.DefaultValue);
        Assert.Same(computation, obj.Variables.Single(p => p.Name == "verticalReach").Computation);
        Assert.Equal("2", vertical.DefaultValue);
        var folder = Path.Combine(Path.GetTempPath(), "StoryboardDesigner.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "ComputedReach.sbe.json");
            var exporter = new JsonExportService();
            exporter.SaveProjectModel(path, project);
            var reopened = Assert.IsType<ProjectModel>(exporter.TryLoadProjectModel(path));
            var restored = reopened.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects.Single();
            Assert.Equal("literal", restored.Variables.Single(p => p.Name == "verticalReach").Computation!.Expression!.Kind);
            exporter.ExportCleanProjectV1(path, reopened);
            using var runtime = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "GameRuntimeJson", "GameObject", obj.ObjectId.ToString("D").ToUpperInvariant() + ".runtime.json")));
            var property = runtime.RootElement.GetProperty("gameProperties").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "verticalReach");
            Assert.Equal(2d, property.GetProperty("computation").GetProperty("expression").GetProperty("value").GetDouble());
        }
        finally { Directory.Delete(folder, true); }
    });

    [Fact]
    public void CheckReach_RequiredReferenceAndInvalidDefaultsUseNormalValidation()
    {
        var room = new Room { Name = "Room" };
        var project = Project(room);
        var action = new CommandAction { Name = "Missing target", ActionType = CommandActionType.CheckReach };
        var context = ValidationRuleTestContext.Create(project) with { CandidateNode = new ValidationActionCandidateNode(action, room, "Room") };
        Assert.NotEmpty(new CheckReachPayloadRule().Evaluate(context));
        action.Payload = new CheckReachPayload("PrimarySelection", "ThisObject");
        Assert.NotEmpty(new CheckReachPayloadRule().Evaluate(context));
        var obj = new GameObject { Name = "Invalid actor", HorizontalReach = -1, VerticalReach = double.NaN };
        Assert.Equal(2, new InteractionReachDefaultsRule().Evaluate(context with { CandidateNode = obj }).Count());
        Assert.Throws<ArgumentOutOfRangeException>(() => obj.ApplyReachDefaults(double.PositiveInfinity, 0));
    }

    [Fact]
    public void CarryObject_AllowsOmittedOrPartialOverridesAndValidatesSuppliedReferences()
    {
        var room = new Room { Name = "Room" };
        var project = Project(room);
        var action = new CommandAction { Name = "Carry item", ActionType = CommandActionType.CarryObject };
        var context = ValidationRuleTestContext.Create(project) with
        {
            CandidateNode = new ValidationActionCandidateNode(action, room, "Room")
        };

        Assert.Empty(new CarryObjectPayloadRule().Evaluate(context));

        var pointId = Guid.NewGuid();
        var directionId = Guid.NewGuid();
        var carrier = new GameObject
        {
            Name = "Carrier",
            CarryAttachmentPoints = [new CarryAttachmentPoint { Id = pointId, Name = "Right hand" }],
            CarryAttachmentDirections = [new CarryAttachmentDirection { Id = directionId, Name = "Forward" }]
        };
        project.GameObjects.Add(carrier);
        action.Payload = new CarryObjectPayload(null, null, new CarryAttachmentSelection(pointId, directionId));
        context = ValidationRuleTestContext.Create(project) with
        {
            CandidateNode = new ValidationActionCandidateNode(action, room, "Room")
        };
        Assert.Empty(new CarryObjectPayloadRule().Evaluate(context));

        action.Payload = new CarryObjectPayload(null, null, new CarryAttachmentSelection(pointId, null));
        context = ValidationRuleTestContext.Create(project) with
        {
            CandidateNode = new ValidationActionCandidateNode(action, room, "Room")
        };
        Assert.Empty(new CarryObjectPayloadRule().Evaluate(context));

        action.Payload = new CarryObjectPayload(null, null, new CarryAttachmentSelection(null, directionId));
        context = ValidationRuleTestContext.Create(project) with
        {
            CandidateNode = new ValidationActionCandidateNode(action, room, "Room")
        };
        Assert.Empty(new CarryObjectPayloadRule().Evaluate(context));

        var otherCarrier = new GameObject
        {
            Name = "Other carrier",
            CarryAttachmentDirections = [new CarryAttachmentDirection { Id = Guid.NewGuid(), Name = "Forward" }]
        };
        project.GameObjects.Add(otherCarrier);
        var invalidDirection = otherCarrier.CarryAttachmentDirections.Single().Id;
        action.Payload = new CarryObjectPayload(null, null, new CarryAttachmentSelection(pointId, invalidDirection));
        context = ValidationRuleTestContext.Create(project) with
        {
            CandidateNode = new ValidationActionCandidateNode(action, room, "Room")
        };
        Assert.Contains(new CarryObjectPayloadRule().Evaluate(context), issue =>
            issue.Description.Contains("same carrier", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CarryAttachmentDefaultDirection_MustBelongToItsActor()
    {
        var directionId = Guid.NewGuid();
        var actor = new GameObject
        {
            Name = "Carrier",
            CarryAttachmentDirections = [new CarryAttachmentDirection { Id = directionId, Name = "Forward" }],
            CarryAttachmentPoints = [new CarryAttachmentPoint { Name = "Right hand", DefaultAttachmentDirectionId = directionId }]
        };
        var context = ValidationRuleTestContext.Create(Project(new Room { Name = "Room" })) with { CandidateNode = actor };
        Assert.Empty(new CarryAttachmentDefaultsRule().Evaluate(context));

        actor.CarryAttachmentPoints[0].DefaultAttachmentDirectionId = Guid.NewGuid();
        Assert.Contains(new CarryAttachmentDefaultsRule().Evaluate(context), issue =>
            issue.Description.Contains("same actor", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CarryObject_ActualDialogSavesOmittedPointOnlyDirectionOnlyAndFullOverrides() => OnSta(() =>
    {
        var pointId = Guid.NewGuid();
        var directionId = Guid.NewGuid();
        var carrier = new GameObject
        {
            Name = "Carrier",
            CarryAttachmentPoints = [new CarryAttachmentPoint { Id = pointId, Name = "Right hand" }],
            CarryAttachmentDirections = [new CarryAttachmentDirection { Id = directionId, Name = "Forward" }]
        };
        var room = new Room { Name = "Room" };
        var project = Project(room);
        project.GameObjects.Add(carrier);
        ScopeHierarchy.AttachParents(project);
        foreach (var (pointOverride, directionOverride) in new (Guid? Point, Guid? Direction)[]
                 { (null, null), (pointId, null), (null, directionId), (pointId, directionId) })
        {
            var action = new CommandAction { Name = "Carry item", ActionType = CommandActionType.CarryObject };
            var dialog = ActionDialog(project, room, action);
            Show(dialog, () =>
            {
                var editorBorder = (Border)dialog.FindName("ActionSpecificEditorBorder");
                var pointInput = (ComboBox)dialog.FindName("CarryAttachmentPointComboBox");
                var directionInput = (ComboBox)dialog.FindName("CarryAttachmentDirectionComboBox");
                Assert.Equal(Visibility.Visible, editorBorder.Visibility);
                Assert.Equal(Visibility.Visible, pointInput.Visibility);
                Assert.Equal(Visibility.Visible, directionInput.Visibility);
                Assert.False(pointInput.IsEditable);
                Assert.Contains(pointInput.Items.Cast<object>(), choice => (Guid)choice.GetType().GetProperty("Id")!.GetValue(choice)! == pointId);

                if (pointOverride.HasValue) pointInput.SelectedValue = pointOverride.Value;
                if (directionOverride.HasValue) directionInput.SelectedValue = directionOverride.Value;
                Click(dialog, "Save");
            });

            var payload = Assert.IsType<CarryObjectPayload>(action.Payload);
            Assert.Null(payload.Actor);
            Assert.Null(payload.Item);
            if (!pointOverride.HasValue && !directionOverride.HasValue)
            {
                Assert.Null(payload.CarryAttachment);
            }
            else
            {
                Assert.Equal(pointOverride, payload.CarryAttachment?.AttachmentPointId);
                Assert.Equal(directionOverride, payload.CarryAttachment?.AttachmentDirectionId);
            }
        }
    });

    private static ProjectModel Project(Room room) => new()
    {
        Name = "InteractionReach",
        Planets = [new Planet { Name = "Planet", Countries = [new Country { Name = "Country", Areas = [new Area { Name = "Area", Rooms = [room] }] }] }]
    };

    private static GamePropertyNodeViewModel PropertyNode(ProjectModel project, GameObject instance, string name)
    {
        var parent = new ProjectRootNodeViewModel(project);
        var method = typeof(MainWindowViewModel).GetMethod("CreateVariablesNode", BindingFlags.NonPublic | BindingFlags.Static)!;
        var container = Assert.IsType<GamePropertiesContainerNodeViewModel>(method.Invoke(null,
            [parent, instance, instance.Variables, PropertyResolutionScope.Object, null, null]));
        return container.Children.OfType<GamePropertyNodeViewModel>().Single(n => n.Variable.Name == name);
    }

    private static void EditAppearance(GameObject obj, ProjectModel project, string horizontal, string vertical, int? objectHeightUnits = null, int? heightInRoom = null)
    {
        var vm = MainWindowViewModelTestHarness.CreateViewModel(project, new TreeContextInteractionServiceStub(), new ProjectUiServiceStub());
        var request = (ObjectBasicPropertiesEditRequest)typeof(MainWindowViewModel)
            .GetMethod("CreateObjectBasicPropertiesEditRequest", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(vm, [obj, obj.Name, obj.NameInGame, obj.Description, Array.Empty<GameObject>(), "objects", true, false])!;
        var settings = new GameObjectSettingsDialog(request);
        Show(settings, () =>
        {
            Exception? nestedFailure = null;
            settings.Dispatcher.BeginInvoke(new Action(() =>
            {
                var appearance = settings.OwnedWindows.OfType<ObjectImageVariantsDialog>().Single();
                try
                {
                    ((TextBox)appearance.FindName("HorizontalReachTextBox")).Text = horizontal;
                    ((TextBox)appearance.FindName("VerticalReachTextBox")).Text = vertical;
                    if (objectHeightUnits.HasValue) ((TextBox)appearance.FindName("ObjectHeightUnitsTextBox")).Text = objectHeightUnits.Value.ToString();
                    if (heightInRoom.HasValue) ((TextBox)appearance.FindName("HeightInRoomTextBox")).Text = heightInRoom.Value.ToString();
                    Click(appearance, "Save");
                }
                catch (Exception ex) { nestedFailure = ex; appearance.Close(); }
            }));
            ((Button)settings.FindName("ManageImageVariantsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (nestedFailure is not null) ExceptionDispatchInfo.Capture(nestedFailure).Throw();
            Click(settings, "Save");
        });
        // Use the same apply operation as the object-settings workflow.
        typeof(MainWindowViewModel).GetMethod("ApplyObjectBasicProperties", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [obj, obj.Name, settings.Values]);
    }

    private static CommandAction EditNewCheck(ProjectModel project, ScopeNodeBase owner, string? actor = null, string? target = null)
    {
        var action = new CommandAction { Name = "Check reach", NoVerbLinkage = true };
        var dialog = ActionDialog(project, owner, action);
        Show(dialog, () =>
        {
            var types = Descendants(dialog).OfType<ComboBox>().Single(c => c.ItemsSource == CommandActionTypeValues.All);
            types.SelectedItem = CommandActionType.CheckReach;
            var actorInput = (ComboBox)dialog.FindName("ReachActorComboBox");
            var targetInput = (ComboBox)dialog.FindName("ReachTargetComboBox");
            Assert.Equal("CurrentPlayer", actorInput.SelectedValue);
            Assert.Equal(owner is GameObject ? "ThisObject" : "", targetInput.SelectedValue);
            if (actor is not null) actorInput.SelectedValue = actor;
            if (target is not null) targetInput.SelectedValue = target;
            Click(dialog, "Save");
        });
        return action;
    }

    private static void ReopenCheck(ProjectModel project, ScopeNodeBase owner, CommandAction action)
    {
        var expected = action.Payload;
        var dialog = ActionDialog(project, owner, action);
        Show(dialog, () => Click(dialog, "Save"));
        Assert.Equal(expected, action.Payload);
    }

    private static RoomActionEditorDialog ActionDialog(ProjectModel project, ScopeNodeBase owner, CommandAction action)
    {
        var choices = project.Planets.Single().Countries.Single().Areas.Single().Rooms.Single().GameObjects
            .Select(o => new MaterializeSourceObjectChoiceItem { ObjectId = o.ObjectId, SourceObject = o, DisplayName = o.Name, SourceCategory = "Current Room" }).ToList();
        return new RoomActionEditorDialog(action, owner is GameObject ? PropertyResolutionScope.Object : PropertyResolutionScope.Room,
            new GamePropertyPickerContext(project, owner, PropertyResolutionScope.Object, _ => []), [], choices, []);
    }

    private static void EditFlow(ProjectModel project, GameObject owner, CommandAction flow, CommandAction check, CommandAction success, CommandAction failure)
    {
        var dialog = new LinkedActionTreeEditorDialog(owner.Name, flow, owner.AvailableActions,
            new GamePropertyPickerContext(project, owner, PropertyResolutionScope.Object, _ => []));
        Show(dialog, () =>
        {
            var tree = (TreeView)dialog.FindName("FlowTree");
            Add(t => t.IsEntryLink, check);
            Select(t => t.Kind == LinkedActionTreeEditorDialog.NodeKind.Branch && t.ParentAction?.Id == check.Id && t.RunWhen == LinkedActionRunWhen.Always);
            ((Button)dialog.FindName("RunConditionalButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Add(t => t.ParentAction?.Id == check.Id && t.RunWhen == LinkedActionRunWhen.OnSuccess, success);
            Add(t => t.ParentAction?.Id == check.Id && t.RunWhen == LinkedActionRunWhen.OnFailure, failure);
            Click(dialog, "Save");

            void Select(Func<LinkedActionTreeEditorDialog.TreeNode, bool> predicate)
            {
                dialog.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                dialog.UpdateLayout();
                foreach (var container in Descendants(tree).OfType<TreeViewItem>().ToList()) container.IsExpanded = true;
                dialog.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
                dialog.UpdateLayout();
                var item = Descendants(tree).OfType<TreeViewItem>().Single(i => i.DataContext is LinkedActionTreeEditorDialog.TreeNode node && predicate(node));
                item.IsSelected = true;
            }
            void Add(Func<LinkedActionTreeEditorDialog.TreeNode, bool> predicate, CommandAction action)
            {
                Select(predicate);
                Exception? pickerFailure = null;
                dialog.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var picker = dialog.OwnedWindows.OfType<SelectLinkedActionDialog>().Single();
                    try
                    {
                        var list = (ListBox)picker.FindName("ActionsListBox");
                        list.SelectedItem = list.Items.Cast<object>().Single(item => ((CommandAction)item.GetType().GetProperty("Action")!.GetValue(item)!).Id == action.Id);
                        Click(picker, "Select");
                    }
                    catch (Exception ex) { pickerFailure = ex; picker.Close(); }
                }));
                ((Button)dialog.FindName("AddExistingButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (pickerFailure is not null) ExceptionDispatchInfo.Capture(pickerFailure).Throw();
            }
        });
    }

    private static void Show(Window dialog, Action edit, bool accepted = true)
    {
        Exception? failure = null;
        dialog.Loaded += (_, _) =>
        {
            try { edit(); }
            catch (Exception ex) { failure = ex; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        };
        var result = dialog.ShowDialog();
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
        Assert.Equal(accepted, result);
    }

    private static void Click(Window dialog, string text) => Descendants(dialog).OfType<Button>()
        .Single(b => b.Content as string == text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void OnSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { failure = ex; } }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "Reach authoring dialog did not complete.");
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
