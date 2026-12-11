using System.Text.Json;

namespace Suwageval.Contracts.Checks;

public sealed record CheckDuring
{
    public required string Event { get; init; }

    public JsonElement? Data { get; init; }
}
