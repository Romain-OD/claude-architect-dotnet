# claude-architect-dotnet

C# code for Claude Architect .NET, the [Dev Skills Unlock](https://www.youtube.com/@DevSkillsUnlock) series on building Claude agents. One folder per episode:

| Episode | Folder | What it shows |
|---|---|---|
| 1. [Your .NET AI Agent Should Be a Workflow](https://youtu.be/IXwxhMNvrcE) | `01-WorkflowsVsAgents/` | a support workflow with a 50 EUR refund limit written in C#, and an agent loop that stops after 5 iterations |
| 2. [Why Your AI Tools Fail](https://youtu.be/hHe510xZNII) | `02-SelfHealingTools/` | strict tool schemas, errors that tell Claude what to do next, an ownership check in code, and a circuit breaker that hands over to a human after 3 failures in a row |
| 3. [Stop Prompt Injection in .NET MCP Servers](https://youtu.be/_Pqo-2Zk_Cg) | `03-SecureMcpServers/` | a read-only MCP server, tool output wrapped as untrusted data, and an approval callback that runs before anything is posted |
| 4. [Fix Claude Prompt Caching & Context Isolation](https://youtu.be/JUk1OPZG2xo) | `04-PromptCaching/` | a cached prompt prefix with the clock kept out of it, and a second Claude call that reads 300 lines of logs and returns a short memo |
| 5. [Grounded RAG with Claude in .NET](https://youtu.be/fmOqHnypgjU) | `05-GroundedRag/` | runbook chunks labelled with version and status, a filter that drops deprecated ones, a score threshold that answers "not found" without calling Claude, and citations that turn into footnotes |

Requires the .NET 10 SDK. Episode 1 calls the Claude API and needs `ANTHROPIC_API_KEY`. The others run without a key, and episodes 2, 4 and 5 can also call Claude if you set one.

## 1. Workflows vs agents

```powershell
dotnet run --project 01-WorkflowsVsAgents
```

The workflow asks Claude to label a ticket, then escalates its 120 EUR refund because that is over the limit. The agent loop looks into "Why are payments slow right now?" with one tool, `get_service_status`.

## 2. Self-healing tools

```powershell
dotnet run --project 02-SelfHealingTools              # checks the tools and the circuit breaker, no API key
dotnet run --project 02-SelfHealingTools -- fragile   # vague tool: if Claude sends "#4821", int.Parse crashes the run
dotnet run --project 02-SelfHealingTools -- heal      # same request, strict tools
dotnet run --project 02-SelfHealingTools -- typo      # valid order ID, wrong customer
dotnet run --project 02-SelfHealingTools -- outage    # order search is down
```

The last four call Claude. Its answers vary, so a run can take a different path from the video.

## 3. Secure MCP servers

```powershell
cd 03-SecureMcpServers
dotnet build server
dotnet run --project host
```

The host starts the server listed in `.mcp.json`, reads a feed item that contains an injected instruction, and checks the wrapping and the approval step. It never calls Claude.

## 4. Prompt caching

```powershell
dotnet run --project 04-PromptCaching
```

Without a key, this is a dry run: it builds the requests for two turns, hashes the tools and system prompt of each, and exits with 0 if they match. With a key, it sends them and prints the cache write, cache read and input tokens.

To break the cache, move the `clock` block from `userBlocks` to the top of `systemBlocks` in `Orchestrator.cs`. The hashes no longer match and the run exits with 1.

## 5. Grounded RAG

```powershell
dotnet run --project 05-GroundedRag                            # "How do we fail over the payment gateway?"
dotnet run --project 05-GroundedRag -- missing                 # a question the runbooks don't answer
dotnet run --project 05-GroundedRag -- missing --force-model   # sends it anyway, under the threshold
dotnet run --project 05-GroundedRag -- check                   # checks the citation rendering, no API key
```

Each run prints the score of every chunk. The deprecated v1.0 payment runbook is dropped by the filter before scoring. Without a key, a run stops before the call and lists the documents Claude would get. With a key, Claude answers from those documents with citations enabled, and an answer with no citation is printed as unsupported.

## License

MIT. This project is not affiliated with or endorsed by Anthropic.
