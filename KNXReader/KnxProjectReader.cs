using System.IO;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace KNXReader;

public static class KnxProjectReader
{
    private const double DeviceWidth = 180;
    private const double DeviceHeight = 96;
    private const double DeviceSpacing = 190;
    private const int DevicesPerRow = 6;
    private const double LineColumnWidth = 1450;
    private const double MainSectionWidth = 1700;

    public static TopologyGraph Read(string projectFile)
    {
        using var archive = ZipFile.OpenRead(projectFile);
        var topologyDocument = LoadTopologyDocument(archive);
        var topology = topologyDocument.Descendants().FirstOrDefault(e => e.Name.LocalName == "Topology")
            ?? throw new InvalidDataException("In der Projektdatei wurde kein Topologie-Bereich gefunden.");

        var projectAreas = topology.Elements()
            .Where(e => e.Name.LocalName == "Area")
            .Select(ParseArea)
            .ToList();
        if (projectAreas.Count == 0)
            throw new InvalidDataException("Die Topologie enthalt keine Bereiche.");

        var areas = projectAreas.Where(a => a.Address != 0).OrderBy(a => a.Address).ToList();
        var backboneDevices = projectAreas
            .Where(a => a.Address == 0)
            .SelectMany(a => a.Lines.Where(l => l.Address == 0).SelectMany(l => l.Devices))
            .ToList();

        if (areas.Count == 0 && backboneDevices.Count == 0)
            throw new InvalidDataException("Die ETS-Datei enthalt keine darstellbaren KNX-Bereiche.");

        var areaWidths = areas.Select(CalculateAreaWidth).ToList();
        var totalWidth = Math.Max(1100, 100 + areaWidths.Sum() + Math.Max(0, areas.Count - 1) * 100);
        var graph = new TopologyGraph { Width = totalWidth, Height = 800 };
        graph.AddNode("backbone", "Bereichslinie", "x.x.x", "Backbone", 50, 105, totalWidth - 100, 0);

        AddBackboneDevices(graph, backboneDevices);

        var areaX = 50d;
        for (var areaIndex = 0; areaIndex < areas.Count; areaIndex++)
        {
            var area = areas[areaIndex];
            var areaWidth = areaWidths[areaIndex];
            var centerX = areaX + 100;
            var areaAddress = area.Address.ToString();
            var mainLine = area.Lines.FirstOrDefault(l => l.Address == 0);
            var childLines = area.Lines.Where(l => l.Address != 0).OrderBy(l => l.Address).ToList();
            var mainBusY = 355d;
            var mainBusId = $"area-{areaAddress}-main-bus";

            graph.AddNode($"area-{areaAddress}-label", $"Bereich {areaAddress}", "", "AreaLabel",
                areaX + 12, 135, 250, 28);
            graph.AddNode(mainBusId, $"Hauptlinie {areaAddress}.0.x", $"{areaAddress}.0.x",
                "MainBus", areaX + 30, mainBusY, areaWidth - 60, 0);

            var areaCoupler = FindEquipment(mainLine?.Devices, IsCoupler);
            AddEquipment(graph, areaCoupler, $"area-{areaAddress}-coupler", "Bereichskoppler",
                $"{areaAddress}.0.0", $"{areaAddress}.0", "Coupler", centerX - 72, 196);
            graph.AddConnection("backbone", $"area-{areaAddress}-coupler");
            graph.AddConnection($"area-{areaAddress}-coupler", mainBusId);

            var mainSupply = FindEquipment(mainLine?.Devices, IsPowerSupply);
            AddEquipment(graph, mainSupply, $"area-{areaAddress}-supply", "Spannungsversorgung",
                $"{areaAddress}.0.x", $"{areaAddress}.0", "PowerSupply", areaX + 430, mainBusY - 30);
            graph.AddConnection(mainBusId, $"area-{areaAddress}-supply");

            var mainDevices = (mainLine?.Devices ?? new List<ProjectDevice>())
                .Where(d => !IsInfrastructure(d))
                .ToList();
            AddDeviceRows(graph, mainDevices, mainBusId, $"area-{areaAddress}-main-spine",
                "MainSpine", "MainBusRow", areaX + 200, mainBusY + 135,
                areaX + 300, areaAddress, "0", true, "");

            for (var lineIndex = 0; lineIndex < childLines.Count; lineIndex++)
            {
                var line = childLines[lineIndex];
                var lineAddress = line.Address.ToString();
                var columnX = areaX + MainSectionWidth + lineIndex * LineColumnWidth;
                var branchX = columnX + 50;
                var devices = line.Devices.Where(d => !IsInfrastructure(d)).ToList();
                var rowCount = Math.Max(1, (int)Math.Ceiling(devices.Count / (double)DevicesPerRow));
                var firstBusY = mainBusY + 255;
                var spineId = $"area-{areaAddress}-line-{lineAddress}-spine";

                var lineCoupler = FindEquipment(line.Devices, IsCoupler);
                var couplerId = $"area-{areaAddress}-line-{lineAddress}-coupler";
                AddEquipment(graph, lineCoupler, couplerId, "Linienkoppler",
                    $"{areaAddress}.{lineAddress}.0", $"{areaAddress}.{lineAddress}", "Coupler", branchX - 72,
                    mainBusY + 60);
                graph.AddConnection(mainBusId, couplerId);
                graph.AddNode(spineId, "", "", "LineSpine", branchX,
                    mainBusY + 60 + 62, 0,
                    Math.Max(0, firstBusY + (rowCount - 1) * 180 - (mainBusY + 60 + 62)));
                graph.AddConnection(couplerId, spineId);

                AddDeviceRows(graph, devices, spineId, spineId,
                    "LineSpine", "LineBus", branchX, firstBusY,
                    columnX + 260, areaAddress, lineAddress, false,
                    $"Linie {areaAddress}.{lineAddress}.x");

                var supply = FindEquipment(line.Devices, IsPowerSupply);
                var supplyId = $"area-{areaAddress}-line-{lineAddress}-supply";
                AddEquipment(graph, supply, supplyId, "Spannungsversorgung",
                    $"{areaAddress}.{lineAddress}.x", $"{areaAddress}.{lineAddress}", "PowerSupply",
                    columnX + 95, firstBusY - 30);
                graph.AddConnection($"{spineId}-bus-0", supplyId);
                graph.Height = Math.Max(graph.Height, firstBusY + rowCount * 180 + DeviceHeight + 80);
            }

            graph.Height = Math.Max(graph.Height, mainBusY + 135 + DeviceHeight + 80);
            areaX += areaWidth + 100;
        }

        return graph;
    }

