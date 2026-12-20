using Xunit;

namespace ClientCore.Tests;

public class NicknameCompleterTests
{
    private static readonly string[] Nicks = { "Rampastring", "rando", "Bob", "Ramp[x]" };

    private static (string Text, int Cursor) Complete(NicknameCompleter completer, string text, int cursor)
    {
        Assert.True(completer.TryComplete(text, cursor, Nicks, out string newText, out int newCursor));
        return (newText, newCursor);
    }

    [Fact]
    public void CompletesAtLineStartWithColon()
    {
        var result = Complete(new NicknameCompleter(), "bo", 2);

        Assert.Equal(("Bob: ", 5), result);
    }

    [Fact]
    public void CompletesMidLineWithSpace()
    {
        var result = Complete(new NicknameCompleter(), "hi bo", 5);

        Assert.Equal(("hi Bob ", 7), result);
    }

    [Fact]
    public void KeepsAtSign()
    {
        Assert.Equal(("@Bob ", 5), Complete(new NicknameCompleter(), "@bo", 3));
        Assert.Equal(("hey @Bob ", 9), Complete(new NicknameCompleter(), "hey @bo", 7));
    }

    [Fact]
    public void CyclesThroughSortedMatchesAndWraps()
    {
        var completer = new NicknameCompleter();

        var first = Complete(completer, "hi ra", 5);
        var second = Complete(completer, first.Text, first.Cursor);
        var third = Complete(completer, second.Text, second.Cursor);
        var fourth = Complete(completer, third.Text, third.Cursor);

        Assert.Equal("hi Rampastring ", first.Text);
        Assert.Equal("hi Ramp[x] ", second.Text);
        Assert.Equal("hi rando ", third.Text);
        Assert.Equal("hi Rampastring ", fourth.Text);
    }

    [Fact]
    public void KeepsTextAfterCursor()
    {
        var completer = new NicknameCompleter();

        var first = Complete(completer, "hi bo and you", 5);
        Assert.Equal(("hi Bob  and you", 7), first);
    }

    [Fact]
    public void StartsNewCycleWhenTextChanged()
    {
        var completer = new NicknameCompleter();

        var first = Complete(completer, "ra", 2);
        var afterEdit = Complete(completer, first.Text + "bo", first.Text.Length + 2);

        Assert.Equal("Rampastring: Bob ", afterEdit.Text);
    }

    [Fact]
    public void ResetStartsNewCycle()
    {
        var completer = new NicknameCompleter();

        var first = Complete(completer, "@ra", 3);
        completer.Reset();

        Assert.False(completer.TryComplete(first.Text, first.Cursor, Nicks, out _, out _));
    }

    [Theory]
    [InlineData("zz", 2)]
    [InlineData("", 0)]
    [InlineData("hi ", 3)]
    public void DoesNothingWithoutMatch(string text, int cursor)
    {
        var completer = new NicknameCompleter();

        Assert.False(completer.TryComplete(text, cursor, Nicks, out string newText, out int newCursor));
        Assert.Equal((text, cursor), (newText, newCursor));
    }

    [Fact]
    public void BareAtSignCyclesAllNicks()
    {
        Assert.Equal(("@Bob ", 5), Complete(new NicknameCompleter(), "@", 1));
    }
}
