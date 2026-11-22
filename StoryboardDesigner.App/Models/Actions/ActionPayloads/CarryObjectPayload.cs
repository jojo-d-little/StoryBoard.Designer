namespace StoryboardDesigner.App.Models;

public sealed record CarryObjectPayload(
    string? Actor,
    string? Item,
    CarryAttachmentSelection? CarryAttachment,
    bool? AutomaticApproach = null,
    bool? EnforceRoomPickupReach = null) : IActionPayload
{
    public CommandActionType ActionType => CommandActionType.CarryObject;
    public IReadOnlyList<string> GetReferenceTokens() =>
        StoryboardDesigner.App.Services.ActionManifestCatalog.GetOutputVariableTokens(ActionType);
    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields() => [];
}
