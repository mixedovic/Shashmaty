using System;
using System.Text;

namespace Shashmaty.Net
{
    /// <summary>Одно сообщение текстового чата комнаты.</summary>
    public sealed class ChatEntry
    {
        public string Sender;
        public string Text;
        /// <summary>UTC-время отправки в тиках; 0 — время неизвестно.</summary>
        public long UtcTicks;
        /// <summary>Локальная запись журнала ходов; в сетевую историю чата не отправляется.</summary>
        public bool IsMoveLog;

        public ChatEntry()
        {
        }

        public ChatEntry(string sender, string text, long utcTicks)
        {
            Sender = sender ?? string.Empty;
            Text = text ?? string.Empty;
            UtcTicks = utcTicks;
        }

        public string LocalTimeLabel()
        {
            if (UtcTicks <= 0) return string.Empty;
            try
            {
                return new DateTime(UtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm");
            }
            catch
            {
                return string.Empty;
            }
        }
    }

    public static class ChatRules
    {
        public const int MaxMessageLength = 300;
        public const int MaxHistory = 100;

        /// <summary>Однострочное сообщение: обрезаем края, схлопываем пробелы/переводы строк.</summary>
        public static bool TryNormalize(string input, out string result, out string error)
        {
            result = string.Empty;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(input))
            {
                error = "Сообщение пустое";
                return false;
            }
            var cleaned = new StringBuilder();
            bool previousSpace = false;
            foreach (char raw in input.Trim())
            {
                char c = char.IsControl(raw) ? ' ' : raw;
                if (char.IsWhiteSpace(c))
                {
                    if (!previousSpace) cleaned.Append(' ');
                    previousSpace = true;
                    continue;
                }
                previousSpace = false;
                cleaned.Append(c);
            }
            string value = cleaned.ToString().Trim();
            if (value.Length == 0)
            {
                error = "Сообщение пустое";
                return false;
            }
            if (value.Length > MaxMessageLength)
            {
                error = "Сообщение длиннее " + MaxMessageLength + " символов";
                return false;
            }
            result = value;
            return true;
        }
    }
}
