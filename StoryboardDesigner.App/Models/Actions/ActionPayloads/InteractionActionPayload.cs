namespace StoryboardDesigner.App.Models;

/// <summary>
/// Stores the optional approach and interaction-reach settings for open, close, unlock, and lock actions.
/// </summary>
/// <param name="ActionType">The open, close, unlock, or lock action that owns these settings.</param>
/// <param name="AutomaticApproach">Whether an eligible direct player command approaches the resolved target. Omission means false.</param>
/// <param name="EnforceReach">Whether the action checks the physical player's interaction reach before execution. Omission means false.</param>
public sealed record InteractionActionPayload(
    CommandActionType ActionType,
    bool? AutomaticApproach = null,
    bool? EnforceReach = null) : IActionPayload
{
    /// <inheritdoc />
    public IReadOnlyList<string> GetScriptFields() => [];

    /// <inheritdoc />
    public IReadOnlyList<string> GetReferenceTokens() => [];
}
