static class Prompts
{
    public const string Role = "You are a senior site reliability engineer. Use tools to investigate incidents.";

    // Long enough to pass the 1,024-token minimum of Claude Sonnet 4.6.
    public static readonly string Runbook = string.Join("\n", Enumerable.Repeat(
        "RUNBOOK RULE: Always check downstream payment gateway timeouts before restarting worker pods. " +
        "Escalate P1 database deadlocks to the DBA on-call rotation with correlation IDs.", 120));

    public static string RawLogs(string service) => string.Join("\n", Enumerable.Range(1, 300).Select(i => i == 247
        ? $"2026-12-04T22:10:04Z ERROR [{service}] SqlException: deadlock victim on dbo.LedgerEntries (corr-991)"
        : $"2026-12-04T22:09:{i % 60:D2}Z INFO [{service}] Healthcheck OK latency=12ms"));
}
