using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace Zephrys;

// Contract v2 supplies neither the current log path nor the board. Follow the
// host's selection and only read while its own hand contains Zephrys.
internal sealed class PowerLog(string settingsFile)
{
    byte[] buffer = new byte[65536];
    string path = "";
    DateTime created, written;
    long offset;
    Game game = new();
    string? root;
    int? perspective;

    static IEnumerable<string?> Candidates()
    {
        yield return Environment.GetEnvironmentVariable("HEARTHSTONE_LOGS");
        foreach (var key in new[] {
            @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone",
            @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone",
            @"HKEY_CURRENT_USER\Software\Blizzard Entertainment\Hearthstone" })
            foreach (var name in new[] { "InstallLocation", "InstallPath" })
                yield return Registry.GetValue(key, name, null) as string;
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            yield return Path.Combine(Environment.GetFolderPath(folder), "Hearthstone");
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
            foreach (var sub in new[] { "Hearthstone", @"Games\Hearthstone", @"Program Files (x86)\Hearthstone" })
                yield return Path.Combine(drive.Name, sub);
    }

    static FileInfo? Latest(string directory) => new DirectoryInfo(directory).EnumerateDirectories("Hearthstone_*")
        .Select(d => d.FullName).Prepend(directory).Select(d => new FileInfo(Path.Combine(d, "Power.log")))
        .Where(f => f.Exists).OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.FullName)
        .FirstOrDefault();

    void Resolve()
    {
        string? folder = null;
        if (File.Exists(settingsFile))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(settingsFile));
            if (json.RootElement.TryGetProperty("Folder", out var dir)) folder = dir.GetString();
            if (json.RootElement.TryGetProperty("Player", out var who) && who.ValueKind == JsonValueKind.Number)
                perspective = who.GetInt32();
        }
        foreach (var candidate in string.IsNullOrWhiteSpace(folder) ? Candidates() : new[] { folder })
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var logs = Path.Combine(candidate, "Logs");
            if (Directory.Exists(logs)) { root = logs; break; }
            if (Directory.Exists(candidate) && Latest(candidate) != null) { root = candidate; break; }
        }
    }

    // Search backwards once on attachment. Older games in a long session
    // are irrelevant. Overlap blocks so a split marker is still found.
    long LastGame(Stream stream)
    {
        ReadOnlySpan<byte> marker = "GameState.DebugPrintPower() - CREATE_GAME"u8;
        long end = stream.Length;
        while (end > 0)
        {
            int length = (int)Math.Min(end, buffer.Length);
            stream.Position = end - length;
            stream.ReadExactly(buffer, 0, length);
            int i = buffer.AsSpan(0, length).LastIndexOf(marker);
            if (i >= 0) return end - length + i;
            if (end == length) break;
            end -= length - marker.Length + 1;
        }
        return 0;
    }

    public Preview[] Read(IReadOnlyList<PisaDeck.Plugin.HandCard> hand, bool duplicates)
    {
        if (!Directory.Exists(root)) Resolve();
        var file = root == null ? null : Latest(root);
        if (file == null) return [];
        using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (path != file.FullName || created != file.CreationTimeUtc || file.Length < offset ||
            (file.Length == offset && written != file.LastWriteTimeUtc))
        {
            game = new();
            offset = LastGame(stream);
            path = file.FullName;
            created = file.CreationTimeUtc;
        }
        stream.Position = offset;
        int pending = 0;
        while (true)
        {
            int n = stream.Read(buffer, pending, buffer.Length - pending);
            if (n == 0) break;
            int start = 0, end = pending + n;
            int next;
            while ((next = Array.IndexOf(buffer, (byte)'\n', start, end - start)) >= 0)
            {
                game.Read(Encoding.UTF8.GetString(buffer, start, next - start));
                start = next + 1;
            }
            offset += start;
            pending = end - start;
            if (pending == buffer.Length)
            {
                if (pending >= 4 * 1024 * 1024) throw new InvalidDataException("Power.log 行过长");
                Array.Resize(ref buffer, buffer.Length * 2);
            }
            Buffer.BlockCopy(buffer, start, buffer, 0, pending);
        }
        written = file.LastWriteTimeUtc;
        return game.Simulate(hand, perspective, duplicates);
    }
}
