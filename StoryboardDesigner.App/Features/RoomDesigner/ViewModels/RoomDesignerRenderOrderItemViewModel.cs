using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Globalization;
using StoryboardDesigner.App.Models;

namespace StoryboardDesigner.App.ViewModels;

public sealed class RoomDesignerRenderOrderItemViewModel : ViewModelBase
{
    private int _drawOrderZIndex;

    public RoomDesignerRenderOrderItemViewModel(Room room, RoomDesignerPreviewObjectViewModel previewObject, int drawOrderZIndex)
    {
        Room = room;
        PreviewObject = previewObject;
        _drawOrderZIndex = drawOrderZIndex;
        PreviewObject.PropertyChanged += PreviewObject_OnPropertyChanged;
    }

    /// <summary>Creates a render-order item for a spawn point.</summary>
    /// <param name="spanVisual">Span geometry to draw around the marker, or <see langword="null"/> to draw none.</param>
    public RoomDesignerRenderOrderItemViewModel(Room room, RoomSpawnPoint spawnPoint, string spawnPointLabel, string spawnPointMarkerText, int drawOrderZIndex,
        RoomSpawnSpanVisual? spanVisual = null)
    {
        Room = room;
        IsSpawnPoint = true;
        SpawnPoint = spawnPoint;
        SpawnPointLabel = spawnPointLabel;
        SpawnPointMarkerText = spawnPointMarkerText;
        SpawnSpan = spanVisual;
        _drawOrderZIndex = drawOrderZIndex;
    }

    /// <summary>Span geometry for a spawn point; <see langword="null"/> when no span segment is drawn.</summary>
    public RoomSpawnSpanVisual? SpawnSpan { get; }

    /// <summary>True when a span segment of anchor positions is drawn for this spawn.</summary>
    public bool HasSpawnSpan => SpawnSpan is not null;

    // Segment endpoints relative to the spawn anchor (the item's canvas origin).
    public double SpawnSpanX1 => SpawnSpan is { IsHorizontal: true } span ? -span.Width / 2 : 0;
    public double SpawnSpanY1 => SpawnSpan is { IsHorizontal: false } span ? -span.Width / 2 : 0;
    public double SpawnSpanX2 => SpawnSpan is { IsHorizontal: true } span ? span.Width / 2 : 0;
    public double SpawnSpanY2 => SpawnSpan is { IsHorizontal: false } span ? span.Width / 2 : 0;

    /// <summary>True when the swept player footprint is drawn (the span applies and the player footprint is known).</summary>
    public bool HasSpawnSpanFootprint => SpawnSpan?.SweptFootprint is not null;

    public double SpawnSpanFootprintLeft => SpawnSpan?.SweptFootprint?.Left ?? 0;
    public double SpawnSpanFootprintTop => SpawnSpan?.SweptFootprint?.Top ?? 0;
    public double SpawnSpanFootprintWidth => SpawnSpan?.SweptFootprint?.Width ?? 0;
    public double SpawnSpanFootprintHeight => SpawnSpan?.SweptFootprint?.Height ?? 0;

    /// <summary>Tooltip describing the span segment.</summary>
    public string SpawnSpanToolTip => SpawnSpan is { } s
        ? $"Span {s.Width.ToString("0.##", CultureInfo.InvariantCulture)} px ({(s.IsHorizontal ? "horizontal" : "vertical")}): allowed player anchor positions"
          + (s.SweptFootprint is null ? "." : "; the shaded area is the player footprint swept across the span (the effective doorway).")
        : string.Empty;

    private Room Room { get; }

    public RoomDesignerPreviewObjectViewModel? PreviewObject { get; }

    public bool IsSpawnPoint { get; }

    public RoomSpawnPoint? SpawnPoint { get; }

    public string SpawnPointLabel { get; } = "Player Spawn Point";

    public string SpawnPointMarkerText { get; } = string.Empty;

    public bool HasObjectPreview => PreviewObject is not null;

    public string DisplayName => IsSpawnPoint
        ? SpawnPoint?.IsDefault == true ? "Player Spawn Point (Default)" : $"Player Spawn Point ({SpawnPointMarkerText})"
        : PreviewObject!.DisplayName;

    public string ToolTipText => IsSpawnPoint
        ? $"{SpawnPointLabel}. Render Z-order: {SpawnPoint?.RenderZOrder?.ToString(CultureInfo.InvariantCulture) ?? "default"}."
          + (SpawnSpan is null ? string.Empty : $" {SpawnSpanToolTip}")
        : DisplayName;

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
            if (PreviewObject is not null)
            {
                PreviewObject.DrawOrderZIndex = value;
            }

