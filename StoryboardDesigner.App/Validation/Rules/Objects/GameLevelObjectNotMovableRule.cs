using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Validation.Contracts;

namespace StoryboardDesigner.App.Validation.Rules.Objects;

/// <summary>
/// Warns when a game-level (player) object does not have the Movable feature ticked. The Engine
/// treats unticked objects as fixed, so such a character cannot walk (Movable Feature
/// Consistency M5).
/// </summary>
public sealed class GameLevelObjectNotMovableRule : IValidationRule
{
    public IReadOnlySet<ScopeNodeKind> SupportedCandidateScopeKinds { get; } =
        new HashSet<ScopeNodeKind> { ScopeNodeKind.Global };

    public ValidationRuleMetadata Metadata { get; } = new(
        RuleId: "OBJ-023",
        Title: "Game-Level Object Not Movable",
        DefaultSeverity: ValidationSeverity.Warning,
        Category: "Objects");

    public IEnumerable<ValidationIssue> Evaluate(ValidationRuleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.CandidateNode is not ProjectModel project)
        {
            yield break;
        }

        foreach (var gameObject in project.GlobalScope.GameObjects)
        {
            if (gameObject.IsMovable)
            {
                continue;
            }

            var name = string.IsNullOrWhiteSpace(gameObject.Name) ? "(unnamed)" : gameObject.Name.Trim();
            yield return new ValidationIssue(
                Metadata.RuleId,
                Metadata.DefaultSeverity,
                $"Global / {name}",
                "This character is not Movable and cannot walk.",
                "Open the object's Settings and tick Movable in the Features grid.");
        }
    }
}
