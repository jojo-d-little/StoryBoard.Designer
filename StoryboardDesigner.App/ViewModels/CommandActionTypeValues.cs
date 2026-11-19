using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;

namespace StoryboardDesigner.App.ViewModels;

public static class CommandActionTypeValues
{
    public static IReadOnlyList<CommandActionType> All { get; } = AddConfiguredPushAction(
    [
        CommandActionType.LinkedActions,
        CommandActionType.Synonym,
        CommandActionType.EchoMessage,
        CommandActionType.NavigateDirection,
        CommandActionType.NavigateDirectionPreFlightCheck,
        CommandActionType.CheckCommandContext,
        CommandActionType.CheckReach,
        CommandActionType.NavigateToAdjacent,
        CommandActionType.MoveRoomObjectOnGrid,
        CommandActionType.MoveRoomObjectByPoints,
        CommandActionType.RotateRoomObjectOnGrid,
        CommandActionType.StackRoomObjectOnAnother,
        CommandActionType.AddObjectPresentationCue,
        CommandActionType.RemoveObjectPresentationCue,
        CommandActionType.CaptureObjectsOnObjectFootprint,
        CommandActionType.ReleaseObjectSet,
        CommandActionType.CheckObjectSetContainsObject,
        CommandActionType.NavigateObjectSetToAdjacent,
        CommandActionType.ClearObjectPresentationCues,
        CommandActionType.SetGameProperty,
        CommandActionType.CheckGameProperty,
        CommandActionType.PlaySoundEffect,
        CommandActionType.PutObjectInContainer,
        CommandActionType.RemoveObjectFromContainer,
        CommandActionType.OpenObject,
        CommandActionType.CloseObject,
        CommandActionType.UnlockObject,
        CommandActionType.LockObject,
        CommandActionType.SetActiveRoomObject,
        CommandActionType.SelectRoomObjectByPoint,
        CommandActionType.ClearRoomObjectSelections,
        CommandActionType.NextPhase,
        CommandActionType.PreviousPhase,
        CommandActionType.SetPhase,
        CommandActionType.TriggerParticleEffect,
        CommandActionType.ManageNarrativePhaseAmbientSounds,
        CommandActionType.StartTimer,
        CommandActionType.CancelTimer,
        CommandActionType.StartSequence,
        CommandActionType.CancelSequence,
        CommandActionType.InvokeProcedure,
        CommandActionType.MaterializeObjectCopy,
        CommandActionType.BuildCompositeByTarget,
        CommandActionType.BuildCompositeByParts,
        CommandActionType.BreakCompositeItem
    ]);

    public static IReadOnlyList<CommandActionType> LinkedFlowAllowed { get; } = AddConfiguredPushAction(
    [
        CommandActionType.LinkedActions,
        CommandActionType.EchoMessage,
        CommandActionType.NavigateDirection,
        CommandActionType.NavigateDirectionPreFlightCheck,
        CommandActionType.CheckCommandContext,
        CommandActionType.CheckReach,
        CommandActionType.NavigateToAdjacent,
        CommandActionType.MoveRoomObjectOnGrid,
        CommandActionType.MoveRoomObjectByPoints,
        CommandActionType.RotateRoomObjectOnGrid,
        CommandActionType.StackRoomObjectOnAnother,
        CommandActionType.AddObjectPresentationCue,
        CommandActionType.RemoveObjectPresentationCue,
        CommandActionType.CaptureObjectsOnObjectFootprint,
        CommandActionType.ReleaseObjectSet,
        CommandActionType.CheckObjectSetContainsObject,
        CommandActionType.NavigateObjectSetToAdjacent,
        CommandActionType.ClearObjectPresentationCues,
        CommandActionType.SetGameProperty,
        CommandActionType.CheckGameProperty,
        CommandActionType.PlaySoundEffect,
        CommandActionType.PutObjectInContainer,
        CommandActionType.RemoveObjectFromContainer,
        CommandActionType.OpenObject,
        CommandActionType.CloseObject,
        CommandActionType.UnlockObject,
        CommandActionType.LockObject,
        CommandActionType.SetActiveRoomObject,
        CommandActionType.SelectRoomObjectByPoint,
        CommandActionType.ClearRoomObjectSelections,
        CommandActionType.NextPhase,
        CommandActionType.PreviousPhase,
        CommandActionType.SetPhase,
        CommandActionType.TriggerParticleEffect,
        CommandActionType.ManageNarrativePhaseAmbientSounds,
        CommandActionType.StartTimer,
        CommandActionType.CancelTimer,
        CommandActionType.StartSequence,
        CommandActionType.CancelSequence,
        CommandActionType.InvokeProcedure,
        CommandActionType.MaterializeObjectCopy,
        CommandActionType.BuildCompositeByTarget,
        CommandActionType.BuildCompositeByParts,
        CommandActionType.BreakCompositeItem
    ]);

    private static IReadOnlyList<CommandActionType> AddConfiguredPushAction(IReadOnlyList<CommandActionType> values)
    {
        if (!ActionManifestCatalog.Actions.Any(definition =>
            string.Equals(definition.ActionType, nameof(CommandActionType.PushRoomObjectOnGrid), StringComparison.OrdinalIgnoreCase)))
        {
            return values;
        }

        var result = values.ToList();
        var moveIndex = result.IndexOf(CommandActionType.MoveRoomObjectOnGrid);
        result.Insert(moveIndex < 0 ? result.Count : moveIndex + 1, CommandActionType.PushRoomObjectOnGrid);
        return result;
    }
}