            OnPropertyChanged();
        }
    }

    public double PositionX => IsSpawnPoint ? SpawnPoint!.X : PreviewObject!.PositionX;

    public double PositionY => IsSpawnPoint ? SpawnPoint!.Y : PreviewObject!.PositionY;

    public double FootprintWidthPixels => IsSpawnPoint ? 24 : PreviewObject!.FootprintWidthPixels;

    public double FootprintHeightPixels => IsSpawnPoint ? 24 : PreviewObject!.FootprintHeightPixels;

    public double PreviewRenderedIconWidthPixels => PreviewObject?.PreviewRenderedIconWidthPixels ?? 0;

    public double PreviewRenderedIconHeightPixels => PreviewObject?.PreviewRenderedIconHeightPixels ?? 0;

    public double ImageLocalAlignmentOffsetX => PreviewObject?.ImageLocalAlignmentOffsetX ?? 0;

    public double ImageLocalAlignmentOffsetY => PreviewObject?.ImageLocalAlignmentOffsetY ?? 0;

    public double ImageRotationDegrees => PreviewObject?.ImageRotationDegrees ?? 0;

    public BitmapSource? ThumbnailSource => PreviewObject?.ThumbnailSource;

    public bool IsLightOnly => PreviewObject?.IsLightOnly ?? false;

    public bool IsSoundOnly => PreviewObject?.IsSoundOnly ?? false;

    public bool HasPointLightMarker => PreviewObject?.HasPointLightMarker ?? false;

    public double PointLightMarkerLeft => PreviewObject?.PointLightMarkerLeft ?? 0;

    public double PointLightMarkerTop => PreviewObject?.PointLightMarkerTop ?? 0;

    public bool HasParticleEffectMarker => PreviewObject?.HasParticleEffectMarker ?? false;

    public double ParticleEffectMarkerLeft => PreviewObject?.ParticleEffectMarkerLeft ?? 0;

    public double ParticleEffectMarkerTop => PreviewObject?.ParticleEffectMarkerTop ?? 0;

    public bool IsSelected => PreviewObject?.IsSelected ?? false;

    public bool IsRenderable => IsSpawnPoint || (PreviewObject?.IsRenderable ?? false);

    public bool IncludeInPreview
    {
        get => IsSpawnPoint || (PreviewObject?.IncludeInPreview ?? false);
        set
        {
            if (PreviewObject is not null)
            {
                PreviewObject.IncludeInPreview = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsRenderable));
            }
        }
    }

    public IReadOnlyList<string> AvailablePreviewVariantNames =>
        PreviewObject?.AvailablePreviewVariantNames ?? Array.Empty<string>();

    public ICommand? SelectPreviewVariantCommand => PreviewObject?.SelectPreviewVariantCommand;

    public void NotifySpawnPointChanged()
    {
        if (!IsSpawnPoint)
        {
            return;
        }

        OnPropertyChanged(nameof(PositionX));
        OnPropertyChanged(nameof(PositionY));
        OnPropertyChanged(nameof(ToolTipText));
    }

    public void Detach()
    {
        if (PreviewObject is not null)
        {
            PreviewObject.PropertyChanged -= PreviewObject_OnPropertyChanged;
        }
    }

    private void PreviewObject_OnPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.PropertyName)
            || string.Equals(e.PropertyName, nameof(RoomDesignerPreviewObjectViewModel.DrawOrderZIndex), StringComparison.Ordinal))
        {
            OnPropertyChanged(nameof(DrawOrderZIndex));
        }

        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(ToolTipText));
        OnPropertyChanged(nameof(PositionX));
        OnPropertyChanged(nameof(PositionY));
        OnPropertyChanged(nameof(FootprintWidthPixels));
        OnPropertyChanged(nameof(FootprintHeightPixels));
        OnPropertyChanged(nameof(PreviewRenderedIconWidthPixels));
        OnPropertyChanged(nameof(PreviewRenderedIconHeightPixels));
        OnPropertyChanged(nameof(ImageLocalAlignmentOffsetX));
        OnPropertyChanged(nameof(ImageLocalAlignmentOffsetY));
        OnPropertyChanged(nameof(ImageRotationDegrees));
        OnPropertyChanged(nameof(ThumbnailSource));
        OnPropertyChanged(nameof(IsLightOnly));
        OnPropertyChanged(nameof(IsSoundOnly));
        OnPropertyChanged(nameof(HasPointLightMarker));
        OnPropertyChanged(nameof(PointLightMarkerLeft));
        OnPropertyChanged(nameof(PointLightMarkerTop));
        OnPropertyChanged(nameof(HasParticleEffectMarker));
        OnPropertyChanged(nameof(ParticleEffectMarkerLeft));
        OnPropertyChanged(nameof(ParticleEffectMarkerTop));
        OnPropertyChanged(nameof(IsSelected));
        OnPropertyChanged(nameof(IsRenderable));
        OnPropertyChanged(nameof(IncludeInPreview));
        OnPropertyChanged(nameof(AvailablePreviewVariantNames));
        OnPropertyChanged(nameof(SelectPreviewVariantCommand));
    }
}
