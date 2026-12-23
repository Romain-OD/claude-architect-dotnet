using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

static class LogInvestigator
{
    public static async Task<string> RunAsync(
        IAnthropicClient client, string service, string rawLogs)
    {
        var response = await client.Messages.Create(new()
        {
            Model = Model.ClaudeHaiku4_5,
            MaxTokens = 512,
            System = "You triage logs. Answer in JSON only.",
            Messages =
            [
                new UserMessageParam
                {
                    Content = $"""
                        Find what broke {service}. Return
                        rootCause, errorCount, keyTimestamps
                        and recommendedAction.
                        <raw_logs>
                        {rawLogs}
                        </raw_logs>
                        """,
                },
            ],
        });

        return string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(b => b.Text));
    }

    public static readonly Tool Tool = new()
    {
        Name = "investigate_service_logs",
        Description = "Reads a service's raw logs in a separate context and returns a short JSON memo.",
        InputSchema = new()
        {
            Properties = new Dictionary<string, JsonElement>
            {
                ["serviceName"] = JsonSerializer.SerializeToElement(new { type = "string" }),
            },
            Required = ["serviceName"],
        },
    };
}
