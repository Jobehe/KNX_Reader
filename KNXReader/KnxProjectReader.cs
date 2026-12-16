using System.IO;
using System.IO.Compression;
using System.Xml.Linq;

namespace KNXReader;

public static class KnxProjectReader
{
    public static TopologyGraph Read(string projectFile)
    {
        using var archive = ZipFile.OpenRead(projectFile);
        var xmlEntries = archive.Entries
            .Where(entry => entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var graph = new TopologyGraph();
        XDocument? selectedDocument = null;

        var orderedEntries = xmlEntries
            .OrderByDescending(entry => entry.FullName.EndsWith("/0.xml", StringComparison.OrdinalIgnoreCase))
            .ThenBy(entry => entry.FullName)
            .ToList();

        foreach (var entry in orderedEntries)
        {
            try
            {
                using var stream = entry.Open();
                var document = XDocument.Load(stream);
                var elements = document.Descendants().ToList();
                if (elements.Any(e => IsTopologyElement(e.Name.LocalName)))
                {
                    selectedDocument = document;
                    break;
                }
            }
            catch
            {
            }
        }

        if (selectedDocument is null)
            throw new InvalidDataException("In der Projektdatei wurde keine KNX-Topologie gefunden.");

        var parentLookup = selectedDocument.Descendants()
            .SelectMany(parent => parent.Elements().Select(child => (Child: child, Parent: parent)))
            .ToDictionary(pair => pair.Child, pair => pair.Parent);

        var topologyElements = selectedDocument.Descendants()
            .Where(e => IsTopologyElement(e.Name.LocalName))
            .ToList();

        var idByElement = topologyElements
            .Select((element, index) => new { Element = element, Id = GetElementId(element, index) })
            .ToDictionary(item => item.Element, item => item.Id);

        var areaElements = topologyElements
            .Where(e => e.Name.LocalName.Equals("Area", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var lineElements = topologyElements
            .Where(e => e.Name.LocalName.Equals("Line", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var deviceElements = topologyElements
            .Where(e => IsDeviceElement(e.Name.LocalName))
            .ToList();

        var areas = areaElements.Any() ? areaElements : lineElements.Take(1).ToList();
        var lines = lineElements.Where(e => !areas.Contains(e)).ToList();
        var devices = deviceElements;

        if (areas.Any())
            LayoutNodes(graph, areas, "Area", 0);
        if (lines.Any())
            LayoutNodes(graph, lines, "Line", 1);
        if (devices.Any())
            LayoutNodes(graph, devices, "Device", 2);

        if (!areas.Any() && !lines.Any() && !devices.Any())
            throw new InvalidDataException("Die Topologie enthalt keine Bereiche, Linien oder Teilnehmer.");

        foreach (var element in topologyElements)
        {
            if (!idByElement.TryGetValue(element, out var targetId))
                continue;

            if (parentLookup.TryGetValue(element, out var parent))
            {
                var parentElement = FindTopologyParent(parent);
                if (parentElement is not null && idByElement.TryGetValue(parentElement, out var sourceId))
                    graph.AddConnection(sourceId, targetId);
            }
        }

        if (graph.Nodes.Count == 0)
            throw new InvalidDataException("Die Topologie enthalt keine auslesbaren Knoten.");

        return graph;
    }

    private static void LayoutNodes(
        TopologyGraph graph,
        List<XElement> elements,
        string type,
        int row)
    {
        var count = elements.Count;
        var columns = type == "Device" ? 8 : 1;
        if (type == "Line")
            columns = Math.Min(count, 6);

        for (var index = 0; index < count; index++)
        {
            var element = elements[index];
            var id = GetElementId(element, index);
            var name = GetName(element);
            var address = GetAddress(element);
            var column = index % columns;
            var gridRow = index / columns;
            var columnCount = Math.Min(columns, count - gridRow * columns);
            var x = 815 - (columnCount - 1) * 220 / 2 + column * 220;
            var y = 120 + (row + gridRow) * 220;
            graph.AddNode(id, name, address, type, x, y);
        }
    }

    private static XElement? FindTopologyParent(XElement element)
    {
        var current = element;
        while (current.Parent is not null)
        {
            current = current.Parent;
            if (IsTopologyElement(current.Name.LocalName))
                return current;
        }
        return null;
    }

    private static bool IsTopologyElement(string name)
    {
        return name.Equals("Area", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Line", StringComparison.OrdinalIgnoreCase)
            || IsDeviceElement(name);
    }

    private static bool IsDeviceElement(string name)
    {
        return name.Equals("DeviceInstance", StringComparison.OrdinalIgnoreCase);
    }

    private static string GetElementId(XElement element, int index)
    {
        foreach (var name in new[] { "Id", "Address", "IndividualAddress", "Puid", "Name" })
        {
            var value = element.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
            if (!string.IsNullOrWhiteSpace(value))
                return value.Replace(":", "_").Replace(".", "_");
        }
        return $"{element.Name.LocalName}_{index}";
    }

    private static string GetName(XElement element)
    {
        foreach (var attribute in element.Attributes())
        {
            if (attribute.Name.LocalName.Equals("Name", StringComparison.OrdinalIgnoreCase)
                || attribute.Name.LocalName.Equals("NameText", StringComparison.OrdinalIgnoreCase)
                || attribute.Name.LocalName.Equals("Description", StringComparison.OrdinalIgnoreCase))
                return attribute.Value;
        }
        var childName = element.Elements().FirstOrDefault(e =>
            e.Name.LocalName.Equals("Name", StringComparison.OrdinalIgnoreCase));
        return childName?.Value
            ?? element.Name.LocalName;
    }

    private static string GetAddress(XElement element)
    {
        foreach (var name in new[] { "IndividualAddress", "Address", "MulticastAddress", "MediumType" })
        {
            var value = element.Attributes().FirstOrDefault(a =>
                a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
            if (!string.IsNullOrWhiteSpace(value))
                return value;
        }
        return "";
    }
}
