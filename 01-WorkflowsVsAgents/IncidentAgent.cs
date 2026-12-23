using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

public static class IncidentAgent
{
    // 2. AGENT LOOP: driven by stop_reason, iteration cap and tool error handling
    public static async Task<string> RunAgentLoopAsync(
        IAnthropicClient client,
        string userPrompt,
        int maxIterations = 5,
        CancellationToken ct = default)
    {
        var messages = new List<MessageParam>
        {
            new UserMessageParam(userPrompt)
        };

        List<ToolUnion> tools =
        [
            new Tool
            {
                Name = "get_service_status",
                Description = "Returns the operational state of an internal service from its exact name (e.g. payments-api, auth-worker).",
                InputSchema = new InputSchema
                {
                    Properties = new Dictionary<string, JsonElement>
                    {
                        ["serviceName"] = JsonSerializer.SerializeToElement(new
                        {
                            type = "string",
                            description = "Technical name of the service to inspect."
                        })
                    },
                    Required = ["serviceName"]
                }
            }
        ];

        for (int step = 0; step < maxIterations; step++)
        {
            var parameters = new MessageCreateParams
            {
                Model = Model.ClaudeSonnet5_5,
                MaxTokens = 1024,
                System = "You are a diagnostic assistant. Use the available tools before concluding.",
                Tools = tools,
                Messages = messages
            };

            var response = await client.Messages.Create(parameters, ct);
            messages.Add(new AssistantMessageParam(response.Content.Select(block => new ContentBlockParam(block.Json)).ToList()));

            if (response.StopReason != StopReason.ToolUse)
            {
                return response.Content.Select(block => block.Value).OfType<TextBlock>().FirstOrDefault()?.Text ?? "No text answer.";
            }

            var toolResults = new List<ContentBlockParam>();

            foreach (var toolUse in response.Content.Select(block => block.Value).OfType<ToolUseBlock>())
            {
                var result = ExecuteDiagnosticTool(toolUse);
                toolResults.Add(result);
            }

            messages.Add(new UserMessageParam(toolResults));
        }

        return "[STOPPED] Maximum iterations reached without a final answer.";
    }

    private static ToolResultBlockParam ExecuteDiagnosticTool(ToolUseBlock toolUse)
    {
        if (toolUse.Name != "get_service_status")
        {
            return new ToolResultBlockParam
            {
                ToolUseID = toolUse.ID,
                IsError = true,
                Content = $"Unknown tool: '{toolUse.Name}'."
            };
        }

        string? serviceName = toolUse.Input.TryGetValue("serviceName", out var prop)
            ? prop.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(serviceName))
        {
            return new ToolResultBlockParam
            {
                ToolUseID = toolUse.ID,
                IsError = true,
                Content = "Parameter 'serviceName' is missing. Provide a valid service name."
            };
        }

        var status = serviceName.Equals("payments-api", StringComparison.OrdinalIgnoreCase)
            ? "DEGRADED: p99 latency = 2400ms on /v1/authorize"
            : "HEALTHY";

        return new ToolResultBlockParam
        {
            ToolUseID = toolUse.ID,
            IsError = false,
            Content = status
        };
    }
}
