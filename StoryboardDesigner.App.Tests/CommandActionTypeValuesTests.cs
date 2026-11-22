using StoryboardDesigner.App.ViewModels;

namespace StoryboardDesigner.App.Tests;

public sealed class CommandActionTypeValuesTests
{
    [Fact]
    public void ReleaseObjectSet_IsAvailableForInlineAndLinkedActions()
    {
        Assert.Contains(CommandActionType.ReleaseObjectSet, CommandActionTypeValues.All);
        Assert.Contains(CommandActionType.ReleaseObjectSet, CommandActionTypeValues.LinkedFlowAllowed);
    }

    [Fact]
    public void DeliveredPushAction_IsAvailableForInlineAndLinkedActions()
    {
        Assert.Contains(CommandActionType.PushRoomObjectOnGrid, CommandActionTypeValues.All);
        Assert.Contains(CommandActionType.PushRoomObjectOnGrid, CommandActionTypeValues.LinkedFlowAllowed);
    }

    [Fact]
    public void All_IncludesNavigateToAdjacent()
    {
        Assert.Contains(CommandActionType.NavigateToAdjacent, CommandActionTypeValues.All);
    }

    [Fact]
    public void All_IncludesMoveTo_WithoutMakingItAvailableInLinkedFlows()
    {
        Assert.Contains(CommandActionType.MoveTo, CommandActionTypeValues.All);
        Assert.DoesNotContain(CommandActionType.MoveTo, CommandActionTypeValues.LinkedFlowAllowed);
    }

    [Fact]
    public void LinkedFlowAllowed_IncludesNavigateToAdjacent()
    {
        Assert.Contains(CommandActionType.NavigateToAdjacent, CommandActionTypeValues.LinkedFlowAllowed);
    }

    [Fact]
    public void All_IncludesSetActiveRoomObject()
    {
        Assert.Contains(CommandActionType.SetActiveRoomObject, CommandActionTypeValues.All);
    }

    [Fact]
    public void LinkedFlowAllowed_IncludesSetActiveRoomObject()
    {
        Assert.Contains(CommandActionType.SetActiveRoomObject, CommandActionTypeValues.LinkedFlowAllowed);
    }

    [Fact]
    public void All_IncludesPointCommandActionTypes()
    {
        Assert.Contains(CommandActionType.SelectRoomObjectByPoint, CommandActionTypeValues.All);
        Assert.Contains(CommandActionType.MoveRoomObjectByPoints, CommandActionTypeValues.All);
        Assert.Contains(CommandActionType.ClearRoomObjectSelections, CommandActionTypeValues.All);
    }

    [Fact]
    public void LinkedFlowAllowed_IncludesPointCommandActionTypes()
    {
        Assert.Contains(CommandActionType.SelectRoomObjectByPoint, CommandActionTypeValues.LinkedFlowAllowed);
        Assert.Contains(CommandActionType.MoveRoomObjectByPoints, CommandActionTypeValues.LinkedFlowAllowed);
        Assert.Contains(CommandActionType.ClearRoomObjectSelections, CommandActionTypeValues.LinkedFlowAllowed);
    }
}
