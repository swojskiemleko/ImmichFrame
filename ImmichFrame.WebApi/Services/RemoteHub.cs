using System.Collections.Concurrent;
using System.Text.Json;

namespace ImmichFrame.WebApi.Services;

/// <summary>
/// Relays commands from the phone remote to frames. Frames report their state every few
/// seconds and pick up queued commands in the same request, so it works for frames in any
/// home that can reach this server. Frame names are kept in a small JSON file.
/// </summary>
public class RemoteHub
{
    public static readonly string[] AllowedCommands = ["next", "previous", "pause", "play", "off", "on", "brightness"];

    private readonly ConcurrentDictionary<string, FrameState> _frames = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<RemoteCommand>> _queues = new();
    private readonly ConcurrentDictionary<string, string> _names;
    private readonly string _namesPath;
    private readonly ILogger<RemoteHub> _logger;
    private readonly object _saveLock = new();

    public RemoteHub(ILogger<RemoteHub> logger)
    {
        _logger = logger;
        var dir = Environment.GetEnvironmentVariable("IMMICHFRAME_DATA_PATH") ?? Path.Combine(Path.GetTempPath(), "immichframe");
        Directory.CreateDirectory(dir);
        _namesPath = Path.Combine(dir, "frame-names.json");
        _names = LoadNames();
    }

    public IReadOnlyList<RemoteCommand> Report(string clientId, FrameReport report)
    {
        var state = _frames.GetOrAdd(clientId, _ => new FrameState());
        state.LastSeen = DateTimeOffset.UtcNow;
        state.AssetId = report.AssetId;
        state.Paused = report.Paused;
        state.ScreenOff = report.ScreenOff;

        var pending = new List<RemoteCommand>();
        if (_queues.TryGetValue(clientId, out var queue))
        {
            while (queue.TryDequeue(out var cmd)) pending.Add(cmd);
        }
        return pending;
    }

    public bool Enqueue(string clientId, string action, double? value)
    {
        if (!AllowedCommands.Contains(action)) return false;
        _queues.GetOrAdd(clientId, _ => new ConcurrentQueue<RemoteCommand>())
            .Enqueue(new RemoteCommand(action, value));
        return true;
    }

    public IEnumerable<FrameInfo> Frames()
    {
        var now = DateTimeOffset.UtcNow;
        return _frames.Select(kv => new FrameInfo(
                kv.Key,
                _names.TryGetValue(kv.Key, out var name) ? name : null,
                (now - kv.Value.LastSeen).TotalSeconds < 30,
                (long)(now - kv.Value.LastSeen).TotalSeconds,
                kv.Value.AssetId,
                kv.Value.Paused,
                kv.Value.ScreenOff))
            .OrderBy(f => f.Name ?? f.Id);
    }

    public void Rename(string clientId, string name)
    {
        var clean = name.Trim();
        if (clean.Length == 0) _names.TryRemove(clientId, out _);
        else _names[clientId] = clean.Length > 60 ? clean[..60] : clean;
        SaveNames();
    }

    private ConcurrentDictionary<string, string> LoadNames()
    {
        try
        {
            if (File.Exists(_namesPath))
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_namesPath));
                if (data != null) return new ConcurrentDictionary<string, string>(data);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read frame names");
        }
        return new ConcurrentDictionary<string, string>();
    }

    private void SaveNames()
    {
        lock (_saveLock)
        {
            try
            {
                File.WriteAllText(_namesPath, JsonSerializer.Serialize(_names));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not save frame names");
            }
        }
    }

    private class FrameState
    {
        public DateTimeOffset LastSeen { get; set; }
        public Guid? AssetId { get; set; }
        public bool Paused { get; set; }
        public bool ScreenOff { get; set; }
    }
}

public record RemoteCommand(string Action, double? Value);

public record FrameReport(Guid? AssetId, bool Paused, bool ScreenOff);

public record FrameInfo(string Id, string? Name, bool Online, long SecondsAgo, Guid? AssetId, bool Paused, bool ScreenOff);
