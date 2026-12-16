using System.Globalization;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security;
using System.Text;
using Bolt.Export.Packaging;
using Bolt.Export.Packing;

namespace Bolt.Export;

/// <summary>Writes the C# project of an exported game: <c>Game.csproj</c>, <c>Game.cs</c>, <c>Program.cs</c>, the packed
/// media in <c>game/</c>, <c>LICENSES.txt</c> and <c>icon.png</c> (see <see cref="ExportProject"/>).</summary>
public static class ProjectWriter
{
    /// <summary>The native libraries of Bolt's packages, as they lie beside a Bolt published for one system (GLFW for
    /// the window, OpenAL Soft for sound).</summary>
    static readonly string[] NativeLibraries =
        ["libglfw.3.dylib", "libopenal.dylib", "libglfw.so.3", "libopenal.so", "glfw3.dll", "soft_oal.dll"];

    /// <summary>Writes the project into <paramref name="folder"/>, which must be empty or missing.</summary>
    /// <param name="libraries">The folder of the installed Bolt libraries (<c>Bolt.Blitz.dll</c> and the rest).</param>
    /// <param name="icon">The maker's PNG icon, a full path; null: Bolt's.</param>
    public static void Write(string folder, PrintedSource printed, ExportSettings settings, PackResult pack, string? icon, string libraries)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ExportProject.ProjectFileName), ProjectFile(settings, libraries));
        File.WriteAllText(Path.Combine(folder, ExportProject.CodeFileName), printed.Code);
        File.WriteAllText(Path.Combine(folder, ExportProject.ProgramFileName), ProgramFile(settings));
        MediaPacker.CopyTo(pack, Path.Combine(folder, ExportProject.MediaFolderName));
        File.WriteAllText(Path.Combine(folder, ExportProject.LicensesFileName), Licences(settings));
        var iconFile = Path.Combine(folder, ExportProject.IconFileName);
        if (icon is null) File.WriteAllBytes(iconFile, Resource("icon.png"));
        else File.Copy(icon, iconFile, overwrite: true);
    }

    /// <summary>Whether a file starts as a PNG image does.</summary>
    public static bool IsPng(string path)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        Span<byte> start = stackalloc byte[8];
        using var stream = File.OpenRead(path);
        return stream.ReadAtLeast(start, 8, throwOnEndOfStream: false) == 8 && start.SequenceEqual(signature);
    }

    /// <summary><c>Game.csproj</c>: an ordinary net10.0 console app that references the installed Bolt libraries and
    /// copies their native libraries. No publish settings: the packager passes those. It does not take
    /// <c>Directory.Build.*</c> files from folders above it, so it builds the same wherever it is kept.</summary>
    internal static string ProjectFile(ExportSettings settings, string libraries)
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(libraries)) + Path.DirectorySeparatorChar;
        var text = new StringBuilder();
        text.Append($"""
            <!-- Made by bolt export: {Xml(settings.Name)} {Xml(settings.Version)}. An ordinary console app; the packager
                 gives the publish settings (PublishAot, or self-contained and trimmed) on the dotnet publish command line. -->
            <Project>

              <!-- Builds the same wherever the folder is kept: no Directory.Build.* or central package versions from above. -->
              <PropertyGroup>
                <ImportDirectoryBuildProps>false</ImportDirectoryBuildProps>
                <ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets>
                <ImportDirectoryPackagesProps>false</ImportDirectoryPackagesProps>
              </PropertyGroup>

              <Import Project="Sdk.props" Sdk="Microsoft.NET.Sdk" />

              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
                <AssemblyName>Game</AssemblyName>
                <RootNamespace>BoltGame</RootNamespace>
                <Product>{Xml(settings.Name)}</Product>
                <AssemblyTitle>{Xml(settings.Name)}</AssemblyTitle>
                <Company>{Xml(settings.Name)}</Company>
                <Copyright>Copyright © {Xml(settings.Name)}</Copyright>
                <Version>{Xml(settings.Version)}</Version>
                <Nullable>disable</Nullable>
                <ImplicitUsings>disable</ImplicitUsings>
                <LangVersion>latest</LangVersion>
                <InvariantGlobalization>true</InvariantGlobalization>
                <SatelliteResourceLanguages>en</SatelliteResourceLanguages>
                <EnableDefaultItems>false</EnableDefaultItems>
                <GenerateDocumentationFile>false</GenerateDocumentationFile>
                <!-- No path of this computer in the app: no symbols, and source paths mapped. -->
                <DebugType>none</DebugType>
                <DebugSymbols>false</DebugSymbols>
                <Deterministic>true</Deterministic>
                <PathMap>$(MSBuildProjectDirectory)=/game</PathMap>
                <!-- Only the libraries themselves, not their .pdb or .xml files. -->
                <AllowedReferenceRelatedFileExtensions>.none</AllowedReferenceRelatedFileExtensions>
                <!-- The installed Bolt's libraries. -->
                <BoltLibraries Condition="'$(BoltLibraries)' == ''">{Xml(folder)}</BoltLibraries>
              </PropertyGroup>

              <!-- NativeAOT before 10.0.13 crashes on macOS when the program that starts the app left SA_SIGINFO on SIGUSR1
                   (dotnet/runtime#132900): a native build on an older SDK takes a newer runtime from NuGet. -->
              <PropertyGroup Condition="'$(PublishAot)' == 'true' and '$(RuntimeFrameworkVersion)' == '' and $([MSBuild]::VersionLessThan('$(BundledNETCoreAppPackageVersion)', '10.0.13'))">
                <RuntimeFrameworkVersion>10.0.16</RuntimeFrameworkVersion>
              </PropertyGroup>

              <ItemGroup>
                <Compile Include="{ExportProject.CodeFileName}" />
                <Compile Include="{ExportProject.ProgramFileName}" />
              </ItemGroup>

              <ItemGroup>

            """);
        foreach (var name in ManagedLibraries(folder))
            text.Append($"    <Reference Include=\"{Xml(name)}\" HintPath=\"$(BoltLibraries){Xml(name)}.dll\" Private=\"true\" />\n");
        text.Append("  </ItemGroup>\n\n");

        if (Directory.Exists(Path.Combine(folder, "runtimes")))
        {
            text.Append("""
                  <!-- The native libraries (GLFW, OpenAL Soft): those of the runtime published for beside the program, or all of
                       them in runtimes/ for a build without one. -->
                  <ItemGroup Condition="'$(RuntimeIdentifier)' != ''">
                    <None Include="$(BoltLibraries)runtimes/$(RuntimeIdentifier)/native/*" Link="%(Filename)%(Extension)" Visible="false"
                          CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
                  </ItemGroup>
                  <ItemGroup Condition="'$(RuntimeIdentifier)' == ''">
                    <None Include="$(BoltLibraries)runtimes/**/*" Link="runtimes/%(RecursiveDir)%(Filename)%(Extension)" Visible="false"
                          CopyToOutputDirectory="PreserveNewest" CopyToPublishDirectory="PreserveNewest" />
                  </ItemGroup>


                """);
        }
        else
        {
            var natives = NativeLibraries.Where(n => File.Exists(Path.Combine(folder, n))).ToList();
            if (natives.Count > 0)
            {
                text.Append("  <!-- The native libraries (GLFW, OpenAL Soft) of this Bolt, which was published for this system. -->\n  <ItemGroup>\n");
                foreach (var name in natives)
                    text.Append($"    <None Include=\"$(BoltLibraries){Xml(name)}\" Link=\"{Xml(name)}\" Visible=\"false\" CopyToOutputDirectory=\"PreserveNewest\" CopyToPublishDirectory=\"PreserveNewest\" />\n");
                text.Append("  </ItemGroup>\n\n");
            }
        }
        text.Append("""
              <Import Project="Sdk.targets" Sdk="Microsoft.NET.Sdk" />

            </Project>

            """);
        return text.ToString().Replace("\r\n", "\n");
    }

    /// <summary><c>Program.cs</c>: runs the printed program as an exported game with the settings of <c>export.json</c>.</summary>
    internal static string ProgramFile(ExportSettings settings) => $$"""
        // Made by bolt export. Runs the printed program (Game.cs) as an exported game.
        return Bolt.Blitz.ExportedGame.Run(BoltGame.Game.Program(), new Bolt.Blitz.ExportedGameSettings
        {
            Id = {{Literal(settings.Id)}},
            Name = {{Literal(settings.Name)}},
            Version = {{Literal(settings.Version)}},
            Compat3D = {{(settings.Compat3D ? "true" : "false")}},
            PixelLighting = {{(settings.PixelLighting ? "true" : "false")}},
            Fullscreen = {{Literal(settings.Fullscreen)}},
            Refresh = {{settings.Refresh.ToString(CultureInfo.InvariantCulture)}},
        }, args);

        """.Replace("\r\n", "\n");

    /// <summary>The Bolt libraries a printed program needs, by assembly name: <c>Bolt.Blitz</c> and every library it
    /// references, directly or not, that lies in <paramref name="folder"/>, without .NET's own.</summary>
    internal static List<string> ManagedLibraries(string folder)
    {
        var found = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>(["Bolt.Blitz"]);
        while (queue.Count > 0)
        {
            var name = queue.Dequeue();
            if (!seen.Add(name) || IsDotnet(name)) continue;
            var path = Path.Combine(folder, name + ".dll");
            if (!File.Exists(path)) continue;
            found.Add(name);
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata) continue;
            var metadata = pe.GetMetadataReader();
            foreach (var handle in metadata.AssemblyReferences)
                queue.Enqueue(metadata.GetString(metadata.GetAssemblyReference(handle).Name));
        }
        if (found.Count == 0)
            throw new ExportException($"Bolt's libraries are not in {folder}: is Bolt installed completely?", 70);
        return found.Order(StringComparer.Ordinal).ToList();
    }

    static bool IsDotnet(string name) =>
        name is "mscorlib" or "netstandard" or "WindowsBase" || name.StartsWith("System", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.Win32", StringComparison.Ordinal) || name.StartsWith("Microsoft.VisualBasic", StringComparison.Ordinal)
        || name.StartsWith("Microsoft.CSharp", StringComparison.Ordinal) || name.StartsWith("Microsoft.NETCore", StringComparison.Ordinal);

    /// <summary><c>LICENSES.txt</c>: Bolt's notice and licence, .NET's, and each package's.</summary>
    internal static string Licences(ExportSettings settings)
    {
        const string rule = "==============================================================================";
        var text = new StringBuilder();
        text.Append($"{settings.Name} {settings.Version} is made with Bolt3D, https://github.com/bolt3d-engine/bolt3d.\n");
        text.Append("These are the licences of the software inside it. The game's own media and credits are its maker's,\n");
        text.Append("in the game's files (CREDITS.md, if it has one).\n\n");
        text.Append(rule).Append("\nBolt3D\n").Append(rule).Append("\n\n");
        text.Append(Text("NOTICE.txt")).Append("\n\n").Append(rule).Append('\n');
        text.Append(Text("LICENSE.txt")).Append("\n\n");
        text.Append(Text("packages.txt"));
        text.Append(Text("LGPL-2.0.txt"));
        return text.ToString().Replace("\r\n", "\n");
    }

    static string Text(string name) => Encoding.UTF8.GetString(Resource(name)).TrimStart('﻿').TrimEnd() + "\n";

    static byte[] Resource(string name)
    {
        using var stream = typeof(ProjectWriter).Assembly.GetManifestResourceStream("Bolt.Export." + name)
            ?? throw new InvalidOperationException($"Bolt.Export has no resource {name}");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    static string Xml(string text) => SecurityElement.Escape(text);

    /// <summary>A C# string literal of <paramref name="text"/>.</summary>
    internal static string Literal(string text)
    {
        var result = new StringBuilder("\"");
        foreach (var c in text)
            result.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ when char.IsControl(c) || char.IsSurrogate(c) || c is (char)0x2028 or (char)0x2029 or (char)0x85 => $"\\u{(int)c:X4}",
                _ => c.ToString(),
            });
        return result.Append('"').ToString();
    }
}
