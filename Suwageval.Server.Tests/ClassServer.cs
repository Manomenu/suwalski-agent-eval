using Microsoft.AspNetCore.Mvc.Testing;
using Suwageval.Server.Tests.Evaluation.Runs;

namespace Suwageval.Server.Tests;

public sealed class ClassServer : IAsyncDisposable
{
    public ClassServer()
    {
        App = RunTestApp.Create(TestDatabase.Clock);
    }

    internal WebApplicationFactory<Program> App { get; }

    public ValueTask DisposeAsync() => App.DisposeAsync();
}
