using System.Text.Json;
using Anthropic;

// dotnet run -- selfcheck   : tool handlers and circuit breaker, no API key needed
// dotnet run -- fragile     : Part A, vague tool + throwing handler
// dotnet run -- heal        : Part B, "#4821" recovers through search_orders
// dotnet run -- typo        : Part B, wrong-but-valid ID caught by the ownership check
// dotnet run -- outage      : Part B, search is down, breaker trips on strike three
var mode = args.FirstOrDefault() ?? "selfcheck";

if (mode == "selfcheck")
{
    SelfCheck.Run();
    return;
}

AnthropicClient client = new();
const string refund = "Hi, I'm alex@example.com. Please refund order #4821, the package arrived damaged.";

string answer = mode switch
{
    "fragile" => await SupportAgent.RunAsync(client, refund, OrderTools.FragileTools,
                     (_, input) => OrderTools.FragileRefund(input)),
    "heal" => await SupportAgent.RunAsync(client, refund, OrderTools.StrictTools, OrderTools.Execute),
    "typo" => await SupportAgent.RunAsync(client,
                  "Hi, I'm alex@example.com. Refund order ORD-4812 please, it arrived damaged.",
                  OrderTools.StrictTools, OrderTools.Execute),
    "outage" => await RunOutage(client),
    _ => $"Unknown mode '{mode}'. Use selfcheck, fragile, heal, typo or outage."
};
Console.WriteLine(answer);

static async Task<string> RunOutage(AnthropicClient client)
{
    OrderTools.SearchIsDown = true;
    return await SupportAgent.RunAsync(client, refund, OrderTools.StrictTools, OrderTools.Execute);
}

static class SelfCheck
{
    public static void Run()
    {
        Check("search by email", Call("search_orders", new { email = "alex@example.com" }), false, "ORD-4821");
        Check("bad id format", Call("issue_refund", new { orderId = "#4821", email = "alex@example.com", reason = "DAMAGED_ITEM" }), true, "Call search_orders");
        Check("valid id, wrong owner", Call("issue_refund", new { orderId = "ORD-4812", email = "alex@example.com", reason = "DAMAGED_ITEM" }), true, "is not an order of");
        Check("refund", Call("issue_refund", new { orderId = "ORD-4821", email = "alex@example.com", reason = "DAMAGED_ITEM" }), false, "approved");
        Check("unknown tool", Call("delete_order", new { }), true, "Available tools");

        Check("strict schema sent", new(false, JsonSerializer.Serialize(OrderTools.StrictTools)), false, "\"additionalProperties\":false");

        OrderTools.SearchIsDown = true;
        var breaker = new ToolCircuitBreaker(3);
        var strikes = 0;
        while (!breaker.IsTripped("search_orders") && Call("search_orders", new { email = "alex@example.com" }).IsError)
            strikes = breaker.RecordFailure("search_orders");
        OrderTools.SearchIsDown = false;
        Check("breaker trips on strike three", new(false, $"{strikes}"), false, "3");

        try
        {
            OrderTools.FragileRefund(Input(new { orderId = "#4821" }));
            Console.WriteLine("FAIL fragile handler did not throw");
        }
        catch (FormatException)
        {
            Console.WriteLine("ok   fragile handler throws FormatException on '#4821'");
        }
    }

    private static ToolOutcome Call(string tool, object input) => OrderTools.Execute(tool, Input(input));

    private static Dictionary<string, JsonElement> Input(object input) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(input))!;

    private static void Check(string name, ToolOutcome outcome, bool isError, string contains)
    {
        var pass = outcome.IsError == isError && outcome.Content.Contains(contains);
        Console.WriteLine($"{(pass ? "ok  " : "FAIL")} {name}: {(outcome.IsError ? "is_error " : "")}{outcome.Content}");
        if (!pass) Environment.ExitCode = 1;
    }
}
