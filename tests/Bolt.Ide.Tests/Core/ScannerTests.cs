using System.Text;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class ScannerTests
{
    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Bolt.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Bolt.sln not found above " + AppContext.BaseDirectory);
    }

    static string Describe(string line) =>
        string.Join(" ", Scanner.ScanLine(line).Select(t => $"{t.Kind}:{line.Substring(t.Start, t.Length)}"));

    static TokenKind[] Kinds(string line) => Scanner.ScanLine(line).Select(t => t.Kind).ToArray();

    [Fact]
    public void Kinds_OfAStatement()
    {
        Assert.Equal(
            [TokenKind.Keyword, TokenKind.Identifier, TokenKind.TypeTag, TokenKind.Operator, TokenKind.Number, TokenKind.Keyword,
             TokenKind.Identifier, TokenKind.String, TokenKind.Comment],
            Kinds("If x#>$FF Then Print \"a;b\" ; note"));
    }

    [Fact]
    public void Numbers_AndTags()
    {
        Assert.Equal("Number:%101 Number:12.5 Number:.5 Number:1 Identifier:e3 Identifier:a TypeTag:$ Identifier:b TypeTag:%", Describe("%101 12.5 .5 1e3 a$ b%"));
        Assert.Equal("Identifier:a TypeTag:$ Operator:= String:\"x\"", Describe("a$=\"x\""));
        Assert.Equal("Unknown:$", Describe("$ "));
    }

    [Fact]
    public void LabelOnlyAtStatementStart()
    {
        Assert.Equal([TokenKind.Label], Kinds(".loop"));
        Assert.Equal([TokenKind.Keyword, TokenKind.Identifier, TokenKind.Operator, TokenKind.Label], Kinds("Goto loop : .next"));
        Assert.Equal(
            [TokenKind.Identifier, TokenKind.TypeTag, TokenKind.Operator, TokenKind.Keyword, TokenKind.Identifier],
            Kinds("p.Player = New Player"));
        Assert.Equal(new Token(TokenKind.TypeTag, 1, 7), Scanner.ScanLine("p.Player")[1]);
    }

    [Fact]
    public void EndOfBlock_IsTwoKeywords_AndPlainEndIsACommand()
    {
        Assert.Equal([TokenKind.Keyword, TokenKind.Keyword], Kinds("End Function"));
        Assert.Equal([TokenKind.Keyword, TokenKind.Keyword], Kinds("end select"));
        Assert.Equal([TokenKind.Identifier], Kinds("End"));
        Assert.Equal([TokenKind.Identifier, TokenKind.Identifier], Kinds("End Bar"));
    }

    [Fact]
    public void UnterminatedString_RunsToLineEnd()
    {
        var tokens = Scanner.ScanLine("Print \"abc");
        Assert.Equal([new Token(TokenKind.Identifier, 0, 5), new Token(TokenKind.String, 6, 4)], tokens);
    }

    [Fact]
    public void Scanner_NeverThrows_OnBrokenText()
    {
        var random = new Random(1234);
        for (var n = 0; n < 2000; n++)
        {
            var bytes = new byte[random.Next(0, 80)];
            random.NextBytes(bytes);
            var line = Encoding.Latin1.GetString(bytes).Replace('\n', ' ');
            var end = 0;
            foreach (var token in Scanner.ScanLine(line))
            {
                Assert.True(token.Length > 0);
                Assert.True(token.Start >= end, "tokens overlap in: " + line);
                end = token.Start + token.Length;
                Assert.True(end <= line.Length);
            }
        }
    }

    [Fact]
    public void EverySampleScansWithoutUnknown()
    {
        var files = Directory.GetFiles(Path.Combine(RepoRoot(), "samples", "blitz"), "*.bb", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var lines = Encoding.Latin1.GetString(File.ReadAllBytes(file)).Split('\n');
            for (var n = 0; n < lines.Length; n++)
            {
                var line = lines[n].TrimEnd('\r');
                foreach (var token in Scanner.ScanLine(line))
                    Assert.True(token.Kind != TokenKind.Unknown, $"{file}:{n + 1}: '{line.Substring(token.Start, token.Length)}' in {line}");
            }
        }
    }
}
