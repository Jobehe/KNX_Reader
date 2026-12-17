using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace KNXReader;

public static class PdfTopologyExporter
{
    private const double MillimetresPerDiagramUnit = 0.24;

    public static void Export(TopologyGraph graph, string fileName)
    {
        var pageWidth = (float)Math.Clamp(graph.Width * MillimetresPerDiagramUnit + 24, 420, 5000);
        var pageHeight = (float)Math.Clamp(graph.Height * MillimetresPerDiagramUnit + 24, 321, 2024);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(pageWidth, pageHeight, Unit.Millimetre);
                page.Margin(12, Unit.Millimetre);
                page.PageColor("#FFFFFF");
                page.DefaultTextStyle(style => style.FontSize(10));
                page.Content().Svg(CreateSvg(graph));
            });
        }).GeneratePdf(fileName);
    }

    private static string CreateSvg(TopologyGraph graph)
    {
        var graphWidth = Math.Max(1000, graph.Width);
        var graphHeight = Math.Max(700, graph.Height);
        var svg = new StringBuilder();
        svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{F(graphWidth)}\" height=\"{F(graphHeight)}\" viewBox=\"0 0 {F(graphWidth)} {F(graphHeight)}\">");
        svg.Append("<rect width=\"100%\" height=\"100%\" fill=\"white\"/>");
        svg.Append("<style>text{font-family:Arial,sans-serif;fill:#222}</style>");
        DrawLabel(svg, "KNX-Bus-Topologie", 8, 36, 24, true, "#222");

        DrawConnections(svg, graph);

        foreach (var bus in graph.Nodes.Where(n => IsBus(n.Type)))
        {
            var strokeWidth = bus.Type == "Backbone" ? 5 : 4;
            var verticalBus = bus.Type is "MainSpine" or "LineSpine";
            var endX = verticalBus ? bus.X : bus.X + bus.Width;
            var endY = verticalBus ? bus.Y + bus.Height : bus.Y;
            svg.Append($"<line x1=\"{F(bus.X)}\" y1=\"{F(bus.Y)}\" x2=\"{F(endX)}\" y2=\"{F(endY)}\" stroke=\"#398A24\" stroke-width=\"{strokeWidth}\"/>");
            if (!string.IsNullOrWhiteSpace(bus.Name))
                DrawLabel(svg, bus.Name, bus.X + 8, bus.Y - 12, 16, true, "#28651E");
        }

        foreach (var node in graph.Nodes)
        {
            if (IsBus(node.Type))
                continue;
            if (node.Type == "AreaLabel")
            {
                DrawLabel(svg, node.Name, node.X, node.Y + 20, 15, true, "#28651E");
                continue;
            }

            var nodeWidth = node.Width > 0 ? node.Width : 190;
            var nodeHeight = node.Height > 0 ? node.Height : 96;
            svg.Append($"<rect x=\"{F(node.X)}\" y=\"{F(node.Y)}\" width=\"{F(nodeWidth)}\" height=\"{F(nodeHeight)}\" fill=\"white\" stroke=\"#555\" stroke-width=\"1.5\"/>");

            if (node.Type == "Device")
            {
                var separator1 = node.Y + 26;
                var separator2 = node.Y + 52;
                svg.Append($"<line x1=\"{F(node.X)}\" y1=\"{F(separator1)}\" x2=\"{F(node.X + nodeWidth)}\" y2=\"{F(separator1)}\" stroke=\"#777\" stroke-width=\"1\"/>");
                svg.Append($"<line x1=\"{F(node.X)}\" y1=\"{F(separator2)}\" x2=\"{F(node.X + nodeWidth)}\" y2=\"{F(separator2)}\" stroke=\"#777\" stroke-width=\"1\"/>");
                DrawCenteredLabel(svg, "Bussteilnehmer", node.X, node.Y + 18, nodeWidth, 13, false);
                DrawCenteredLabel(svg, $"PA: {node.Address}", node.X, node.Y + 44, nodeWidth, 13, false);
                DrawWrappedLabel(svg, node.Name, node.X + 6, node.Y + 70, nodeWidth - 12, 11, 12, 3);
            }
            else
            {
                DrawWrappedLabel(svg, node.Name, node.X + 5, node.Y + 18, nodeWidth - 10, 11, 12, 2);
                DrawCenteredLabel(svg, $"PA: {node.Address}", node.X, node.Y + 43, nodeWidth, 12, false);
                if (node.IsSchematic)
                    DrawCenteredLabel(svg, "schematisch", node.X, node.Y + 57, nodeWidth, 10, false, "#777");
            }
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static void DrawConnections(StringBuilder svg, TopologyGraph graph)
    {
        foreach (var connection in graph.Connections)
        {
            var source = graph.Nodes.FirstOrDefault(n => n.Id == connection.SourceId);
            var target = graph.Nodes.FirstOrDefault(n => n.Id == connection.TargetId);
            if (source is null || target is null)
                continue;

            double x;
            double y1;
            double y2;
            if (IsBus(source.Type) && target.Type == "PowerSupply")
                continue;

            if (IsBus(source.Type) && IsBus(target.Type)
                && source.Type is "MainBus" or "Backbone"
                && target.Type is "MainSpine" or "LineSpine")
            {
                x = target.X;
                y1 = source.Y;
                y2 = target.Y;
            }
            else if (IsBus(source.Type) && IsBus(target.Type)
                && source.Type is "MainSpine" or "LineSpine"
                && target.Type is "MainBusRow" or "LineBus")
            {
                svg.Append($"<line x1=\"{F(source.X)}\" y1=\"{F(target.Y)}\" x2=\"{F(target.X)}\" y2=\"{F(target.Y)}\" stroke=\"#398A24\" stroke-width=\"3\"/>");
                continue;
            }
            else if (IsBus(source.Type) && target.Type == "Device")
            {
                x = target.X + target.Width / 2;
                y1 = source.Y;
                y2 = target.Y;
            }
            else if (IsBus(source.Type) && target.Type == "Coupler")
            {
                x = target.X + target.Width / 2;
                y1 = source.Y;
                y2 = target.Y;
            }
            else if (source.Type == "Coupler" && IsBus(target.Type))
            {
                x = source.X + source.Width / 2;
                y1 = source.Y + source.Height;
                y2 = target.Y;
            }
            else
            {
                continue;
            }

            svg.Append($"<line x1=\"{F(x)}\" y1=\"{F(y1)}\" x2=\"{F(x)}\" y2=\"{F(y2)}\" stroke=\"#398A24\" stroke-width=\"3\"/>");
        }
    }

    private static void DrawLabel(
        StringBuilder svg,
        string text,
        double x,
        double y,
        double size,
        bool bold,
        string color = "#222")
    {
        svg.Append($"<text x=\"{F(x)}\" y=\"{F(y)}\" font-size=\"{F(size)}\" font-weight=\"{(bold ? "bold" : "normal")}\" fill=\"{color}\">{Escape(text)}</text>");
    }

    private static void DrawCenteredLabel(
        StringBuilder svg,
        string text,
        double x,
        double y,
        double width,
        double size,
        bool bold,
        string color = "#222")
    {
        svg.Append($"<text x=\"{F(x + width / 2)}\" y=\"{F(y)}\" text-anchor=\"middle\" font-size=\"{F(size)}\" font-weight=\"{(bold ? "bold" : "normal")}\" fill=\"{color}\">{Escape(text)}</text>");
    }

    private static void DrawWrappedLabel(
        StringBuilder svg,
        string text,
        double x,
        double y,
        double width,
        double size,
        double lineHeight,
        int maxLines)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lines = new List<string>();
        var current = "";
        foreach (var word in words)
        {
            var candidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
            if (candidate.Length * size * 0.55 > width && !string.IsNullOrEmpty(current))
            {
                lines.Add(current);
                current = word;
                if (lines.Count == maxLines - 1)
                    break;
            }
            else
                current = candidate;
        }

        if (lines.Count < maxLines && !string.IsNullOrWhiteSpace(current))
        {
            var consumed = string.Join(" ", lines);
            if (!text.StartsWith(consumed, StringComparison.Ordinal))
                lines.Add(current);
        }

        var joined = string.Join(" ", lines);
        if (joined.Length < text.Length && lines.Count > 0)
            lines[^1] = lines[^1].TrimEnd('.', ' ') + "...";

        for (var index = 0; index < lines.Count; index++)
        {
            svg.Append($"<text x=\"{F(x + width / 2)}\" y=\"{F(y + index * lineHeight)}\" text-anchor=\"middle\" font-size=\"{F(size)}\">{Escape(lines[index])}</text>");
        }
    }

    private static bool IsBus(string type) =>
        type is "Backbone" or "MainBus" or "MainBusRow" or "LineBus" or "MainSpine" or "LineSpine";

    private static string F(double value) =>
        value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Escape(string value) =>
        value.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
}
