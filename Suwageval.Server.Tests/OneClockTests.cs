using System.Text.RegularExpressions;

namespace Suwageval.Server.Tests;

public sealed partial class OneClockTests
{
    [GeneratedRegex(
        @"\b(now\(\)|current_timestamp|clock_timestamp|statement_timestamp|transaction_timestamp|localtimestamp)|DateTime(Offset)?\.(Utc)?Now\b",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex OtherClock();

    private static string ServerSources()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var server = Path.Combine(folder.FullName, "Suwageval.Server");
            if (Directory.Exists(server))
            {
                return server;
            }
        }
        throw new DirectoryNotFoundException("Suwageval.Server was not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void The_server_reads_the_time_only_from_the_injected_clock()
    {
        var root = ServerSources();
        var separator = Path.DirectorySeparatorChar;
        var offending = Directory
            .EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{separator}bin{separator}") && !file.Contains($"{separator}obj{separator}"))
            .SelectMany(file =>
                File.ReadLines(file)
                    .Select((line, index) => (line, number: index + 1))
                    .Where(entry => OtherClock().IsMatch(entry.line))
                    .Select(entry => $"{Path.GetRelativePath(root, file)}:{entry.number}: {entry.line.Trim()}")
            )
            .ToList();

        Assert.True(
            offending.Count == 0,
            "Read the time from the injected TimeProvider and pass it as a parameter, never from the database's or the machine's clock:\n"
                + string.Join('\n', offending)
        );
    }
}
