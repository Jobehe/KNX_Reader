using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace KNXReader;

public partial class MainWindow : Window
{
    private TopologyGraph _graph = new();
    private double _zoom = 1;
    private FrameworkElement? _draggedNode;
    private Point _dragOffset;

    public MainWindow()
    {
        InitializeComponent();
        LoadDemoTopology();
    }

    private void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "KNX ETS-Projekt (*.knxproj)|*.knxproj|Alle Dateien (*.*)|*.*",
            Title = "ETS6-Projekt öffnen"
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            _graph = KnxProjectReader.Read(dialog.FileName);
            RenderTopology();
            FitToView();
            StatusText.Text = $"{_graph.Nodes.Count} Knoten aus {dialog.FileName} geladen";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Projekt konnte nicht gelesen werden";
            MessageBox.Show(ex.Message, "KNX-Projekt lesen", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "PDF-Datei (*.pdf)|*.pdf",
            FileName = "KNX_Topologie.pdf",
            Title = "Topologie als PDF speichern"
        };
        if (dialog.ShowDialog() != true)
            return;

        try
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
            PdfTopologyExporter.Export(_graph, dialog.FileName);
            StatusText.Text = $"PDF exportiert: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "PDF-Export", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadDemoTopology()
    {
        _graph = new TopologyGraph();
        var backbone = _graph.AddNode("main", "Hauptlinie", "", "Line", 820, 120);
        var area = _graph.AddNode("area", "Bereich EG", "", "Area", 820, 300);
        _graph.AddConnection(backbone.Id, area.Id);

        var devices = new[]
        {
            ("switch", "Schaltaktor EG", "1.1.10", "Device", 350, 560),
            ("sensor", "Taster Eingang", "1.1.11", "Device", 650, 560),
            ("dimmer", "Dimmaktor", "1.1.12", "Device", 950, 560),
            ("hvac", "Raumcontroller", "1.1.13", "Device", 1250, 560)
        };
        foreach (var (id, name, address, type, x, y) in devices)
        {
            var device = _graph.AddNode(id, name, address, type, x, y);
            _graph.AddConnection(area.Id, device.Id);
        }

        RenderTopology();
        ExportButton.IsEnabled = true;
        StatusText.Text = "Beispieltopologie - Projekt öffnen";
    }

    private void RenderTopology()
    {
        TopologyCanvas.Children.Clear();
        var maxRight = _graph.Nodes.Count == 0 ? 1800 : _graph.Nodes.Max(n => n.X + 170) + 120;
        var maxBottom = _graph.Nodes.Count == 0 ? 1000 : _graph.Nodes.Max(n => n.Y + 74) + 120;
        TopologyCanvas.Width = Math.Max(1800, maxRight);
        TopologyCanvas.Height = Math.Max(1000, maxBottom);

        foreach (var node in _graph.Nodes)
        {
            if (node.Type == "Area")
            {
                var line = new Line
                {
                    X1 = node.X - 180,
                    X2 = node.X + 180,
                    Y1 = node.Y + 24,
                    Y2 = node.Y + 24,
                    Stroke = new SolidColorBrush(Color.FromRgb(55, 75, 95)),
                    StrokeThickness = 5
                };
                Canvas.SetLeft(line, 0);
                Canvas.SetTop(line, 0);
                TopologyCanvas.Children.Add(line);

                var label = new TextBlock
                {
                    Text = $"Bereichslinie {node.Address}",
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(55, 75, 95)),
                    Background = Brushes.White
                };
                Canvas.SetLeft(label, node.X - 100);
                Canvas.SetTop(label, node.Y + 10);
                TopologyCanvas.Children.Add(label);
                continue;
            }

            if (node.Type == "Line")
            {
                var line = new Line
                {
                    X1 = node.X - 95,
                    X2 = node.X + 95,
                    Y1 = node.Y + 24,
                    Y2 = node.Y + 24,
                    Stroke = new SolidColorBrush(Color.FromRgb(88, 106, 126)),
                    StrokeThickness = 4
                };
                Canvas.SetLeft(line, 0);
                Canvas.SetTop(line, 0);
                TopologyCanvas.Children.Add(line);

                var label = new TextBlock
                {
                    Text = node.Name.Equals("Hauptlinie", StringComparison.OrdinalIgnoreCase)
                        ? $"Hauptlinie {node.Address}.x"
                        : $"Linie {node.Address}.x",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(55, 75, 95)),
                    Background = Brushes.White
                };
                Canvas.SetLeft(label, node.X - 70);
                Canvas.SetTop(label, node.Y + 10);
                TopologyCanvas.Children.Add(label);
                continue;
            }

