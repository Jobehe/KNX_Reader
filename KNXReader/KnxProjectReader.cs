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
                if (elements.Any(e => e.Name.LocalName == "Topology"))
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

        var topology = selectedDocument.Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "Topology");
        if (topology is null)
            throw new InvalidDataException("In der Projektdatei wurde kein Topologie-Bereich gefunden.");

        var areas = topology.Elements()
            .Where(e => e.Name.LocalName == "Area")
            .ToList();
        if (areas.Count == 0)
            throw new InvalidDataException("Die Topologie enthalt keine Bereiche.");

        var areaCount = areas.Count;
        var areaSpacing = 260;
        var startX = Math.Max(120, 815 - (areaCount - 1) * areaSpacing / 2);

        for (var areaIndex = 0; areaIndex < areas.Count; areaIndex++)
        {
            var area = areas[areaIndex];
            var areaAddress = GetAttribute(area, "Address");
            var areaId = GetElementId(area, areaIndex);
            var areaName = "Bereichslinie";
            var areaX = startX + areaIndex * areaSpacing;
            var areaAddressText = $"{areaAddress}.x.x";
            var areaNode = graph.AddNode(areaId, areaName, areaAddressText, "Area", areaX, 100);

            var lines = area.Elements()
                .Where(e => e.Name.LocalName == "Line")
                .ToList();

            for (var lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                var line = lines[lineIndex];
                var lineAddress = GetAttribute(line, "Address");
                var lineId = GetElementId(line, lineIndex);
                var lineName = GetName(line);
                var lineAddressText = string.IsNullOrEmpty(areaAddress)
                    ? lineAddress
                    : $"{areaAddress}.{lineAddress}";
                var lineX = areaX + (lineIndex - (lines.Count - 1) / 2.0) * 210;
                var lineNode = graph.AddNode(lineId, lineName, lineAddressText, "Line", lineX, 340);
                graph.AddConnection(areaNode.Id, lineNode.Id);

                var devices = line.Elements()
                    .Where(e => e.Name.LocalName == "DeviceInstance")
                    .ToList();
                var deviceColumns = Math.Max(1, Math.Min(6, devices.Count));
                for (var deviceIndex = 0; deviceIndex < devices.Count; deviceIndex++)
                {
                    var device = devices[deviceIndex];
                    var deviceAddress = GetAttribute(device, "Address");
                    var deviceId = GetElementId(device, deviceIndex);
                    var deviceName = GetName(device);
                    if (deviceName == "DeviceInstance" || string.IsNullOrWhiteSpace(deviceName))
                        deviceName = $"Teilnehmer {deviceAddress}";

                    var column = deviceIndex % deviceColumns;
                    var deviceRow = deviceIndex / deviceColumns;
                    var rowCount = Math.Min(deviceColumns, devices.Count - deviceRow * deviceColumns);
                    var deviceX = lineX - (rowCount - 1) * 190 / 2 + column * 190;
                    var deviceY = 580 + deviceRow * 180;
                    var address = $"{areaAddress}.{lineAddress}.{deviceAddress}";
                    var deviceNode = graph.AddNode(deviceId, deviceName, address, "Device", deviceX, deviceY);
                    graph.AddConnection(lineNode.Id, deviceNode.Id);
                }
            }
        }

        if (graph.Nodes.Count == 0)
            throw new InvalidDataException("Die Topologie enthalt keine auslesbaren Knoten.");

        return graph;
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
        foreach (var name in new[] { "Name", "Description", "Comment" })
        {
            var value = GetAttribute(element, name);
            if (!string.IsNullOrWhiteSpace(value))
                return value.Replace("\r", " ").Replace("\n", " ").Trim();
        }
        return element.Name.LocalName;
    }

    private static string GetAttribute(XElement element, string name)
    {
        return element.Attributes()
            .FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?.Value
            ?? "";
    }
}
