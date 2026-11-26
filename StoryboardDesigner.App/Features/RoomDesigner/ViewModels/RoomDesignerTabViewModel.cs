using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Security.Cryptography;
using System.Windows.Input;
using Microsoft.Win32;
using StoryboardDesigner.App.Models;
using StoryboardDesigner.App.Services;

namespace StoryboardDesigner.App.ViewModels;

public sealed class RoomDesignerTabViewModel : ViewModelBase, IDisposable
{
    private readonly record struct RoomChildMoveUndoEntry(Guid ObjectId, double PreviousX, double PreviousY, double NextX, double NextY);
    private readonly record struct RoomImageMoveUndoEntry(RoomImageEntry Entry, double PreviousX, double PreviousY, double NextX, double NextY);
    private readonly record struct StructuralPartPreviewPlacement(double X, double Y, double RotationDegrees);

    private readonly Action? _onEdited;
    private readonly Action<RoomDesignerTabViewModel>? _onDesignerPreferencesChanged;
    private readonly Func<string?>? _projectFilePathAccessor;
    private readonly Func<string?>? _runtimeExportDirectoryAccessor;
    private readonly Func<Guid, GameObject?>? _definitionResolver;
    private readonly Func<GameObject, bool>? _editRoomChildObjectImageAction;
    private readonly Area? _area;
    private readonly Func<GameObject?>? _playerObjectResolver;
    private bool _hasSpanWidthError;
    private readonly Stack<RoomChildMoveUndoEntry> _roomChildMoveUndoStack = new();
    private readonly Stack<RoomImageMoveUndoEntry> _roomImageMoveUndoStack = new();
    private readonly HashSet<GameObject> _definitionSettingsSubscriptions = new();
    private readonly HashSet<GameObject> _rootPlacementSubscriptions = new();
    private readonly Dictionary<Guid, (Guid ParentPlacementId, int? RelativeOrder)> _derivedStructuralPartOrders = new();
    private int _designerCanvasWidth;
    private int _designerCanvasHeight;
    private int _roomGridCellSize;
    private bool _isGridVisible;
    private bool _isSnapToGridEnabled = true;
    private bool _isSavingRoomRenderOrder;
    private RoomDesignerImageSlotViewModel? _selectedDirectionSlot;
    private RoomDesignerPreviewObjectViewModel? _selectedRoomChildObject;
    private RoomDesignerRenderOrderItemViewModel? _selectedRoomRenderOrderItem;
    private RoomDesignerImageSlotViewModel? _selectedDirectionPiece;
    private RoomDesignerImageSlotViewModel? _snapToDirectionPiece;
    private bool _isUpdatingRenderOrderSelection;
    private string _roomChildObjectFilter = "All";
    private RoomDesignerPreviewPlacementComparisonMode _previewPlacementComparisonMode = RoomDesignerPreviewPlacementComparisonMode.SharedOnly;
    private GameDiagnosticsLevel _selectedRoomDesignerDiagnosticsLevel = GameDiagnosticsLevel.Medium;

    public RoomDesignerTabViewModel(
        Room room,
        int designerCanvasWidth,
        int designerCanvasHeight,
        int roomGridCellSize = 40,
        Action? onEdited = null,
        Func<string?>? projectFilePathAccessor = null,
        Func<Guid, GameObject?>? definitionResolver = null,
        Func<GameObject, bool>? editRoomChildObjectImageAction = null,
        bool isGridVisible = false,
        bool isSnapToGridEnabled = true,
        Action<RoomDesignerTabViewModel>? onDesignerPreferencesChanged = null,
        Area? area = null,
        Func<string?>? runtimeExportDirectoryAccessor = null,
        Func<GameObject?>? playerObjectResolver = null)
    {
        Room = room;
        _area = area ?? room.ParentScope as Area;
        Room.PropertyChanged += Room_OnPropertyChanged;
        _onEdited = onEdited;
        _onDesignerPreferencesChanged = onDesignerPreferencesChanged;
        _projectFilePathAccessor = projectFilePathAccessor;
        _runtimeExportDirectoryAccessor = runtimeExportDirectoryAccessor;
        _definitionResolver = definitionResolver;
        _playerObjectResolver = playerObjectResolver;
        _editRoomChildObjectImageAction = editRoomChildObjectImageAction;
        _designerCanvasWidth = designerCanvasWidth;
        _designerCanvasHeight = designerCanvasHeight;
        _roomGridCellSize = roomGridCellSize > 0 ? roomGridCellSize : 40;
        _isGridVisible = isGridVisible;
        _isSnapToGridEnabled = isSnapToGridEnabled;
        RoomImageSlots = new ObservableCollection<RoomDesignerImageSlotViewModel>();
        RoomChildObjects = new ObservableCollection<RoomDesignerPreviewObjectViewModel>();
        RoomRenderOrderItems = new ObservableCollection<RoomDesignerRenderOrderItemViewModel>();
        RoomPreviewRenderOrderItems = new ObservableCollection<RoomDesignerRenderOrderItemViewModel>();
        SelectRoomChildObjectCommand = new RelayCommandOfT<RoomDesignerPreviewObjectViewModel>(SelectRoomChildObject);
        MoveRoomChildObjectUpCommand = new RelayCommandOfT<object>(MoveRoomChildObjectUp, CanMoveRoomChildObjectUp);
        MoveRoomChildObjectDownCommand = new RelayCommandOfT<object>(MoveRoomChildObjectDown, CanMoveRoomChildObjectDown);
        EditRoomChildObjectImageCommand = new RelayCommandOfT<RoomDesignerPreviewObjectViewModel>(EditRoomChildObjectImage);
        ToggleDefaultSpawnPointCommand = new RelayCommand(ToggleDefaultSpawnPoint);
        AddDirectionPiecesCommand = new RelayCommand(AddDirectionPieces);
        DuplicateDirectionPieceCommand = new RelayCommand(DuplicateSelectedDirectionPiece, () => SelectedDirectionPiece is not null);
        RemoveDirectionPieceCommand = new RelayCommand(RemoveSelectedDirectionPiece, () => SelectedDirectionPiece is not null);
        MoveDirectionPieceUpCommand = new RelayCommand(MoveSelectedDirectionPieceUp, CanMoveSelectedDirectionPieceUp);
        MoveDirectionPieceDownCommand = new RelayCommand(MoveSelectedDirectionPieceDown, CanMoveSelectedDirectionPieceDown);
        SetSnapToDirectionPieceCommand = new RelayCommandOfT<RoomDesignerImageSlotViewModel>(SetSnapToDirectionPiece);
        BuildImageSlots();
        BuildRoomChildObjects();
    }

    public Room Room { get; }

    public ObservableCollection<RoomDesignerImageSlotViewModel> RoomImageSlots { get; }

    public ObservableCollection<RoomDesignerPreviewObjectViewModel> RoomChildObjects { get; }

    public ObservableCollection<RoomDesignerRenderOrderItemViewModel> RoomRenderOrderItems { get; }

    public ObservableCollection<RoomDesignerRenderOrderItemViewModel> RoomPreviewRenderOrderItems { get; }

    public IReadOnlyList<string> RoomChildObjectFilterOptions { get; } = ["All", "Visible", "Hidden"];

    public IReadOnlyList<Direction10> SpawnPointFacingOptions { get; } = Enum.GetValues<Direction10>()
        .Where(FoundationDirection10Formatting.IsUsable)
        .ToArray();

    public bool HasDefaultSpawnPoint => Room.SpawnPoints.Any(static point => point.IsDefault);

    public string DefaultSpawnPointButtonText => HasDefaultSpawnPoint ? "Default: On" : "Default: Off";

    public bool IsSelectedSpawnPoint => SelectedRoomRenderOrderItem?.IsSpawnPoint == true;

    public double? SelectedSpawnPointX
    {
        get => SelectedRoomRenderOrderItem?.SpawnPoint?.X;
        set => UpdateSelectedSpawnCoordinate(value, isX: true);
    }

    public double? SelectedSpawnPointY
    {
        get => SelectedRoomRenderOrderItem?.SpawnPoint?.Y;
        set => UpdateSelectedSpawnCoordinate(value, isX: false);
    }

    public Direction10? SelectedSpawnPointFacingOverride
    {
        get => SelectedRoomRenderOrderItem?.SpawnPoint?.FacingOverride;
        set
        {
            if (SelectedRoomRenderOrderItem?.SpawnPoint is not { } point || point.FacingOverride == value) return;
            UpdateSpawnPoint(point, point with { FacingOverride = value });
            _onEdited?.Invoke();
        }
    }

    public bool SelectedSpawnPointUseExactPosition
    {
        get => SelectedRoomRenderOrderItem?.SpawnPoint?.UseExactPosition == true;
        set
        {
            if (SelectedRoomRenderOrderItem?.SpawnPoint is not { } point || point.UseExactPosition == value) return;
            UpdateSpawnPoint(point, point with { UseExactPosition = value });
            _onEdited?.Invoke();
        }
    }

    /// <summary>Tooltip for the spawn span width editor.</summary>
    public string SpawnPointSpanWidthToolTip =>
        "Optional width in room pixels across the connection's direction of travel, centred on this spawn's coordinate. "
        + "On exit, automatic approach walks to the nearest position inside the span and then out to the room edge; "
        + "on arrival, the player's sideways position is kept inside the span. Leave empty (or 0) for point behaviour. "
        + "Ignored for diagonal and up/down connections, initial entry and reset.";

    /// <summary>
    /// Editable text for the selected spawn's span width. Empty means omitted; otherwise the value must be a finite
    /// number &gt;= 0. Invalid input leaves the authored value unchanged and sets <see cref="HasSelectedSpawnPointSpanWidthError"/>.
    /// </summary>
    public string SelectedSpawnPointSpanWidthText
    {
        get => SelectedRoomRenderOrderItem?.SpawnPoint?.SpanWidth is double width
            ? width.ToString(CultureInfo.InvariantCulture)
            : string.Empty;
        set
        {
            if (SelectedRoomRenderOrderItem?.SpawnPoint is not { } point) return;
            if (!TryParseSpawnSpanWidth(value, out var width))
            {
                SetSpanWidthError(true);
                OnPropertyChanged();
                return;
            }

            SetSpanWidthError(false);
            if (point.SpanWidth == width) return;
            UpdateSpawnPoint(point, point with { SpanWidth = width });
            _onEdited?.Invoke();
        }
    }

