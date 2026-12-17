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
        _graph = new TopologyGraph { Width = 1800, Height = 1050 };
        _graph.AddNode("backbone", "Bereichslinie", "x.x.x", "Backbone", 50, 105, 1700, 0);
        _graph.AddNode("area-label", "Bereich 1", "", "AreaLabel", 80, 135, 250, 28);
        _graph.AddNode("main-bus", "Hauptlinie 1.0.x", "1.0.x", "MainBus", 80, 355, 1640, 0);
        _graph.AddNode("area-coupler", "Bereichskoppler", "1.0.0", "Coupler", 280, 196, 145, 62, true);
        _graph.AddNode("main-supply", "Spannungsversorgung", "1.0.x", "PowerSupply", 520, 325, 145, 62, true);
        _graph.AddNode("line-bus", "Linie 1.1.x", "1.1.x", "LineBus", 250, 650, 1470, 0);
        _graph.AddNode("line-coupler", "Linienkoppler", "1.1.0", "Coupler", 178, 470, 145, 62, true);
        _graph.AddNode("line-supply", "Spannungsversorgung", "1.1.x", "PowerSupply", 405, 619, 145, 62, true);

        _graph.AddConnection("backbone", "area-coupler");
        _graph.AddConnection("area-coupler", "main-bus");
        _graph.AddConnection("main-bus", "main-supply");
        _graph.AddConnection("main-bus", "line-coupler");
        _graph.AddConnection("line-coupler", "line-bus");
        _graph.AddConnection("line-bus", "line-supply");

        var devices = new[]
        {
            ("switch", "Schaltaktor EG", "1.1.10"),
            ("sensor", "Taster Eingang", "1.1.11"),
            ("dimmer", "Dimmaktor", "1.1.12"),
            ("hvac", "Raumcontroller", "1.1.13")
        };
        for (var index = 0; index < devices.Length; index++)
        {
            var (id, name, address) = devices[index];
            var device = _graph.AddNode(id, name, address, "Device", 620 + index * 215, 785, 190, 96);
            _graph.AddConnection("line-bus", device.Id);
        }

        RenderTopology();
        ExportButton.IsEnabled = true;
        StatusText.Text = "Beispieltopologie - Projekt öffnen";
    }

    private void RenderTopology()
    {
        TopologyCanvas.Children.Clear();
        TopologyCanvas.Width = Math.Max(1800, _graph.Width);
        TopologyCanvas.Height = Math.Max(1000, _graph.Height);

        foreach (var bus in _graph.Nodes.Where(n => IsBus(n.Type)))
        {
            var verticalBus = bus.Type is "MainSpine" or "LineSpine";
            var line = new Line
            {
                X1 = bus.X,
                X2 = verticalBus ? bus.X : bus.X + bus.Width,
                Y1 = bus.Y,
                Y2 = verticalBus ? bus.Y + bus.Height : bus.Y,
                Stroke = new SolidColorBrush(Color.FromRgb(54, 138, 32)),
                StrokeThickness = bus.Type == "Backbone" ? 5 : 4
            };
            TopologyCanvas.Children.Add(line);

            if (string.IsNullOrWhiteSpace(bus.Name))
                continue;

            var label = new TextBlock
            {
                Text = bus.Name,
                FontSize = bus.Type == "Backbone" ? 18 : 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(44, 99, 31)),
                Background = Brushes.White
            };
            Canvas.SetLeft(label, bus.X + 10);
            Canvas.SetTop(label, bus.Y - 30);
            TopologyCanvas.Children.Add(label);
        }

        foreach (var node in _graph.Nodes)
        {
            if (IsBus(node.Type))
                continue;

            if (node.Type == "AreaLabel")
            {
                var label = CreateDiagramLabel(node.Name, 15, true);
                Canvas.SetLeft(label, node.X);
                Canvas.SetTop(label, node.Y);
                TopologyCanvas.Children.Add(label);
                continue;
            }

            var equipment = node.Type is "Coupler" or "PowerSupply";
            var width = node.Width > 0 ? node.Width : 190;
            var height = node.Height > 0 ? node.Height : 96;
            var border = new Border
            {
                Width = width,
                Height = height,
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(85, 85, 85)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.SizeAll,
                Tag = node
            };
            var stack = new StackPanel { Margin = new Thickness(5, 3, 5, 3) };
            stack.Children.Add(new TextBlock
            {
                Text = equipment
                    ? node.Name
                    : "Bussteilnehmer",
                FontSize = equipment ? 11 : 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            });
            stack.Children.Add(new TextBlock
            {
                Text = $"PA: {node.Address}",
                FontSize = 11,
                Foreground = Brushes.Black,
                TextAlignment = TextAlignment.Center
            });
            if (node.Type == "Device")
                stack.Children.Add(new TextBlock
                {
                    Text = node.Name,
                    FontSize = 10,
                    Foreground = Brushes.Black,
                    TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                });
            if (node.IsSchematic)
                stack.Children.Add(new TextBlock
                {
                    Text = "schematisch",
                    FontSize = 9,
                    Foreground = Brushes.Gray,
                    TextAlignment = TextAlignment.Center
                });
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

    private static TextBlock CreateDiagramLabel(string text, double fontSize, bool bold) => new()
    {
        Text = text,
        FontSize = fontSize,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = new SolidColorBrush(Color.FromRgb(44, 99, 31)),
        Background = Brushes.White
    };

    private static bool IsBus(string type) =>
        type is "Backbone" or "MainBus" or "MainBusRow" or "LineBus" or "MainSpine" or "LineSpine";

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

            var points = GetConnectionPoints(source, target);
            if (points.Count < 2)
                continue;
            TopologyCanvas.Children.Insert(0, new Polyline
            {
                Stroke = new SolidColorBrush(Color.FromRgb(54, 138, 32)),
                StrokeThickness = 3,
                Points = points
            });
        }
    }

    private static PointCollection GetConnectionPoints(TopologyNode source, TopologyNode target)
    {
        var points = new PointCollection();
        if (IsBus(source.Type) && target.Type == "Device")
        {
            var x = target.X + target.Width / 2;
            points.Add(new Point(x, source.Y));
            points.Add(new Point(x, target.Y));
        }
        else if (IsBus(source.Type) && target.Type == "Coupler")
        {
            var x = target.X + target.Width / 2;
            points.Add(new Point(x, source.Y));
            points.Add(new Point(x, target.Y));
        }
        else if (source.Type == "Coupler" && IsBus(target.Type))
        {
            var x = source.X + source.Width / 2;
            points.Add(new Point(x, source.Y + source.Height));
            points.Add(new Point(x, target.Y));
        }
        else if (IsBus(source.Type) && IsBus(target.Type)
            && source.Type is "MainBus" or "Backbone"
            && target.Type is "MainSpine" or "LineSpine")
        {
            points.Add(new Point(target.X, source.Y));
            points.Add(new Point(target.X, target.Y));
        }
        else if (IsBus(source.Type) && IsBus(target.Type)
            && source.Type is "MainSpine" or "LineSpine"
            && target.Type is "MainBusRow" or "LineBus")
        {
            points.Add(new Point(source.X, target.Y));
            points.Add(new Point(target.X, target.Y));
        }
        return points;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom * 1.2);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom / 1.2);

    private void SetZoom(double zoom)
    {
        _zoom = Math.Max(0.03, Math.Min(4, zoom));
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
        SetZoom(Math.Max(0.03, Math.Min(1.5, Math.Min(zoomX, zoomY))));
    }
}
