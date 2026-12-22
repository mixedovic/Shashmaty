using System;
using System.Text;

namespace Shashmaty.Net
{
    /// <summary>Настройки комнаты, которые задаёт хост в форме «Создать комнату».</summary>
    public sealed class RoomSettings
    {
        public string RoomName = "Комната";
        public string Password = string.Empty;
        public bool TimerEnabled;
        public int TimerMinutes = 10;
        public bool CatapultEnabled;
        /// <summary>Второй игрок — компьютер (чёрные). Доступно в оффлайн и сетевой игре.</summary>
        public bool BotEnabled;
        /// <summary>Разрешить третьему подключившемуся смотреть партию и писать в чат. Только сеть.</summary>
        public bool ObserverEnabled;

        public bool HasPassword { get { return !string.IsNullOrEmpty(Password); } }

        public int TimerTotalMs
        {
            get { return TimerEnabled ? TimerMinutes * 60 * 1000 : 0; }
        }

        public RoomSettings Clone()
        {
            return new RoomSettings
            {
                RoomName = RoomName ?? string.Empty,
                Password = Password ?? string.Empty,
                TimerEnabled = TimerEnabled,
                TimerMinutes = TimerMinutes,
                CatapultEnabled = CatapultEnabled,
                BotEnabled = BotEnabled,
                ObserverEnabled = ObserverEnabled
            };
        }
    }

    /// <summary>Проверка названия комнаты, пароля и допустимых значений таймера.</summary>
    public static class RoomRules
    {
        public const int MaxRoomNameLength = 24;
        public const int MaxPasswordLength = 32;

        public static bool IsAllowedTimerMinutes(int minutes)
        {
            return minutes == 5 || minutes == 10 || minutes == 15 || minutes == 20;
        }

        public static bool TryNormalizeRoomName(string input, out string result, out string error)
        {
            result = string.Empty;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(input))
            {
                error = "Введите название комнаты";
                return false;
            }
            var cleaned = new StringBuilder();
            bool previousSpace = false;
            foreach (char raw in input.Trim())
            {
                if (char.IsControl(raw))
                {
                    error = "Название содержит недопустимые символы";
                    return false;
                }
                if (char.IsWhiteSpace(raw))
                {
                    if (!previousSpace) cleaned.Append(' ');
                    previousSpace = true;
                    continue;
                }
                previousSpace = false;
                bool allowed = char.IsLetterOrDigit(raw) || raw == ' ' || raw == '-' || raw == '_' || raw == '.';
                if (!allowed)
                {
                    error = "В названии можно использовать буквы, цифры, пробел, дефис, точку и _";
                    return false;
                }
                cleaned.Append(raw);
            }
            result = cleaned.ToString();
            if (result.Length < 1 || result.Length > MaxRoomNameLength)
            {
                error = "Название комнаты должно содержать от 1 до " + MaxRoomNameLength + " символов";
                result = string.Empty;
                return false;
            }
            return true;
        }

        public static bool TryNormalizePassword(string input, out string result, out string error)
        {
            result = string.Empty;
            error = string.Empty;
            string value = (input ?? string.Empty).Trim();
            if (value.Length == 0)
            {
                return true;
            }
            if (value.Length > MaxPasswordLength)
            {
                error = "Пароль не должен превышать " + MaxPasswordLength + " символов";
                return false;
            }
            foreach (char c in value)
            {
                if (char.IsControl(c))
                {
                    error = "Пароль содержит недопустимые символы";
                    return false;
                }
            }
            result = value;
            return true;
        }
    }
}
