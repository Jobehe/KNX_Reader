using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace KNXReader;

public static class PdfTopologyExporter
{
    public static void Export(TopologyGraph graph, string fileName)
    {
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A3.Landscape());
                page.Margin(20);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10));
                page.Header().Text("KNX Topologie").SemiBold().FontSize(18);
                page.Content().Svg(CreateSvg(graph));
            });
        }).GeneratePdf(fileName);
    }

    private static string CreateSvg(TopologyGraph graph)
    {
        if (graph.Nodes.Count == 0)
            return "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1200\" height=\"700\"></svg>";

        var left = graph.Nodes.Min(n => n.X);
        var top = graph.Nodes.Min(n => n.Y);
        var right = graph.Nodes.Max(n => n.X + 170);
        var bottom = graph.Nodes.Max(n => n.Y + 74);
        var width = 1200;
        var height = 700;
        var scale = Math.Min((width - 80) / (right - left + 170), (height - 80) / (bottom - top + 100));

        float X(double value) => (float)(40 + (value - left) * scale);
        float Y(double value) => (float)(40 + (value - top) * scale);

        var svg = new StringBuilder();
        svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\">");

        foreach (var connection in graph.Connections)
        {
            var source = graph.Nodes.FirstOrDefault(n => n.Id == connection.SourceId);
            var target = graph.Nodes.FirstOrDefault(n => n.Id == connection.TargetId);
            if (source is null || target is null)
                continue;

            var sx = X(source.X + 85);
            var sy = Y(source.Y + 74);
            var tx = X(target.X + 85);
            var ty = Y(target.Y);
            var my = (float)((sy + ty) / 2);
            svg.Append($"<polyline points=\"{F(sx)},{F(sy)} {F(sx)},{F(my)} {F(tx)},{F(my)} {F(tx)},{F(ty)}\" fill=\"none\" stroke=\"#586A7E\" stroke-width=\"3\"/>");
        }

        foreach (var node in graph.Nodes)
        {
            var x = X(node.X);
            var y = Y(node.Y);

            if (node.Type == "Area")
            {
                var lineY = y + 24 * scale;
                var lineStart = x - 180 * scale;
                var lineEnd = x + 180 * scale;
                svg.Append($"<line x1=\"{F(lineStart)}\" y1=\"{F(lineY)}\" x2=\"{F(lineEnd)}\" y2=\"{F(lineY)}\" stroke=\"#374B5F\" stroke-width=\"5\"/>");
                svg.Append($"<rect x=\"{F(x - 105 * scale)}\" y=\"{F(y + 6 * scale)}\" width=\"{F(210 * scale)}\" height=\"{F(36 * scale)}\" fill=\"white\"/>");
                svg.Append($"<text x=\"{F(x)}\" y=\"{F(y + 30 * scale)}\" fill=\"#374B5F\" font-family=\"Arial\" font-size=\"14\" font-weight=\"bold\" text-anchor=\"middle\">Bereichslinie {Escape(node.Address)}</text>");
                continue;
            }

            if (node.Type == "Line")
            {
                var lineY = y + 24 * scale;
                var lineStart = x - 95 * scale;
                var lineEnd = x + 95 * scale;
                svg.Append($"<line x1=\"{F(lineStart)}\" y1=\"{F(lineY)}\" x2=\"{F(lineEnd)}\" y2=\"{F(lineY)}\" stroke=\"#586A7E\" stroke-width=\"4\"/>");
                svg.Append($"<rect x=\"{F(x - 75 * scale)}\" y=\"{F(y + 6 * scale)}\" width=\"{F(150 * scale)}\" height=\"{F(36 * scale)}\" fill=\"white\"/>");
                var lineLabel = node.Name.Equals("Hauptlinie", StringComparison.OrdinalIgnoreCase)
                    ? $"Hauptlinie {node.Address}.x"
                    : $"Linie {node.Address}.x";
                svg.Append($"<text x=\"{F(x)}\" y=\"{F(y + 30 * scale)}\" fill=\"#374B5F\" font-family=\"Arial\" font-size=\"13\" text-anchor=\"middle\">{Escape(lineLabel)}</text>");
                continue;
            }

            var nodeWidth = 170 * scale;
            var nodeHeight = 74 * scale;
            var fill = node.Type == "Device" ? "#36739E" : "#4B5F78";
            svg.Append($"<rect x=\"{F(x)}\" y=\"{F(y)}\" width=\"{F(nodeWidth)}\" height=\"{F(nodeHeight)}\" rx=\"8\" fill=\"{fill}\" stroke=\"{fill}\" stroke-width=\"2\"/>");
            svg.Append($"<text x=\"{F(x + 10)}\" y=\"{F(y + 26)}\" fill=\"white\" font-family=\"Arial\" font-size=\"14\" font-weight=\"bold\">{Escape(node.Name)}</text>");
            if (!string.IsNullOrWhiteSpace(node.Address))
                svg.Append($"<text x=\"{F(x + 10)}\" y=\"{F(y + 48)}\" fill=\"#DCE8F4\" font-family=\"Arial\" font-size=\"11\">{Escape(node.Address)}</text>");
        }

        svg.Append("</svg>");
        return svg.ToString();
    }

    private static string F(double value) =>
        value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Escape(string value) =>
        value.Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
}
