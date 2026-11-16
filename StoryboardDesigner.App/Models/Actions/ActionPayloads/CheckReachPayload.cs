namespace StoryboardDesigner.App.Models;

/// <summary>Checks the current physical reach of an actor toward an explicitly authored target.</summary>
/// <param name="Actor">CurrentPlayer or the UUID of a physical actor.</param>
/// <param name="Target">ThisObject, CurrentPlayer, or the UUID of a physical target.</param>
public sealed record CheckReachPayload(string Actor = "CurrentPlayer", string Target = "") : IActionPayload
{
    /// <summary>The session player token or the concrete UUID of the reaching actor.</summary>
    public string Actor { get; init; } = Actor;

    /// <summary>The owner/player token or concrete UUID of the physical target.</summary>
    public string Target { get; init; } = Target;

    internal static CheckReachPayload ForOwner(IScopedAwareNode? owner) => new(Target: IsPhysicalOwner(owner) ? "ThisObject" : "");

    internal static bool IsPhysicalOwner(IScopedAwareNode? owner) => owner is GameObject obj
        && obj.EnumerateSelfAndAncestors().OfType<GameObject>()
            .All(part => part.ParentScope is not GameObject || part.IsPartOfParent);

    /// <summary>The explicit, read-only reach action.</summary>
    public CommandActionType ActionType => CommandActionType.CheckReach;

    public IReadOnlyList<string> GetReferenceTokens() => Services.ActionManifestCatalog.GetOutputVariableTokens(ActionType);
    public IReadOnlyList<(string FieldName, string Value)> GetScriptFields() => [];

    public static bool IsActorReference(string? value) => value == "CurrentPlayer" || IsObjectId(value);
    public static bool IsTargetReference(string? value) => value is "ThisObject" or "CurrentPlayer" || IsObjectId(value);
    private static bool IsObjectId(string? value) => Guid.TryParse(value, out var id) && id != Guid.Empty;
}
