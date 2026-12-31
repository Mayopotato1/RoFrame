using System.Text;
using System.Xml;
using RobloxFpsUnlocker;

string scratch = Path.Combine(Path.GetTempPath(), $"RobloxFpsTests-{Guid.NewGuid():N}");
bool running = false;
var settings = new Settings(scratch, () => running);
const string original = """
    <?xml version="1.0" encoding="utf-8"?>
    <roblox>
      <!-- <int name="FramerateCap">60</int> -->
      <Item class="UserGameSettings">
        <Properties>
          <string name="Caption">🎮 &amp; café</string>
          <int name = 'FramerateCap'> +0060 </int>
          <int name="Volume">60</int>
        </Properties>
      </Item>
      <Item class="AnotherClass">
        <Properties><int name="FramerateCap">60</int></Properties>
      </Item>
    </roblox>
    """;

try
{
    Throws<InvalidDataException>(() => settings.ReadCap(), "Installation absent");
    string version = Path.Combine(scratch, "Roblox", "Versions", "version-test");
    Directory.CreateDirectory(version);
    File.WriteAllBytes(Path.Combine(version, "RobloxStudioBeta.exe"), []);
    Throws<InvalidDataException>(() => settings.ReadCap(), "Studio alone is not Player");
    File.WriteAllBytes(Path.Combine(version, "RobloxPlayerBeta.exe"), []);
    Throws<InvalidDataException>(() => settings.ReadCap(), "Config absent");

    var utf8Bom = new UTF8Encoding(true);
    string crlf = original.ReplaceLineEndings("\r\n");
    File.WriteAllText(settings.ConfigPath, crlf, utf8Bom);
    byte[] originalBytes = File.ReadAllBytes(settings.ConfigPath);
    Check(settings.ReadCap().Value == 60, "Automatic desktop detection and current cap");

    foreach (int cap in new[] { 60, 120, 144, 165, 240, 360, 480 })
    {
        settings.Apply(new Preferences(cap.ToString()), true);
        Check(settings.ReadCap().Value == cap, $"Preset {cap}");
    }

    string backups = Path.Combine(scratch, "RobloxFpsUnlocker", "Backups");
    Check(File.ReadAllBytes(Directory.GetFiles(backups).Single()).SequenceEqual(originalBytes), "Byte-identical original backup");
    settings.Apply(new Preferences("Unlimited"), true);
    Check(settings.ReadCap().Value == 9999, "Unlimited writes 9999");
    string expected = crlf.Replace("+0060", "9999");
    Check(File.ReadAllBytes(settings.ConfigPath).SequenceEqual(utf8Bom.GetPreamble().Concat(utf8Bom.GetBytes(expected))),
        "Only the cap bytes change");

    var relaunched = new Settings(scratch, () => running);
    Check(relaunched.Load() is { Enabled: true, Preset: "Unlimited", Original: "+0060" }, "Enabled preferences persist");
    relaunched.Apply(new Preferences("Custom", "173"), true);
    Check(settings.Load() is { Preset: "Custom", Custom: "173", Enabled: true }, "Custom preference persists");
    Check(settings.ReadCap().Value == 173, "Custom cap writes");

    foreach (string invalid in new[] { "", "abc", "-1", "0", "10000", "1.5", "999999999999" })
        Throws<InvalidDataException>(() => settings.Apply(new Preferences("Custom", invalid), true), $"Rejects custom '{invalid}'");
    Check(settings.ReadCap().Value == 173 && settings.Load().Custom == "173", "Invalid input leaves both files intact");

    running = true;
    Throws<InvalidOperationException>(() => relaunched.Apply(new Preferences("480"), true), "Blocks applying while Roblox runs");
    Throws<InvalidOperationException>(() => relaunched.Apply(new Preferences("480"), false), "Blocks restoring while Roblox runs");
    Check(settings.ReadCap().Value == 173 && settings.Load().Enabled, "Running Roblox leaves both files intact");
    running = false;

    string externalEdit = File.ReadAllText(settings.ConfigPath).Replace("Volume\">60", "Volume\">41");
    File.WriteAllText(settings.ConfigPath, externalEdit, utf8Bom);
    relaunched.Apply(new Preferences("Custom", ""), false);
    Check(File.ReadAllText(settings.ConfigPath) == crlf.Replace("Volume\">60", "Volume\">41"), "Restore keeps newer unrelated settings");
    Check(new Settings(scratch).Load() is { Enabled: false, Preset: "Custom", Custom: "173" }, "Disabled preference persists after restore");

    settings.Apply(new Preferences("165"), false);
    Check(settings.Load() is { Enabled: false, Preset: "165" } && settings.ReadCap().Value == 60, "Save while disabled");

    File.WriteAllText(settings.ConfigPath, original.Replace("utf-8", "utf-16").Replace("+0060", "-1"), Encoding.Unicode);
    byte[] utf16Original = File.ReadAllBytes(settings.ConfigPath);
    settings.Apply(new Preferences("144"), true);
    Check(settings.ReadCap().Value == 144, "UTF-16 cap writes");
    settings.Apply(new Preferences("144"), false);
    Check(File.ReadAllBytes(settings.ConfigPath).SequenceEqual(utf16Original), "UTF-16 original restored exactly");

    File.WriteAllText(settings.ConfigPath, original.Replace("+0060", "NaN"));
    Throws<InvalidDataException>(() => settings.Apply(new Preferences("240"), true), "Rejects an invalid XML cap");
    File.WriteAllText(settings.ConfigPath, original.Replace("name = 'FramerateCap'", "name='Other'"));
    Throws<InvalidDataException>(() => settings.ReadCap(), "Rejects missing cap even with decoys");
    File.WriteAllText(settings.ConfigPath, "<roblox>");
    Throws<XmlException>(() => settings.ReadCap(), "Rejects malformed XML");

    if (args is ["--read-local"])
    {
        var local = new Settings(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        Console.WriteLine($"LIVE READ ONLY: desktop Roblox detected; XML cap = {local.ReadCap().Value}.");
    }

    Console.WriteLine("All fixture checks passed.");
}
finally
{
    if (Directory.Exists(scratch))
        Directory.Delete(scratch, recursive: true);
}

static void Check(bool condition, string description)
{
    if (!condition)
        throw new Exception($"FAIL: {description}");
    Console.WriteLine($"PASS: {description}");
}

static void Throws<T>(Action action, string description) where T : Exception
{
    try { action(); }
    catch (T) { Check(true, description); return; }
    Check(false, description);
}
