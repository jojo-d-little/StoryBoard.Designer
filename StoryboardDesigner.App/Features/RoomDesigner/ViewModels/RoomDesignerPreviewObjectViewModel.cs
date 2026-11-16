using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;

namespace StoryboardDesigner.App.ViewModels;

public enum RoomDesignerPreviewPlacementComparisonMode
{
    SharedOnly
}

public sealed class RoomDesignerPreviewObjectViewModel : ViewModelBase, IDisposable
{
    private readonly Action? _onEdited;
    private readonly Func<string?>? _projectFilePathAccessor;
    private readonly Func<string?>? _runtimeExportDirectoryAccessor;
    private readonly Func<Guid, GameObject?>? _definitionResolver;
    private readonly double? _previewPositionX;
    private readonly double? _previewPositionY;
    private readonly double? _previewRoomRotationDegrees;
    private bool _isSelected;
    private int _drawOrderZIndex;
    private string? _selectedPreviewVariantName;
    private int _gridCellSize = 40;
    private RoomDesignerPreviewPlacementComparisonMode _placementComparisonMode = RoomDesignerPreviewPlacementComparisonMode.SharedOnly;
    private GameObject _effectiveDefinitionOwnedSource;

    public RoomDesignerPreviewObjectViewModel(
        GameObject gameObject,
        Action? onEdited = null,
        Func<string?>? projectFilePathAccessor = null,
        Func<Guid, GameObject?>? definitionResolver = null,
        Func<string?>? runtimeExportDirectoryAccessor = null,
        double? previewPositionX = null,
        double? previewPositionY = null,
        double? previewRoomRotationDegrees = null,
        bool isDefinitionPreview = false)
    {
        GameObject = gameObject;
        _onEdited = onEdited;
        _projectFilePathAccessor = projectFilePathAccessor;
        _runtimeExportDirectoryAccessor = runtimeExportDirectoryAccessor;
        _definitionResolver = definitionResolver;
        _previewPositionX = previewPositionX;
        _previewPositionY = previewPositionY;
        _previewRoomRotationDegrees = previewRoomRotationDegrees;
        IsDefinitionPreview = isDefinitionPreview;
        _effectiveDefinitionOwnedSource = gameObject;
        SelectPreviewVariantCommand = new RelayCommandOfT<string>(SelectPreviewVariant);
        RefreshEffectiveDefinitionOwnedSource();
        GameObject.PropertyChanged += OnGameObjectPropertyChanged;
    }

    public GameObject GameObject { get; }

    public bool IsDefinitionPreview { get; }

    public string DisplayName => string.IsNullOrWhiteSpace(GameObject.Name)
        ? "(unnamed object)"
        : GameObject.Name;

    public ICommand SelectPreviewVariantCommand { get; }

