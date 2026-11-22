namespace StoryboardDesigner.App.Models;

public sealed record PushRoomObjectOnGridPayload : IActionPayload
{
    public PushRoomObjectOnGridPayload(
        string? actor = null,
        string? target = null,
        string? directionToken = null,
        string? destinationToken = null,
        int? distanceInCells = null,
        int defaultDistanceInCells = 1,
        string? movementEffectKey = null,
        MovementTravelVisualizationMode? travelVisualizationMode = null,
        bool? automaticApproach = null)
    {
        Actor = Normalize(actor);
        Target = Normalize(target);
        DirectionToken = Normalize(directionToken);
        DestinationToken = Normalize(destinationToken);
        DistanceInCells = distanceInCells is >= 1 ? distanceInCells : null;
        DefaultDistanceInCells = Math.Max(1, defaultDistanceInCells);
        MovementEffectKey = Normalize(movementEffectKey);
        TravelVisualizationMode = travelVisualizationMode;
        AutomaticApproach = automaticApproach;
    }

    public CommandActionType ActionType => CommandActionType.PushRoomObjectOnGrid;
    public string? Actor { get; init; }
    public string? Target { get; init; }
    public string? DirectionToken { get; init; }
    public string? DestinationToken { get; init; }
    public int? DistanceInCells { get; init; }
    public int DefaultDistanceInCells { get; init; }
    public string? MovementEffectKey { get; init; }
    public MovementTravelVisualizationMode? TravelVisualizationMode { get; init; }
    public bool? AutomaticApproach { get; init; }

    public IReadOnlyList<string> GetReferenceTokens() =>
        StoryboardDesigner.App.Services.ActionManifestCatalog.GetOutputVariableTokens(ActionType);

    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields() => [];

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
