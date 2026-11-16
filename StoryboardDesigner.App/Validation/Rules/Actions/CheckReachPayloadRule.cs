using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Validation.Contracts;
using StoryboardDesigner.App.Validation.Execution;

namespace StoryboardDesigner.App.Validation.Rules.Actions;

/// <summary>Validates explicit reach references without treating selection as a target.</summary>
public sealed class CheckReachPayloadRule : IValidationRule
{
    public ValidationRuleMetadata Metadata { get; } = new("ACT-CHECK-REACH-001", "Check Reach Configuration", ValidationSeverity.Error, "Actions");
    public IReadOnlySet<ScopeNodeKind> SupportedCandidateScopeKinds { get; } = EmptyScopeNodeKindSet.Instance;
    public bool SupportsActionCandidates => true;

    public IEnumerable<ValidationIssue> Evaluate(ValidationRuleContext ruleContext)
    {
        if (!ActionRuleSupport.TryGetCandidateContext(ruleContext, out var context)
            || context.Action.ActionType != CommandActionType.CheckReach) yield break;
        var payload = context.Action.Payload as CheckReachPayload;
        var errors = new List<string>();
        if (payload is null || !CheckReachPayload.IsActorReference(payload.Actor)) errors.Add("Choose CurrentPlayer or an explicit actor UUID.");
        if (payload is null || !CheckReachPayload.IsTargetReference(payload.Target)) errors.Add("Choose ThisObject, CurrentPlayer, or an explicit target UUID; a target is required.");
        if (payload?.Target == "ThisObject" && ruleContext.CandidateNode is ValidationActionCandidateNode candidate
            && !CheckReachPayload.IsPhysicalOwner(candidate.OwnerScope))
            errors.Add("ThisObject requires a physical object action owner.");
        if (payload is not null)
        {
            foreach (var (label, reference) in new[] { ("actor", payload.Actor), ("target", payload.Target) })
                if (Guid.TryParse(reference, out var id) && !context.ObjectById.ContainsKey(id))
                    errors.Add($"The explicit reach {label} '{reference}' does not exist.");
        }
        foreach (var message in errors)
            yield return new ValidationIssue(Metadata.RuleId, Metadata.DefaultSeverity,
                ActionRuleSupport.BuildActionIssuePath(context.Path, context.Action), message);
    }
}
