using System.Reflection;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;
using StoryboardDesigner.App.ViewModels;

namespace StoryboardDesigner.App.Tests;

public sealed class CarryObjectNewObjectConfigurationTests
{
    [Fact]
    public void ConfigureNewObject_PreservesCarryListsFromAppearanceEditor()
    {
        var seededPoint = new CarryAttachmentPoint { Name = "Seed point", OffsetXPx = 3, OffsetYPx = 5 };
        var seededDirection = new CarryAttachmentDirection { Name = "Seed direction", RotationDegrees = 90 };
        var seededGrip = new CarryGripPoint { Name = "Seed grip", OffsetXPx = 7, OffsetYPx = 9 };
        var editedPoint = new CarryAttachmentPoint { Name = "Hand", OffsetXPx = 20, OffsetYPx = 12, ElevationPx = 8 };
        var editedDirection = new CarryAttachmentDirection { Name = "Forward", RotationDegrees = 0 };
        var editedGrip = new CarryGripPoint { Name = "Handle", OffsetXPx = 6, OffsetYPx = 4, ElevationPx = 2, RotationDegrees = 15 };
        var target = new GameObject
        {
            Name = "Carrier",
            CarryAttachmentPoints = [seededPoint],
            CarryAttachmentDirections = [seededDirection],
            CarryGripPoints = [seededGrip]
        };
        var project = new ProjectModel { Name = "Carry configuration", GameObjects = [target] };
        ObjectBasicPropertiesEditRequest? received = null;
        var treeContext = new TreeContextInteractionServiceStub
        {
            EditObjectBasicPropertiesHandler = initial =>
            {
                received = initial;
                return initial with
                {
                    CarryAttachmentPoints = [editedPoint],
                    CarryAttachmentDirections = [editedDirection],
                    CarryGripPoints = [editedGrip]
                };
            }
        };
        var viewModel = MainWindowViewModelTestHarness.CreateViewModel(project, treeContext, new ProjectUiServiceStub());
        var method = typeof(MainWindowViewModel).GetMethod("TryConfigureNewObjectBeforeInsert", BindingFlags.Instance | BindingFlags.NonPublic)!;
        object?[] arguments = [target, new List<GameObject>(), Array.Empty<GameObject>(), target.Name, null];

        var configured = (bool)method.Invoke(viewModel, arguments)!;

        Assert.True(configured);
        Assert.Equal("Carrier", arguments[4]);
        Assert.NotNull(received);
        Assert.Equal("Seed point", Assert.Single(received!.CarryAttachmentPoints!).Name);
        Assert.Equal("Seed direction", Assert.Single(received.CarryAttachmentDirections!).Name);
        Assert.Equal("Seed grip", Assert.Single(received.CarryGripPoints!).Name);
        Assert.Equal(editedPoint.Name, Assert.Single(target.CarryAttachmentPoints).Name);
        Assert.Equal(editedPoint.OffsetXPx, target.CarryAttachmentPoints[0].OffsetXPx);
        Assert.Equal(editedDirection.Name, Assert.Single(target.CarryAttachmentDirections).Name);
        Assert.Equal(editedGrip.Name, Assert.Single(target.CarryGripPoints).Name);
        Assert.Equal(editedGrip.RotationDegrees, target.CarryGripPoints[0].RotationDegrees);
    }
}
