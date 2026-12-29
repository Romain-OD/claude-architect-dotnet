using System.Text.Json;
using Anthropic.Models.Messages;

static class GroundedAnswer
{
    public static MessageCreateParams BuildRequest(
        string question, IEnumerable<RunbookChunk> chunks)
    {
        List<ContentBlockParam> blocks = [];
        foreach (var chunk in chunks)
        {
            blocks.Add(new DocumentBlockParam
            {
                Source = new PlainTextSource(chunk.Content),
                Title = chunk.ChunkId,
                Context = JsonSerializer.Serialize(
                    new { chunk.Version, chunk.EffectiveDate }),
                Citations = new() { Enabled = true },
            });
        }
        blocks.Add(new TextBlockParam(question));

        return new()
        {
            Model = Model.ClaudeSonnet4_6,
            MaxTokens = 1024,
            System = """
                Answer only from the documents, one step per line.
                If they don't contain the answer, say so.
                """,
            Messages = [new UserMessageParam { Content = blocks }],
        };
    }

    public static string Render(Message response)
    {
        var textBlocks = response.Content
            .Select(b => b.Value).OfType<TextBlock>();
        var answer = "";
        List<string> footnotes = [];
        foreach (var block in textBlocks)
        {
            answer += block.Text;
            foreach (var cite in block.Citations ?? [])
            {
                var n = footnotes.Count + 1;
                answer += $" [{n}]";
                footnotes.Add($"[{n}] {cite.DocumentTitle}: " +
                    cite.CitedText);
            }
        }

        return footnotes.Count == 0
            ? $"UNSUPPORTED, no citations:\n{answer}"
            : $"{answer}\n\n{string.Join('\n', footnotes)}";
    }
}
