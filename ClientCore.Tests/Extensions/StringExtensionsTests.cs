using ClientCore.Extensions;

using Xunit;

namespace ClientCore.Tests.Extensions;

public class StringExtensionsTests
{
    [Theory]
    [InlineData("@Rampastring hello", true)]
    [InlineData("hello @rampastring", true)]
    [InlineData("hey @Rampastring, you there?", true)]
    [InlineData("(@Rampastring)", true)]
    [InlineData("Rampastring hello", false)]
    [InlineData("@Rampastring2 hello", false)]
    [InlineData("@Rampastring_ hello", false)]
    [InlineData("mail@Rampastring.com", false)]
    [InlineData("", false)]
    public void MentionsUser_DetectsMention(string text, bool expected)
    {
        Assert.Equal(expected, text.MentionsUser("Rampastring"));
    }

    [Fact]
    public void MentionsUser_HandlesNickSpecialCharacters()
    {
        Assert.True("ping @[Ra]mp| now".MentionsUser("[Ra]mp|"));
        Assert.False("ping @[Ra]mp|x now".MentionsUser("[Ra]mp|"));
    }

    [Fact]
    public void MentionsUser_TreatsEveryAllowedNicknameCharacterAsPartOfName()
    {
        foreach (char c in ProgramConstants.NICKNAME_ALLOWED_CHARACTERS)
        {
            Assert.False($"@Rampastring{c} hello".MentionsUser("Rampastring"), $"Trailing '{c}'");
            Assert.False($"{c}@Rampastring hello".MentionsUser("Rampastring"), $"Leading '{c}'");
        }
    }
}
