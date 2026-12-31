using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace RobloxFpsUnlocker;

internal sealed record Preferences(string Preset = "60", string Custom = "60", string? Original = null)
{
    public static readonly string[] Presets = ["60", "120", "144", "165", "240", "360", "480", "Unlimited", "Custom"];

    public bool Enabled => Original is not null;

    public int DesiredCap => Preset switch
    {
        "Unlimited" => 9999,
        "Custom" => ReadCustom(Custom),
        _ when Presets.Contains(Preset) => int.Parse(Preset, CultureInfo.InvariantCulture),
        _ => throw new InvalidDataException("Select a valid FPS preset.")
    };

    private static int ReadCustom(string value)
    {
        if (int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int cap)
            && cap is >= 1 and <= 9999)
            return cap;

        throw new InvalidDataException("Enter a whole number from 1 to 9999 for Custom FPS.");
    }
}

internal sealed class Settings
{
    private const string FileName = "GlobalBasicSettings_13.xml";
    private readonly string robloxRoot;
    private readonly string appRoot;
    private readonly Func<bool> isRobloxRunning;

    public Settings(string localAppData, Func<bool>? runningCheck = null)
    {
        robloxRoot = Path.Combine(localAppData, "Roblox");
        appRoot = Path.Combine(localAppData, "RobloxFpsUnlocker");
        isRobloxRunning = runningCheck ?? IsRobloxRunning;
    }

    public string ConfigPath => Path.Combine(robloxRoot, FileName);
    private string PreferencesPath => Path.Combine(appRoot, "preferences.json");

    public Preferences Load()
    {
        try
        {
            var saved = JsonSerializer.Deserialize<Preferences>(File.ReadAllBytes(PreferencesPath))
                ?? throw new InvalidDataException("Preferences are empty.");

            if (saved.Custom is null || !Preferences.Presets.Contains(saved.Preset)
                || (saved.Original is not null && !CapFile.TryParse(saved.Original, out _)))
                throw new InvalidDataException("Preferences contain invalid values.");

            _ = saved.DesiredCap;
            return saved;
        }
        catch (FileNotFoundException) { return new(); }
        catch (DirectoryNotFoundException) { return new(); }
    }

    public bool IsInstalled()
    {
        var versions = Path.Combine(robloxRoot, "Versions");
        return Directory.Exists(versions) && Directory.EnumerateDirectories(versions, "version-*")
            .Any(folder => File.Exists(Path.Combine(folder, "RobloxPlayerBeta.exe")));
    }

    public CapFile ReadCap()
    {
        if (!IsInstalled())
            throw new InvalidDataException("Roblox Player (desktop installation) was not found.");

        if (!File.Exists(ConfigPath))
            throw new InvalidDataException($"Roblox settings are missing. Open Roblox Player once and close it to create {FileName}.");

        return CapFile.Read(ConfigPath);
    }

    public bool Running => isRobloxRunning();

