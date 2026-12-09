#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

using Rampastring.Tools;

namespace ClientCore
{
    /// <summary>
    /// Saves chat messages to monthly text files per conversation, like the FunkyFr3sh client did.
    /// </summary>
    public static class ChatLogger
    {
        private static readonly Encoding encoding = new UTF8Encoding(false);

        private static bool writeFailed;

        public static string ChatHistoryDirectory => SafePath.CombineDirectoryPath(ProgramConstants.ClientUserFilesPath, "ChatHistory");

        /// <summary>
        /// Saves a message if chat history saving is enabled. Stops saving for the session after a write error.
        /// </summary>
        /// <param name="conversation">The channel or private message partner name. Used in the file name.</param>
        /// <param name="dateTime">The date and time of the message.</param>
        /// <param name="senderName">The sender of the message, or null for system messages.</param>
        /// <param name="message">The message.</param>
        public static void Log(string conversation, DateTime dateTime, string? senderName, string message)
        {
            if (writeFailed || !UserINISettings.Instance.SaveChatHistory)
                return;

            try
            {
                Append(ChatHistoryDirectory, conversation, dateTime, senderName, message);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                writeFailed = true;
                Logger.Log("Failed to save chat history, disabling it for this session: " + ex.Message);
            }
        }

        /// <summary>
        /// Applies the chat history age and size limits.
        /// </summary>
        public static void PruneChatHistory()
        {
            // Chat history files are plain top-level files, so the game log rules fit them as is.
            GameLogManager.PruneGameLogs(new DirectoryInfo(ChatHistoryDirectory),
                UserINISettings.Instance.MaxChatHistoryAgeDays.Value,
                UserINISettings.Instance.MaxChatHistoryFolderSizeMB.Value,
                DateTime.UtcNow);
        }

        internal static void Append(string directory, string conversation, DateTime dateTime, string? senderName, string message)
        {
            Directory.CreateDirectory(directory);
            File.AppendAllText(Path.Combine(directory, GetFileName(conversation, dateTime)), FormatLine(dateTime, senderName, message) + Environment.NewLine, encoding);
        }

        internal static string GetFileName(string conversation, DateTime dateTime)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            string name = new string(conversation.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray()).Trim();

            if (name.Length == 0)
                name = "_";

            return name + dateTime.ToString("_yyyy_M", CultureInfo.InvariantCulture) + ".txt";
        }

        internal static string FormatLine(DateTime dateTime, string? senderName, string message)
        {
            string timestamp = "[" + dateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "] ";

            return string.IsNullOrEmpty(senderName)
                ? timestamp + message
                : timestamp + "<" + senderName + "> " + message;
        }
    }
}
