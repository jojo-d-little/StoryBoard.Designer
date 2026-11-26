namespace StoryboardDesigner.App.Models;

public sealed record ContainerTransferPayload(
    string TargetContainerId,
    bool? AutomaticApproach = null,
    bool? EnforceReach = null) : IActionPayload
{
    public CommandActionType ActionType => CommandActionType.PutObjectInContainer;

    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields()
    {
        return [];
    }
}