    private static XDocument LoadTopologyDocument(ZipArchive archive)
    {
        var xmlEntries = archive.Entries
            .Where(entry => entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(entry => entry.FullName.EndsWith("/0.xml", StringComparison.OrdinalIgnoreCase));

        foreach (var entry in xmlEntries)
        {
            try
            {
                using var stream = entry.Open();
                var document = XDocument.Load(stream);
                if (document.Descendants().Any(e => e.Name.LocalName == "Topology"))
                    return document;
            }
            catch (XmlException)
            {
                // Other archive entries can contain non-project XML.
            }
        }

        throw new InvalidDataException("In der Projektdatei wurde keine KNX-Topologie gefunden.");
    }

    private static ProjectArea ParseArea(XElement element)
    {
        var address = ParseAddress(GetAttribute(element, "Address"));
        var lines = element.Elements()
            .Where(e => e.Name.LocalName == "Line")
            .Select(line => new ProjectLine(
                ParseAddress(GetAttribute(line, "Address")),
                line.Elements()
                    .Where(e => e.Name.LocalName == "DeviceInstance")
                    .Select(ParseDevice)
                    .ToList()))
            .ToList();
        return new ProjectArea(address, lines);
    }

    private static ProjectDevice ParseDevice(XElement element)
    {
        var address = ParseAddress(GetAttribute(element, "Address"));
        var description = GetAttribute(element, "Description");
        var name = GetAttribute(element, "Name");
        var product = GetAttribute(element, "ProductRefId");
        var hardware = GetAttribute(element, "Hardware2ProgramRefId");
        return new ProjectDevice(
            address,
            string.IsNullOrWhiteSpace(description) ? name : description,
            $"{name} {description} {product} {hardware}");
    }

    private static double CalculateAreaWidth(ProjectArea area)
    {
        var childLineCount = area.Lines.Count(line => line.Address != 0);
        return Math.Max(MainSectionWidth, MainSectionWidth + childLineCount * LineColumnWidth + 80);
    }

    private static void AddBackboneDevices(TopologyGraph graph, List<ProjectDevice> devices)
    {
        var ordinaryDevices = devices.Where(d => !IsInfrastructure(d)).ToList();
        for (var index = 0; index < ordinaryDevices.Count; index++)
        {
            var device = ordinaryDevices[index];
            var node = graph.AddNode($"backbone-device-{device.Address}-{index}",
                GetDeviceName(device), $"0.0.{device.Address}", "Device",
                300 + index * DeviceSpacing, 200, DeviceWidth, DeviceHeight);
            graph.AddConnection("backbone", node.Id);
        }
    }

    private static void AddDeviceRows(
        TopologyGraph graph,
        List<ProjectDevice> devices,
        string parentBusId,
        string spineId,
        string spineType,
        string rowBusType,
        double spineX,
        double firstBusY,
        double firstDeviceX,
        string areaAddress,
        string lineAddress,
        bool connectSpineToParentBus,
        string firstRowLabel)
    {
        var rowCount = Math.Max(1, (int)Math.Ceiling(devices.Count / (double)DevicesPerRow));
        if (devices.Count == 0 && string.IsNullOrEmpty(firstRowLabel))
            return;

        if (connectSpineToParentBus)
        {
            graph.AddNode(spineId, "", "", spineType, spineX, firstBusY - 135, 0,
                Math.Max(0, firstBusY + (rowCount - 1) * 180 - (firstBusY - 135)));
            graph.AddConnection(parentBusId, spineId);
        }

        if (devices.Count == 0)
            return;

        for (var row = 0; row < rowCount; row++)
        {
            var rowBusY = firstBusY + row * 180;
            var rowBusId = $"{parentBusId}-bus-{row}";
            var rowBusX = spineX;
            graph.AddNode(rowBusId, row == 0 ? firstRowLabel : "", "", rowBusType,
                rowBusX, rowBusY, 1380, 0);
            graph.AddConnection(spineId, rowBusId);

            var startIndex = row * DevicesPerRow;
            var endIndex = Math.Min(devices.Count, startIndex + DevicesPerRow);
            var deviceStartX = row == 0 ? firstDeviceX : spineX + 100;
            for (var index = startIndex; index < endIndex; index++)
            {
                var device = devices[index];
                var node = graph.AddNode($"device-{areaAddress}-{lineAddress}-{device.Address}",
                    GetDeviceName(device),
                    $"{areaAddress}.{lineAddress}.{device.Address}",
                    "Device",
                    deviceStartX + (index - startIndex) * DeviceSpacing,
                    rowBusY + 80,
                    DeviceWidth,
                    DeviceHeight);
                graph.AddConnection(rowBusId, node.Id);
            }
        }
    }

    private static void AddEquipment(
        TopologyGraph graph,
        ProjectDevice? existing,
        string id,
        string schematicName,
        string schematicAddress,
        string physicalLineAddress,
        string type,
        double x,
        double y)
    {
        var node = graph.AddNode(id,
            existing is null ? schematicName : GetDeviceName(existing),
            existing is null ? schematicAddress : $"{physicalLineAddress}.{existing.Address}",
            type,
            x,
            y,
            145,
            62,
            existing is null);
        if (existing is not null)
            node.Name = $"{schematicName}: {GetDeviceName(existing)}";
    }

    private static ProjectDevice? FindEquipment(IEnumerable<ProjectDevice>? devices, Func<ProjectDevice, bool> predicate) =>
        devices?.FirstOrDefault(predicate);

    private static bool IsInfrastructure(ProjectDevice device) =>
        IsCoupler(device) || IsPowerSupply(device);

    private static bool IsCoupler(ProjectDevice device) =>
        ContainsAny(device.SearchText, "linienkoppler", "bereichskoppler", "line coupler", "area coupler");

    private static bool IsPowerSupply(ProjectDevice device) =>
        ContainsAny(device.SearchText, "spannungsversorgung", "bus power supply", "power supply", "busversorgung");

    private static bool ContainsAny(string text, params string[] terms) =>
        terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static string GetDeviceName(ProjectDevice device) =>
        string.IsNullOrWhiteSpace(device.Name) ? $"Teilnehmer {device.Address}" : device.Name;

    private static int ParseAddress(string value) =>
        int.TryParse(value, out var address) ? address : 0;

    private static string GetAttribute(XElement element, string name) =>
        element.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value ?? "";

    private sealed record ProjectArea(int Address, List<ProjectLine> Lines);
    private sealed record ProjectLine(int Address, List<ProjectDevice> Devices);
    private sealed record ProjectDevice(int Address, string Name, string SearchText);
}
