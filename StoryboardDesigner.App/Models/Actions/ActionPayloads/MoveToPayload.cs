namespace StoryboardDesigner.App.Models;

public sealed record MoveToPayload(
    string? Actor = null,
    string? GoalMode = null,
    double? X = null,
    double? Y = null,
    string? Target = null,
    double? MaximumHorizontalDistanceCells = null,
    double? MaximumVerticalDistance = null,
    string? Side = null,
    string? Facing = null,
    string? MovementEffectKey = null,
    MovementTravelVisualizationMode? TravelVisualizationMode = null) : IActionPayload
{
    public CommandActionType ActionType => CommandActionType.MoveTo;
    public IReadOnlyList<string> GetReferenceTokens() =>
        StoryboardDesigner.App.Services.ActionManifestCatalog.GetOutputVariableTokens(ActionType);
    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields() => [];
}
