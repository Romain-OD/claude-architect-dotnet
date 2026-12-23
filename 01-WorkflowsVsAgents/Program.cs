using Anthropic;

AnthropicClient client = new();

var ticket = new SupportRequest(
    TicketId: "T-1042",
    CustomerTier: "Pro",
    Message: "I was charged twice this month. Please refund 120 EUR.",
    RequestedCredit: 120m);

Console.WriteLine(await SupportWorkflow.RunDeterministicWorkflowAsync(client, ticket));

Console.WriteLine(await IncidentAgent.RunAgentLoopAsync(client, "Why are payments slow right now?"));
