// Three strikes per tool. Counts consecutive failures; any success resets.
public sealed class ToolCircuitBreaker(int maxConsecutiveFailures = 3)
{
    private readonly Dictionary<string, int> _failures = new(StringComparer.OrdinalIgnoreCase);

    public bool IsTripped(string toolName) =>
        _failures.GetValueOrDefault(toolName) >= maxConsecutiveFailures;

    public void RecordSuccess(string toolName) => _failures[toolName] = 0;

    public int RecordFailure(string toolName) =>
        _failures[toolName] = _failures.GetValueOrDefault(toolName) + 1;
}
