using Sprache;

namespace Bolt.Blitz.Tests;

public class LexicalTests
{
    [Theory] [InlineData("player_x", "player_x")] [InlineData("EndGame", "endgame")] [InlineData("Tolerance", "tolerance")]
    [InlineData("Stepper", "stepper")] [InlineData("Notes", "notes")] [InlineData("format", "format")]
    public void Identifiers_that_start_with_a_keyword_are_identifiers(string src, string expected) => Assert.Equal(expected, Lexical.Identifier.End().Parse(src));

    [Theory] [InlineData("If")] [InlineData("WEND")] [InlineData("step")] [InlineData("EndIf")] [InlineData("elseif")]
    public void A_bare_keyword_is_not_an_identifier(string src) => Assert.False(Lexical.Identifier.End().TryParse(src).WasSuccessful);

    [Theory] [InlineData("1abc")] [InlineData("_x")] [InlineData("")]
    public void An_identifier_starts_with_a_letter(string src) => Assert.False(Lexical.Identifier.TryParse(src).WasSuccessful);

    [Theory] [InlineData("End If")] [InlineData("end   if")] [InlineData("END\tIF")]
    public void Two_word_keywords_allow_any_blank_run(string src) => Assert.True(Lexical.Keyword("end if").End().TryParse(src).WasSuccessful);

    [Fact] public void Two_word_keyword_needs_a_blank_between_the_words() => Assert.False(Lexical.Keyword("end if").TryParse("endif").WasSuccessful);
    [Fact] public void Keyword_does_not_match_a_longer_word() => Assert.False(Lexical.Keyword("to").TryParse("total").WasSuccessful);
    [Fact] public void Keyword_does_not_match_before_an_underscore_or_digit() { Assert.False(Lexical.Keyword("to").TryParse("to_x").WasSuccessful); Assert.False(Lexical.Keyword("to").TryParse("to2").WasSuccessful); }
    [Fact] public void Keyword_matches_before_punctuation() => Assert.True(Lexical.Keyword("to").TryParse("TO(").WasSuccessful);

    [Fact] public void The_keyword_set_follows_toker_cpp()
    {
        foreach (var k in "dim goto gosub return exit if then else endif elseif while wend for to step next function type each local global field const select case default repeat until forever data read restore abs sgn mod pi true false int float str include new delete first last insert before after null object handle and or xor not shl shr sar".Split(' '))
            Assert.Contains(k, Lexical.Keywords);
        foreach (var c in new[] { "end", "stop", "print", "debuglog" })
            Assert.DoesNotContain(c, Lexical.Keywords);
    }

    [Theory] [InlineData("10", 10)] [InlineData("$FF", 255)] [InlineData("$ff", 255)] [InlineData("%101", 5)] [InlineData("$FFFFFFFF", -1)] [InlineData("0", 0)]
    public void Integer_literals(string src, int value) => Assert.Equal(value, Lexical.IntLiteral.End().Parse(src));

    [Theory] [InlineData("$")] [InlineData("%")] [InlineData("%2")] [InlineData("$g")]
    public void A_bare_sigil_is_not_an_integer(string src) => Assert.False(Lexical.IntLiteral.TryParse(src).WasSuccessful);

    [Theory] [InlineData("1.5", 1.5f)] [InlineData(".5", 0.5f)] [InlineData("2.", 2f)]
    public void Float_literals(string src, float value) => Assert.Equal(value, Lexical.FloatLiteral.End().Parse(src));

    [Fact] public void A_plain_integer_is_not_a_float() => Assert.False(Lexical.FloatLiteral.TryParse("12").WasSuccessful);

    [Fact] public void String_literal_keeps_latin1_and_semicolons() => Assert.Equal("café; not a comment", Lexical.StringLiteral.End().Parse("\"café; not a comment\""));
    [Fact] public void Empty_string_literal() => Assert.Equal("", Lexical.StringLiteral.End().Parse("\"\""));
    [Fact] public void Unterminated_string_runs_to_the_line_end_keeping_blanks()
    {
        var r = Lexical.StringLiteral.TryParse("\"abc  \nnext");
        Assert.True(r.WasSuccessful); Assert.Equal("abc  ", r.Value); Assert.Equal('\n', r.Remainder.Current);
    }
    [Fact] public void Unterminated_string_runs_to_the_end_of_input() => Assert.Equal("abc", Lexical.StringLiteral.End().Parse("\"abc"));
    [Fact] public void Unterminated_string_stops_at_a_carriage_return() => Assert.Equal("abc", Lexical.StringLiteral.Then(v => Lexical.LineEnd.Return(v)).Parse("\"abc\r\nx"));

    [Fact] public void Whitespace_eats_comments_but_not_the_line_end()
    {
        var r = Lexical.Ws.Then(_ => Lexical.LineEnd).TryParse("  \t ; comment © here\r\nx");
        Assert.True(r.WasSuccessful); Assert.Equal("x", r.Remainder.Source[r.Remainder.Position..]);
    }

    [Fact] public void Whitespace_may_be_empty() => Assert.True(Lexical.Ws.End().TryParse("").WasSuccessful);
    [Fact] public void A_comment_stops_at_a_lone_cr() => Assert.Equal("x", Lexical.Ws.Then(_ => Lexical.LineEnd).Then(_ => Parse.Char('x').Once().Text()).Parse("; hi\rx"));

    [Theory] [InlineData("\r\n")] [InlineData("\n")] [InlineData("\r")]
    public void All_three_line_endings(string end) => Assert.True(Lexical.LineEnd.End().TryParse(end).WasSuccessful);

    [Fact] public void Token_consumes_trailing_whitespace_and_comment()
    {
        var r = Lexical.Token(Parse.Char('a')).TryParse("a  ; c\nb");
        Assert.True(r.WasSuccessful); Assert.Equal("\nb", r.Remainder.Source[r.Remainder.Position..]);
    }

    [Theory] [InlineData("%", BlitzKind.Int)] [InlineData("#", BlitzKind.Float)] [InlineData("$", BlitzKind.String)] [InlineData("", BlitzKind.Unspecified)]
    public void Tags(string src, BlitzKind kind) => Assert.Equal(kind, Lexical.Tag.Parse(src).Kind);

    [Fact] public void Object_tag() => Assert.Equal(TypeTag.Object("enemy"), Lexical.Tag.Parse(".Enemy"));

    [Fact] public void A_percent_or_dollar_that_starts_a_literal_is_not_a_tag()
    {
        Assert.Equal(BlitzKind.Unspecified, Lexical.Tag.Parse("%101").Kind);
        Assert.Equal(BlitzKind.Unspecified, Lexical.Tag.Parse("$FF").Kind);
        Assert.Equal(BlitzKind.Int, Lexical.Tag.Parse("% 1").Kind);
    }

    [Fact] public void A_dot_before_a_digit_is_not_a_tag() => Assert.Equal(BlitzKind.Unspecified, Lexical.Tag.Parse(".5").Kind);
}
