// One step of a runbook, with the label it carries.
sealed record RunbookChunk(
    string ChunkId,
    string DocumentTitle,
    string Section,
    string Version,
    string Status, // "active" or "deprecated"
    DateOnly EffectiveDate,
    string Content);
