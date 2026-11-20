using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.ViewModels;

namespace StoryboardDesigner.App.Tests;

public sealed class CarryObjectGlobalSettingsPersistenceTests
{
    [Fact]
    public void EditGlobalObjectBasicProperties_PreservesCarryListsWhenSettingsDialogCloses()
    {
        var initialPoint = new CarryAttachmentPoint { Name = "Existing hand", OffsetXPx = 4, OffsetYPx = 6 };
        var initialDirection = new CarryAttachmentDirection { Name = "Existing forward", RotationDegrees = 0 };
        var initialGrip = new CarryGripPoint { Name = "Existing handle", OffsetXPx = 8, OffsetYPx = 10 };
        var addedPoint = new CarryAttachmentPoint { Name = "Back", OffsetXPx = 20, OffsetYPx = 35, ElevationPx = 12 };
        var addedDirection = new CarryAttachmentDirection { Name = "Down", RotationDegrees = 90 };
        var addedGrip = new CarryGripPoint { Name = "Strap", OffsetXPx = 16, OffsetYPx = 18, ElevationPx = 5, RotationDegrees = -10 };
        var gameObject = new GameObject
        {
            Name = "Carrier",
            CarryAttachmentPoints = [initialPoint],
            CarryAttachmentDirections = [initialDirection],
            CarryGripPoints = [initialGrip]
        };
        var project = new ProjectModel { GlobalObjectScopeName = "Global Objects", GameObjects = [gameObject] };
        ObjectBasicPropertiesEditRequest? received = null;
        var treeContext = new TreeContextInteractionServiceStub
        {
            EditObjectBasicPropertiesHandler = initial =>
            {
                received = initial;
                return initial with
                {
                    CarryAttachmentPoints = [initialPoint, addedPoint],
                    CarryAttachmentDirections = [initialDirection, addedDirection],
                    CarryGripPoints = [initialGrip, addedGrip]
                };
            }
        };
        var viewModel = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());
        ScopeHierarchy.AttachParents(project);
        var rootNode = new ProjectRootNodeViewModel(project);
        var globalObjectsNode = new GlobalObjectsNodeViewModel(project, rootNode);
        var objectNode = new GlobalObjectNodeViewModel(gameObject, globalObjectsNode);

        var edited = viewModel.EditObjectBasicProperties(objectNode);

        Assert.True(edited);
        Assert.NotNull(received);
        Assert.Equal("Existing hand", Assert.Single(received!.CarryAttachmentPoints!).Name);
        Assert.Equal("Existing forward", Assert.Single(received.CarryAttachmentDirections!).Name);
        Assert.Equal("Existing handle", Assert.Single(received.CarryGripPoints!).Name);
        Assert.Equal(new[] { "Existing hand", "Back" }, gameObject.CarryAttachmentPoints.Select(point => point.Name));
        Assert.Equal(20, gameObject.CarryAttachmentPoints[1].OffsetXPx);
        Assert.Equal(12, gameObject.CarryAttachmentPoints[1].ElevationPx);
        Assert.Equal(new[] { "Existing forward", "Down" }, gameObject.CarryAttachmentDirections.Select(direction => direction.Name));
        Assert.Equal(new[] { "Existing handle", "Strap" }, gameObject.CarryGripPoints.Select(grip => grip.Name));
        Assert.Equal(-10, gameObject.CarryGripPoints[1].RotationDegrees);
    }
}