    /// <summary>True when the last span width entry was rejected.</summary>
    public bool HasSelectedSpawnPointSpanWidthError => _hasSpanWidthError;

    /// <summary>Explains how the selected spawn's span applies, or why the last entry was rejected.</summary>
    public string SelectedSpawnPointSpanStatusText
    {
        get
        {
            if (_hasSpanWidthError) return "Span width must be empty or a finite number of pixels ≥ 0.";
            if (SelectedRoomRenderOrderItem?.SpawnPoint is not { } point) return string.Empty;
            var direction = ResolveSpawnTravelDirection(_area, Room, point);
            if (direction is null)
                return point.SpanWidth is > 0
                    ? "Span ignored: this spawn has no north, south, east or west connection."
                    : "Span applies only to north, south, east or west connections.";
            var axis = direction is Direction10.North or Direction10.South ? "horizontal" : "vertical";
            return point.SpanWidth is > 0
                ? $"Span is {axis} across the {direction.Value.ToString().ToLowerInvariant()} connection."
                : $"No span: point behaviour on the {direction.Value.ToString().ToLowerInvariant()} connection.";
        }
    }

    /// <summary>Parses span width text. Empty or whitespace is omitted (<see langword="null"/>); otherwise a finite number &gt;= 0 is required.</summary>
    public static bool TryParseSpawnSpanWidth(string? text, out double? width)
    {
        width = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            && !double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out parsed))
            return false;
        if (!double.IsFinite(parsed) || parsed < 0) return false;
        width = parsed;
        return true;
    }

    /// <summary>
    /// Direction of travel for the spawn's associated connection, from this room toward the other room, when it is
    /// cardinal (north, south, east or west); otherwise <see langword="null"/>, meaning a span does not apply.
    /// </summary>
    public static Direction10? ResolveSpawnTravelDirection(Area? area, Room room, RoomSpawnPoint point)
    {
        if (point.TraversalConnectionId is not Guid traversalId || area is null) return null;
        var traversal = area.TraversalConnections.FirstOrDefault(connection => connection.TraversalConnectionId == traversalId);
        if (traversal is null || (traversal.RoomAId != room.Id && traversal.RoomBId != room.Id)) return null;
        var direction = RoomSpawnPointAuthoringService.DirectionFromRoom(traversal, room.Id);
        return direction is Direction10.North or Direction10.South or Direction10.East or Direction10.West
            ? direction
            : null;
    }

    /// <summary>
    /// Canvas geometry for a spawn's span, or <see langword="null"/> when nothing should be drawn (omitted or 0 width,
    /// or no cardinal connection). The player footprint is included when the project's player object resolves.
    /// </summary>
    internal RoomSpawnSpanVisual? BuildSpawnSpanVisual(RoomSpawnPoint point)
    {
        if (point.SpanWidth is not double width || !double.IsFinite(width) || width <= 0) return null;
        var direction = ResolveSpawnTravelDirection(_area, Room, point);
        if (direction is null) return null;

        double? footprintWidth = null;
        double? footprintHeight = null;
        if (_playerObjectResolver?.Invoke() is { } player)
        {
            var source = player.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
            var size = RoomDesignerPreviewObjectViewModel.ResolveUnrotatedFootprintSize(source, _roomGridCellSize);
            footprintWidth = size.Width;
            footprintHeight = size.Height;
        }

        return new RoomSpawnSpanVisual(
            IsHorizontal: direction is Direction10.North or Direction10.South,
            Width: width,
            PlayerFootprintWidth: footprintWidth,
            PlayerFootprintHeight: footprintHeight);
    }

    private void SetSpanWidthError(bool hasError)
    {
        if (_hasSpanWidthError == hasError) return;
        _hasSpanWidthError = hasError;
        OnPropertyChanged(nameof(HasSelectedSpawnPointSpanWidthError));
        OnPropertyChanged(nameof(SelectedSpawnPointSpanStatusText));
    }

    public IReadOnlyList<RoomDesignerPreviewPlacementComparisonMode> PreviewPlacementComparisonModeOptions { get; } =
    [
        RoomDesignerPreviewPlacementComparisonMode.SharedOnly
    ];

    public IReadOnlyList<GameDiagnosticsLevel> RoomDesignerDiagnosticsLevelOptions { get; } =
    [
        GameDiagnosticsLevel.None,
        GameDiagnosticsLevel.Low,
        GameDiagnosticsLevel.Medium,
        GameDiagnosticsLevel.High
    ];

    public ICommand SelectRoomChildObjectCommand { get; }
    public ICommand MoveRoomChildObjectUpCommand { get; }
    public ICommand MoveRoomChildObjectDownCommand { get; }
    public ICommand EditRoomChildObjectImageCommand { get; }
    public ICommand ToggleDefaultSpawnPointCommand { get; }
    public ICommand AddDirectionPiecesCommand { get; }
    public ICommand DuplicateDirectionPieceCommand { get; }
    public ICommand RemoveDirectionPieceCommand { get; }
    public ICommand MoveDirectionPieceUpCommand { get; }
    public ICommand MoveDirectionPieceDownCommand { get; }
    public ICommand SetSnapToDirectionPieceCommand { get; }

    public RoomDesignerImageSlotViewModel? SelectedDirectionPiece
    {
        get => _selectedDirectionPiece;
        set
        {
            if (ReferenceEquals(_selectedDirectionPiece, value)) return;
            if (_selectedDirectionPiece is not null) _selectedDirectionPiece.IsCompositionSelected = false;
            _selectedDirectionPiece = value;
            if (_selectedDirectionPiece is not null) _selectedDirectionPiece.IsCompositionSelected = true;
            OnPropertyChanged();
            RaiseDirectionPieceCommandStates();
        }
    }

    public RoomDesignerImageSlotViewModel? SnapToDirectionPiece => _snapToDirectionPiece;

    public bool IsCompositionPiece(RoomDesignerImageSlotViewModel? item) => item is not null
        && Room.Images.FirstOrDefault(image => image.Slot == item.Entry.Slot) is { } baseEntry
        && !ReferenceEquals(baseEntry, item.Entry);

    public void SetSnapToDirectionPiece(RoomDesignerImageSlotViewModel? item)
    {
        if (item is not null && item.Entry.Slot == RoomImageSlot.Default) return;
        if (ReferenceEquals(_snapToDirectionPiece, item)) return;
        if (_snapToDirectionPiece is not null) _snapToDirectionPiece.IsSnapTarget = false;
        _snapToDirectionPiece = item;
        if (_snapToDirectionPiece is not null) _snapToDirectionPiece.IsSnapTarget = true;
        OnPropertyChanged(nameof(SnapToDirectionPiece));
    }

    public bool CommitDirectionPieceDrag(RoomDesignerImageSlotViewModel item, double originX, double originY, double deltaX, double deltaY, double screenScale)
    {
        if (!IsCompositionPiece(item) || !double.IsFinite(deltaX) || !double.IsFinite(deltaY)) return false;

        var nextX = originX + deltaX;
        var nextY = originY + deltaY;
        var target = SnapToDirectionPiece;
        var snappedToTarget = false;
        if (target is not null && target.Entry.Slot == item.Entry.Slot && !ReferenceEquals(target, item))
        {
            var movingCorners = item.ResolveTransformedCorners(nextX, nextY);
            var targetCorners = target.ResolveTransformedCorners();
            var closestSquared = double.PositiveInfinity;
            var correctionX = 0d;
            var correctionY = 0d;
            foreach (var moving in movingCorners)
            foreach (var fixedCorner in targetCorners)
            {
                var dx = fixedCorner.X - moving.X;
                var dy = fixedCorner.Y - moving.Y;
                var distanceSquared = (dx * dx + dy * dy) * screenScale * screenScale;
                if (distanceSquared < closestSquared)
                {
                    closestSquared = distanceSquared;
                    correctionX = dx;
                    correctionY = dy;
                }
            }

            if (closestSquared <= 100)
            {
                nextX += correctionX;
                nextY += correctionY;
                snappedToTarget = true;
            }
        }

        if (Math.Abs(nextX - originX) < 0.000001 && Math.Abs(nextY - originY) < 0.000001)
        {
            if (snappedToTarget) SetSnapToDirectionPiece(item);
            return false;
        }

        item.OverlayOffsetX = nextX;
        item.OverlayOffsetY = nextY;
        _roomImageMoveUndoStack.Push(new RoomImageMoveUndoEntry(item.Entry, originX, originY, nextX, nextY));
        if (snappedToTarget) SetSnapToDirectionPiece(item);
        return true;
    }

    public bool UndoLastDirectionPieceMove()
    {
        if (!_roomImageMoveUndoStack.TryPop(out var entry)) return false;
        var item = RoomImageSlots.FirstOrDefault(slot => ReferenceEquals(slot.Entry, entry.Entry));
        if (item is null) return false;
        SelectedDirectionPiece = IsCompositionPiece(item) ? item : null;
        item.OverlayOffsetX = entry.PreviousX;
        item.OverlayOffsetY = entry.PreviousY;
        return true;
    }

    public IReadOnlyList<RoomDesignerImageSlotViewModel> CurrentDirectionPieces
    {
        get
        {
            var selectedBase = SelectedDirectionSlot;
            if (selectedBase is null) return Array.Empty<RoomDesignerImageSlotViewModel>();
            return RoomImageSlots
                .Where(slot => slot.Entry.Slot == selectedBase.Entry.Slot && !ReferenceEquals(slot, selectedBase))
                .OrderByDescending(slot => Room.Images.IndexOf(slot.Entry))
                .ToList();
        }
    }

    public IReadOnlyList<RuntimeRoomImageDisplayMode> DisplayModeOptions { get; } =
    [
        RuntimeRoomImageDisplayMode.Independent,
        RuntimeRoomImageDisplayMode.Overlay
    ];

    public IEnumerable<RoomDesignerImageSlotViewModel> DirectionSlots => RoomImageSlots
        .Where(static slot => slot.Entry.Slot is RoomImageSlot.North
            or RoomImageSlot.NorthEast
            or RoomImageSlot.East
            or RoomImageSlot.SouthEast
            or RoomImageSlot.South
            or RoomImageSlot.SouthWest
            or RoomImageSlot.West
            or RoomImageSlot.NorthWest
            or RoomImageSlot.Up
            or RoomImageSlot.Down)
        .GroupBy(static slot => slot.Entry.Slot)
        .Select(static group => group.First());

    public RoomDesignerImageSlotViewModel? SelectedDirectionSlot
    {
        get => _selectedDirectionSlot;
        set
        {
            if (_selectedDirectionSlot == value)
            {
                return;
            }

            _selectedDirectionSlot = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedDirectionThumbnailSource));
            OnPropertyChanged(nameof(ShowNoDirectionImagePlaceholder));
            OnPropertyChanged(nameof(SelectedDirectionHiddenIndicatorText));
            OnPropertyChanged(nameof(CurrentDirectionPieces));
            SelectedDirectionPiece = CurrentDirectionPieces.FirstOrDefault();
            SetSnapToDirectionPiece(null);
            RaiseDirectionPieceCommandStates();
            RaisePreviewPropertiesChanged();
        }
    }

    public RoomDesignerPreviewObjectViewModel? SelectedRoomChildObject
    {
        get => _selectedRoomChildObject;
        set
        {
            if (ReferenceEquals(_selectedRoomChildObject, value))
            {
                return;
            }

            if (_selectedRoomChildObject is not null)
            {
                _selectedRoomChildObject.IsSelected = false;
            }

            _selectedRoomChildObject = value;
            if (_selectedRoomChildObject is not null)
            {
                _selectedRoomChildObject.IsSelected = true;
            }

            OnPropertyChanged();
            if (!_isUpdatingRenderOrderSelection)
            {
                _selectedRoomRenderOrderItem = RoomRenderOrderItems.FirstOrDefault(item => ReferenceEquals(item.PreviewObject, value));
                OnPropertyChanged(nameof(SelectedRoomRenderOrderItem));
            }
            OnPropertyChanged(nameof(RoomDesignerDiagnosticsLines));
            RaiseRoomChildCommandStates();
        }
    }

    public RoomDesignerRenderOrderItemViewModel? SelectedRoomRenderOrderItem
    {
        get => _selectedRoomRenderOrderItem;
        set
        {
            if (ReferenceEquals(_selectedRoomRenderOrderItem, value))
            {
                return;
            }

            // A rebuild replaces the item for the same, unchanged spawn. Re-pushing its field values would overwrite
            // text the producer is typing in the spawn editors, so only notify them when the spawn itself changed.
            var spawnFieldsChanged = value?.SpawnPoint is null
                || _selectedRoomRenderOrderItem?.SpawnPoint is null
                || value.SpawnPoint != _selectedRoomRenderOrderItem.SpawnPoint;
            _selectedRoomRenderOrderItem = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSelectedSpawnPoint));
            if (spawnFieldsChanged)
            {
                OnPropertyChanged(nameof(SelectedSpawnPointFacingOverride));
                OnPropertyChanged(nameof(SelectedSpawnPointUseExactPosition));
                _hasSpanWidthError = false;
                OnPropertyChanged(nameof(HasSelectedSpawnPointSpanWidthError));
                OnPropertyChanged(nameof(SelectedSpawnPointSpanWidthText));
                OnPropertyChanged(nameof(SelectedSpawnPointSpanStatusText));
                OnPropertyChanged(nameof(SelectedSpawnPointX));
                OnPropertyChanged(nameof(SelectedSpawnPointY));
            }
            _isUpdatingRenderOrderSelection = true;
            SelectedRoomChildObject = value?.PreviewObject;
            _isUpdatingRenderOrderSelection = false;
            RaiseRoomChildCommandStates();
        }
    }

    public RoomDesignerPreviewPlacementComparisonMode PreviewPlacementComparisonMode
    {
        get => _previewPlacementComparisonMode;
        set
        {
            if (_previewPlacementComparisonMode == value)
            {
                return;
            }

            _previewPlacementComparisonMode = value;
            foreach (var roomChild in RoomChildObjects)
            {
                roomChild.PlacementComparisonMode = _previewPlacementComparisonMode;
            }

            OnPropertyChanged();
            OnPropertyChanged(nameof(RoomDesignerDiagnosticsLines));
            _onEdited?.Invoke();
        }
    }

    public GameDiagnosticsLevel SelectedRoomDesignerDiagnosticsLevel
    {
        get => _selectedRoomDesignerDiagnosticsLevel;
        set
        {
            if (_selectedRoomDesignerDiagnosticsLevel == value)
            {
                return;
            }

            _selectedRoomDesignerDiagnosticsLevel = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(RoomDesignerDiagnosticsLines));
        }
    }

    public string RoomChildObjectFilter
    {
        get => _roomChildObjectFilter;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "All" : value.Trim();
            if (string.Equals(_roomChildObjectFilter, normalized, StringComparison.Ordinal))
            {
                return;
            }

            _roomChildObjectFilter = normalized;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FilteredRoomChildObjects));
            OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        }
    }

    public RuntimeRoomImageDisplayMode RoomDisplayMode
    {
        get => Room.RoomDisplayMode;
        set
        {
            if (Room.RoomDisplayMode == value)
            {
                return;
            }

            Room.RoomDisplayMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsOverlayMode));
            OnPropertyChanged(nameof(IsIndependentMode));
            RaisePreviewPropertiesChanged();
            _onEdited?.Invoke();
        }
    }

    public bool IsOverlayMode => RoomDisplayMode == RuntimeRoomImageDisplayMode.Overlay;

    public bool IsIndependentMode => RoomDisplayMode == RuntimeRoomImageDisplayMode.Independent;

    public object? SelectedDirectionThumbnailSource => SelectedDirectionSlot?.ThumbnailSource;

    public bool ShowNoDirectionImagePlaceholder => SelectedDirectionSlot?.ThumbnailSource is null;

    public string SelectedDirectionHiddenIndicatorText => SelectedDirectionSlot is { IsPreviewVisible: false }
        ? "Hidden in Preview"
        : string.Empty;

    public object? OverlayPreviewBaseImageSource => DefaultSlot?.ThumbnailSource;

    public IEnumerable<RoomDesignerImageSlotViewModel> OverlayPreviewSlots => RoomImageSlots
        .Where(slot => slot.Entry.Slot != RoomImageSlot.Default
            && FindSlot(slot.Entry.Slot)?.IsPreviewVisible == true
            && slot.HasConfiguredImage)
        .OrderBy(slot => FindSlot(slot.Entry.Slot)?.OverlayRenderOrder ?? slot.OverlayRenderOrder)
        .ThenBy(slot => slot.Entry.Slot);

    public IEnumerable<RoomDesignerImageSlotViewModel> IndependentPreviewSlots => SelectedDirectionSlot is { IsPreviewVisible: true } selected
        ? RoomImageSlots.Where(slot => slot.Entry.Slot == selected.Entry.Slot && slot.HasConfiguredImage)
        : Enumerable.Empty<RoomDesignerImageSlotViewModel>();

    public object? OverlayPreviewDirectionalImageSource => SelectedDirectionSlot is { IsPreviewVisible: true }
        ? SelectedDirectionSlot.VariantThumbnailSource
        : null;

    public double OverlayPreviewDirectionalOffsetX => SelectedDirectionSlot?.OverlayOffsetX ?? 0;

    public double OverlayPreviewDirectionalOffsetY => SelectedDirectionSlot?.OverlayOffsetY ?? 0;

    public double OverlayPreviewDirectionalRotation => SelectedDirectionSlot?.OverlayRotationDegrees ?? 0;

    public System.Windows.HorizontalAlignment OverlayPreviewDirectionalHorizontalAlignment =>
        SelectedDirectionSlot?.OverlayHorizontalAlignment ?? System.Windows.HorizontalAlignment.Left;

    public System.Windows.VerticalAlignment OverlayPreviewDirectionalVerticalAlignment =>
        SelectedDirectionSlot?.OverlayVerticalAlignment ?? System.Windows.VerticalAlignment.Top;

    public System.Windows.Point OverlayPreviewDirectionalRenderTransformOrigin =>
        SelectedDirectionSlot?.OverlayRenderTransformOrigin ?? new System.Windows.Point(0.5, 0.5);

    public object? IndependentPreviewImageSource => SelectedDirectionSlot is { IsPreviewVisible: true }
        ? SelectedDirectionSlot.ThumbnailSource
        : null;

    public bool ShowNoPreviewImagePlaceholder => IsOverlayMode
        ? OverlayPreviewBaseImageSource is null && !OverlayPreviewSlots.Any(slot => slot.VariantThumbnailSource is not null)
        : !IndependentPreviewSlots.Any(slot => slot.VariantThumbnailSource is not null);

    public IReadOnlyList<RoomDesignerPreviewObjectViewModel> RenderableRoomChildObjects =>
        RoomChildObjects.Where(static item => item.IsRenderable).ToList();

    public IReadOnlyList<RoomDesignerPreviewObjectViewModel> FilteredRoomChildObjects => RoomChildObjectFilter switch
    {
        "Visible" => RoomChildObjects.Where(static item => item.IncludeInPreview).ToList(),
        "Hidden" => RoomChildObjects.Where(static item => !item.IncludeInPreview).ToList(),
        _ => RoomChildObjects.ToList()
    };

    public IReadOnlyList<RoomDesignerRenderOrderItemViewModel> FilteredRoomRenderOrderItems => RoomChildObjectFilter switch
    {
        "Visible" => RoomRenderOrderItems.Where(static item => item.IsSpawnPoint || item.IncludeInPreview).ToList(),
        "Hidden" => RoomRenderOrderItems.Where(static item => !item.IsSpawnPoint && !item.IncludeInPreview).ToList(),
        _ => RoomRenderOrderItems.ToList()
    };

    public IReadOnlyList<RoomDesignerRenderOrderItemViewModel> RenderableRoomRenderOrderItems =>
        RoomPreviewRenderOrderItems.Where(static item => item.IsRenderable).ToList();

    public IReadOnlyList<string> RoomDesignerDiagnosticsLines => BuildRoomDesignerDiagnosticsLines();

    public bool HasRenderableRoomChildObjects => RenderableRoomRenderOrderItems.Count > 0;

    public double SpawnPointPreviewX => Room.SpawnPoint.X;

    public double SpawnPointPreviewY => Room.SpawnPoint.Y;

    public string SpawnPointPreviewToolTip =>
        $"Room spawn point (drag to move). Render Z-order: {Room.SpawnPoint.RenderZOrder?.ToString(CultureInfo.InvariantCulture) ?? "default"}.";

    public int DesignerCanvasWidth
    {
        get => _designerCanvasWidth;
        set
        {
            if (_designerCanvasWidth == value)
            {
                return;
            }

            _designerCanvasWidth = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SpawnPointPreviewX));
            OnPropertyChanged(nameof(EffectiveGridColumns));
            OnPropertyChanged(nameof(EffectiveGridRows));
            OnPropertyChanged(nameof(EffectiveGridSummary));
        }
    }

    public int DesignerCanvasHeight
    {
        get => _designerCanvasHeight;
        set
        {
            if (_designerCanvasHeight == value)
            {
                return;
            }

            _designerCanvasHeight = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SpawnPointPreviewY));
            OnPropertyChanged(nameof(EffectiveGridColumns));
            OnPropertyChanged(nameof(EffectiveGridRows));
            OnPropertyChanged(nameof(EffectiveGridSummary));
        }
    }

    public int RoomGridCellSize
    {
        get => _roomGridCellSize;
        set
        {
            var sanitized = value > 0 ? value : 40;
            if (_roomGridCellSize == sanitized)
            {
                return;
            }

            _roomGridCellSize = sanitized;
            BuildRoomChildObjects();

            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveGridColumns));
            OnPropertyChanged(nameof(EffectiveGridRows));
            OnPropertyChanged(nameof(EffectiveGridSummary));
        }
    }

    public int EffectiveGridColumns => Math.Max(1, DesignerCanvasWidth / Math.Max(1, RoomGridCellSize));

    public int EffectiveGridRows => Math.Max(1, DesignerCanvasHeight / Math.Max(1, RoomGridCellSize));

    public string EffectiveGridSummary => $"{EffectiveGridColumns} columns x {EffectiveGridRows} rows";

    public bool IsGridVisible
    {
        get => _isGridVisible;
        set
        {
            if (_isGridVisible == value)
            {
                return;
            }

            _isGridVisible = value;
            OnPropertyChanged();
            _onDesignerPreferencesChanged?.Invoke(this);
        }
    }

    public bool IsSnapToGridEnabled
    {
        get => _isSnapToGridEnabled;
        set
        {
            if (_isSnapToGridEnabled == value)
            {
                return;
            }

            _isSnapToGridEnabled = value;
            OnPropertyChanged();
            _onDesignerPreferencesChanged?.Invoke(this);
        }
    }

    public bool TryMoveRoomSpawnPoint(RoomDesignerRenderOrderItemViewModel item, double x, double y)
    {
        if (item.SpawnPoint is null || !double.IsFinite(x) || !double.IsFinite(y)) return false;

        var nextX = Math.Clamp(x, 0, Math.Max(0, DesignerCanvasWidth));
        var nextY = Math.Clamp(y, 0, Math.Max(0, DesignerCanvasHeight));
        if (IsSnapToGridEnabled)
        {
            nextX = Math.Clamp(SnapCoordinate(nextX), 0, Math.Max(0, DesignerCanvasWidth));
            nextY = Math.Clamp(SnapCoordinate(nextY), 0, Math.Max(0, DesignerCanvasHeight));
        }

        UpdateSpawnPoint(item.SpawnPoint, item.SpawnPoint with { X = nextX, Y = nextY });
        _onEdited?.Invoke();
        return true;
    }

    private void Room_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!string.Equals(e.PropertyName, nameof(Room.SpawnPoints), StringComparison.Ordinal)
            && !string.Equals(e.PropertyName, nameof(Room.SpawnPoint), StringComparison.Ordinal))
        {
            return;
        }

        OnPropertyChanged(nameof(SpawnPointPreviewX));
        OnPropertyChanged(nameof(SpawnPointPreviewY));
        OnPropertyChanged(nameof(SpawnPointPreviewToolTip));
        var spawnPointItem = RoomRenderOrderItems.FirstOrDefault(static item => item.IsSpawnPoint);
        if (_isSavingRoomRenderOrder)
        {
            spawnPointItem?.NotifySpawnPointChanged();
            return;
        }

        var selectedObjectId = _selectedRoomRenderOrderItem?.PreviewObject?.GameObject.ObjectId;
        var selectedSpawnPoint = _selectedRoomRenderOrderItem?.IsSpawnPoint == true;
        var selectedTraversalId = _selectedRoomRenderOrderItem?.SpawnPoint?.TraversalConnectionId;
        var selectedIsDefaultSpawn = _selectedRoomRenderOrderItem?.SpawnPoint?.IsDefault == true;
        BuildRoomRenderOrderItems();
        if (selectedSpawnPoint)
        {
            SelectedRoomRenderOrderItem = RoomRenderOrderItems.FirstOrDefault(item => item.IsSpawnPoint
                && item.SpawnPoint?.TraversalConnectionId == selectedTraversalId
                && item.SpawnPoint?.IsDefault == selectedIsDefaultSpawn);
        }
        else if (selectedObjectId.HasValue)
        {
            _selectedRoomRenderOrderItem = RoomRenderOrderItems.FirstOrDefault(item =>
                item.PreviewObject?.GameObject.ObjectId == selectedObjectId.Value);
            OnPropertyChanged(nameof(SelectedRoomRenderOrderItem));
        }

        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(FilteredRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        RaiseRoomChildCommandStates();
    }

    public IEnumerable<RoomDesignerImageSlotViewModel> OverlaySlots => RoomImageSlots.Where(slot =>
        slot.Entry.Slot != RoomImageSlot.Default
        && slot.HasConfiguredImage);

    public string Title => Room.Name;

    public string Description
    {
        get => Room.Description;
        set
        {
            if (Room.Description == value)
            {
                return;
            }

            Room.Description = value;
            OnPropertyChanged();
        }
    }

    public void BuildImageSlots()
    {
        SetSnapToDirectionPiece(null);
        RoomImageSlots.Clear();
        foreach (var entry in Room.Images.OrderBy(static i => i.Slot))
        {
            RoomImageSlots.Add(CreateImageSlotViewModel(entry));
        }

        OnPropertyChanged(nameof(DefaultSlot));
        OnPropertyChanged(nameof(NorthSlot));
        OnPropertyChanged(nameof(NorthEastSlot));
        OnPropertyChanged(nameof(EastSlot));
        OnPropertyChanged(nameof(SouthEastSlot));
        OnPropertyChanged(nameof(SouthSlot));
        OnPropertyChanged(nameof(SouthWestSlot));
        OnPropertyChanged(nameof(WestSlot));
        OnPropertyChanged(nameof(NorthWestSlot));
        OnPropertyChanged(nameof(UpSlot));
        OnPropertyChanged(nameof(DownSlot));
        OnPropertyChanged(nameof(OverlaySlots));
        OnPropertyChanged(nameof(DirectionSlots));

        SelectedDirectionSlot = DirectionSlots.FirstOrDefault();
        OnPropertyChanged(nameof(RoomDisplayMode));
        OnPropertyChanged(nameof(IsOverlayMode));
        OnPropertyChanged(nameof(IsIndependentMode));
        RaisePreviewPropertiesChanged();
        OnPropertyChanged(nameof(CurrentDirectionPieces));
        SelectedDirectionPiece = CurrentDirectionPieces.FirstOrDefault();
    }

    private void AddDirectionPieces()
    {
        if (SelectedDirectionSlot is not { } selectedBase) return;

        var picker = new Microsoft.Win32.OpenFileDialog
        {
            Title = $"Add images to {selectedBase.SlotLabel}",
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|All files|*.*",
            Multiselect = true,
            CheckFileExists = true
        };
        if (picker.ShowDialog() != true) return;

        foreach (var path in picker.FileNames)
        {
            var entry = new RoomImageEntry
            {
                Slot = selectedBase.Entry.Slot,
                OverlayRenderOrder = selectedBase.Entry.OverlayRenderOrder,
                Image = new RoomImageVariant { FullImagePath = path }
            };
            var lastInGroup = Room.Images.FindLastIndex(image => image.Slot == entry.Slot);
            Room.Images.Insert(lastInGroup >= 0 ? lastInGroup + 1 : Room.Images.Count, entry);
            RoomImageSlots.Add(CreateImageSlotViewModel(entry));
        }

        OrderRoomImageSlotViewModels();
        SelectedDirectionPiece = CurrentDirectionPieces.LastOrDefault();
        OnPropertyChanged(nameof(CurrentDirectionPieces));
        OnSlotEdited();
    }

    private void DuplicateSelectedDirectionPiece()
    {
        if (SelectedDirectionPiece is not { } selected) return;
        var source = selected.Entry;
        var duplicate = new RoomImageEntry
        {
            Slot = source.Slot,
            OverlayRenderOrder = FindSlot(source.Slot)?.Entry.OverlayRenderOrder ?? source.OverlayRenderOrder,
            OverlayOffsetX = source.OverlayOffsetX,
            OverlayOffsetY = source.OverlayOffsetY,
            OverlayRotationDegrees = source.OverlayRotationDegrees,
            Image = new RoomImageVariant
            {
                FullImagePath = source.Image.FullImagePath,
                GrayMapImagePath = source.Image.GrayMapImagePath,
                NormalMapImagePath = source.Image.NormalMapImagePath
            }
        };
        var lastInGroup = Room.Images.FindLastIndex(image => image.Slot == duplicate.Slot);
        Room.Images.Insert(lastInGroup + 1, duplicate);
        RoomImageSlots.Add(CreateImageSlotViewModel(duplicate));
        OrderRoomImageSlotViewModels();
        OnPropertyChanged(nameof(CurrentDirectionPieces));
        SelectedDirectionPiece = RoomImageSlots.First(slot => ReferenceEquals(slot.Entry, duplicate));
        OnSlotEdited();
    }

    private void RemoveSelectedDirectionPiece()
    {
        if (SelectedDirectionPiece is not { } selected) return;
        Room.Images.Remove(selected.Entry);
        RoomImageSlots.Remove(selected);
        if (ReferenceEquals(SnapToDirectionPiece, selected)) SetSnapToDirectionPiece(null);
        SelectedDirectionPiece = CurrentDirectionPieces.FirstOrDefault();
        OnPropertyChanged(nameof(CurrentDirectionPieces));
        OnSlotEdited();
    }

    private bool CanMoveSelectedDirectionPieceUp() => CanMoveSelectedDirectionPiece(-1);
    private bool CanMoveSelectedDirectionPieceDown() => CanMoveSelectedDirectionPiece(1);
    private void MoveSelectedDirectionPieceUp() => MoveSelectedDirectionPiece(-1);
    private void MoveSelectedDirectionPieceDown() => MoveSelectedDirectionPiece(1);

    private bool CanMoveSelectedDirectionPiece(int delta)
    {
        if (SelectedDirectionPiece is null) return false;
        var pieces = CurrentDirectionPieces.ToList();
        var index = pieces.IndexOf(SelectedDirectionPiece);
        return index + delta >= 0 && index + delta < pieces.Count;
    }

    private void MoveSelectedDirectionPiece(int delta)
    {
        if (SelectedDirectionPiece is null) return;
        var pieces = CurrentDirectionPieces.ToList();
        var current = pieces.IndexOf(SelectedDirectionPiece);
        var target = current + delta;
        if (current < 0 || target < 0 || target >= pieces.Count) return;

        var other = pieces[target];
        var currentImageIndex = Room.Images.IndexOf(SelectedDirectionPiece.Entry);
        var otherImageIndex = Room.Images.IndexOf(other.Entry);
        (Room.Images[currentImageIndex], Room.Images[otherImageIndex]) = (Room.Images[otherImageIndex], Room.Images[currentImageIndex]);
        OrderRoomImageSlotViewModels();
        OnPropertyChanged(nameof(CurrentDirectionPieces));
        OnSlotEdited();
    }

    private RoomDesignerImageSlotViewModel CreateImageSlotViewModel(RoomImageEntry entry) =>
        new(entry, OnSlotEdited, _projectFilePathAccessor, preferredSourceBucket: "rooms", runtimeExportDirectoryAccessor: _runtimeExportDirectoryAccessor,
            roomWidthPixels: Room.RoomImageCanvasWidth, roomHeightPixels: Room.RoomImageCanvasHeight,
            isAdditionalCompositionPiece: !ReferenceEquals(Room.Images.FirstOrDefault(image => image.Slot == entry.Slot), entry));

    private void OrderRoomImageSlotViewModels()
    {
        var ordered = RoomImageSlots.OrderBy(static slot => slot.Entry.Slot)
            .ThenBy(slot => Room.Images.IndexOf(slot.Entry))
            .ToList();
        for (var index = 0; index < ordered.Count; index++)
        {
            var currentIndex = RoomImageSlots.IndexOf(ordered[index]);
            if (currentIndex != index) RoomImageSlots.Move(currentIndex, index);
        }
    }

    private void RaiseDirectionPieceCommandStates()
    {
        (DuplicateDirectionPieceCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (RemoveDirectionPieceCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (MoveDirectionPieceUpCommand as RelayCommand)?.RaiseCanExecuteChanged();
        (MoveDirectionPieceDownCommand as RelayCommand)?.RaiseCanExecuteChanged();
    }

    public void BuildRoomChildObjects()
    {
        RefreshDefinitionSettingsSubscriptions();
        RefreshRootPlacementSubscriptions();
        var selectedObjectId = SelectedRoomChildObject?.GameObject.ObjectId;
        var selectedSpawnPoint = _selectedRoomRenderOrderItem?.IsSpawnPoint == true;
        var selectedSpawnTraversalId = _selectedRoomRenderOrderItem?.SpawnPoint?.TraversalConnectionId;
        var selectedSpawnIsDefault = _selectedRoomRenderOrderItem?.SpawnPoint?.IsDefault == true;

        foreach (var preview in RoomChildObjects)
        {
            preview.Dispose();
        }
        _derivedStructuralPartOrders.Clear();
        RoomChildObjects.Clear();

        // Leave a full room-object/family rank interval between each root so structural
        // part ranks cannot cross the Z layer assigned to a neighboring room object.
        var drawOrderStride = GetRoomDrawOrderStride();
        for (var index = 0; index < Room.GameObjects.Count; index++)
        {
            var gameObject = Room.GameObjects[index];
            var rootDrawOrder = (Room.GameObjects.Count - index) * drawOrderStride;
            var preview = new RoomDesignerPreviewObjectViewModel(gameObject, OnRoomChildObjectEdited, _projectFilePathAccessor, _definitionResolver, _runtimeExportDirectoryAccessor)
            {
                DrawOrderZIndex = gameObject.RenderZOrder != 0
                    ? gameObject.RenderZOrder * drawOrderStride
                    : rootDrawOrder
            };
            preview.PlacementComparisonMode = _previewPlacementComparisonMode;
            preview.UpdateGridCellSize(_roomGridCellSize);

            RoomChildObjects.Add(preview);
            AddVisibleContainedObjectPreviews(preview, preview.DrawOrderZIndex, 1, gameObject.ObjectId);
        }

        // Once the author has explicitly arranged the visible room objects, preserve that
        // flat draw order across rebuilds even though the objects remain in their original
        // containment hierarchy.
        if (RoomChildObjects.Count > 0 && RoomChildObjects.All(item => item.GameObject.RenderZOrder != 0))
        {
            var orderedPreviews = RoomChildObjects
                .OrderByDescending(item => item.GameObject.RenderZOrder)
                .ToList();
            RoomChildObjects.Clear();
            foreach (var preview in orderedPreviews)
            {
                preview.DrawOrderZIndex = preview.GameObject.RenderZOrder * drawOrderStride;
                RoomChildObjects.Add(preview);
            }
        }

        BuildRoomRenderOrderItems();

        SelectedRoomChildObject = selectedObjectId.HasValue
            ? RoomChildObjects.FirstOrDefault(item => item.GameObject.ObjectId == selectedObjectId.Value)
            : selectedSpawnPoint ? null : RoomChildObjects.FirstOrDefault();
        if (selectedSpawnPoint)
        {
            // Keep the same spawn selected across rebuilds (the project-wide edit notification rebuilds on every
            // keystroke); falling back to the first spawn would jump to the default while the producer types.
            SelectedRoomRenderOrderItem = RoomRenderOrderItems.FirstOrDefault(item => item.IsSpawnPoint
                    && item.SpawnPoint?.TraversalConnectionId == selectedSpawnTraversalId
                    && item.SpawnPoint?.IsDefault == selectedSpawnIsDefault)
                ?? RoomRenderOrderItems.FirstOrDefault(static item => item.IsSpawnPoint);
        }

        OnPropertyChanged(nameof(RenderableRoomChildObjects));
        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(HasRenderableRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        OnPropertyChanged(nameof(RoomDesignerDiagnosticsLines));
        RaiseRoomChildCommandStates();
    }

    public void Dispose()
    {
        Room.PropertyChanged -= Room_OnPropertyChanged;
        foreach (var root in _rootPlacementSubscriptions)
        {
            root.PropertyChanged -= OnRootPlacementPropertyChanged;
        }
        _rootPlacementSubscriptions.Clear();
        foreach (var source in _definitionSettingsSubscriptions)
        {
            source.PropertyChanged -= OnDefinitionSettingsPropertyChanged;
        }
        _definitionSettingsSubscriptions.Clear();
        foreach (var preview in RoomChildObjects)
        {
            preview.Dispose();
        }
        _derivedStructuralPartOrders.Clear();
        RoomChildObjects.Clear();
        foreach (var renderOrderItem in RoomPreviewRenderOrderItems)
        {
            renderOrderItem.Detach();
        }
        RoomPreviewRenderOrderItems.Clear();
        RoomRenderOrderItems.Clear();
    }

    private void BuildRoomRenderOrderItems()
    {
        foreach (var existingItem in RoomPreviewRenderOrderItems)
        {
            existingItem.Detach();
        }

        RoomPreviewRenderOrderItems.Clear();
        RoomRenderOrderItems.Clear();
        foreach (var preview in RoomChildObjects)
        {
            var item = new RoomDesignerRenderOrderItemViewModel(Room, preview, preview.DrawOrderZIndex);
            RoomPreviewRenderOrderItems.Add(item);
            if (!preview.IsDefinitionPreview && !preview.GameObject.IsPartOfParent)
            {
                RoomRenderOrderItems.Add(item);
            }
        }

        var drawOrderStride = GetRoomDrawOrderStride();
        var defaultSpawnPointOrder = RoomPreviewRenderOrderItems.Count == 0
            ? drawOrderStride
            : RoomPreviewRenderOrderItems.Max(static item => item.DrawOrderZIndex) + drawOrderStride;
        var spawnPoints = Room.SpawnPoints;
        for (var index = 0; index < spawnPoints.Count; index++)
        {
            var point = spawnPoints[index];
            var label = point.IsDefault ? "Player Spawn Point (Default)" : "Player Spawn Point";
            var markerText = "•";
            if (point.TraversalConnectionId is Guid traversalId)
            {
                var traversal = _area?.TraversalConnections.FirstOrDefault(connection => connection.TraversalConnectionId == traversalId);
                var sourceName = traversal is null
                    ? "unknown traversal"
                    : _area!.Rooms.FirstOrDefault(room => room.Id == (traversal.RoomAId == Room.Id ? traversal.RoomBId : traversal.RoomAId))?.Name ?? "unknown room";
                var arrival = traversal is null ? "unknown direction" : RoomSpawnPointAuthoringService.DirectionFromRoom(traversal, Room.Id).ToString();
                label += $" — {arrival} toward {sourceName} (arrives in {Room.Name})";
                markerText = traversal is null
                    ? "?"
                    : GetSpawnPointDirectionMarker(RoomSpawnPointAuthoringService.DirectionFromRoom(traversal, Room.Id));
            }
            var spawnOrder = point.RenderZOrder is int authoredSpawnOrder
                ? authoredSpawnOrder * drawOrderStride
                : defaultSpawnPointOrder + index * drawOrderStride;
            var item = new RoomDesignerRenderOrderItemViewModel(Room, point, label, markerText, spawnOrder,
                BuildSpawnSpanVisual(point));
            RoomPreviewRenderOrderItems.Add(item);
            RoomRenderOrderItems.Add(item);
        }

        var orderedPreviewItems = RoomPreviewRenderOrderItems
            .OrderByDescending(static item => item.DrawOrderZIndex)
            .ToList();
        RoomPreviewRenderOrderItems.Clear();
        foreach (var item in orderedPreviewItems)
        {
            RoomPreviewRenderOrderItems.Add(item);
        }

        var orderedItems = RoomRenderOrderItems
            .OrderByDescending(static item => item.DrawOrderZIndex)
            .ToList();
        RoomRenderOrderItems.Clear();
        foreach (var item in orderedItems)
        {
            RoomRenderOrderItems.Add(item);
        }
        OnPropertyChanged(nameof(HasDefaultSpawnPoint));
        OnPropertyChanged(nameof(DefaultSpawnPointButtonText));
    }

    private void ToggleDefaultSpawnPoint()
    {
        if (HasDefaultSpawnPoint)
        {
            Room.SetDefaultSpawnPoint(null);
        }
        else
        {
            Room.SetDefaultSpawnPoint(new RoomSpawnPoint(
                DesignerCanvasWidth / 2d,
                DesignerCanvasHeight / 2d,
                GetTopSpawnPointRenderOrder(),
                IsDefault: true));
        }
        _onEdited?.Invoke();
    }

    private int GetTopSpawnPointRenderOrder()
    {
        var drawOrderStride = GetRoomDrawOrderStride();
        return RoomRenderOrderItems.Count == 0
            ? 1
            : (RoomRenderOrderItems.Max(static item => item.DrawOrderZIndex) / drawOrderStride) + 1;
    }

    private static string GetSpawnPointDirectionMarker(Direction10 direction) => direction switch
    {
        Direction10.North => "N",
        Direction10.NorthEast => "NE",
        Direction10.East => "E",
        Direction10.SouthEast => "SE",
        Direction10.South => "S",
        Direction10.SouthWest => "SW",
        Direction10.West => "W",
        Direction10.NorthWest => "NW",
        Direction10.Up => "U",
        Direction10.Down => "D",
        _ => "?"
    };

    private void UpdateSpawnPoint(RoomSpawnPoint previous, RoomSpawnPoint next)
    {
        if (previous.X != next.X || previous.Y != next.Y)
            next = next with { IsAutoGeneratedPosition = false, GeneratedPositionX = null, GeneratedPositionY = null };
        var points = Room.SpawnPoints.ToList();
        var index = points.FindIndex(point => point == previous);
        if (index < 0) return;
        points[index] = next;
        Room.SpawnPoints = points;
    }

    private void UpdateSelectedSpawnCoordinate(double? value, bool isX)
    {
        if (value is not double coordinate || !double.IsFinite(coordinate)
            || SelectedRoomRenderOrderItem?.SpawnPoint is not { } point) return;
        UpdateSpawnPoint(point, point with { X = isX ? Math.Clamp(coordinate, 0, DesignerCanvasWidth) : point.X,
            Y = isX ? point.Y : Math.Clamp(coordinate, 0, DesignerCanvasHeight) });
        _onEdited?.Invoke();
    }

    private void RefreshDefinitionSettingsSubscriptions()
    {
        var activeSources = new HashSet<GameObject>();
        void Visit(GameObject current)
        {
            var effectiveSource = current.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
            activeSources.Add(effectiveSource);
            var children = current.IsRoomInstance ? effectiveSource.ContainedObjects : current.ContainedObjects;
            foreach (var child in children)
            {
                Visit(child);
            }
        }

        foreach (var root in Room.GameObjects)
        {
            Visit(root);
        }

        foreach (var obsolete in _definitionSettingsSubscriptions.Except(activeSources).ToList())
        {
            obsolete.PropertyChanged -= OnDefinitionSettingsPropertyChanged;
            _definitionSettingsSubscriptions.Remove(obsolete);
        }

        foreach (var source in activeSources.Except(_definitionSettingsSubscriptions))
        {
            source.PropertyChanged += OnDefinitionSettingsPropertyChanged;
            _definitionSettingsSubscriptions.Add(source);
        }
    }

    private void OnDefinitionSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(e.PropertyName)
            || string.Equals(e.PropertyName, nameof(GameObject.HideContainedObjects), StringComparison.Ordinal))
        {
            BuildRoomChildObjects();
        }
    }

    private void RefreshRootPlacementSubscriptions()
    {
        var currentRoots = Room.GameObjects.ToHashSet();
        foreach (var obsolete in _rootPlacementSubscriptions.Except(currentRoots).ToList())
        {
            obsolete.PropertyChanged -= OnRootPlacementPropertyChanged;
            _rootPlacementSubscriptions.Remove(obsolete);
        }
        foreach (var root in currentRoots.Except(_rootPlacementSubscriptions))
        {
            root.PropertyChanged += OnRootPlacementPropertyChanged;
            _rootPlacementSubscriptions.Add(root);
        }
    }

    private void OnRootPlacementPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null
            || e.PropertyName == nameof(GameObject.PositionX)
            || e.PropertyName == nameof(GameObject.PositionY)
            || e.PropertyName == nameof(GameObject.ImageRotationDegrees))
        {
            BuildRoomChildObjects();
        }
    }

    private void AddVisibleContainedObjectPreviews(RoomDesignerPreviewObjectViewModel parentPreview, int rootDrawOrder, int depth, Guid rootPlacementId)
    {
        var parent = parentPreview.GameObject;
        var effectiveParent = parent.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
        var children = parent.IsRoomInstance ? effectiveParent.ContainedObjects : parent.ContainedObjects;
        foreach (var child in children)
        {
            var effectiveChild = child.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
            var isStructuralPart = effectiveChild.IsPartOfParent;
            var isVisibleWhileContained = isStructuralPart
                || (effectiveChild.IsInventoriable && effectiveChild.ShowWhenContained.HasValue
                    ? effectiveChild.ShowWhenContained.Value
                    : !effectiveParent.HideContainedObjects);
            if (!isVisibleWhileContained)
            {
                continue;
            }

            // Structural parts defined by a linked object need a throwaway proxy because
            // their placement is inherited from the definition rather than the instance.
            var previewObject = parent.IsRoomInstance
                ? isStructuralPart
                    ? CreateLinkedStructuralPartPreview(parentPreview, child, effectiveParent, effectiveChild)
                    : CreateLinkedContainedObjectPreview(parent, child, effectiveChild)
                : child;
            var structuralPlacement = isStructuralPart && !parent.IsRoomInstance
                ? ResolveStructuralPartPreviewPlacement(parentPreview, effectiveParent, effectiveChild)
                : (StructuralPartPreviewPlacement?)null;
            if (parent.IsRoomInstance && isStructuralPart)
            {
                _derivedStructuralPartOrders[previewObject.ObjectId] =
                    (rootPlacementId, effectiveChild.StructuralPartRelativeRenderOrder);
            }

            var preview = new RoomDesignerPreviewObjectViewModel(
                previewObject,
                OnRoomChildObjectEdited,
                _projectFilePathAccessor,
                _definitionResolver,
                _runtimeExportDirectoryAccessor,
                structuralPlacement?.X,
                structuralPlacement?.Y,
                structuralPlacement?.RotationDegrees,
                isDefinitionPreview: parent.IsRoomInstance)
            {
                // Structural children use their definition-owned rank relative to the
                // parent's draw order; ordinary contained objects retain room ordering.
                DrawOrderZIndex = isStructuralPart
                    ? ResolveStructuralPartDrawOrder(rootDrawOrder, effectiveChild.StructuralPartRelativeRenderOrder)
                    : rootDrawOrder + (effectiveChild.RenderZOrder != 0 ? effectiveChild.RenderZOrder : -depth)
            };
            preview.PlacementComparisonMode = _previewPlacementComparisonMode;
            preview.UpdateGridCellSize(_roomGridCellSize);
            RoomChildObjects.Add(preview);

            AddVisibleContainedObjectPreviews(preview, rootDrawOrder, depth + 1, rootPlacementId);
        }
    }

    private static GameObject CreateLinkedContainedObjectPreview(GameObject parent, GameObject child, GameObject effectiveChild)
    {
        var placement = effectiveChild.Placement;
        return new GameObject
        {
            ObjectId = CreateDerivedPreviewId(parent.ObjectId, child.ObjectId),
            Name = effectiveChild.Name,
            LinkedBaseObjectId = child.ObjectId,
            IsPartOfParent = effectiveChild.IsPartOfParent,
            Placement = placement is null
                ? new StructuralPartPlacement()
                : new StructuralPartPlacement
                {
                    Mode = placement.Mode,
                    ParentRelativeOffsetX = placement.ParentRelativeOffsetX,
                    ParentRelativeOffsetY = placement.ParentRelativeOffsetY,
                    RoomCoordinateX = placement.RoomCoordinateX,
                    RoomCoordinateY = placement.RoomCoordinateY
                },
            PositionX = effectiveChild.PositionX,
            PositionY = effectiveChild.PositionY,
            ImageRotationDegrees = effectiveChild.ImageRotationDegrees
        };
    }

    private GameObject CreateLinkedStructuralPartPreview(RoomDesignerPreviewObjectViewModel parentPreview, GameObject child, GameObject effectiveParent, GameObject effectiveChild)
    {
        var authoredPlacement = effectiveChild.Placement ?? new StructuralPartPlacement();
        var resolvedPlacement = ResolveStructuralPartPreviewPlacement(parentPreview, effectiveParent, effectiveChild);

        return new GameObject
        {
            ObjectId = CreateDerivedPreviewId(parentPreview.GameObject.ObjectId, child.ObjectId),
            Name = effectiveChild.Name,
            LinkedBaseObjectId = child.ObjectId,
            IsPartOfParent = true,
            Placement = new StructuralPartPlacement
            {
                Mode = authoredPlacement.Mode,
                ParentRelativeOffsetX = authoredPlacement.ParentRelativeOffsetX,
                ParentRelativeOffsetY = authoredPlacement.ParentRelativeOffsetY,
                RoomCoordinateX = authoredPlacement.RoomCoordinateX,
                RoomCoordinateY = authoredPlacement.RoomCoordinateY
            },
            PositionX = resolvedPlacement.X,
            PositionY = resolvedPlacement.Y,
            ImageRotationDegrees = resolvedPlacement.RotationDegrees
        };
    }

    private StructuralPartPreviewPlacement ResolveStructuralPartPreviewPlacement(
        RoomDesignerPreviewObjectViewModel parentPreview,
        GameObject effectiveParent,
        GameObject effectiveChild)
    {
        var placement = effectiveChild.Placement ?? new StructuralPartPlacement();
        if (placement.Mode != StructuralPartPlacementKind.ParentRelative)
        {
            return new StructuralPartPreviewPlacement(
                placement.RoomCoordinateX ?? effectiveChild.PositionX,
                placement.RoomCoordinateY ?? effectiveChild.PositionY,
                effectiveChild.ImageRotationDegrees);
        }

        var offsetX = placement.ParentRelativeOffsetX.GetValueOrDefault();
        var offsetY = placement.ParentRelativeOffsetY.GetValueOrDefault();
        var parentScale = effectiveParent.ResolveImageScale(null);
        if (double.IsFinite(parentScale) && parentScale > 0)
        {
            offsetX *= parentScale;
            offsetY *= parentScale;
        }

        // Nest from the concrete parent's composed footprint, never its authored
        // local position or its fitted bitmap origin. Scale adaptation stays above.
        var childSize = RoomDesignerPreviewObjectViewModel.ResolveUnrotatedFootprintSize(effectiveChild, _roomGridCellSize);
        var composed = FoundationRenderablePlacementMath.ComposeChildFootprintPlacement(
            parentPreview.PositionX,
            parentPreview.PositionY,
            parentPreview.RoomRotationDegrees,
            parentPreview.UnrotatedFootprintWidthPixels,
            parentPreview.UnrotatedFootprintHeightPixels,
            offsetX,
            offsetY,
            effectiveChild.ImageRotationDegrees,
            childSize.Width,
            childSize.Height);
        return new StructuralPartPreviewPlacement(
            composed.RoomOriginX,
            composed.RoomOriginY,
            composed.AbsoluteRotationDegrees);
    }

    private static Guid CreateDerivedPreviewId(Guid parentPlacementId, Guid childDefinitionId)
    {
        var material = parentPlacementId.ToByteArray().Concat(childDefinitionId.ToByteArray()).ToArray();
        return new Guid(SHA256.HashData(material).AsSpan(0, 16));
    }

    private static int ResolveStructuralPartDrawOrder(int parentDrawOrder, int? relativeOrder) =>
        parentDrawOrder + (relativeOrder is null or 0 ? 1 : relativeOrder.Value);

    private void RefreshDerivedStructuralPartDrawOrders()
    {
        foreach (var (previewObjectId, placement) in _derivedStructuralPartOrders)
        {
            var parent = RoomChildObjects.FirstOrDefault(preview =>
                !preview.GameObject.IsPartOfParent && preview.GameObject.ObjectId == placement.ParentPlacementId);
            var part = RoomChildObjects.FirstOrDefault(preview => preview.GameObject.ObjectId == previewObjectId);
            if (parent is not null && part is not null)
            {
                part.DrawOrderZIndex = ResolveStructuralPartDrawOrder(parent.DrawOrderZIndex, placement.RelativeOrder);
            }
        }
    }

    private static int CountRoomObjectTree(IEnumerable<GameObject> objects)
    {
        var count = 0;
        foreach (var gameObject in objects)
        {
            count++;
            count += CountRoomObjectTree(gameObject.ContainedObjects);
        }

        return count;
    }

    private int GetRoomDrawOrderStride()
    {
        var maximumRelativeOrder = 1L;
        foreach (var roomObject in Room.GameObjects)
        {
            if (!roomObject.IsRoomInstance)
            {
                continue;
            }

            var effectiveParent = roomObject.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
            foreach (var child in effectiveParent.ContainedObjects)
            {
                var effectiveChild = child.ResolveEffectiveDefinitionOwnedSource(_definitionResolver);
                if (effectiveChild.IsPartOfParent)
                {
                    maximumRelativeOrder = Math.Max(
                        maximumRelativeOrder,
                        Math.Abs((long)(effectiveChild.StructuralPartRelativeRenderOrder ?? 1)));
                }
            }
        }

        var minimumStride = (long)CountRoomObjectTree(Room.GameObjects) + 1;
        var familyStride = (maximumRelativeOrder * 2) + 1;
        return (int)Math.Min(int.MaxValue, Math.Max(minimumStride, familyStride));
    }

    private void OnSlotEdited()
    {
        _onEdited?.Invoke();
        OnPropertyChanged(nameof(OverlaySlots));
        OnPropertyChanged(nameof(OverlayPreviewSlots));
        OnPropertyChanged(nameof(IndependentPreviewSlots));
        OnPropertyChanged(nameof(SelectedDirectionThumbnailSource));
        OnPropertyChanged(nameof(ShowNoDirectionImagePlaceholder));
        OnPropertyChanged(nameof(SelectedDirectionHiddenIndicatorText));
        RaisePreviewPropertiesChanged();
    }

    private void OnRoomChildObjectEdited()
    {
        _onEdited?.Invoke();
        OnPropertyChanged(nameof(RenderableRoomChildObjects));
        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(HasRenderableRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        OnPropertyChanged(nameof(RoomDesignerDiagnosticsLines));
        RaiseRoomChildCommandStates();
    }

    public bool NudgeSelectedRoomChildObject(
        double deltaX,
        double deltaY,
        double previewWidth,
        double previewHeight,
        double objectWidth,
        double objectHeight)
    {
        var selected = SelectedRoomChildObject;
        if (selected is null || !selected.IsRenderable)
        {
            return false;
        }

        var maxX = Math.Max(0, previewWidth - objectWidth);
        var maxY = Math.Max(0, previewHeight - objectHeight);

        var nextX = Math.Clamp(selected.PositionX + deltaX, 0, maxX);
        var nextY = Math.Clamp(selected.PositionY + deltaY, 0, maxY);
        nextX = Math.Clamp(SnapCoordinate(nextX), 0, maxX);
        nextY = Math.Clamp(SnapCoordinate(nextY), 0, maxY);

        var changed = Math.Abs(nextX - selected.PositionX) > 0.0001
                      || Math.Abs(nextY - selected.PositionY) > 0.0001;
        if (!changed)
        {
            return false;
        }

        return TryCommitRoomChildObjectMove(selected, selected.PositionX, selected.PositionY, nextX, nextY);
    }

    public bool TryCommitRoomChildObjectMove(
        RoomDesignerPreviewObjectViewModel? selected,
        double previousX,
        double previousY,
        double nextX,
        double nextY)
    {
        if (selected is null || selected.IsDefinitionPreview || selected.GameObject.IsPartOfParent)
        {
            return false;
        }

        var normalizedPreviousX = double.IsFinite(previousX) ? previousX : 0;
        var normalizedPreviousY = double.IsFinite(previousY) ? previousY : 0;
        var normalizedNextX = double.IsFinite(nextX) ? nextX : 0;
        var normalizedNextY = double.IsFinite(nextY) ? nextY : 0;

        var changed = Math.Abs(normalizedNextX - normalizedPreviousX) > 0.0001
                      || Math.Abs(normalizedNextY - normalizedPreviousY) > 0.0001;
        if (!changed)
        {
            return false;
        }

        selected.PositionX = normalizedNextX;
        selected.PositionY = normalizedNextY;
        _roomChildMoveUndoStack.Push(new RoomChildMoveUndoEntry(selected.GameObject.ObjectId, normalizedPreviousX, normalizedPreviousY, normalizedNextX, normalizedNextY));
        return true;
    }

    public double SnapCoordinate(double value)
    {
        var normalized = double.IsFinite(value) ? value : 0;
        if (!IsSnapToGridEnabled)
        {
            return normalized;
        }

        var cellSize = Math.Max(1, RoomGridCellSize);
        return Math.Round(normalized / cellSize) * cellSize;
    }

    public double GetKeyboardNudgeStep(bool accelerated)
    {
        if (IsSnapToGridEnabled)
        {
            var baseStep = Math.Max(1, RoomGridCellSize);
            return accelerated ? baseStep * 5 : baseStep;
        }

        return accelerated ? 10 : 1;
    }

    public bool TryUndoLastRoomChildMove()
    {
        if (_roomChildMoveUndoStack.Count == 0)
        {
            return false;
        }

        var entry = _roomChildMoveUndoStack.Pop();
        var selected = RoomChildObjects.FirstOrDefault(item => item.GameObject.ObjectId == entry.ObjectId);
        if (selected is null)
        {
            return false;
        }

        SelectedRoomChildObject = selected;
        selected.PositionX = entry.PreviousX;
        selected.PositionY = entry.PreviousY;
        return true;
    }

    public RoomDesignerImageSlotViewModel? DefaultSlot => FindSlot(RoomImageSlot.Default);
    public RoomDesignerImageSlotViewModel? NorthSlot => FindSlot(RoomImageSlot.North);
    public RoomDesignerImageSlotViewModel? NorthEastSlot => FindSlot(RoomImageSlot.NorthEast);
    public RoomDesignerImageSlotViewModel? EastSlot => FindSlot(RoomImageSlot.East);
    public RoomDesignerImageSlotViewModel? SouthEastSlot => FindSlot(RoomImageSlot.SouthEast);
    public RoomDesignerImageSlotViewModel? SouthSlot => FindSlot(RoomImageSlot.South);
    public RoomDesignerImageSlotViewModel? SouthWestSlot => FindSlot(RoomImageSlot.SouthWest);
    public RoomDesignerImageSlotViewModel? WestSlot => FindSlot(RoomImageSlot.West);
    public RoomDesignerImageSlotViewModel? NorthWestSlot => FindSlot(RoomImageSlot.NorthWest);
    public RoomDesignerImageSlotViewModel? UpSlot => FindSlot(RoomImageSlot.Up);
    public RoomDesignerImageSlotViewModel? DownSlot => FindSlot(RoomImageSlot.Down);

    private RoomDesignerImageSlotViewModel? FindSlot(RoomImageSlot slot)
    {
        return RoomImageSlots.FirstOrDefault(s => s.Entry.Slot == slot);
    }

    private void SelectRoomChildObject(RoomDesignerPreviewObjectViewModel? preview)
    {
        if (preview is null)
        {
            return;
        }

        SelectedRoomChildObject = preview;
        RaiseRoomChildCommandStates();
    }

    private RoomDesignerRenderOrderItemViewModel? ResolveRenderOrderItem(object? value) => value switch
    {
        RoomDesignerRenderOrderItemViewModel item => item,
        RoomDesignerPreviewObjectViewModel preview => RoomRenderOrderItems.FirstOrDefault(item => ReferenceEquals(item.PreviewObject, preview)),
        _ => null
    };

    private bool CanMoveRoomChildObjectUp(object? value)
    {
        var item = ResolveRenderOrderItem(value);
        return item is not null && RoomRenderOrderItems.IndexOf(item) > 0;
    }

    private bool CanMoveRoomChildObjectDown(object? value)
    {
        var item = ResolveRenderOrderItem(value);
        return item is not null
               && RoomRenderOrderItems.IndexOf(item) >= 0
               && RoomRenderOrderItems.IndexOf(item) < RoomRenderOrderItems.Count - 1;
    }

    private void MoveRoomChildObjectUp(object? value)
    {
        var item = ResolveRenderOrderItem(value);
        if (item is null)
        {
            return;
        }

        var currentIndex = RoomRenderOrderItems.IndexOf(item);
        if (currentIndex <= 0)
        {
            return;
        }

        SelectedRoomRenderOrderItem = item;
        RoomRenderOrderItems.Move(currentIndex, currentIndex - 1);
        SaveRoomPreviewDrawOrder();
        SynchronizeRoomChildObjectOrder();
        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(FilteredRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        RaiseRoomChildCommandStates();
        _onEdited?.Invoke();
    }

    private void MoveRoomChildObjectDown(object? value)
    {
        var item = ResolveRenderOrderItem(value);
        if (item is null)
        {
            return;
        }

        var currentIndex = RoomRenderOrderItems.IndexOf(item);
        if (currentIndex < 0 || currentIndex >= RoomRenderOrderItems.Count - 1)
        {
            return;
        }

        SelectedRoomRenderOrderItem = item;
        RoomRenderOrderItems.Move(currentIndex, currentIndex + 1);
        SaveRoomPreviewDrawOrder();
        SynchronizeRoomChildObjectOrder();
        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(FilteredRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        RaiseRoomChildCommandStates();
        _onEdited?.Invoke();
    }

    private void SaveRoomPreviewDrawOrder()
    {
        _isSavingRoomRenderOrder = true;
        try
        {
            var count = RoomRenderOrderItems.Count;
            var drawOrderStride = GetRoomDrawOrderStride();
            for (var index = 0; index < count; index++)
            {
                var item = RoomRenderOrderItems[index];
                var zOrder = count - index;
                item.DrawOrderZIndex = zOrder * drawOrderStride;
                if (item.IsSpawnPoint)
                {
                    if (item.SpawnPoint is { } point)
                        UpdateSpawnPoint(point, point with { RenderZOrder = zOrder });
                }
                else if (item.PreviewObject is { } preview)
                {
                    preview.GameObject.RenderZOrder = zOrder;
                }
            }

        }
        finally
        {
            _isSavingRoomRenderOrder = false;
        }

        OnPropertyChanged(nameof(RenderableRoomChildObjects));
        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(HasRenderableRoomChildObjects));
        RefreshDerivedStructuralPartDrawOrders();
    }

    private void SynchronizeRoomChildObjectOrder()
    {
        var orderedPreviews = RoomChildObjects
            .OrderByDescending(static preview => preview.DrawOrderZIndex)
            .ToList();
        for (var index = 0; index < orderedPreviews.Count; index++)
        {
            var currentIndex = RoomChildObjects.IndexOf(orderedPreviews[index]);
            if (currentIndex != index)
            {
                RoomChildObjects.Move(currentIndex, index);
            }
        }
    }

    private void EditRoomChildObjectImage(RoomDesignerPreviewObjectViewModel? preview)
    {
        if (preview is null || preview.IsDefinitionPreview || _editRoomChildObjectImageAction is null)
        {
            return;
        }

        if (_editRoomChildObjectImageAction(preview.GameObject))
        {
            OnRoomChildObjectEdited();
        }
    }

    private void RaiseRoomChildCommandStates()
    {
        if (MoveRoomChildObjectUpCommand is RelayCommandOfT<object> moveUp)
        {
            moveUp.RaiseCanExecuteChanged();
        }

        if (MoveRoomChildObjectDownCommand is RelayCommandOfT<object> moveDown)
        {
            moveDown.RaiseCanExecuteChanged();
        }
    }

    private void RaisePreviewPropertiesChanged()
    {
        OnPropertyChanged(nameof(OverlayPreviewBaseImageSource));
        OnPropertyChanged(nameof(OverlayPreviewSlots));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalImageSource));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalOffsetX));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalOffsetY));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalRotation));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalHorizontalAlignment));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalVerticalAlignment));
        OnPropertyChanged(nameof(OverlayPreviewDirectionalRenderTransformOrigin));
        OnPropertyChanged(nameof(IndependentPreviewImageSource));
        OnPropertyChanged(nameof(ShowNoPreviewImagePlaceholder));
        OnPropertyChanged(nameof(RenderableRoomChildObjects));
        OnPropertyChanged(nameof(RenderableRoomRenderOrderItems));
        OnPropertyChanged(nameof(HasRenderableRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomChildObjects));
        OnPropertyChanged(nameof(FilteredRoomRenderOrderItems));
        OnPropertyChanged(nameof(RoomDesignerDiagnosticsLines));
    }

    private IReadOnlyList<string> BuildRoomDesignerDiagnosticsLines()
    {
        if (SelectedRoomDesignerDiagnosticsLevel == GameDiagnosticsLevel.None)
        {
            return ["Diagnostics disabled."];
        }

        var selected = SelectedRoomChildObject;
        var lines = new List<string>
        {
            selected is null
                ? $"level={SelectedRoomDesignerDiagnosticsLevel}; mode={PreviewPlacementComparisonMode}; selected=none"
                : $"level={SelectedRoomDesignerDiagnosticsLevel}; mode={PreviewPlacementComparisonMode}; selected='{selected.DisplayName}'"
        };

        if (selected is not null)
        {
            lines.Add(selected.PlacementComparisonSnapshot);
        }

        lines.Add($"canvas={DesignerCanvasWidth}x{DesignerCanvasHeight}; roomDisplayMode={RoomDisplayMode}; gridCell={RoomGridCellSize}; overlayVisibleSlots={OverlayPreviewSlots.Count()}");

        var selectedDirection = SelectedDirectionSlot;
        if (selectedDirection is null)
        {
            lines.Add("selectedDirection=none");
        }
        else
        {
            var origin = selectedDirection.OverlayRenderTransformOrigin;
            lines.Add(
                $"selectedDirection={selectedDirection.Entry.Slot}; visible={selectedDirection.IsPreviewVisible}; hasImage={selectedDirection.HasConfiguredImage}; align=({selectedDirection.OverlayHorizontalAlignment},{selectedDirection.OverlayVerticalAlignment}); origin=({Format(origin.X)},{Format(origin.Y)}); offset=({Format(selectedDirection.OverlayOffsetX)},{Format(selectedDirection.OverlayOffsetY)}); rot={Format(selectedDirection.OverlayRotationDegrees)}; order={selectedDirection.OverlayRenderOrder}");
        }

        if (SelectedRoomDesignerDiagnosticsLevel >= GameDiagnosticsLevel.Medium)
        {
            if (selected is null)
            {
                lines.Add("No selected room object.");
            }
            else
            {
                lines.Add(
                    $"position=({Format(selected.PositionX)},{Format(selected.PositionY)}); roomRot={Format(selected.RoomRotationDegrees)}; imageRot={Format(selected.ImageRotationDegrees)}; scale={Format(selected.EffectiveImageScale)}");
                lines.Add(
                    $"footprintPx=({Format(selected.FootprintWidthPixels)}x{Format(selected.FootprintHeightPixels)}); baseIconPx=({Format(selected.PreviewBaseIconWidthPixels)}x{Format(selected.PreviewBaseIconHeightPixels)})");
            }

            foreach (var slot in OverlayPreviewSlots)
            {
                var origin = slot.OverlayRenderTransformOrigin;
                lines.Add(
                    $"overlaySlot={slot.Entry.Slot}; align=({slot.OverlayHorizontalAlignment},{slot.OverlayVerticalAlignment}); origin=({Format(origin.X)},{Format(origin.Y)}); offset=({Format(slot.OverlayOffsetX)},{Format(slot.OverlayOffsetY)}); rot={Format(slot.OverlayRotationDegrees)}; order={slot.OverlayRenderOrder}; hasImage={slot.HasConfiguredImage}");
            }
        }

        if (SelectedRoomDesignerDiagnosticsLevel >= GameDiagnosticsLevel.High && selected is not null)
        {
            lines.Add(
                $"selectedOffset=({Format(selected.ImageLocalAlignmentOffsetX)},{Format(selected.ImageLocalAlignmentOffsetY)}); delta=({Format(selected.PlacementComparisonDeltaX)},{Format(selected.PlacementComparisonDeltaY)})");
            lines.Add(
                $"renderable={selected.IsRenderable}; includeInPreview={selected.IncludeInPreview}; z={selected.DrawOrderZIndex}");

            var renderables = RenderableRoomChildObjects;
            lines.Add($"roomRenderableCount={renderables.Count}");
            foreach (var roomChild in renderables)
            {
                lines.Add($"object='{roomChild.DisplayName}'; {roomChild.PlacementComparisonSnapshot}");
            }
        }

        return lines;
    }

    private static string Format(double value)
    {
        if (!double.IsFinite(value))
        {
            return "n/a";
        }

        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}

