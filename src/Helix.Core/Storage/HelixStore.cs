using System.Text.Json;
using Helix.Core.Models;

namespace Helix.Core.Storage;

public sealed class HelixStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _statePath;
    private readonly Func<byte[], byte[]>? _protect;
    private readonly Func<byte[], byte[]>? _unprotect;

    public HelixStore(
        string statePath,
        Func<byte[], byte[]>? protect = null,
        Func<byte[], byte[]>? unprotect = null)
    {
        _statePath = statePath;
        _protect = protect;
        _unprotect = unprotect;
    }

    public string StatePath => _statePath;

    public bool Exists => File.Exists(_statePath);

    public HelixState LoadOrCreate()
    {
        if (!File.Exists(_statePath))
            return new HelixState();

        try
        {
            byte[] raw = File.ReadAllBytes(_statePath);
            byte[] jsonBytes = raw;

            // Detect DPAPI envelope prefix "HLX1"
            if (raw.Length > 4 && raw[0] == (byte)'H' && raw[1] == (byte)'L' && raw[2] == (byte)'X' && raw[3] == (byte)'1')
            {
                if (_unprotect is null) return new HelixState();
                jsonBytes = _unprotect(raw[4..]);
            }

            var state = JsonSerializer.Deserialize<HelixState>(jsonBytes, JsonOptions);
            return state ?? new HelixState();
        }
        catch
        {
            return new HelixState();
        }
    }

    public void Save(HelixState state)
    {
        string? dir = Path.GetDirectoryName(_statePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        state.Version = "0.15.0";
        byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
        byte[] output;
        if (_protect is not null)
        {
            byte[] encrypted = _protect(jsonBytes);
            output = new byte[4 + encrypted.Length];
            output[0] = (byte)'H'; output[1] = (byte)'L'; output[2] = (byte)'X'; output[3] = (byte)'1';
            Buffer.BlockCopy(encrypted, 0, output, 4, encrypted.Length);
        }
        else
        {
            output = jsonBytes;
        }

        string tempPath = _statePath + ".tmp";
        File.WriteAllBytes(tempPath, output);
        if (File.Exists(_statePath)) File.Delete(_statePath);
        File.Move(tempPath, _statePath);
    }
}
