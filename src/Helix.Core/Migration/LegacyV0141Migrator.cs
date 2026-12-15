using System.Buffers.Binary;
using System.Text;
using Helix.Core.Link;
using Helix.Core.Models;

namespace Helix.Core.Migration;

/// <summary>
/// Byte-accurate migrator from Helix Strand v0.9 - v0.14.1 binary database (HelixStrand.v09),
/// INI preferences (HelixStrand.v09.ini / HelixIsland.ini), and Windows Credential Manager records.
/// Dissolves legacy "Workspaces" cleanly into Link (global resources), Strand (continuous memory &amp; notes),
/// and Reach (dynamic scene prep rules) without losing any user data.
/// </summary>
public static class LegacyV0141Migrator
{
    public const uint MagicV06 = 0x36014c48;
    public const uint MagicV08 = 0x38014c48;

    private const int ProfileBytes = 4292;  // title[48] + role[48] + instructions[2048] + int keep
    private const int ResourceBytes = 2636; // title[80] + path[512] + ability[192] + int launch + int share + Layout(1060)

    public sealed class ParsedLegacyDatabase
    {
        public string Endpoint { get; set; } = "";
        public string Model { get; set; } = "";
        public int ActiveIndex { get; set; }
        public List<LegacySpace> Spaces { get; set; } = new();
    }

    public sealed class LegacySpace
    {
        public string Title { get; set; } = "";
        public string Role { get; set; } = "";
        public string Instructions { get; set; } = "";
        public bool KeepHistory { get; set; }
        public uint Ligase { get; set; }
        public List<LegacyResource> Resources { get; set; } = new();
        public List<string> Messages { get; set; } = new();
    }

    public sealed class LegacyResource
    {
        public string Title { get; set; } = "";
        public string Path { get; set; } = "";
        public string Ability { get; set; } = "";
        public bool Launch { get; set; }
        public bool Share { get; set; }
    }

    public sealed class LegacyIniSettings
    {
        public int? Glass { get; set; }
        public int? Tint { get; set; }
        public int? Size { get; set; }
        public int? Speed { get; set; }
        public int? AnchorX { get; set; }
        public int? AnchorY { get; set; }
        public bool? PulseEnabled { get; set; }
        public bool? WindowTitleEnabled { get; set; }
        public bool? FocusProtection { get; set; }
        public int? DisabledOfferMask { get; set; }
        public int[]? OfferWeights { get; set; }
    }

    public static ParsedLegacyDatabase? ParseDecryptedV09Database(ReadOnlySpan<byte> data)
    {
        int pos = 0;
        if (data.Length < 12 + 1024 + 256) return null;

        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(pos, 4)); pos += 4;
        if (magic != MagicV06 && magic != MagicV08) return null;

