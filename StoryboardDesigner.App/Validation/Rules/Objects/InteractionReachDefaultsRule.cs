using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Validation.Contracts;

namespace StoryboardDesigner.App.Validation.Rules.Objects;

/// <summary>Rejects invalid authored reach defaults without manufacturing missing capabilities.</summary>
public sealed class InteractionReachDefaultsRule : IValidationRule
{
    public ValidationRuleMetadata Metadata { get; } = new("OBJECT-REACH-001", "Interaction Reach Defaults", ValidationSeverity.Error, "Objects");
    public IReadOnlySet<ScopeNodeKind> SupportedCandidateScopeKinds { get; } = new HashSet<ScopeNodeKind> { ScopeNodeKind.GameObject };

    public IEnumerable<ValidationIssue> Evaluate(ValidationRuleContext context)
    {
        if (context.CandidateNode is not GameObject obj) yield break;
        foreach (var (label, value) in new[] { ("Horizontal Reach", obj.HorizontalReach), ("Vertical Reach", obj.VerticalReach) })
            if (!InteractionReachSettings.IsValid(value))
                yield return new ValidationIssue(Metadata.RuleId, Metadata.DefaultSeverity, $"{obj.Name} / {label}",
                    "Reach defaults must be finite nonnegative numbers, or blank. Zero permits contact only.");
        foreach (var property in obj.Variables.Where(property => InteractionReachSettings.IsReachKey(property.Name)
                     && property.Computation is null && !property.SharedVariableId.HasValue))
            if (!InteractionReachSettings.TryParse(property.DefaultValue, out var value) || value is null)
                yield return new ValidationIssue(Metadata.RuleId, Metadata.DefaultSeverity, $"{obj.Name} / {property.Name}",
                    "A literal reach game property must be a finite nonnegative number. Remove the property to omit the capability.");
    }
}
