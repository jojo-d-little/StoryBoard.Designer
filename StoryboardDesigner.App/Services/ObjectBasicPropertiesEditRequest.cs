using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.ViewModels;
using Storyboard.Shared.RuntimeContracts.Enums;

namespace StoryboardDesigner.App.Services;

public sealed record StructuralPartPlacementEditItem(
    Guid ObjectId,
    string Name,
    int FootprintWidthCells,
    int FootprintHeightCells,
    string FootprintOrientation,
    StructuralPartPlacement Placement,
    int? StructuralPartRelativeRenderOrder = null,
    bool IsLinkedInstance = false,
    string PreviewImagePath = "",
    double PreviewImageScale = 1,
    double PreviewImageRotationDegrees = 0,
    double PreviewImageOffsetX = 0,
    double PreviewImageOffsetY = 0,
    double PreviewImageTransparency = 0);

/// <summary>Immutable values presented by the Game Object Settings editor.</summary>
/// <param name="InheritParentCueCategories">
/// Complete set of installed catalog cue categories inherited by an eligible direct parent-relative child;
/// null preserves the catalog-default representation for data not edited through the inheritance controls.
/// </param>
public sealed record ObjectBasicPropertiesEditRequest(
    string Name,
    string NameInGame,
    string ProducerNotes,
    bool IsInventoriable,
    int InventoryPointsDefaultValue,
    bool IsContainer,
    int ContainerPointsDefaultValue,
    bool IsCapacityPointShareDividerEnabled,
    int CapacityPointShareDividerDefaultValue,
    bool IsOpenable,
    bool IsOpenDefaultValue,
    bool IsLockable,
    bool IsLockedDefaultValue,
    bool IsActivatable,
    bool IsActiveDefaultValue,
    bool IsHidable,
    bool IsHiddenDefaultValue,
    bool IsQuantifiable,
    int Quantity,
    string QuantifiablePlacementDistributionMode,
    bool IsCompositeTarget,
    bool IsCompositeReversible,
    string CompositePartRequirementMode,
    int CompositeMinimumRequiredPartCount,
    List<Guid> CompositeRequiredPartObjectIds,
    IReadOnlyList<GameObjectSelectionOption> AvailableCompositePartOptions,
    string Description,
    string FullImagePath = "",
    double ImageRotationDegrees = 0,
    string ProjectFilePath = "",
    string PreferredImageSourceBucket = "objects",
    string LinkedEditNotice = "",
    IReadOnlyList<ObjectImageVariant>? ImageVariants = null,
    string ImageVariantChooserScript = "",
    IReadOnlyList<string>? ImageVariantChooserReferenceTokens = null,
    LockOperationRequirements? LockOperationRequirements = null,
    IReadOnlyList<GameObjectSelectionOption>? AvailableLockKeyOptions = null,
    List<CompositePartRequirement>? CompositeRequiredParts = null,
    string ObjectNameSynonyms = "",
    bool IsMovable = false,
    bool IsMovableDefaultValue = false,
    RuntimeObjectSpatialTypes SpatialType = RuntimeObjectSpatialTypes.SolidObject,
    int StackGroup = 0,
    int FootprintWidthCells = 1,
    int FootprintHeightCells = 1,
    string FootprintOrientation = "N",
    string FootprintCornerStyle = "rounded",
    string HeadingDirection = "N",
    int ObjectHeightUnits = 1,
    int HeightInRoom = 0,
    double? StackScaleStepOverride = null,
    double? MinStackScaleOverride = null,
    ObjectMovementRestrictions? MovementRestrictions = null,
    int ProjectRoomGridCellSize = 40,
    int ProjectRoomCanvasWidth = 800,
    int ProjectRoomCanvasHeight = 600,
    string LinkedBaseObjectName = "",
    PointLight? PointLight = null,
    LightOcclusion? LightOcclusion = null,
    bool IsPointLightEnabledDefaultValue = true,
    PointLightDefaults? PointLightDefaults = null,
    bool HideContainedObjects = true,
    bool? ShowWhenContained = null,
    double ImageTransparency = 0,
    IReadOnlyList<ObjectSoundEmitter>? SoundEmitters = null,
    IReadOnlyList<SoundEffectChoiceItem>? SoundEffectChoices = null,
    GamePropertyPickerContext? SoundEmitterActivationPickerContext = null,
    GamePropertyPickerContext? ImageVariantChooserPickerContext = null,
    ParticleEffectAttachment? ParticleEffect = null,
    bool IsPartOfParent = false,
    StructuralPartPlacement? StructuralPartPlacement = null,
    IReadOnlyList<string>? InheritParentCueCategories = null,
    GamePropertyPickerContext? ParticleEffectVariablePickerContext = null,
    Func<string, string, GamePropertyDefinition?>? ParticleEffectNewComputedVariableFactory = null,
    IReadOnlyList<GamePropertyDefinition>? ParticleEffectNewVariables = null,
    IReadOnlyList<StructuralPartPlacementEditItem>? StructuralPartPlacements = null,
    double? HorizontalReach = null,
    double? VerticalReach = null,
    IReadOnlyList<CarryAttachmentPoint>? CarryAttachmentPoints = null,
    IReadOnlyList<CarryAttachmentDirection>? CarryAttachmentDirections = null,
    IReadOnlyList<CarryGripPoint>? CarryGripPoints = null)
{
    /// <summary>Optional Base horizontal default; instance overrides use ordinary game properties.</summary>
    public double? HorizontalReach { get; init; } = HorizontalReach;

    /// <summary>Optional Base vertical default; instance overrides use ordinary game properties.</summary>
    public double? VerticalReach { get; init; } = VerticalReach;
}
