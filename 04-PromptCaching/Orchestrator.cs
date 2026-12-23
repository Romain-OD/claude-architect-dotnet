using Anthropic;
using Anthropic.Models.Messages;

static class Orchestrator
{
    public static MessageCreateParams BuildRequest(
        List<MessageParam> conversation, string question)
    {
        var clock = $"Current UTC time: {DateTime.UtcNow:O}";

        List<TextBlockParam> systemBlocks =
        [
            new TextBlockParam { Text = Prompts.Role },
            new TextBlockParam
            {
                Text = Prompts.Runbook,
                CacheControl = new CacheControlEphemeral(),
            },
        ];

        List<ContentBlockParam> userBlocks =
        [
            new TextBlockParam { Text = question },
            new TextBlockParam { Text = clock },
        ];

        conversation.Add(new UserMessageParam { Content = userBlocks });
        return new()
        {
            Model = Model.ClaudeSonnet4_6,
            MaxTokens = 1024,
            Tools = [LogInvestigator.Tool],
            System = systemBlocks,
            Messages = conversation,
        };
    }

    public static async Task AskAsync(IAnthropicClient client,
        List<MessageParam> conversation, int turn, string question)
    {
        var request = BuildRequest(conversation, question);
        while (true)
        {
            var response = await client.Messages.Create(request);
            var usage = response.Usage;

            Console.WriteLine($"""
                [Turn {turn}]
                cache write  {usage.CacheCreationInputTokens}
                cache read   {usage.CacheReadInputTokens}
                input        {usage.InputTokens}
                """);

            conversation.Add(new AssistantMessageParam
            {
                Content = response.Content.Select(b => new ContentBlockParam(b.Json)).ToList(),
            });
            if (response.StopReason != StopReason.ToolUse) return;

            List<ContentBlockParam> results = [];
            foreach (var call in response.Content.Select(b => b.Value).OfType<ToolUseBlock>())
            {
                var service = call.Input["serviceName"].GetString()!;
                var memo = await LogInvestigator.RunAsync(client, service, Prompts.RawLogs(service));
                results.Add(new ToolResultBlockParam { ToolUseID = call.ID, Content = memo });
            }
            conversation.Add(new UserMessageParam { Content = results });
            request = request with { Messages = conversation };
        }
    }
}