    public IReadOnlyList<string> AvailablePreviewVariantNames => _effectiveDefinitionOwnedSource.ImageVariants
        .Where(static variant => !string.IsNullOrWhiteSpace(variant.VariantName))
        .Select(static variant => variant.VariantName.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    public bool HasMultiplePreviewVariants => AvailablePreviewVariantNames.Count > 1;

    public string? SelectedPreviewVariantName
    {
        get => _selectedPreviewVariantName;
        set
        {
            if (string.Equals(_selectedPreviewVariantName, value, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _selectedPreviewVariantName = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ThumbnailSource));
            OnPropertyChanged(nameof(PreviewBaseIconWidthPixels));
            OnPropertyChanged(nameof(PreviewBaseIconHeightPixels));
            OnPropertyChanged(nameof(PreviewRenderedIconWidthPixels));
            OnPropertyChanged(nameof(PreviewRenderedIconHeightPixels));
            OnPropertyChanged(nameof(PreviewBaseIconSizePixels));
            OnPropertyChanged(nameof(ImageRotationDegrees));
            OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
            OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
            OnPropertyChanged(nameof(ImageScale));
            OnPropertyChanged(nameof(EffectiveImageScale));
            OnPropertyChanged(nameof(IconLayerOffsetXPixels));
            OnPropertyChanged(nameof(IconLayerOffsetYPixels));
            OnPropertyChanged(nameof(IconLayerPositionX));
            OnPropertyChanged(nameof(IconLayerPositionY));
            OnPropertyChanged(nameof(IsRenderable));
        }
    }

    public bool IncludeInPreview
    {
        get => _effectiveDefinitionOwnedSource.IncludeInPreview;
        set
        {
            if (IsDefinitionPreview || GameObject.IsRoomInstance || _effectiveDefinitionOwnedSource.IncludeInPreview == value)
            {
                return;
            }

            GameObject.IncludeInPreview = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsRenderable));
            _onEdited?.Invoke();
        }
    }

    public double PositionX
    {
        get => _previewPositionX ?? GameObject.PositionX;
        set
        {
            if (IsDefinitionPreview || GameObject.IsPartOfParent)
            {
                return;
            }
            if (Math.Abs(GameObject.PositionX - value) < 0.0001)
            {
                return;
            }

            GameObject.PositionX = value;
            OnPropertyChanged();
            _onEdited?.Invoke();
        }
    }

    public double PositionY
    {
        get => _previewPositionY ?? GameObject.PositionY;
        set
        {
            if (IsDefinitionPreview || GameObject.IsPartOfParent)
            {
                return;
            }
            if (Math.Abs(GameObject.PositionY - value) < 0.0001)
            {
                return;
            }

            GameObject.PositionY = value;
            OnPropertyChanged();
            _onEdited?.Invoke();
        }
    }

    public double RoomRotationDegrees
    {
        get => _previewRoomRotationDegrees ?? GameObject.ImageRotationDegrees;
        set
        {
            if (IsDefinitionPreview || GameObject.IsPartOfParent)
            {
                return;
            }
            var sanitized = double.IsFinite(value) ? value : 0;
            var snapped = SnapRoomRotationToQuarterTurn(sanitized);
            if (Math.Abs(GameObject.ImageRotationDegrees - snapped) < 0.0001)
            {
                return;
            }

            GameObject.ImageRotationDegrees = snapped;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ImageRotationDegrees));
            _onEdited?.Invoke();
        }
    }

    // Final image angle shown in room preview: room-authored rotation + variant-local fit rotation.
    public double ImageRotationDegrees => RoomRotationDegrees + _effectiveDefinitionOwnedSource.ResolveImageLocalAlignmentRotationDegrees(SelectedPreviewVariantName);

    public string? StructuralPartOffsetSummary => !GameObject.IsPartOfParent
        ? null
        : GameObject.Placement.Mode == StructuralPartPlacementKind.ParentRelative
            ? $"Base Object local offset: {GameObject.Placement.ParentRelativeOffsetX.GetValueOrDefault():0.##}, {GameObject.Placement.ParentRelativeOffsetY.GetValueOrDefault():0.##} px. Edit this part in its Base Object."
            : $"Room coordinates: {GameObject.Placement.RoomCoordinateX.GetValueOrDefault():0.##}, {GameObject.Placement.RoomCoordinateY.GetValueOrDefault():0.##} px. Edit this part in its Base Object.";

    // Local icon placement inside the footprint frame after applying preview transform rules.
    public double ImageLocalAlignmentOffsetX => ResolveRotatedImageLocalAlignmentOffset().X;

    // Local icon placement inside the footprint frame after applying preview transform rules.
    public double ImageLocalAlignmentOffsetY => ResolveRotatedImageLocalAlignmentOffset().Y;

    public RoomDesignerPreviewPlacementComparisonMode PlacementComparisonMode
    {
        get => _placementComparisonMode;
        set
        {
            if (_placementComparisonMode == value)
            {
                return;
            }

            _placementComparisonMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
            OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
            OnPropertyChanged(nameof(PlacementComparisonDeltaX));
            OnPropertyChanged(nameof(PlacementComparisonDeltaY));
            OnPropertyChanged(nameof(PlacementComparisonSnapshot));
        }
    }

    // Shared - legacy offset delta, useful while running side-by-side comparisons.
    public double PlacementComparisonDeltaX => ResolvePlacementComparisonDelta().X;

    // Shared - legacy offset delta, useful while running side-by-side comparisons.
    public double PlacementComparisonDeltaY => ResolvePlacementComparisonDelta().Y;

    // Diagnostics snapshot for side-by-side parity investigation without changing selected draw behavior.
    public string PlacementComparisonSnapshot => BuildPlacementComparisonSnapshot();

    public double ImageScale => _effectiveDefinitionOwnedSource.ResolveImageScale(SelectedPreviewVariantName);

    public double EffectiveImageScale => ImageScale > 0 ? ImageScale : 1d;

    public double PreviewBaseIconWidthPixels => ResolvePreviewBaseIconWidthPixels();

    public double PreviewBaseIconHeightPixels => ResolvePreviewBaseIconHeightPixels();

    public double PreviewRenderedIconWidthPixels => PreviewBaseIconWidthPixels * EffectiveImageScale;

    public double PreviewRenderedIconHeightPixels => PreviewBaseIconHeightPixels * EffectiveImageScale;

    public double PreviewBaseIconSizePixels => Math.Max(PreviewBaseIconWidthPixels, PreviewBaseIconHeightPixels);

    public double PreviewBaseIconOffsetXPixels => 0;

    public double PreviewBaseIconOffsetYPixels => 0;

    public Thickness PreviewBaseIconMargin => new(PreviewBaseIconOffsetXPixels, PreviewBaseIconOffsetYPixels, 0, 0);

    public double IconLayerOffsetXPixels => PreviewBaseIconOffsetXPixels;

    public double IconLayerOffsetYPixels => PreviewBaseIconOffsetYPixels;

    public double IconLayerPositionX => PositionX + IconLayerOffsetXPixels;

    public double IconLayerPositionY => PositionY + IconLayerOffsetYPixels;

    // Footprint dimensions are axis-swapped when orientation/rotation is an odd quarter-turn.
    public int OrientedFootprintWidthCells => UsesSwappedFootprintAxes(_effectiveDefinitionOwnedSource.FootprintOrientation, RoomRotationDegrees)
        ? ResolveFootprintCellCount(_effectiveDefinitionOwnedSource.FootprintHeightCells)
        : ResolveFootprintCellCount(_effectiveDefinitionOwnedSource.FootprintWidthCells);

    // Footprint dimensions are axis-swapped when orientation/rotation is an odd quarter-turn.
    public int OrientedFootprintHeightCells => UsesSwappedFootprintAxes(_effectiveDefinitionOwnedSource.FootprintOrientation, RoomRotationDegrees)
        ? ResolveFootprintCellCount(_effectiveDefinitionOwnedSource.FootprintWidthCells)
        : ResolveFootprintCellCount(_effectiveDefinitionOwnedSource.FootprintHeightCells);

    public double FootprintWidthPixels => OrientedFootprintWidthCells * Math.Max(1, _gridCellSize);

    public double FootprintHeightPixels => OrientedFootprintHeightCells * Math.Max(1, _gridCellSize);

    // Physical footprint dimensions before the room rotation is applied. The shared
    // placement math rotates this rectangle and rebases its bounds for the image.
    public double UnrotatedFootprintWidthPixels => ResolveUnrotatedFootprintSize(_effectiveDefinitionOwnedSource, _gridCellSize).Width;

    public double UnrotatedFootprintHeightPixels => ResolveUnrotatedFootprintSize(_effectiveDefinitionOwnedSource, _gridCellSize).Height;

    internal static (double Width, double Height) ResolveUnrotatedFootprintSize(GameObject source, int gridCellSize)
    {
        var swapped = UsesSwappedFootprintAxes(source.FootprintOrientation, 0d);
        var cellSize = Math.Max(1, gridCellSize);
        return (
            ResolveFootprintCellCount(swapped ? source.FootprintHeightCells : source.FootprintWidthCells) * cellSize,
            ResolveFootprintCellCount(swapped ? source.FootprintWidthCells : source.FootprintHeightCells) * cellSize);
    }

    public int FootprintLayerZIndex => _drawOrderZIndex * 2;

    public int IconLayerZIndex => (_drawOrderZIndex * 2) + 1;

    public int DrawOrderZIndex
    {
        get => _drawOrderZIndex;
        set
        {
            if (_drawOrderZIndex == value)
            {
                return;
            }

            _drawOrderZIndex = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FootprintLayerZIndex));
            OnPropertyChanged(nameof(IconLayerZIndex));
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public bool IsLightOnly => ThumbnailSource is null && _effectiveDefinitionOwnedSource.PointLight is not null;

    public bool IsParticleEffectOnly => ThumbnailSource is null
        && _effectiveDefinitionOwnedSource.PointLight is null
        && _effectiveDefinitionOwnedSource.ParticleEffect is not null;

    public bool HasPointLightMarker => TryResolveConfiguredPoint(
        _effectiveDefinitionOwnedSource.PointLight?.OffsetXPx,
        _effectiveDefinitionOwnedSource.PointLight?.OffsetYPx,
        out _,
        out _);

    public double PointLightMarkerLeft => TryResolveConfiguredPoint(
        _effectiveDefinitionOwnedSource.PointLight?.OffsetXPx,
        _effectiveDefinitionOwnedSource.PointLight?.OffsetYPx,
        out var x,
        out _) ? x : 0;

    public double PointLightMarkerTop => TryResolveConfiguredPoint(
        _effectiveDefinitionOwnedSource.PointLight?.OffsetXPx,
        _effectiveDefinitionOwnedSource.PointLight?.OffsetYPx,
        out _,
        out var y) ? y : 0;

    public bool HasParticleEffectMarker => TryResolveConfiguredPoint(
        _effectiveDefinitionOwnedSource.ParticleEffect?.OffsetXPx,
        _effectiveDefinitionOwnedSource.ParticleEffect?.OffsetYPx,
        out _,
        out _);

    public double ParticleEffectMarkerLeft => TryResolveConfiguredPoint(
        _effectiveDefinitionOwnedSource.ParticleEffect?.OffsetXPx,
        _effectiveDefinitionOwnedSource.ParticleEffect?.OffsetYPx,
        out var x,
        out _) ? x : 0;

    public double ParticleEffectMarkerTop => TryResolveConfiguredPoint(
        _effectiveDefinitionOwnedSource.ParticleEffect?.OffsetXPx,
        _effectiveDefinitionOwnedSource.ParticleEffect?.OffsetYPx,
        out _,
        out var y) ? y : 0;

    private bool TryResolveConfiguredPoint(double? configuredX, double? configuredY, out double x, out double y)
    {
        x = 0;
        y = 0;
        var baseWidth = UnrotatedFootprintWidthPixels;
        var baseHeight = UnrotatedFootprintHeightPixels;
        if (configuredX is not double pointX
            || configuredY is not double pointY
            || !double.IsFinite(pointX)
            || !double.IsFinite(pointY)
            || pointX < 0
            || pointY < 0
            || pointX > baseWidth
            || pointY > baseHeight)
        {
            return false;
        }

        // Point offsets are authored from the unrotated footprint's top-left.
        // Rotate that local position with the object so its marker follows the
        // same quarter-turns used by the room placement preview.
        switch ((int)Math.Round(NormalizeDegrees(RoomRotationDegrees) / 90d) % 4)
        {
            case 1:
                x = baseHeight - pointY;
                y = pointX;
                break;
            case 2:
                x = baseWidth - pointX;
                y = baseHeight - pointY;
                break;
            case 3:
                x = pointY;
                y = baseWidth - pointX;
                break;
            default:
                x = pointX;
                y = pointY;
                break;
        }

        return true;
    }

    public bool IsSoundOnly => ThumbnailSource is null
        && _effectiveDefinitionOwnedSource.PointLight is null
        && _effectiveDefinitionOwnedSource.SoundEmitters.Count > 0;

    public bool IsRenderable => IncludeInPreview && (ThumbnailSource is not null || IsLightOnly || IsSoundOnly || IsParticleEffectOnly);

    public BitmapImage? ThumbnailSource => LoadThumbnail(_effectiveDefinitionOwnedSource.ResolveImagePath(SelectedPreviewVariantName));

    public void UpdateGridCellSize(int gridCellSize)
    {
        var sanitized = gridCellSize > 0 ? gridCellSize : 40;
        if (_gridCellSize == sanitized)
        {
            return;
        }

        _gridCellSize = sanitized;
        OnPropertyChanged(nameof(FootprintWidthPixels));
        OnPropertyChanged(nameof(FootprintHeightPixels));
        OnPropertyChanged(nameof(UnrotatedFootprintWidthPixels));
        OnPropertyChanged(nameof(UnrotatedFootprintHeightPixels));
        OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
        OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
        OnPropertyChanged(nameof(PlacementComparisonDeltaX));
        OnPropertyChanged(nameof(PlacementComparisonDeltaY));
        OnPropertyChanged(nameof(PlacementComparisonSnapshot));
        OnPropertyChanged(nameof(PreviewBaseIconWidthPixels));
        OnPropertyChanged(nameof(PreviewBaseIconHeightPixels));
        OnPropertyChanged(nameof(PreviewRenderedIconWidthPixels));
        OnPropertyChanged(nameof(PreviewRenderedIconHeightPixels));
        OnPropertyChanged(nameof(PreviewBaseIconSizePixels));
        OnPropertyChanged(nameof(PreviewBaseIconOffsetXPixels));
        OnPropertyChanged(nameof(PreviewBaseIconOffsetYPixels));
        OnPropertyChanged(nameof(PreviewBaseIconMargin));
        OnPropertyChanged(nameof(IconLayerOffsetXPixels));
        OnPropertyChanged(nameof(IconLayerOffsetYPixels));
        OnPropertyChanged(nameof(IconLayerPositionX));
        OnPropertyChanged(nameof(IconLayerPositionY));
    }

    public void Dispose()
    {
        GameObject.PropertyChanged -= OnGameObjectPropertyChanged;
        if (!ReferenceEquals(_effectiveDefinitionOwnedSource, GameObject))
        {
            _effectiveDefinitionOwnedSource.PropertyChanged -= OnEffectiveDefinitionOwnedSourcePropertyChanged;
        }
    }

    private void SelectPreviewVariant(string? variantName)
    {
        SelectedPreviewVariantName = variantName;
    }

    private BitmapImage? LoadThumbnail(string configuredPath)
    {
        var resolvedPath = DesignerImagePathResolver.ResolveForPreview(configuredPath, _projectFilePathAccessor?.Invoke(), preferredSourceBucket: "objects", runtimeExportDirectory: _runtimeExportDirectoryAccessor?.Invoke());
        if (string.IsNullOrWhiteSpace(resolvedPath) || !File.Exists(resolvedPath))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(resolvedPath, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private void OnGameObjectPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(GameObject.Name):
                OnPropertyChanged(nameof(DisplayName));
                break;
            case nameof(GameObject.LinkedBaseObjectId):
                RefreshEffectiveDefinitionOwnedSource(raiseDependentProperties: true);
                break;
            case nameof(GameObject.ImageVariants):
                RaiseImageDerivedPropertyChanges();
                break;
            case nameof(GameObject.PointLight):
            case nameof(GameObject.ParticleEffect):
                OnPropertyChanged(nameof(IsLightOnly));
                OnPropertyChanged(nameof(IsParticleEffectOnly));
                OnPropertyChanged(nameof(IsSoundOnly));
                OnPropertyChanged(nameof(IsRenderable));
                OnPropertyChanged(nameof(HasPointLightMarker));
                OnPropertyChanged(nameof(PointLightMarkerLeft));
                OnPropertyChanged(nameof(PointLightMarkerTop));
                OnPropertyChanged(nameof(HasParticleEffectMarker));
                OnPropertyChanged(nameof(ParticleEffectMarkerLeft));
                OnPropertyChanged(nameof(ParticleEffectMarkerTop));
                break;
            case nameof(GameObject.FootprintWidthCells):
            case nameof(GameObject.FootprintHeightCells):
            case nameof(GameObject.FootprintOrientation):
                OnPropertyChanged(nameof(OrientedFootprintWidthCells));
                OnPropertyChanged(nameof(OrientedFootprintHeightCells));
                OnPropertyChanged(nameof(FootprintWidthPixels));
                OnPropertyChanged(nameof(FootprintHeightPixels));
                OnPropertyChanged(nameof(HasPointLightMarker));
                OnPropertyChanged(nameof(PointLightMarkerLeft));
                OnPropertyChanged(nameof(PointLightMarkerTop));
                OnPropertyChanged(nameof(HasParticleEffectMarker));
                OnPropertyChanged(nameof(ParticleEffectMarkerLeft));
                OnPropertyChanged(nameof(ParticleEffectMarkerTop));
                OnPropertyChanged(nameof(UnrotatedFootprintWidthPixels));
                OnPropertyChanged(nameof(UnrotatedFootprintHeightPixels));
                OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
                OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
                OnPropertyChanged(nameof(PlacementComparisonDeltaX));
                OnPropertyChanged(nameof(PlacementComparisonDeltaY));
                OnPropertyChanged(nameof(PlacementComparisonSnapshot));
                OnPropertyChanged(nameof(PreviewBaseIconWidthPixels));
                OnPropertyChanged(nameof(PreviewBaseIconHeightPixels));
                OnPropertyChanged(nameof(PreviewRenderedIconWidthPixels));
                OnPropertyChanged(nameof(PreviewRenderedIconHeightPixels));
                OnPropertyChanged(nameof(PreviewBaseIconSizePixels));
                OnPropertyChanged(nameof(PreviewBaseIconOffsetXPixels));
                OnPropertyChanged(nameof(PreviewBaseIconOffsetYPixels));
                OnPropertyChanged(nameof(PreviewBaseIconMargin));
                OnPropertyChanged(nameof(IconLayerOffsetXPixels));
                OnPropertyChanged(nameof(IconLayerOffsetYPixels));
                OnPropertyChanged(nameof(IconLayerPositionX));
                OnPropertyChanged(nameof(IconLayerPositionY));
                break;
            case nameof(GameObject.ImageRotationDegrees):
                OnPropertyChanged(nameof(RoomRotationDegrees));
                OnPropertyChanged(nameof(ImageRotationDegrees));
                OnPropertyChanged(nameof(OrientedFootprintWidthCells));
                OnPropertyChanged(nameof(OrientedFootprintHeightCells));
                OnPropertyChanged(nameof(FootprintWidthPixels));
                OnPropertyChanged(nameof(FootprintHeightPixels));
                OnPropertyChanged(nameof(HasPointLightMarker));
                OnPropertyChanged(nameof(PointLightMarkerLeft));
                OnPropertyChanged(nameof(PointLightMarkerTop));
                OnPropertyChanged(nameof(HasParticleEffectMarker));
                OnPropertyChanged(nameof(ParticleEffectMarkerLeft));
                OnPropertyChanged(nameof(ParticleEffectMarkerTop));
                OnPropertyChanged(nameof(UnrotatedFootprintWidthPixels));
                OnPropertyChanged(nameof(UnrotatedFootprintHeightPixels));
                OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
                OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
                OnPropertyChanged(nameof(PlacementComparisonDeltaX));
                OnPropertyChanged(nameof(PlacementComparisonDeltaY));
                OnPropertyChanged(nameof(PlacementComparisonSnapshot));
                OnPropertyChanged(nameof(PreviewBaseIconWidthPixels));
                OnPropertyChanged(nameof(PreviewBaseIconHeightPixels));
                OnPropertyChanged(nameof(PreviewRenderedIconWidthPixels));
                OnPropertyChanged(nameof(PreviewRenderedIconHeightPixels));
                OnPropertyChanged(nameof(PreviewBaseIconSizePixels));
                OnPropertyChanged(nameof(PreviewBaseIconOffsetXPixels));
                OnPropertyChanged(nameof(PreviewBaseIconOffsetYPixels));
                OnPropertyChanged(nameof(PreviewBaseIconMargin));
                OnPropertyChanged(nameof(IconLayerOffsetXPixels));
                OnPropertyChanged(nameof(IconLayerOffsetYPixels));
                OnPropertyChanged(nameof(IconLayerPositionX));
                OnPropertyChanged(nameof(IconLayerPositionY));
                break;
            case nameof(GameObject.IncludeInPreview):
                OnPropertyChanged(nameof(IncludeInPreview));
                OnPropertyChanged(nameof(IsRenderable));
                break;
            case nameof(GameObject.PositionX):
                OnPropertyChanged(nameof(PositionX));
                OnPropertyChanged(nameof(IconLayerPositionX));
                break;
            case nameof(GameObject.PositionY):
                OnPropertyChanged(nameof(PositionY));
                OnPropertyChanged(nameof(IconLayerPositionY));
                break;
        }
    }

    private void OnEffectiveDefinitionOwnedSourcePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.PropertyName)
            || string.Equals(e.PropertyName, nameof(GameObject.ImageVariants), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(GameObject.ImageVariantChooserScript), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(GameObject.PointLight), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(GameObject.ParticleEffect), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(GameObject.IncludeInPreview), StringComparison.Ordinal))
        {
            RaiseImageDerivedPropertyChanges();
        }

        if (string.IsNullOrWhiteSpace(e.PropertyName)
            || string.Equals(e.PropertyName, nameof(GameObject.FootprintWidthCells), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(GameObject.FootprintHeightCells), StringComparison.Ordinal)
            || string.Equals(e.PropertyName, nameof(GameObject.FootprintOrientation), StringComparison.Ordinal))
        {
            OnPropertyChanged(nameof(OrientedFootprintWidthCells));
            OnPropertyChanged(nameof(OrientedFootprintHeightCells));
            OnPropertyChanged(nameof(FootprintWidthPixels));
            OnPropertyChanged(nameof(FootprintHeightPixels));
            OnPropertyChanged(nameof(UnrotatedFootprintWidthPixels));
            OnPropertyChanged(nameof(UnrotatedFootprintHeightPixels));
        }

        if (string.IsNullOrWhiteSpace(e.PropertyName)
            || string.Equals(e.PropertyName, nameof(GameObject.HideContainedObjects), StringComparison.Ordinal))
        {
            OnPropertyChanged(nameof(IncludeInPreview));
        }
    }

    private static bool UsesSwappedFootprintAxes(string? orientation, double roomRotationDegrees)
    {
        var swappedByOrientation = string.Equals(orientation, "E", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(orientation, "W", StringComparison.OrdinalIgnoreCase);

        var swappedByRoomRotation = IsOddQuarterTurn(roomRotationDegrees);
        return swappedByOrientation ^ swappedByRoomRotation;
    }

    private (double X, double Y) ResolveRotatedImageLocalAlignmentOffset()
    {
        return ComputeSharedPlacementOffset();
    }

    private (double X, double Y) ResolvePlacementComparisonDelta()
    {
        return (0d, 0d);
    }

    private string BuildPlacementComparisonSnapshot()
    {
        var selected = ComputeSharedPlacementOffset();
        return
            $"mode={PlacementComparisonMode};selected=({selected.X:0.###},{selected.Y:0.###});" +
            $"legacy=({selected.X:0.###},{selected.Y:0.###});" +
            $"shared=({selected.X:0.###},{selected.Y:0.###});" +
            "delta=(0,0)";
    }

    private (double X, double Y) ComputeSharedPlacementOffset()
    {
        var rawOffsetX = _effectiveDefinitionOwnedSource.ResolveImageLocalAlignmentOffsetX(SelectedPreviewVariantName);
        var rawOffsetY = _effectiveDefinitionOwnedSource.ResolveImageLocalAlignmentOffsetY(SelectedPreviewVariantName);
        var localRotationDegrees = _effectiveDefinitionOwnedSource.ResolveImageLocalAlignmentRotationDegrees(SelectedPreviewVariantName);
        var roomRotationDegrees = RoomRotationDegrees;

        return FoundationRenderablePlacementMath.ComputeIconLocalOffset(
            roomRotationDegrees,
            localRotationDegrees,
            rawOffsetX,
            rawOffsetY,
            UnrotatedFootprintWidthPixels,
            UnrotatedFootprintHeightPixels,
            PreviewRenderedIconWidthPixels,
            PreviewRenderedIconHeightPixels);
    }

    private double ResolvePreviewBaseIconWidthPixels()
    {
        var thumbnail = ThumbnailSource;
        if (thumbnail is null || thumbnail.PixelWidth <= 0)
        {
            return Math.Max(1, _gridCellSize);
        }

        return thumbnail.PixelWidth;
    }

    private double ResolvePreviewBaseIconHeightPixels()
    {
        var thumbnail = ThumbnailSource;
        if (thumbnail is null || thumbnail.PixelHeight <= 0)
        {
            return Math.Max(1, _gridCellSize);
        }

        return thumbnail.PixelHeight;
    }

    private static int ResolveFootprintCellCount(int? configured)
    {
        var value = configured.GetValueOrDefault();
        return value > 0 ? value : 1;
    }

    private static double NormalizeDegrees(double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            return 0;
        }

        var normalized = degrees % 360d;
        return normalized < 0 ? normalized + 360d : normalized;
    }

    private static bool IsOddQuarterTurn(double degrees)
    {
        var normalized = NormalizeDegrees(degrees);
        var quarterTurns = (int)Math.Round(normalized / 90d);
        var snapped = quarterTurns * 90d;
        if (Math.Abs(normalized - snapped) > 0.0001)
        {
            return false;
        }

        return (quarterTurns & 1) == 1;
    }

    private static double SnapRoomRotationToQuarterTurn(double degrees)
    {
        var normalized = NormalizeDegrees(degrees);
        var quarterTurns = (int)Math.Round(normalized / 90d, MidpointRounding.AwayFromZero);
        var snapped = quarterTurns * 90d;
        snapped %= 360d;
        return snapped < 0 ? snapped + 360d : snapped;
    }

    private void RefreshEffectiveDefinitionOwnedSource(bool raiseDependentProperties = false)
    {
        var resolved = GameObject.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
        if (ReferenceEquals(resolved, _effectiveDefinitionOwnedSource))
        {
            return;
        }

        if (!ReferenceEquals(_effectiveDefinitionOwnedSource, GameObject))
        {
            _effectiveDefinitionOwnedSource.PropertyChanged -= OnEffectiveDefinitionOwnedSourcePropertyChanged;
        }

        _effectiveDefinitionOwnedSource = resolved;

        if (!ReferenceEquals(_effectiveDefinitionOwnedSource, GameObject))
        {
            _effectiveDefinitionOwnedSource.PropertyChanged += OnEffectiveDefinitionOwnedSourcePropertyChanged;
        }

        if (raiseDependentProperties)
        {
            RaiseImageDerivedPropertyChanges();
        }
    }

    private void RaiseImageDerivedPropertyChanges()
    {
        if (!string.IsNullOrWhiteSpace(_selectedPreviewVariantName)
            && !AvailablePreviewVariantNames.Contains(_selectedPreviewVariantName, StringComparer.OrdinalIgnoreCase))
        {
            _selectedPreviewVariantName = null;
            OnPropertyChanged(nameof(SelectedPreviewVariantName));
        }

        OnPropertyChanged(nameof(AvailablePreviewVariantNames));
        OnPropertyChanged(nameof(HasMultiplePreviewVariants));
        OnPropertyChanged(nameof(ThumbnailSource));
        OnPropertyChanged(nameof(IsLightOnly));
        OnPropertyChanged(nameof(IsParticleEffectOnly));
        OnPropertyChanged(nameof(IsSoundOnly));
        OnPropertyChanged(nameof(HasPointLightMarker));
        OnPropertyChanged(nameof(PointLightMarkerLeft));
        OnPropertyChanged(nameof(PointLightMarkerTop));
        OnPropertyChanged(nameof(HasParticleEffectMarker));
        OnPropertyChanged(nameof(ParticleEffectMarkerLeft));
        OnPropertyChanged(nameof(ParticleEffectMarkerTop));
        OnPropertyChanged(nameof(PreviewBaseIconWidthPixels));
        OnPropertyChanged(nameof(PreviewBaseIconHeightPixels));
        OnPropertyChanged(nameof(PreviewRenderedIconWidthPixels));
        OnPropertyChanged(nameof(PreviewRenderedIconHeightPixels));
        OnPropertyChanged(nameof(PreviewBaseIconSizePixels));
        OnPropertyChanged(nameof(ImageRotationDegrees));
        OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
        OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
        OnPropertyChanged(nameof(PlacementComparisonDeltaX));
        OnPropertyChanged(nameof(PlacementComparisonDeltaY));
        OnPropertyChanged(nameof(PlacementComparisonSnapshot));
        OnPropertyChanged(nameof(ImageScale));
        OnPropertyChanged(nameof(EffectiveImageScale));
        OnPropertyChanged(nameof(IconLayerOffsetXPixels));
        OnPropertyChanged(nameof(IconLayerOffsetYPixels));
        OnPropertyChanged(nameof(IconLayerPositionX));
        OnPropertyChanged(nameof(IconLayerPositionY));
        OnPropertyChanged(nameof(IsRenderable));
    }
}
