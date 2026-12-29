using System.Text.Json;
using Anthropic.Models.Messages;

// dotnet run -- check: the video's rules, without calling the API.
static class Check
{
    public static void Run()
    {
        DateOnly dayBefore = new(2026, 9, 9), today = new(2026, 12, 15);
        const string failover = "How do we fail over the payment gateway?";

        Expect("the deprecated runbook is filtered out, version 2 ranks first",
            Ids(failover, today) is ["RB-PAY-001-V2", "RB-MQ-004-V1"]);
        Expect("version 2 isn't true before its effective date",
            Ids(failover, dayBefore) is ["RB-MQ-004-V1"]);
        Expect("a cited sentence becomes a footnote",
            Render("""{"type":"text","text":"Promote it.","citations":[{"type":"char_location","cited_text":"Promote the secondary cluster.","document_index":0,"document_title":"RB-PAY-001-V2","start_char_index":82,"end_char_index":112}]}""")
                == "Promote it. [1]\n\n[1] RB-PAY-001-V2: Promote the secondary cluster.");
        Expect("no citation means unsupported",
            Render("""{"type":"text","text":"Not in the documents."}""").StartsWith("UNSUPPORTED"));
        Console.WriteLine("All rules hold.");
    }

    static string[] Ids(string question, DateOnly day) =>
        [.. Retriever.Search(question, day).Select(hit => hit.Chunk.ChunkId)];

    static string Render(string block) => GroundedAnswer.Render(
        JsonSerializer.Deserialize<Message>($$"""{"content":[{{block}}]}""")!);

    static void Expect(string rule, bool holds)
    {
        if (!holds) throw new InvalidOperationException($"Broken rule: {rule}");
    }
}
