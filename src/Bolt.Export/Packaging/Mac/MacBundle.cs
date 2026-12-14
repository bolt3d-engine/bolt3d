using System.Security;
using System.Text;

namespace Bolt.Export.Packaging.Mac;

/// <summary>The names and the <c>Info.plist</c> of a game's <c>.app</c>.</summary>
internal static class MacBundle
{
    /// <summary>The file in <c>Contents/Resources</c> that says Bolt made the app: an export replaces only an app that has it.</summary>
    public const string MarkerName = "made-with-bolt.txt";

    public const string IconName = "icon";

    /// <summary>A name the Finder and the file system take, for the app folder and its executable: the game's name without
    /// <c>/</c>, <c>:</c>, control characters and leading dots; <c>Game</c> if nothing is left.</summary>
    public static string FileName(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name) text.Append(c is '/' or ':' or '\\' || char.IsControl(c) ? '-' : c);
        var result = text.ToString().Trim().TrimStart('.').Trim();
        return result.Length == 0 ? "Game" : result;
    }

    /// <summary><c>bolt3d.&lt;id&gt;</c>, with every character a bundle id cannot have (anything but ASCII letters, digits,
    /// <c>-</c> and <c>.</c>) made <c>-</c>.</summary>
    public static string BundleId(string id)
    {
        var text = new StringBuilder("bolt3d.");
        foreach (var c in id.Trim()) text.Append(char.IsAsciiLetterOrDigit(c) || c is '-' or '.' ? c : '-');
        var result = text.ToString().TrimEnd('.');
        return result == "bolt3d" ? "bolt3d.game" : result;
    }

    /// <summary>The app's Info.plist. <paramref name="icon"/> is the icon file's name without <c>.icns</c>, null for none;
    /// <paramref name="minimumMacOS"/> is the lowest macOS the executable was built for.</summary>
    public static string InfoPlist(ExportSettings settings, string executable, string? icon, string minimumMacOS)
    {
        var keys = new List<(string Key, string Value)>
        {
            ("CFBundleDevelopmentRegion", "en"),
            ("CFBundleDisplayName", settings.Name),
            ("CFBundleExecutable", executable),
            ("CFBundleIdentifier", BundleId(settings.Id)),
            ("CFBundleInfoDictionaryVersion", "6.0"),
            ("CFBundleName", settings.Name),
            ("CFBundlePackageType", "APPL"),
            ("CFBundleShortVersionString", settings.Version),
            ("CFBundleVersion", settings.Version),
            ("LSApplicationCategoryType", "public.app-category.games"),
            ("LSMinimumSystemVersion", minimumMacOS),
        };
        if (icon is not null) keys.Add(("CFBundleIconFile", icon));
        keys.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));

        var text = new StringBuilder();
        text.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        text.Append("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n");
        text.Append("<plist version=\"1.0\">\n<dict>\n");
        foreach (var (key, value) in keys)
            text.Append("\t<key>").Append(key).Append("</key>\n\t<string>").Append(SecurityElement.Escape(value)).Append("</string>\n");
        text.Append("\t<key>NSHighResolutionCapable</key>\n\t<true/>\n");
        text.Append("</dict>\n</plist>\n");
        return text.ToString();
    }

    /// <summary>The marker's text: what made the app, and that an export may replace it.</summary>
    public static string Marker(ExportSettings settings, ExportKind kind, string rid) =>
        $"""
        Made by Bolt3D's export (bolt export): {settings.Name} {settings.Version}, {(kind == ExportKind.Native ? "native" : ".NET inside")}, {rid}.
        Exporting again into the same folder replaces this app. Bolt never replaces an app without this file.

        """;

    /// <summary>The entitlements of an app under the hardened runtime. Library validation is off: OpenAL Soft is shipped as
    /// a separate library so that a player can put in their own build (its licence, the LGPL, asks for that), and such a
    /// library is not signed by the maker; an app signed ad hoc has no team at all, so with validation on it could load
    /// none of its own libraries. With .NET inside, the JIT writes code, which needs <c>allow-jit</c>.</summary>
    public static string Entitlements(bool jit) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
        {(jit ? "\t<key>com.apple.security.cs.allow-jit</key>\n\t<true/>\n" : "")}	<key>com.apple.security.cs.disable-library-validation</key>
        	<true/>
        </dict>
        </plist>

        """;
}
