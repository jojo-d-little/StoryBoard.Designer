namespace StoryboardDesigner.App.Views.Controls;

/// <summary>
/// Interaction logic for RoomDesignerWorkspaceView.xaml
/// </summary>
public partial class RoomDesignerWorkspaceView : System.Windows.Controls.UserControl
{
    public RoomDesignerWorkspaceView()
    {
        InitializeComponent();
    }

    private void RoomObjectThumbnailButton_OnClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button || button.ContextMenu is null)
        {
            return;
        }

        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.IsOpen = true;
    }

    private void NudgeDirectionPiece_OnClick(object sender, System.Windows.RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string tag }
            || DataContext is not StoryboardDesigner.App.ViewModels.RoomDesignerTabViewModel tab
            || tab.SelectedDirectionPiece is not { } piece)
        {
            return;
        }

        var parts = tag.Split(':', 2);
        if (parts.Length != 2 || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var delta))
        {
            return;
        }

        if (string.Equals(parts[0], "X", StringComparison.OrdinalIgnoreCase))
            piece.OverlayOffsetX += delta;
        else if (string.Equals(parts[0], "Y", StringComparison.OrdinalIgnoreCase))
            piece.OverlayOffsetY += delta;
    }
}
