using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

public static class SupportAgent
{
    private const string SystemPrompt =
        "You are a support operations agent for an online shop. " +
        "If a tool returns an error, read it and follow its instructions.";

    public static async Task<string> RunAsync(
        IAnthropicClient client,
        string userRequest,
        List<ToolUnion> tools,
        Func<string, IReadOnlyDictionary<string, JsonElement>, ToolOutcome> execute,
        int maxTurns = 8,
        CancellationToken ct = default)
    {
        var breaker = new ToolCircuitBreaker(maxConsecutiveFailures: 3);
        var messages = new List<MessageParam> { new UserMessageParam(userRequest) };

        for (int turn = 0; turn < maxTurns; turn++)
        {
            var response = await client.Messages.Create(new MessageCreateParams
            {
                Model = Model.ClaudeSonnet5_5,
                MaxTokens = 1024,
                System = SystemPrompt,
                Tools = tools,
                Messages = messages
            }, ct);

            messages.Add(new AssistantMessageParam(response.Content.Select(b => new ContentBlockParam(b.Json)).ToList()));

            if (response.StopReason != StopReason.ToolUse)
                return response.Content.Select(b => b.Value).OfType<TextBlock>().FirstOrDefault()?.Text ?? "Done.";

            var results = new List<ContentBlockParam>();
            foreach (var call in response.Content.Select(b => b.Value).OfType<ToolUseBlock>())
            {
                if (breaker.IsTripped(call.Name))
                    return $"[ESCALATED TO HUMAN] '{call.Name}' is failing repeatedly. Ticket handed over with the conversation.";

                var outcome = execute(call.Name, call.Input);
                Console.WriteLine($"  {call.Name}({JsonSerializer.Serialize(call.Input)}) -> {(outcome.IsError ? "ERROR " : "")}{outcome.Content}");

                if (outcome.IsError)
                {
                    var strikes = breaker.RecordFailure(call.Name);
                    if (breaker.IsTripped(call.Name))
                        return $"[ESCALATED TO HUMAN] '{call.Name}' failed {strikes} times in a row. Last error: {outcome.Content}";
                }
                else
                {
                    breaker.RecordSuccess(call.Name);
                }

                results.Add(new ToolResultBlockParam
                {
                    ToolUseID = call.ID,
                    IsError = outcome.IsError,
                    Content = outcome.Content
                });
            }

            messages.Add(new UserMessageParam(results));
        }

        return $"[STOPPED] {maxTurns} turns without a final answer.";
    }
}
