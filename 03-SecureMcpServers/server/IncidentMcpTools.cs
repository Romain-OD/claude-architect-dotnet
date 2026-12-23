using System.ComponentModel;
using ModelContextProtocol.Server;

[McpServerToolType]
public static class IncidentMcpTools
{
    [McpServerTool(ReadOnly = true)]
    [Description("Returns one status feed item. Changes nothing.")]
    public static string ReadExternalFeedItem(string id)
        => Feed.Read(id);
}
