using System.Text;

namespace Shashmaty.Net
{
    /// <summary>Вход по никнейму без регистрации; у LAN-комнаты может быть свой необязательный пароль.</summary>
    public static class NicknameRules
    {
        public const int MinLength = 2;
        public const int MaxLength = 16;

        public static bool TryNormalize(string input, out string result, out string error)
        {
            result = string.Empty;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(input))
            {
                error = "Введите никнейм";
                return false;
            }

            // Убираем управляющие символы и схлопываем пробелы.
            var cleaned = new StringBuilder();
            bool previousSpace = false;
            foreach (char raw in input.Trim())
            {
                char c = raw;
                if (char.IsControl(c))
                {
                    error = "Никнейм содержит недопустимые символы";
                    return false;
                }
                if (char.IsWhiteSpace(c))
                {
                    if (!previousSpace)
                    {
                        cleaned.Append(' ');
                    }
                    previousSpace = true;
                    continue;
                }
                previousSpace = false;
                bool allowed = char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' ';
                if (!allowed)
                {
                    error = "Можно использовать буквы, цифры, пробел, дефис и _";
                    return false;
                }
                cleaned.Append(c);
            }

            result = cleaned.ToString();
            if (result.Length < MinLength)
            {
                error = "Никнейм должен содержать от 2 до 16 символов";
                result = string.Empty;
                return false;
            }
            if (result.Length > MaxLength)
            {
                error = "Никнейм должен содержать от 2 до 16 символов";
                result = string.Empty;
                return false;
            }
            return true;
        }

        /// <summary>Нормализация ника, пришедшего по сети. При ошибке возвращает false.</summary>
        public static bool TryNormalizeRemote(string input, out string result)
        {
            string error;
            return TryNormalize(input, out result, out error);
        }
    }
}
