using Dassie.Syntax.Helpers;

namespace Dassie.Tests.Syntax.Helpers;

public class LiteralParserTests
{
    public static TheoryData<string, object> ParseInteger_Tests_TestData => new()
    {
        { "5", 5 },
        { "30s", (short)30 },
        { "0b1101un", (nuint)0b1101 },
        { "0xABCUL", 0xABCUL },
        { "1'2'3sB", (sbyte)123 },
        { "0b", (byte)0 },
        { "0B", (byte)0 }
    };

    [Theory]
    [MemberData(nameof(ParseInteger_Tests_TestData))]
    public static void ParseInteger_Tests(string literal, object expected)
    {
        Assert.Equal(expected, LiteralParser.ParseInteger(literal));
    }

    [Theory]
    [InlineData("50", 50d)]
    [InlineData("3.14s", 3.14f)]
    [InlineData("1'2'3.56'7", 123.567)]
    public static void ParseReal_Tests(string literal, object expected)
    {
        Assert.Equal(expected, LiteralParser.ParseReal(literal));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public static void ParseBoolean_Tests(string literal, bool expected)
    {
        Assert.Equal(expected, LiteralParser.ParseBoolean(literal));
    }

    [Theory]
    [InlineData("'A'", 'A')]
    [InlineData("'^''", '\'')]
    [InlineData("'^U00000041'", '\U00000041')]
    public static void ParseCharacter_Tests(string literal, char expected)
    {
        Assert.Equal(expected, LiteralParser.ParseCharacter(literal));
    }
}