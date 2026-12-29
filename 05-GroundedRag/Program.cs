// dotnet run -- failover
// dotnet run -- missing [--force-model]
// dotnet run -- check
// Without ANTHROPIC_API_KEY it stops before the call
// and names the documents Claude would get.
using Anthropic;

if (args is ["check"])
{
    Check.Run();
    return;
}

var force = args.Contains("--force-model");
var question = args.Contains("missing")
    ? "What's the pod eviction timeout for redis cache?"
    : "How do we fail over the payment gateway?";

Console.WriteLine($"\n{question}\n");
var today = DateOnly.FromDateTime(DateTime.Today);
var hits = Retriever.Search(question, today);
foreach (var chunk in Runbooks.Chunks)
{
    var hit = hits.Find(h => h.Chunk == chunk);
    var result = hit is null
        ? "dropped by the filter"
        : $"score {hit.Score:0.00}";
    Console.WriteLine($"{chunk.ChunkId,-13}  {chunk.Version} " +
        $"{chunk.Status,-10}  {result}");
}
Console.WriteLine();

var bestScore = hits.FirstOrDefault()?.Score ?? 0;
if (bestScore < Retriever.Threshold && !force)
{
    Console.WriteLine($"{bestScore:0.00} is under " +
        $"{Retriever.Threshold:0.00}: don't ask Claude.");
    Console.WriteLine("Not found in the active runbooks.");
    return;
}

var sources = hits
    .Where(h => force || h.Score >= Retriever.Threshold)
    .Select(h => h.Chunk).ToList();
var request = GroundedAnswer.BuildRequest(question, sources);

if (Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is null)
{
    Console.WriteLine("Dry run, no API call. Claude would get:");
    sources.ForEach(c => Console.WriteLine(c.ChunkId));
    return;
}

using AnthropicClient client = new();
var response = await client.Messages.Create(request);
Console.WriteLine(GroundedAnswer.Render(response));
