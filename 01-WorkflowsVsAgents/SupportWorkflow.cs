using Anthropic;
using Anthropic.Models.Messages;

public sealed record SupportRequest(
    string TicketId,
    string CustomerTier,
    string Message,
    decimal RequestedCredit);

public static class SupportWorkflow
{
    // 1. DETERMINISTIC WORKFLOW: fixed steps + business guard in C#
    public static async Task<string> RunDeterministicWorkflowAsync(
        IAnthropicClient client,
        SupportRequest request,
        CancellationToken ct = default)
    {
        // Step 1: one narrow LLM call to classify the intent
        var classificationParams = new MessageCreateParams
        {
            Model = Model.ClaudeSonnet5_5,
            MaxTokens = 256,
            System = "Classify the request with exactly one label: BILLING_CREDIT, TECHNICAL_ISSUE or OTHER.",
            Messages = [new UserMessageParam(request.Message)]
        };

        var classificationResponse = await client.Messages.Create(classificationParams, ct);
        var category = classificationResponse.Content
            .Select(block => block.Value).OfType<TextBlock>()
            .FirstOrDefault()?.Text.Trim() ?? "OTHER";

        // Step 2: deterministic rule in code (never left to the prompt alone)
        const decimal autoApprovalLimit = 50m;
        bool requiresHumanApproval = category == "BILLING_CREDIT" && request.RequestedCredit > autoApprovalLimit;

        if (requiresHumanApproval)
        {
            return $"[HITL REQUIRED] {request.TicketId}: {request.RequestedCredit} EUR > {autoApprovalLimit} EUR. Escalated to an operator.";
        }

        // Step 3: write the reply for the validated category
        var replyParams = new MessageCreateParams
        {
            Model = Model.ClaudeSonnet5_5,
            MaxTokens = 512,
            System = "Write a concise, factual and polite reply.",
            Messages =
            [
                new UserMessageParam($"Validated category: {category}. Request: {request.Message}")
            ]
        };

        var replyResponse = await client.Messages.Create(replyParams, ct);
        return replyResponse.Content.Select(block => block.Value).OfType<TextBlock>().FirstOrDefault()?.Text ?? "No reply available.";
    }
}
