// dotnet run
// Without ANTHROPIC_API_KEY it builds both requests and hashes the part above the cache marker, nothing is sent.
// It exits with 1 when turn 2 can't read what turn 1 wrote: move the clock line to the top of systemBlocks to see that.
using System.Security.Cryptography;
using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

string[] questions = ["Why is payments-api timing out?", "What should on-call do first?"];
List<MessageParam> conversation = [];

if (Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is not null)
{
    using AnthropicClient client = new();
    foreach (var (i, question) in questions.Index())
        await Orchestrator.AskAsync(client, conversation, i + 1, question);
    return 0;
}

Console.WriteLine("Dry run, no API call. Hash of tools + system prompt:\n");
HashSet<string> written = [];
var hit = false;
foreach (var (i, question) in questions.Index())
{
    var request = Orchestrator.BuildRequest(conversation, question);
    var prefix = JsonSerializer.SerializeToUtf8Bytes(new { request.Tools, request.System });
    var hash = Convert.ToHexString(SHA256.HashData(prefix))[..8];
    hit = !written.Add(hash);
    Console.WriteLine($"[Turn {i + 1}] {hash}  {(hit ? "same prefix: cache read" : "new prefix: cache write")}");
}
return hit ? 0 : 1;