        int num = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(pos, 4)); pos += 4;
        int idx = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(pos, 4)); pos += 4;
        if (num < 1 || num > 128 || idx < 0 || idx >= num) return null;

        string endpoint = ReadUtf16Z(data.Slice(pos, 1024)); pos += 1024;
        string model = ReadUtf16Z(data.Slice(pos, 256)); pos += 256;

        var db = new ParsedLegacyDatabase
        {
            Endpoint = endpoint,
            Model = model,
            ActiveIndex = idx
        };

        for (int i = 0; i < num; i++)
        {
            if (pos + ProfileBytes > data.Length) return null;
            var prof = data.Slice(pos, ProfileBytes); pos += ProfileBytes;

            var space = new LegacySpace
            {
                Title = ReadUtf16Z(prof.Slice(0, 96)),
                Role = ReadUtf16Z(prof.Slice(96, 96)),
                Instructions = ReadUtf16Z(prof.Slice(192, 4096)),
                KeepHistory = BinaryPrimitives.ReadInt32LittleEndian(prof.Slice(4288, 4)) != 0
            };

            if (magic == MagicV08)
            {
                if (pos + 4 > data.Length) return null;
                space.Ligase = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(pos, 4)) & 15u;
                pos += 4;
            }

            if (pos + 4 > data.Length) return null;
            int resourceCount = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(pos, 4)); pos += 4;
            if (resourceCount < 0 || resourceCount > 2048) return null;

            for (int j = 0; j < resourceCount; j++)
            {
                if (pos + ResourceBytes > data.Length) return null;
                var rb = data.Slice(pos, ResourceBytes); pos += ResourceBytes;
                space.Resources.Add(new LegacyResource
                {
                    Title = ReadUtf16Z(rb.Slice(0, 160)),
                    Path = ReadUtf16Z(rb.Slice(160, 1024)),
                    Ability = ReadUtf16Z(rb.Slice(1184, 384)),
                    Launch = BinaryPrimitives.ReadInt32LittleEndian(rb.Slice(1568, 4)) != 0,
                    Share = BinaryPrimitives.ReadInt32LittleEndian(rb.Slice(1572, 4)) != 0
                });
            }

            if (pos + 4 > data.Length) return null;
            int msgCount = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(pos, 4)); pos += 4;
            if (msgCount < 0 || msgCount > 8 || msgCount % 2 != 0) return null;

            for (int j = 0; j < msgCount; j++)
            {
                if (pos + 4 > data.Length) return null;
                int charLen = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(pos, 4)); pos += 4;
                if (charLen < 0 || charLen >= 32768 || pos + charLen * 2 > data.Length) return null;
                space.Messages.Add(Encoding.Unicode.GetString(data.Slice(pos, charLen * 2).ToArray()));
                pos += charLen * 2;
            }

            db.Spaces.Add(space);
        }

        if (pos != data.Length) return null;
        return db;
    }

    /// <summary>
    /// Decodes Win32 WritePrivateProfileStructW hex format (payload bytes as uppercase hex + 1-byte sum checksum).
    /// </summary>
    public static byte[]? DecodePrivateProfileStruct(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        hex = hex.Trim();
        if (hex.Length < 4 || hex.Length % 2 != 0) return null;
        int totalBytes = hex.Length / 2;
        byte[] raw = new byte[totalBytes];
        for (int i = 0; i < totalBytes; i++)
        {
            if (!byte.TryParse(hex.Substring(i * 2, 2), System.Globalization.NumberStyles.HexNumber, null, out raw[i]))
                return null;
        }
        int payloadLen = totalBytes - 1;
        byte sum = 0;
        for (int i = 0; i < payloadLen; i++) sum = unchecked((byte)(sum + raw[i]));
        if (sum != raw[payloadLen]) return null;
        return raw[..payloadLen];
    }

    public static LegacyIniSettings ParseLegacyIniText(string iniText)
    {
        var settings = new LegacyIniSettings();
        string section = "";
        foreach (var rawLine in iniText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
            if (line.StartsWith("[") && line.EndsWith("]"))
            {
                section = line[1..^1].Trim();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line[..eq].Trim();
            string val = line[(eq + 1)..].Trim();

            if (section.Equals("Strand", StringComparison.OrdinalIgnoreCase))
            {
                if (key.Equals("Glass", StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = DecodePrivateProfileStruct(val);
                    if (bytes is { Length: 4 })
                    {
                        int g = BinaryPrimitives.ReadInt32LittleEndian(bytes);
                        if (g is >= 0 and <= 2) settings.Glass = g;
                    }
                }
                else if (key.Equals("Appearance", StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = DecodePrivateProfileStruct(val);
                    if (bytes is { Length: 20 })
                    {
                        settings.Tint = Compat.Clamp(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0, 4)), 0, 3);
                        settings.Size = Compat.Clamp(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4, 4)), 0, 2);
                        settings.Speed = Compat.Clamp(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8, 4)), 0, 2);
                        settings.AnchorX = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4));
                        settings.AnchorY = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16, 4));
                    }
                }
            }
            else if (section.Equals("Pulse12", StringComparison.OrdinalIgnoreCase) &&
                     key.Equals("Preferences", StringComparison.OrdinalIgnoreCase))
            {
                var bytes = DecodePrivateProfileStruct(val);
                if (bytes is { Length: 28 })
                {
                    settings.PulseEnabled = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0, 4)) != 0;
                    settings.WindowTitleEnabled = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4, 4)) != 0;
                    settings.FocusProtection = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8, 4)) != 0;
                    settings.DisabledOfferMask = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12, 4));
                    settings.OfferWeights =
                    [
                        Compat.Clamp(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(16, 4)), -2, 2),
                        Compat.Clamp(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(20, 4)), -2, 2),
                        Compat.Clamp(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24, 4)), -2, 2)
                    ];
                }
            }
        }
        return settings;
    }

    /// <summary>
    /// Parses v0.14.1 Credential Manager record for Helix.Strand.ChatCompletions (2048 bytes: address[512] + key[512]).
    /// </summary>
    public static (string Address, string Key)? ParseLegacyApiCredential(ReadOnlySpan<byte> blob)
    {
        if (blob.Length != 2048) return null;
        string address = ReadUtf16Z(blob.Slice(0, 1024));
        string key = ReadUtf16Z(blob.Slice(1024, 1024));
        if (string.IsNullOrWhiteSpace(address) || string.IsNullOrWhiteSpace(key)) return null;
        return (address, key);
    }

    public static byte[] EncodeLegacyApiCredential(string address, string key)
    {
        byte[] buf = new byte[2048];
        WriteUtf16Z(buf.AsSpan(0, 1024), address);
        WriteUtf16Z(buf.AsSpan(1024, 1024), key);
        return buf;
    }

    /// <summary>
    /// Parses v0.14.1 Credential Manager record for Helix.Strand.AppPair.v13 (2072 bytes).
    /// </summary>
    public static AppPairRule? ParseLegacyPairCredential(ReadOnlySpan<byte> blob)
    {
        if (blob.Length != 2072) return null;
        string trigger = ReadUtf16Z(blob.Slice(0, 1024));
        string target = ReadUtf16Z(blob.Slice(1024, 1024));
        if (string.IsNullOrWhiteSpace(trigger) || string.IsNullOrWhiteSpace(target)) return null;
        bool paused = BinaryPrimitives.ReadInt32LittleEndian(blob.Slice(2060, 4)) != 0;
        int launched = BinaryPrimitives.ReadInt32LittleEndian(blob.Slice(2064, 4));
        int skipped = BinaryPrimitives.ReadInt32LittleEndian(blob.Slice(2068, 4));
        return new AppPairRule
        {
            TriggerPath = trigger,
            TargetPath = target,
            TriggerName = LinkCatalogService.CleanDisplayName(trigger),
            TargetName = LinkCatalogService.CleanDisplayName(target),
            Mode = "persistent",
            Paused = paused,
            LaunchedCount = Math.Max(0, launched),
            SkippedCount = Math.Max(0, skipped)
        };
    }

    /// <summary>
    /// Applies parsed legacy v0.14.1 data into a v0.15 HelixState, removing Workspace boundaries
    /// while preserving all resources, conversations, preferences, appearance, and automation rules.
    /// </summary>
    public static MigrationSummary ApplyToState(
        HelixState state,
        ParsedLegacyDatabase? db,
        LegacyIniSettings? ini,
        AppPairRule? pairRule,
        string sourceVersion = "v0.14.1")
    {
        var summary = new MigrationSummary { SourceVersion = sourceVersion };

        if (db is not null)
        {
            summary.MigratedSpaces = db.Spaces.Count;
            if (!string.IsNullOrWhiteSpace(db.Endpoint))
            {
                state.Config.Endpoint = db.Endpoint;
                summary.MigratedEndpoint = true;
            }
            if (!string.IsNullOrWhiteSpace(db.Model))
            {
                state.Config.Model = db.Model;
            }

            foreach (var sp in db.Spaces)
            {
                string tag = string.IsNullOrWhiteSpace(sp.Title) ? "迁移资源" : sp.Title.Trim();
                var sceneResourceIds = new List<string>();

                // Preserve legacy space instructions as Strand personal preference notes
                if (!string.IsNullOrWhiteSpace(sp.Instructions))
                {
                    string noteText = $"[{tag}偏好] {sp.Instructions.Trim()}";
                    if (!state.MemoryNotes.Any(n => n.Content == noteText))
                    {
                        state.MemoryNotes.Add(new StrandMemoryNote
                        {
                            Category = "preference",
                            Content = noteText,
                            Source = "migrated"
                        });
                        summary.MigratedMemoryNotes++;
                    }
                }

                // Dissolve workspace resources into global Link catalog (tagged by former workspace name)
                foreach (var res in sp.Resources)
                {
                    if (string.IsNullOrWhiteSpace(res.Path) && string.IsNullOrWhiteSpace(res.Title)) continue;
                    if (LinkCatalogService.IsSystemNoisePath(res.Path)) continue;

                    var existing = state.Resources.FirstOrDefault(r =>
                        !string.IsNullOrWhiteSpace(res.Path) &&
                        r.Path.Equals(res.Path, StringComparison.OrdinalIgnoreCase));

                    if (existing is not null)
                    {
                        if (!existing.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase))
                            existing.Tags.Add(tag);
                        if (res.Share) existing.ShareWithAi = true;
                        if (string.IsNullOrWhiteSpace(existing.UsageNote) && !string.IsNullOrWhiteSpace(res.Ability))
                            existing.UsageNote = res.Ability.Trim();
                        sceneResourceIds.Add(existing.Id);
                    }
                    else
                    {
                        var item = new LinkResource
                        {
                            Title = string.IsNullOrWhiteSpace(res.Title)
                                ? LinkCatalogService.CleanDisplayName(res.Path)
                                : res.Title.Trim(),
                            Path = res.Path.Trim(),
                            Kind = LinkCatalogService.InferKind(res.Path),
                            UsageNote = res.Ability.Trim(),
                            ShareWithAi = res.Share || true,
                            Tags = [tag]
                        };
                        state.Resources.Add(item);
                        sceneResourceIds.Add(item.Id);
                        summary.MigratedResources++;
                    }
                }

                // Convert former workspace launch group into a dynamic Reach scene prep rule
                if (sceneResourceIds.Count > 0 &&
                    !state.SceneRules.Any(r => r.Name.Equals(tag, StringComparison.OrdinalIgnoreCase)))
                {
                    state.SceneRules.Add(new ScenePrepRule
                    {
                        Name = tag,
                        Triggers = BuildSceneTriggers(tag),
                        ResourceIds = sceneResourceIds.Distinct().ToList(),
                        Tags = [tag]
                    });
                }

                // Migrate conversation turns into unified Strand continuous memory
                for (int m = 0; m < sp.Messages.Count; m++)
                {
                    var text = sp.Messages[m];
                    if (string.IsNullOrWhiteSpace(text)) continue;
                    state.Messages.Add(new StrandMessage
                    {
                        Role = m % 2 == 0 ? "user" : "assistant",
                        Content = text,
                        ContextBadge = $"来自旧版 · {tag}"
                    });
                    summary.MigratedMessages++;
                }
            }
        }

        if (ini is not null)
        {
            if (ini.Glass is int g)
            {
                state.Config.GlassPreset = g == 1 ? "light" : g == 2 ? "solid" : "soft";
                summary.MigratedAppearance = true;
            }
            if (ini.Tint is int t) { state.Config.TintPreset = t; summary.MigratedAppearance = true; }
            if (ini.Size is int sz) { state.Config.HelixSize = sz; summary.MigratedAppearance = true; }
            if (ini.Speed is int spd) { state.Config.HelixSpeed = spd; summary.MigratedAppearance = true; }
            if (ini.AnchorX is int ax and > 0) state.Config.AnchorX = ax;
            if (ini.AnchorY is int ay and >= 0) state.Config.AnchorY = ay;
            if (ini.PulseEnabled is bool pe) state.Config.PulseEnabled = pe;
            if (ini.WindowTitleEnabled is bool wt) state.Config.WindowTitleEnabled = wt;
            if (ini.FocusProtection is bool fp) state.Config.FocusProtection = fp;
            if (ini.DisabledOfferMask is int dm) state.Config.DisabledOfferMask = dm;
            if (ini.OfferWeights is { Length: 3 } ow) state.Config.OfferWeights = ow;
        }

        if (pairRule is not null)
        {
            if (!state.PairRules.Any(p =>
                    p.TriggerPath.Equals(pairRule.TriggerPath, StringComparison.OrdinalIgnoreCase) &&
                    p.TargetPath.Equals(pairRule.TargetPath, StringComparison.OrdinalIgnoreCase)))
            {
                state.PairRules.Add(pairRule);
                summary.MigratedPairRule = true;
            }
        }

        state.Migration = summary;
        return summary;
    }

    private static List<string> BuildSceneTriggers(string name)
    {
        var triggers = new List<string> { name };
        if (name.Contains("医学") || name.Contains("学习"))
            triggers.AddRange(["学习", "看书", "复习", "医学"]);
        else if (name.Contains("编程") || name.Contains("开发"))
            triggers.AddRange(["开发", "写代码", "编程"]);
        else if (name.Contains("动画") || name.Contains("创作"))
            triggers.AddRange(["动画", "创作", "画画"]);
        return triggers.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string ReadUtf16Z(ReadOnlySpan<byte> bytes)
    {
        int len = 0;
        while (len + 1 < bytes.Length && (bytes[len] != 0 || bytes[len + 1] != 0))
            len += 2;
        return len == 0 ? "" : Encoding.Unicode.GetString(bytes.Slice(0, len).ToArray());
    }

    private static void WriteUtf16Z(Span<byte> dest, string value)
    {
        dest.Clear();
        if (string.IsNullOrEmpty(value)) return;
        int maxChars = (dest.Length / 2) - 1;
        string slice = value.Length > maxChars ? value.Substring(0, maxChars) : value;
        byte[] encoded = Encoding.Unicode.GetBytes(slice);
        encoded.AsSpan(0, Math.Min(encoded.Length, dest.Length - 2)).CopyTo(dest);
    }
}
