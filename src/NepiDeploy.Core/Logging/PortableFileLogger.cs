namespace NepiDeploy.Core.Logging;

public sealed class LogEntry
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public string Level { get; init; } = "INFO";
    public string Category { get; init; } = "App";
    public string Message { get; init; } = string.Empty;

    public override string ToString() => $"[{Timestamp:yyyy-MM-dd HH:mm:ss}] [{Level}] [{Category}] {Message}";
}

/// <summary>
/// Streams logs directly to portable Logs/ files while keeping only a bounded recent buffer in memory.
/// </summary>
public sealed class PortableFileLogger
{
    private readonly string _logsDirectory;
    private readonly object _sync = new();
    private readonly Queue<LogEntry> _recent = new();
    private const int MaxInMemoryEntries = 250;

    public event EventHandler<LogEntry>? EntryLogged;

    public PortableFileLogger(string logsDirectory)
    {
        _logsDirectory = logsDirectory;
        Directory.CreateDirectory(_logsDirectory);
    }

    public string CurrentLogFilePath => Path.Combine(_logsDirectory, $"nepideploy-{DateTime.Now:yyyy-MM-dd}.log");

    public void Info(string category, string message) => Write("INFO", category, message);
    public void Warn(string category, string message) => Write("WARN", category, message);
    public void Error(string category, string message, Exception? ex = null)
    {
        var full = ex == null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
        Write("ERROR", category, full);
    }

    public IReadOnlyList<LogEntry> GetRecentEntries()
    {
        lock (_sync)
        {
            return _recent.ToArray();
        }
    }

    public string ExportLogsArchive(string destinationFilePath)
    {
        lock (_sync)
        {
            using var writer = new StreamWriter(destinationFilePath, false);
            writer.WriteLine($"Nepi Deploy Log Export — {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            writer.WriteLine(new string('=', 72));
            if (Directory.Exists(_logsDirectory))
            {
                foreach (var file in Directory.EnumerateFiles(_logsDirectory, "*.log").OrderBy(f => f))
                {
                    writer.WriteLine($"\n--- {Path.GetFileName(file)} ---");
                    writer.WriteLine(File.ReadAllText(file));
                }
            }
            return destinationFilePath;
        }
    }

    private void Write(string level, string category, string message)
    {
        var entry = new LogEntry
        {
            Timestamp = DateTimeOffset.Now,
            Level = level,
            Category = category,
            Message = message
        };

        lock (_sync)
        {
            _recent.Enqueue(entry);
            while (_recent.Count > MaxInMemoryEntries)
                _recent.Dequeue();

            try
            {
                Directory.CreateDirectory(_logsDirectory);
                File.AppendAllText(CurrentLogFilePath, entry + Environment.NewLine);
            }
            catch
            {
                // Do not crash UI if removable drive is temporarily detached
            }
        }

        EntryLogged?.Invoke(this, entry);
    }
}
