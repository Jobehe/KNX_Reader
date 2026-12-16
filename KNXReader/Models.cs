namespace KNXReader;

public sealed class TopologyNode
{
    public required string Id { get; init; }
    public required string Name { get; set; }
    public string Address { get; set; } = "";
    public required string Type { get; init; }
    public double X { get; set; }
    public double Y { get; set; }
}

public sealed class TopologyConnection
{
    public required string SourceId { get; init; }
    public required string TargetId { get; init; }
}

public sealed class TopologyGraph
{
    public List<TopologyNode> Nodes { get; } = new();
    public List<TopologyConnection> Connections { get; } = new();

    public TopologyNode AddNode(string id, string name, string address, string type, double x, double y)
    {
        var node = new TopologyNode
        {
            Id = id,
            Name = name,
            Address = address,
            Type = type,
            X = x,
            Y = y
        };
        Nodes.Add(node);
        return node;
    }

    public void AddConnection(string sourceId, string targetId)
    {
        if (!Connections.Any(c => c.SourceId == sourceId && c.TargetId == targetId))
            Connections.Add(new TopologyConnection { SourceId = sourceId, TargetId = targetId });
    }
}
