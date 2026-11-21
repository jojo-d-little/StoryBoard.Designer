using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Validation.Contracts;
using StoryboardDesigner.App.Validation.Execution;

namespace StoryboardDesigner.App.Validation.Rules.Actions;

/// <summary>Validates optional CarryObject attachment overrides when they are authored.</summary>
public sealed class CarryObjectPayloadRule : IValidationRule
{
    public ValidationRuleMetadata Metadata { get; } = new("ACT-CARRY-001", "Carry Object Attachment", ValidationSeverity.Error, "Actions");
    public IReadOnlySet<ScopeNodeKind> SupportedCandidateScopeKinds { get; } = EmptyScopeNodeKindSet.Instance;
    public bool SupportsActionCandidates => true;

    public IEnumerable<ValidationIssue> Evaluate(ValidationRuleContext ruleContext)
    {
        if (!ActionRuleSupport.TryGetCandidateContext(ruleContext, out var context)
            || context.Action.ActionType != CommandActionType.CarryObject)
        {
            yield break;
        }

        var errors = new List<string>();
        var payload = context.Action.Payload as CarryObjectPayload;
        var pointId = payload?.CarryAttachment?.AttachmentPointId;
        var directionId = payload?.CarryAttachment?.AttachmentDirectionId;
        if (pointId == Guid.Empty)
        {
            errors.Add("CarryObject attachment point override cannot be an empty UUID; leave it blank for automatic selection.");
        }
        if (directionId == Guid.Empty)
        {
            errors.Add("CarryObject direction override cannot be an empty UUID; leave it blank for automatic selection.");
        }

        var actor = payload?.Actor?.Trim();
        if (!string.IsNullOrWhiteSpace(actor)
            && !string.Equals(actor, "CurrentPlayer", StringComparison.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(actor, out var actorId))
            {
                errors.Add("CarryObject actor override must be CurrentPlayer or an object UUID.");
            }
            else if (!context.ObjectById.ContainsKey(actorId))
            {
                errors.Add($"CarryObject actor override '{actor}' does not exist in the project.");
            }
        }

        var item = payload?.Item?.Trim();
        if (!string.IsNullOrWhiteSpace(item)
            && !string.Equals(item, "ThisObject", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(item, "CurrentPlayer", StringComparison.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(item, out var itemId))
            {
                errors.Add("CarryObject item override must be ThisObject, CurrentPlayer, or an object UUID.");
            }
            else if (!context.ObjectById.ContainsKey(itemId))
            {
                errors.Add($"CarryObject item override '{item}' does not exist in the project.");
            }
        }
        if (string.Equals(item, "ThisObject", StringComparison.OrdinalIgnoreCase)
            && ruleContext.CandidateNode is ValidationActionCandidateNode candidate
            && !CheckReachPayload.IsPhysicalOwner(candidate.OwnerScope))
        {
            errors.Add("CarryObject item override ThisObject requires a physical object action owner.");
        }

        GameObject? pointOwner = null;
        GameObject? directionOwner = null;
        if (pointId.HasValue && pointId.Value != Guid.Empty)
        {
            pointOwner = context.ObjectById.Values.FirstOrDefault(gameObject =>
                gameObject.CarryAttachmentPoints.Any(point => point.Id == pointId));
            if (pointOwner is null)
            {
                errors.Add($"CarryObject attachment point '{pointId:D}' does not exist on a project object.");
            }
        }
        if (directionId.HasValue && directionId.Value != Guid.Empty)
        {
            directionOwner = context.ObjectById.Values.FirstOrDefault(gameObject =>
                gameObject.CarryAttachmentDirections.Any(direction => direction.Id == directionId.Value));
            if (directionOwner is null)
            {
                errors.Add($"CarryObject attachment direction '{directionId.Value:D}' does not exist on a project object.");
            }
        }
        if (pointOwner is not null && directionOwner is not null && pointOwner.ObjectId != directionOwner.ObjectId)
        {
            errors.Add("CarryObject attachment point and direction must belong to the same carrier.");
        }

        foreach (var message in errors)
        {
            yield return new ValidationIssue(Metadata.RuleId, Metadata.DefaultSeverity,
                ActionRuleSupport.BuildActionIssuePath(context.Path, context.Action), message);
        }
    }
}