    public string Apply(Preferences selection, bool enable)
    {
        var saved = Load();
        try
        {
            _ = selection.DesiredCap;
        }
        catch (InvalidDataException) when (!enable && saved.Enabled)
        {
            // An invalid, unapplied selection must not prevent restoring the original.
            selection = saved;
        }
        selection = selection with { Original = saved.Original };

        if (!enable && !saved.Enabled)
        {
            Save(selection);
            return "Preferences saved. FPS adjustment is disabled.";
        }

        EnsureClosed();
        var current = ReadCap();
        string target;

        if (enable)
        {
            int desired = selection.DesiredCap;
            if (!saved.Enabled)
            {
                var backup = Path.Combine(appRoot, "Backups", $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.xml");
                AtomicWrite(backup, current.Bytes);
                selection = selection with { Original = current.Literal };
            }

            // Keep the original available if a write fails or the app exits midway.
            Save(selection);
            target = current.Value == desired ? current.Literal : desired.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            target = saved.Original!;
        }

        if (current.Literal != target)
        {
            EnsureClosed();
            if (!File.ReadAllBytes(ConfigPath).AsSpan().SequenceEqual(current.Bytes))
                throw new IOException("Roblox settings changed during the operation. Refresh and try again.");

            AtomicWrite(ConfigPath, current.WithValue(target), replaceExisting: true);
        }

        var confirmed = CapFile.Read(ConfigPath);
        if (confirmed.Literal != target)
            throw new IOException("The FPS value changed before it could be confirmed.");

        if (enable)
            return $"Enabled. Confirmed {confirmed.Value} FPS in the file.";

        Save(selection with { Original = null });
        return $"Disabled. Confirmed the original {confirmed.Value} FPS in the file.";
    }

    private void Save(Preferences preferences) =>
        AtomicWrite(PreferencesPath, JsonSerializer.SerializeToUtf8Bytes(preferences));

    private void EnsureClosed()
    {
        if (Running)
            throw new InvalidOperationException("Roblox is running. Close it, apply the change, then reopen Roblox.");
    }

    private static bool IsRobloxRunning()
    {
        foreach (string name in new[] { "RobloxPlayerBeta", "RobloxPlayer", "Roblox", "Windows10Universal" })
        {
            var processes = Process.GetProcessesByName(name);
            foreach (var process in processes)
                process.Dispose();
            if (processes.Length != 0)
                return true;
        }

        return false;
    }

    private static void AtomicWrite(string path, byte[] bytes, bool replaceExisting = false)
    {
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        string temporary = Path.Combine(folder, $".fps-{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            if (replaceExisting)
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}

internal sealed class CapFile
{
    private static readonly Regex ValuePattern = new(
        """\G<int(?=\s|>)(?:[^"'<>]|"[^"]*"|'[^']*')*>[ \t\r\n]*(?<value>[+-]?[0-9]+)[ \t\r\n]*</int\s*>""");
    private static readonly Regex LineBreak = new("\\r\\n|\\r|\\n");
    private readonly int offset;
    private readonly int length;
    private readonly Encoding encoding;

    private CapFile(byte[] bytes, int offset, int length, Encoding encoding, string literal, int value)
    {
        Bytes = bytes;
        this.offset = offset;
        this.length = length;
        this.encoding = encoding;
        Literal = literal;
        Value = value;
    }

    public byte[] Bytes { get; }
    public string Literal { get; }
    public int Value { get; }

    public static bool TryParse(string literal, out int value) =>
        int.TryParse(literal, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    public static CapFile Read(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        var document = XDocument.Load(reader, LoadOptions.SetLineInfo);
        var elements = document.Root?.Elements("Item")
            .Where(item => (string?)item.Attribute("class") == "UserGameSettings")
            .Elements("Properties").Elements()
            .Where(property => (string?)property.Attribute("name") == "FramerateCap").ToArray();

        if (document.Root?.Name != "roblox" || elements is null || elements.Length != 1 || elements[0].Name != "int")
            throw new InvalidDataException("Expected one integer FramerateCap in Roblox's UserGameSettings.");

        var (encoding, preambleLength) = DetectEncoding(bytes);
        string xml = encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength);
        var position = (IXmlLineInfo)elements[0];
        int lineStart = 0;

        for (int line = 1; line < position.LineNumber; line++)
        {
            var lineBreak = LineBreak.Match(xml, lineStart);
            if (!lineBreak.Success)
                throw new InvalidDataException("Could not locate FramerateCap in the file.");
            lineStart = lineBreak.Index + lineBreak.Length;
        }

        // LINQ to XML reports the position of the element name, just after '<'.
        int elementStart = lineStart + position.LinePosition - 2;
        if (elementStart < 0 || elementStart >= xml.Length)
            throw new InvalidDataException("Could not locate FramerateCap in the file.");

        var literal = ValuePattern.Match(xml, elementStart).Groups["value"];
        if (!literal.Success || !TryParse(literal.Value, out int value))
            throw new InvalidDataException("FramerateCap does not contain a valid integer.");

        int byteOffset = preambleLength + encoding.GetByteCount(xml.AsSpan(0, literal.Index));
        int byteLength = encoding.GetByteCount(literal.Value);
        return new(bytes, byteOffset, byteLength, encoding, literal.Value, value);
    }

    private static (Encoding Encoding, int Preamble) DetectEncoding(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0xFF, 0xFE, 0, 0 }) || bytes.StartsWith(new byte[] { 0, 0, 0xFE, 0xFF }))
            throw new InvalidDataException("The settings file uses an unsupported encoding.");

        if (bytes.StartsWith(new byte[] { 0xFF, 0xFE }))
            return (new UnicodeEncoding(false, false, true), 2);
        if (bytes.StartsWith(new byte[] { 0xFE, 0xFF }))
            return (new UnicodeEncoding(true, false, true), 2);
        if (bytes.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
            return (new UTF8Encoding(false, true), 3);

        return (new UTF8Encoding(false, true), 0);
    }

    public byte[] WithValue(string literal)
    {
        byte[] replacement = encoding.GetBytes(literal);
        byte[] result = new byte[Bytes.Length - length + replacement.Length];
        Bytes.AsSpan(0, offset).CopyTo(result);
        replacement.CopyTo(result.AsSpan(offset));
        Bytes.AsSpan(offset + length).CopyTo(result.AsSpan(offset + replacement.Length));
        return result;
    }
}
