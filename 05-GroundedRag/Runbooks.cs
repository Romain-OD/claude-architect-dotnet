static class Runbooks
{
    public static readonly RunbookChunk[] Chunks =
    [
        new("RB-PAY-001-V1",
            "Payment Gateway Failover", "Manual Traffic Shift",
            "1.0", "deprecated", new(2024, 3, 15),
            "Run legacy-failover.sh --force-primary."),

        new("RB-PAY-001-V2",
            "Payment Gateway Failover", "Automated Drain",
            "2.1", "active", new(2026, 9, 10),
            "Check that /healthz returns 200. " +
            "Drain connections with a 30-second grace period. " +
            "Promote the secondary cluster."),

        new("RB-MQ-004-V1",
            "Message Queue Backlog", "Consumer Lag",
            "1.2", "active", new(2026, 8, 22),
            "Check consumer lag before you scale the pods."),
    ];
}
