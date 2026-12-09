using System;
using System.IO;

using Xunit;

namespace ClientCore.Tests;

/// <summary>Tests the chat history files in a temporary directory.</summary>
public sealed class ChatLoggerTests : IDisposable
{
    private static readonly DateTime messageTime = new(2026, 12, 9, 6, 38, 47);

    private readonly string directory = Path.Combine(Path.GetTempPath(), "ChatLoggerTests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, true);
    }

    [Fact]
    public void FormatsUserAndSystemMessages()
    {
        Assert.Equal("[2026-12-09 06:38:47] <Rampastring> hi", ChatLogger.FormatLine(messageTime, "Rampastring", "hi"));
        Assert.Equal("[2026-12-09 06:38:47] Rampastring has joined General Chat.",
            ChatLogger.FormatLine(messageTime, null, "Rampastring has joined General Chat."));
    }

    [Fact]
    public void NamesFilesPerConversationAndMonth()
    {
        Assert.Equal("General Chat_2026_12.txt", ChatLogger.GetFileName("General Chat", messageTime));
        Assert.Equal("#cncnet_2026_1.txt", ChatLogger.GetFileName("#cncnet", new DateTime(2026, 1, 31)));
        Assert.Equal("a_b_2026_12.txt", ChatLogger.GetFileName("a/b", messageTime));
        Assert.Equal("__2026_12.txt", ChatLogger.GetFileName("  ", messageTime));
    }

    [Fact]
    public void AppendsMessagesToTheConversationFile()
    {
        ChatLogger.Append(directory, "Rampastring", messageTime, "Rampastring", "hi");
        ChatLogger.Append(directory, "Rampastring", messageTime, "Me", "héllo");

        string path = Path.Combine(directory, "Rampastring_2026_12.txt");
        string[] lines = File.ReadAllLines(path);

        Assert.NotEqual(0xEF, File.ReadAllBytes(path)[0]);

        Assert.Equal(new[] { "[2026-12-09 06:38:47] <Rampastring> hi", "[2026-12-09 06:38:47] <Me> héllo" }, lines);
        Assert.Single(Directory.GetFiles(directory));
    }
}
