sealed record Hit(RunbookChunk Chunk, double Score);

static class Retriever
{
    public const double Threshold = 0.5;

    public static List<Hit> Search(string question, DateOnly today) =>
    [
        .. Runbooks.Chunks
            .Where(c => c.Status == "active")
            .Where(c => c.EffectiveDate <= today)
            .Where(c => !IsSuperseded(c, today))
            .Select(c => new Hit(c, Rerank(question, c)))
            .OrderByDescending(hit => hit.Score),
    ];

    static bool IsSuperseded(RunbookChunk chunk, DateOnly today) =>
        Runbooks.Chunks.Any(newer =>
            newer.DocumentTitle == chunk.DocumentTitle &&
            newer.Status == "active" &&
            newer.EffectiveDate <= today &&
            newer.EffectiveDate > chunk.EffectiveDate);

    // Stand-in for a reranker model: the share of the question's words
    // that start a word of the chunk. Swap in a real one, then set
    // Threshold from the scores it gives on your own questions.
    static double Rerank(string question, RunbookChunk chunk)
    {
        var words = Words($"{chunk.DocumentTitle} {chunk.Section} {chunk.Content}");
        return Words(question).Average(q => words.Any(w => w.StartsWith(q)) ? 1.0 : 0);
    }

    static string[] Words(string text) =>
        [.. text.ToLowerInvariant().Split([' ', '?', '.', '-', '/']).Where(w => w.Length > 2)];
}
