namespace StoryboardDesigner.App.Models;

public sealed record StackRoomObjectOnAnotherPayload : IActionPayload
{
    public StackRoomObjectOnAnotherPayload(
        string movementEffectKey = MovementPresentationEffectKeys.DefaultMedium,
        bool? automaticApproach = null,
        bool? enforceReach = null)
    {
        MovementEffectKey = movementEffectKey?.Trim() ?? string.Empty;
        AutomaticApproach = automaticApproach;
        EnforceReach = enforceReach;
    }

    public CommandActionType ActionType => CommandActionType.StackRoomObjectOnAnother;

    public string MovementEffectKey { get; init; }

    public bool? AutomaticApproach { get; init; }

    public bool? EnforceReach { get; init; }

    public IReadOnlyList<string> GetReferenceTokens()
    {
        return StoryboardDesigner.App.Services.ActionManifestCatalog.GetOutputVariableTokens(ActionType);
    }

    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields()
    {
        return [];
    }
}
