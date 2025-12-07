using System.Collections.Concurrent;

namespace Fab.Diagnostics;

public record TraceEntry(DateTimeOffset Timestamp, string Category, string Message);

public interface ITraceRecorder
{
    Task RecordAsync(string category, string message, CancellationToken cancellationToken = default);
}

public sealed class ConsoleTraceRecorder : ITraceRecorder
{
    public Task RecordAsync(string category, string message, CancellationToken cancellationToken = default)
    {
        var line = $"[{DateTimeOffset.UtcNow:O}] [{category}] {message}";
        Console.WriteLine(line);
        return Task.CompletedTask;
    }
}

public sealed class InMemoryTraceRecorder : ITraceRecorder
{
    private readonly ConcurrentQueue<TraceEntry> _entries = new();

    public IReadOnlyCollection<TraceEntry> Entries => _entries;

    public Task RecordAsync(string category, string message, CancellationToken cancellationToken = default)
    {
        _entries.Enqueue(new TraceEntry(DateTimeOffset.UtcNow, category, message));
        return Task.CompletedTask;
    }
}