            var border = new Border
            {
                Width = 170,
                Height = 74,
                CornerRadius = new CornerRadius(8),
                Background = node.Type == "Device"
                    ? new SolidColorBrush(Color.FromRgb(54, 115, 158))
                    : new SolidColorBrush(Color.FromRgb(75, 95, 120)),
                BorderBrush = new SolidColorBrush(node.Type == "Device"
                    ? Color.FromRgb(54, 115, 158)
                    : Color.FromRgb(75, 95, 120)),
                BorderThickness = new Thickness(2),
                Cursor = Cursors.SizeAll,
                Tag = node
            };
            var stack = new StackPanel { Margin = new Thickness(10) };
            stack.Children.Add(new TextBlock
            {
                Text = node.Name,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrWhiteSpace(node.Address))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = node.Address,
                    Margin = new Thickness(0, 4, 0, 0),
                    Foreground = new SolidColorBrush(Color.FromRgb(220, 232, 244))
                });
            }
            border.Child = stack;
            Canvas.SetLeft(border, node.X);
            Canvas.SetTop(border, node.Y);
            border.MouseLeftButtonDown += Node_MouseLeftButtonDown;
            border.MouseMove += Node_MouseMove;
            border.MouseLeftButtonUp += Node_MouseLeftButtonUp;
            TopologyCanvas.Children.Add(border);
        }

        RenderConnections();
        ExportButton.IsEnabled = true;
    }

    private void Node_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _draggedNode = (FrameworkElement)sender;
        _dragOffset = e.GetPosition(_draggedNode);
        _draggedNode.CaptureMouse();
    }

    private void Node_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggedNode is null || e.LeftButton != MouseButtonState.Pressed)
            return;

        var position = e.GetPosition(TopologyCanvas);
        var x = position.X - _dragOffset.X;
        var y = position.Y - _dragOffset.Y;
        Canvas.SetLeft(_draggedNode, Math.Max(0, x));
        Canvas.SetTop(_draggedNode, Math.Max(0, y));
        if (_draggedNode.Tag is TopologyNode node)
        {
            node.X = Math.Max(0, x);
            node.Y = Math.Max(0, y);
        }
        RenderConnections();
    }

    private void Node_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggedNode is not null)
            _draggedNode.ReleaseMouseCapture();
        _draggedNode = null;
    }

    private void RenderConnections()
    {
        foreach (var child in TopologyCanvas.Children.OfType<Polyline>().ToList())
            TopologyCanvas.Children.Remove(child);

        foreach (var connection in _graph.Connections)
        {
            var source = _graph.Nodes.FirstOrDefault(n => n.Id == connection.SourceId);
            var target = _graph.Nodes.FirstOrDefault(n => n.Id == connection.TargetId);
            if (source is null || target is null)
                continue;

            var sx = source.X + 85;
            var sy = source.Y + 74;
            var tx = target.X + 85;
            var ty = target.Y;
            var line = new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromRgb(88, 106, 126)),
                StrokeThickness = 3,
                Points = new PointCollection
                {
                    new(sx, sy),
                    new(sx, sy + (ty - sy) / 2),
                    new(tx, sy + (ty - sy) / 2),
                    new(tx, ty)
                }
            };
            TopologyCanvas.Children.Insert(0, line);
        }
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.2);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.2);

    private void SetZoom(double zoom)
    {
        _zoom = Math.Max(0.25, Math.Min(4, zoom));
        CanvasScale.ScaleX = _zoom;
        CanvasScale.ScaleY = _zoom;
        ZoomText.Text = $"{_zoom:P0}";
    }

    private void CanvasScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;
        SetZoom(_zoom * (e.Delta > 0 ? 1.1 : 1 / 1.1));
        e.Handled = true;
    }

    private void Fit_Click(object sender, RoutedEventArgs e) => FitToView();

    private void FitToView()
    {
        if (_graph.Nodes.Count == 0)
            return;
        var left = _graph.Nodes.Min(n => n.X);
        var top = _graph.Nodes.Min(n => n.Y);
        var right = _graph.Nodes.Max(n => n.X + 170);
        var bottom = _graph.Nodes.Max(n => n.Y + 74);
        var width = right - left + 120;
        var height = bottom - top + 120;
        var zoomX = CanvasScroller.ActualWidth / width;
        var zoomY = CanvasScroller.ActualHeight / height;
        SetZoom(Math.Max(0.25, Math.Min(1.5, Math.Min(zoomX, zoomY))));
    }
}
