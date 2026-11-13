namespace StoryboardDesigner.App.Views.Controls;

using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using StoryboardDesigner.App.ViewModels;

/// <summary>
/// Interaction logic for RoomDesignerOverlayPreviewControl.xaml
/// </summary>
public partial class RoomDesignerOverlayPreviewControl : System.Windows.Controls.UserControl
{
    private bool _isDragging;
    private Point _dragStart;
    private double _originX;
    private double _originY;
    private int _originZ;
    private Button? _dragButton;
    private ContentPresenter? _dragPresenter;
    private RoomDesignerPreviewObjectViewModel? _dragObject;
    private bool _isDraggingSpawnPoint;
    private Point _spawnPointDragStart;
    private double _spawnPointOriginX;
    private double _spawnPointOriginY;
    private RoomDesignerRenderOrderItemViewModel? _dragSpawnPointItem;
    private Ellipse? _spawnPointMarker;
    private RoomDesignerTabViewModel? _observedTab;
    private bool _isDraggingDirectionPiece;
    private Point _directionPieceDragStart;
    private double _directionPieceOriginX;
    private double _directionPieceOriginY;
    private RoomDesignerImageSlotViewModel? _dragDirectionPiece;
    private Grid? _dragDirectionPieceVisual;

    public RoomDesignerOverlayPreviewControl()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        PreviewLayerGrid.SizeChanged += PreviewLayerGrid_OnSizeChanged;
    }

    private void SpawnPointMarker_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Ellipse marker || marker.DataContext is not RoomDesignerRenderOrderItemViewModel item || DataContext is not RoomDesignerTabViewModel tab)
        {
            return;
        }

        _isDraggingSpawnPoint = true;
        _spawnPointMarker = marker;
        _dragSpawnPointItem = item;
        tab.SelectedRoomRenderOrderItem = item;
        _spawnPointDragStart = e.GetPosition(PreviewLayerGrid);
        _spawnPointOriginX = item.PositionX;
        _spawnPointOriginY = item.PositionY;
        marker.CaptureMouse();
        e.Handled = true;
    }

    private void SpawnPointMarker_OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDraggingSpawnPoint || _spawnPointMarker is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = e.GetPosition(PreviewLayerGrid);
        var dx = current.X - _spawnPointDragStart.X;
        var dy = current.Y - _spawnPointDragStart.Y;
        _spawnPointMarker.RenderTransform = new TranslateTransform(-12 + dx, -12 + dy);
        e.Handled = true;
    }

    private void SpawnPointMarker_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingSpawnPoint || _spawnPointMarker is null)
        {
            return;
        }

        var marker = _spawnPointMarker;
        var current = e.GetPosition(PreviewLayerGrid);
        var dx = current.X - _spawnPointDragStart.X;
        var dy = current.Y - _spawnPointDragStart.Y;
        marker.RenderTransform = new TranslateTransform(-12, -12);

        if ((Math.Abs(dx) > 2 || Math.Abs(dy) > 2)
            && DataContext is RoomDesignerTabViewModel tab)
        {
            if (_dragSpawnPointItem is not null)
                tab.TryMoveRoomSpawnPoint(_dragSpawnPointItem, _spawnPointOriginX + dx, _spawnPointOriginY + dy);
        }

        marker.ReleaseMouseCapture();
        _spawnPointMarker = null;
        _dragSpawnPointItem = null;
        _isDraggingSpawnPoint = false;
        e.Handled = true;
    }

    private void RoomObjectThumb_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        Focus();

        if (sender is not Button button
            || button.DataContext is not RoomDesignerRenderOrderItemViewModel renderOrderItem
            || renderOrderItem.PreviewObject is not { } previewObject)
        {
            return;
        }

        if (DataContext is RoomDesignerTabViewModel tab)
        {
            tab.SelectedRoomChildObject = previewObject;
        }

        if (previewObject.GameObject.IsPartOfParent)
        {
            e.Handled = true;
            return;
        }

        var presenter = FindAncestor<ContentPresenter>(button);
        if (presenter is null)
        {
            return;
        }

        _isDragging = true;
        _dragStart = e.GetPosition(PreviewLayerGrid);
        _originX = previewObject.PositionX;
        _originY = previewObject.PositionY;
        _originZ = Panel.GetZIndex(presenter);
        _dragButton = button;
        _dragPresenter = presenter;
        _dragObject = previewObject;

        Panel.SetZIndex(presenter, int.MaxValue);
        button.CaptureMouse();
        e.Handled = true;
    }

    private void RoomObjectThumb_OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging || _dragPresenter is null)
        {
            return;
        }

        var current = e.GetPosition(PreviewLayerGrid);
        var dx = current.X - _dragStart.X;
        var dy = current.Y - _dragStart.Y;

        _dragPresenter.RenderTransform = new TranslateTransform(dx, dy);
        e.Handled = true;
    }

    private void RoomObjectThumb_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
        {
            return;
        }

        CommitDrag(sender as Button, e.GetPosition(PreviewLayerGrid));
        e.Handled = true;
    }

    private void CommitDrag(Button? sourceButton, Point current)
    {
        if (_dragObject is null)
        {
            ResetDragState();
            return;
        }

        var dx = current.X - _dragStart.X;
        var dy = current.Y - _dragStart.Y;

        var dragWidth = sourceButton?.ActualWidth ?? _dragPresenter?.ActualWidth ?? 0;
        var dragHeight = sourceButton?.ActualHeight ?? _dragPresenter?.ActualHeight ?? 0;

        var previewWidth = DataContext is RoomDesignerTabViewModel tabForBounds && tabForBounds.DesignerCanvasWidth > 0
            ? tabForBounds.DesignerCanvasWidth
            : PreviewLayerGrid.ActualWidth;
        var previewHeight = DataContext is RoomDesignerTabViewModel tabForBoundsHeight && tabForBoundsHeight.DesignerCanvasHeight > 0
            ? tabForBoundsHeight.DesignerCanvasHeight
            : PreviewLayerGrid.ActualHeight;

        var maxX = Math.Max(0, previewWidth - dragWidth);
        var maxY = Math.Max(0, previewHeight - dragHeight);

        var nextX = Math.Clamp(_originX + dx, 0, maxX);
        var nextY = Math.Clamp(_originY + dy, 0, maxY);

        if (DataContext is RoomDesignerTabViewModel tab)
        {
            nextX = Math.Clamp(tab.SnapCoordinate(nextX), 0, maxX);
            nextY = Math.Clamp(tab.SnapCoordinate(nextY), 0, maxY);
            tab.TryCommitRoomChildObjectMove(_dragObject, _originX, _originY, nextX, nextY);
        }
        else
        {
            _dragObject.PositionX = nextX;
            _dragObject.PositionY = nextY;
        }

        ResetDragState();
    }

    private void ResetDragState()
    {
        if (_dragButton is not null)
        {
            _dragButton.ReleaseMouseCapture();
        }

        if (_dragPresenter is not null)
        {
            Panel.SetZIndex(_dragPresenter, _originZ);
            _dragPresenter.RenderTransform = Transform.Identity;
        }

        _isDragging = false;
        _dragButton = null;
        _dragPresenter = null;
        _dragObject = null;
    }

    private static T? FindAncestor<T>(DependencyObject? start)
        where T : DependencyObject
    {
        var current = start;
        while (current is not null)
        {
            if (current is T typed)
            {
                return typed;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not RoomDesignerTabViewModel tab)
        {
            return;
        }

        if (e.Key == Key.Escape && tab.SelectedDirectionPiece is not null && tab.UndoLastDirectionPieceMove())
        {
            e.Handled = true;
            return;
        }

        if (tab.SelectedDirectionPiece is { } selectedPiece)
        {
            var pieceDeltaX = e.Key switch { Key.Left => -1d, Key.Right => 1d, _ => 0d };
            var pieceDeltaY = e.Key switch { Key.Up => -1d, Key.Down => 1d, _ => 0d };
            if (pieceDeltaX != 0 || pieceDeltaY != 0)
            {
                selectedPiece.OverlayOffsetX += pieceDeltaX;
                selectedPiece.OverlayOffsetY += pieceDeltaY;
                e.Handled = true;
                return;
            }
        }

        if (tab.SelectedRoomChildObject is null) return;

        var step = tab.GetKeyboardNudgeStep((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift);
        var deltaX = 0.0;
        var deltaY = 0.0;

        switch (e.Key)
        {
            case Key.Left:
                deltaX = -step;
                break;
            case Key.Right:
                deltaX = step;
                break;
            case Key.Up:
                deltaY = -step;
                break;
            case Key.Down:
                deltaY = step;
                break;
            default:
                return;
        }

        var presenter = RoomObjectPreviewItemsControl.ItemContainerGenerator.ContainerFromItem(tab.SelectedRoomChildObject) as ContentPresenter;
        var objectWidth = presenter?.ActualWidth ?? tab.SelectedRoomChildObject.FootprintWidthPixels;
        var objectHeight = presenter?.ActualHeight ?? tab.SelectedRoomChildObject.FootprintHeightPixels;
        var previewWidth = tab.DesignerCanvasWidth > 0 ? tab.DesignerCanvasWidth : PreviewLayerGrid.ActualWidth;
        var previewHeight = tab.DesignerCanvasHeight > 0 ? tab.DesignerCanvasHeight : PreviewLayerGrid.ActualHeight;

        if (tab.NudgeSelectedRoomChildObject(
                deltaX,
                deltaY,
            previewWidth,
            previewHeight,
                objectWidth,
                objectHeight))
        {
            e.Handled = true;
        }
    }

    private void DirectionPiece_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Grid visual
            || visual.DataContext is not RoomDesignerImageSlotViewModel piece
            || DataContext is not RoomDesignerTabViewModel tab
            || !tab.IsCompositionPiece(piece)) return;

        tab.SelectedDirectionPiece = piece;
        _isDraggingDirectionPiece = true;
        _dragDirectionPiece = piece;
        _dragDirectionPieceVisual = visual;
        _directionPieceDragStart = e.GetPosition(PreviewLayerGrid);
        _directionPieceOriginX = piece.OverlayOffsetX;
        _directionPieceOriginY = piece.OverlayOffsetY;
        visual.CaptureMouse();
        e.Handled = true;
    }

    private void DirectionPiece_OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDraggingDirectionPiece || _dragDirectionPieceVisual is null || e.LeftButton != MouseButtonState.Pressed) return;
        var current = e.GetPosition(PreviewLayerGrid);
        if (_dragDirectionPieceVisual.RenderTransform is TransformGroup { Children.Count: > 1 } transforms
            && transforms.Children[1] is TranslateTransform translation)
        {
            translation.X = current.X - _directionPieceDragStart.X;
            translation.Y = current.Y - _directionPieceDragStart.Y;
        }
        e.Handled = true;
    }

    private void DirectionPiece_OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingDirectionPiece || _dragDirectionPiece is null || DataContext is not RoomDesignerTabViewModel tab) return;
        var current = e.GetPosition(PreviewLayerGrid);
        var deltaX = current.X - _directionPieceDragStart.X;
        var deltaY = current.Y - _directionPieceDragStart.Y;
        var scaleX = tab.DesignerCanvasWidth > 0 && PreviewLayerGrid.ActualWidth > 0
            ? PreviewLayerGrid.ActualWidth / tab.DesignerCanvasWidth
            : 1;
        var scaleY = tab.DesignerCanvasHeight > 0 && PreviewLayerGrid.ActualHeight > 0
            ? PreviewLayerGrid.ActualHeight / tab.DesignerCanvasHeight
            : 1;

        if (_dragDirectionPieceVisual is not null)
        {
            if (_dragDirectionPieceVisual.RenderTransform is TransformGroup { Children.Count: > 1 } transforms
                && transforms.Children[1] is TranslateTransform translation)
            {
                translation.X = 0;
                translation.Y = 0;
            }
            _dragDirectionPieceVisual.ReleaseMouseCapture();
        }

        tab.CommitDirectionPieceDrag(
            _dragDirectionPiece,
            _directionPieceOriginX,
            _directionPieceOriginY,
            scaleX > 0 ? deltaX / scaleX : deltaX,
            scaleY > 0 ? deltaY / scaleY : deltaY,
            (scaleX + scaleY) / 2);

        _dragDirectionPiece = null;
        _dragDirectionPieceVisual = null;
        _isDraggingDirectionPiece = false;
        e.Handled = true;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        RefreshGridOverlay();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_observedTab is not null)
        {
            _observedTab.PropertyChanged -= OnObservedTabPropertyChanged;
        }

        _observedTab = e.NewValue as RoomDesignerTabViewModel;
        if (_observedTab is not null)
        {
            _observedTab.PropertyChanged += OnObservedTabPropertyChanged;
        }

        RefreshGridOverlay();
    }

    private void OnObservedTabPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RoomDesignerTabViewModel.IsGridVisible)
            || e.PropertyName == nameof(RoomDesignerTabViewModel.RoomGridCellSize)
            || e.PropertyName == nameof(RoomDesignerTabViewModel.DesignerCanvasWidth)
            || e.PropertyName == nameof(RoomDesignerTabViewModel.DesignerCanvasHeight))
        {
            RefreshGridOverlay();
        }
    }

    private void PreviewLayerGrid_OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        RefreshGridOverlay();
    }

    private void RefreshGridOverlay()
    {
        if (GridOverlayCanvas is null)
        {
            return;
        }

        GridOverlayCanvas.Children.Clear();

        if (DataContext is not RoomDesignerTabViewModel tab || !tab.IsGridVisible)
        {
            return;
        }

        var cellSize = Math.Max(1, tab.RoomGridCellSize);
        var width = PreviewLayerGrid.ActualWidth;
        var height = PreviewLayerGrid.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        GridOverlayCanvas.Width = width;
        GridOverlayCanvas.Height = height;

        var stroke = new SolidColorBrush(Color.FromArgb(90, 148, 163, 184));
        stroke.Freeze();

        for (var x = cellSize; x < width; x += cellSize)
        {
            GridOverlayCanvas.Children.Add(new Line
            {
                X1 = x,
                Y1 = 0,
                X2 = x,
                Y2 = height,
                Stroke = stroke,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            });
        }

        for (var y = cellSize; y < height; y += cellSize)
        {
            GridOverlayCanvas.Children.Add(new Line
            {
                X1 = 0,
                Y1 = y,
                X2 = width,
                Y2 = y,
                Stroke = stroke,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            });
        }
    }
}
