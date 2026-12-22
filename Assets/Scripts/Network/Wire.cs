using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Shashmaty.Net
{
    /// <summary>Пакет прикладного протокола: тип и строковые поля.</summary>
    public sealed class NetPacket
    {
        public readonly string Type;
        public readonly string[] Fields;

        public NetPacket(string type, params string[] fields)
        {
            Type = type ?? string.Empty;
            Fields = fields ?? new string[0];
        }

        public string Get(int index)
        {
            return index >= 0 && index < Fields.Length ? Fields[index] : string.Empty;
        }

        public int GetInt(int index, int fallback = 0)
        {
            int value;
            return int.TryParse(Get(index), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value : fallback;
        }

        public long GetLong(int index, long fallback = 0)
        {
            long value;
            return long.TryParse(Get(index), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value : fallback;
        }

        public bool GetBool(int index)
        {
            return Get(index) == "1";
        }

        public float GetFloat(int index, float fallback = 0f)
        {
            float value;
            return float.TryParse(Get(index), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                ? value : fallback;
        }

        public override string ToString()
        {
            return Type + "(" + Fields.Length + ")";
        }
    }

    /// <summary>
    /// Текстовый кадр протокола: «ТИП|поле|поле…». Спецсимволы экранируются, поэтому
    /// в полях допустимы переводы строк (журнал ходов) и кириллица.
    /// </summary>
    public static class Wire
    {
        public static string Encode(NetPacket packet)
        {
            var sb = new StringBuilder();
            sb.Append(Escape(packet.Type));
            for (int i = 0; i < packet.Fields.Length; i++)
            {
                sb.Append('|');
                sb.Append(Escape(packet.Fields[i] ?? string.Empty));
            }
            sb.Append('\n');
            return sb.ToString();
        }

        public static bool TryDecode(string line, out NetPacket packet)
        {
            packet = null;
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }
            var fields = new List<string>();
            var current = new StringBuilder();
            bool hasAny = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\')
                {
                    if (i + 1 >= line.Length)
                    {
                        return false;
                    }
                    char e = line[++i];
                    if (e == 'p') current.Append('|');
                    else if (e == 'n') current.Append('\n');
                    else if (e == 'r') current.Append('\r');
                    else if (e == '\\') current.Append('\\');
                    else current.Append(e);
                    hasAny = true;
                }
                else if (c == '|')
                {
                    fields.Add(current.ToString());
                    current.Length = 0;
                    hasAny = true;
                }
                else
                {
                    current.Append(c);
                    hasAny = true;
                }
            }
            if (!hasAny || fields.Count == 0)
            {
                return false;
            }
            fields.Add(current.ToString());
            string type = fields[0];
            fields.RemoveAt(0);
            packet = new NetPacket(type, fields.ToArray());
            return type.Length > 0;
        }

        private static string Escape(string value)
        {
            var sb = new StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '|': sb.Append("\\p"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }
}
