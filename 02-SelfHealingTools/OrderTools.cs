using System.Text.Json;
using System.Text.RegularExpressions;
using Anthropic.Models.Messages;

public sealed record ToolOutcome(bool IsError, string Content);

public sealed record Order(string OrderId, string Email, string Status, decimal Total);

public static partial class OrderTools
{
    public static readonly List<Order> Orders =
    [
        new("ORD-4821", "alex@example.com", "DELIVERED", 79.90m),
        new("ORD-4812", "sam@example.com", "DELIVERED", 249.00m),
    ];

    // Flip to true to simulate a downstream outage for the circuit breaker demo.
    public static bool SearchIsDown { get; set; }

    [GeneratedRegex(@"^ORD-\d{4}$")]
    private static partial Regex OrderId();

    // ---------- Part A: the fragile way ----------

    public static List<ToolUnion> FragileTools =>
    [
        new Tool
        {
            Name = "refund",
            Description = "Refunds an order.",
            InputSchema = new InputSchema
            {
                Properties = new Dictionary<string, JsonElement>
                {
                    ["orderId"] = JsonSerializer.SerializeToElement(new { type = "string" }),
                    ["reason"] = JsonSerializer.SerializeToElement(new { type = "string" })
                }
            }
        }
    ];

    public static ToolOutcome FragileRefund(IReadOnlyDictionary<string, JsonElement> input)
    {
        // "#4821" or "4821" or a missing field: this throws and takes the whole run down.
        var orderNumber = int.Parse(input["orderId"].GetString()!.Replace("ORD-", ""));
        var order = Orders.Single(o => o.OrderId == $"ORD-{orderNumber}");
        return new(false, $"Refund approved for {order.OrderId}.");
    }

    // ---------- Part B: the self-healing way ----------

    public static List<ToolUnion> StrictTools =>
    [
        new Tool
        {
            Name = "search_orders",
            Description =
                "Finds a customer's orders from their email address. " +
                "Returns each order's exact ID (format ORD-XXXX), status and total. " +
                "Call this FIRST whenever you do not have an exact ORD-XXXX ID from a previous tool result. " +
                "Do not call it to look up an order by number; it only searches by email.",
            Strict = true,
            InputSchema = StrictSchema(
                new()
                {
                    ["email"] = new
                    {
                        type = "string",
                        description = "The customer's email address, e.g. alex@example.com."
                    }
                },
                required: ["email"])
        },
        new Tool
        {
            Name = "issue_refund",
            Description =
                "Issues a full refund for one delivered order that belongs to the customer. " +
                "The orderId must be an exact ID returned by search_orders. " +
                "DO NOT build an ID from what the customer typed, such as '#4821' or 'order 4821'. " +
                "Do not use this for partial refunds or cancellations; tell the customer a human will handle those.",
            Strict = true,
            InputSchema = StrictSchema(
                new()
                {
                    ["orderId"] = new
                    {
                        type = "string",
                        pattern = @"^ORD-\d{4}$",
                        description = "Exact order ID from search_orders, format ORD-XXXX."
                    },
                    ["email"] = new
                    {
                        type = "string",
                        description = "The email of the customer asking for the refund."
                    },
                    ["reason"] = new
                    {
                        type = "string",
                        @enum = new[] { "DAMAGED_ITEM", "LATE_DELIVERY", "DUPLICATE_CHARGE" },
                        description = "Refund reason code."
                    }
                },
                required: ["orderId", "email", "reason"])
        }
    ];

    // Strict tool use requires additionalProperties: false, which InputSchema has no property for.
    private static InputSchema StrictSchema(Dictionary<string, object> properties, string[] required) =>
        new(new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(properties),
            ["required"] = JsonSerializer.SerializeToElement(required),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false)
        });

    public static ToolOutcome Execute(string toolName, IReadOnlyDictionary<string, JsonElement> input)
    {
        try
        {
            return toolName switch
            {
                "search_orders" => SearchOrders(input),
                "issue_refund" => IssueRefund(input),
                _ => new(true, $"Unknown tool '{toolName}'. Available tools: search_orders, issue_refund.")
            };
        }
        catch (Exception ex)
        {
            // Never let one tool crash the loop. Log ex in real code; give the model a next step.
            return new(true, $"'{toolName}' failed unexpectedly ({ex.GetType().Name}). Do not retry with the same input; tell the customer a human will follow up.");
        }
    }

    private static ToolOutcome SearchOrders(IReadOnlyDictionary<string, JsonElement> input)
    {
        if (SearchIsDown)
            return new(true, "Order search is unavailable (timeout after 5 s). Retry once. If it fails again, stop and tell the customer a human will follow up.");

        var email = Text(input, "email");
        if (email is null || !email.Contains('@'))
            return new(true, $"'{email}' is not an email address. Ask the customer for the email on their account, then call search_orders again.");

        var found = Orders.Where(o => o.Email.Equals(email, StringComparison.OrdinalIgnoreCase))
                          .Select(o => new { orderId = o.OrderId, status = o.Status, total = o.Total });
        return new(false, JsonSerializer.Serialize(new { orders = found }));
    }

    private static ToolOutcome IssueRefund(IReadOnlyDictionary<string, JsonElement> input)
    {
        var orderId = Text(input, "orderId");
        var email = Text(input, "email");

        // Strict mode makes this unreachable from Claude, but the tool must not trust its caller.
        if (orderId is null || !OrderId().IsMatch(orderId))
            return new(true, $"Invalid orderId '{orderId}'. Expected format ORD-XXXX. Call search_orders with the customer's email to get the exact ID.");

        // A well-formed ID can still be the wrong order. Ownership is checked here, in code.
        var order = Orders.SingleOrDefault(o => o.OrderId == orderId);
        if (order is null || !order.Email.Equals(email, StringComparison.OrdinalIgnoreCase))
            return new(true, $"{orderId} is not an order of {email}. Do not guess another ID. Call search_orders with {email} and use an orderId from its result.");

        if (order.Status != "DELIVERED")
            return new(true, $"{orderId} is {order.Status}, not DELIVERED. Refunds need a delivered order; tell the customer a human will review it.");

        return new(false, $"Refund of {order.Total} EUR approved for {orderId} (reason: {Text(input, "reason")}).");
    }

    private static string? Text(IReadOnlyDictionary<string, JsonElement> input, string key) =>
        input.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
