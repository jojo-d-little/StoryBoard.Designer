namespace StoryboardDesigner.App.Models;

public sealed record DropCarriedObjectPayload(
    string? Actor = null,
    string? Item = null,
    string? DirectionToken = null,
    string? MovementEffectKey = null) : IActionPayload
{
    public CommandActionType ActionType => CommandActionType.DropCarriedObject;
    public IReadOnlyList<string> GetReferenceTokens() =>
        StoryboardDesigner.App.Services.ActionManifestCatalog.GetOutputVariableTokens(ActionType);
    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields() => [];
}
