using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Validation.Contracts;

namespace StoryboardDesigner.App.Validation.Rules.Objects;

/// <summary>Checks actor attachment default directions against that actor's authored directions.</summary>
public sealed class CarryAttachmentDefaultsRule : IValidationRule
{
    public ValidationRuleMetadata Metadata { get; } = new("OBJECT-CARRY-001", "Carry Attachment Defaults", ValidationSeverity.Error, "Objects");
    public IReadOnlySet<ScopeNodeKind> SupportedCandidateScopeKinds { get; } = new HashSet<ScopeNodeKind> { ScopeNodeKind.GameObject };

    public IEnumerable<ValidationIssue> Evaluate(ValidationRuleContext context)
    {
        if (context.CandidateNode is not GameObject gameObject)
        {
            yield break;
        }

        var directions = gameObject.CarryAttachmentDirections.Select(direction => direction.Id).ToHashSet();
        foreach (var point in gameObject.CarryAttachmentPoints)
        {
            if (point.DefaultAttachmentDirectionId is not Guid directionId)
            {
                continue;
            }

            if (directionId == Guid.Empty || !directions.Contains(directionId))
            {
                yield return new ValidationIssue(Metadata.RuleId, Metadata.DefaultSeverity,
                    $"{gameObject.Name} / {point.Name} / Default direction",
                    "The default direction must reference a direction authored on the same actor, or be blank.");
            }
        }
    }
}
