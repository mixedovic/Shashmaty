using System;
using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>Пользовательские настройки Unity-клиента: масштаб и переназначаемые клавиши Windows.</summary>
    public static class GameSettings
    {
        private const string KeyUpPref = "shashmaty.key.up";
        private const string KeyDownPref = "shashmaty.key.down";
        private const string KeyLeftPref = "shashmaty.key.left";
        private const string KeyRightPref = "shashmaty.key.right";
        private const string KeyShiftPref = "shashmaty.key.shift";
        private const string ScalePref = "shashmaty.scale.percent";
        private const string UiScalePref = "shashmaty.ui.scale.percent";

        public static KeyCode KeyUp { get; private set; } = KeyCode.W;
        public static KeyCode KeyDown { get; private set; } = KeyCode.S;
        public static KeyCode KeyLeft { get; private set; } = KeyCode.A;
        public static KeyCode KeyRight { get; private set; } = KeyCode.D;
        public static KeyCode KeyShift { get; private set; } = KeyCode.LeftShift;
        public static int ScalePercent { get; private set; } = 100;
        /// <summary>Масштаб всего интерфейса. На Android ограничен 80–110%, чтобы HUD не обрезался.</summary>
        public static int UiScalePercent { get; private set; } = 100;

        public static void Load()
        {
            KeyUp = ReadKey(KeyUpPref, KeyCode.W);
            KeyDown = ReadKey(KeyDownPref, KeyCode.S);
            KeyLeft = ReadKey(KeyLeftPref, KeyCode.A);
            KeyRight = ReadKey(KeyRightPref, KeyCode.D);
            KeyShift = ReadKey(KeyShiftPref, KeyCode.LeftShift);
            ScalePercent = Mathf.Clamp(PlayerPrefs.GetInt(ScalePref, 100), 80, 130);
            int uiScale = PlayerPrefs.GetInt(UiScalePref, 100);
            UiScalePercent = Mathf.Clamp(uiScale, 80, UiScaleMax);
        }

        private static KeyCode ReadKey(string pref, KeyCode fallback)
        {
            int saved = PlayerPrefs.GetInt(pref, (int)fallback);
            KeyCode key = (KeyCode)saved;
            return saved > 0 && Enum.IsDefined(typeof(KeyCode), key) ? key : fallback;
        }

        public static void Save()
        {
            PlayerPrefs.SetInt(KeyUpPref, (int)KeyUp);
            PlayerPrefs.SetInt(KeyDownPref, (int)KeyDown);
            PlayerPrefs.SetInt(KeyLeftPref, (int)KeyLeft);
            PlayerPrefs.SetInt(KeyRightPref, (int)KeyRight);
            PlayerPrefs.SetInt(KeyShiftPref, (int)KeyShift);
            PlayerPrefs.SetInt(ScalePref, ScalePercent);
            PlayerPrefs.SetInt(UiScalePref, UiScalePercent);
            PlayerPrefs.Save();
        }

        public static void SetScalePercent(int percent)
        {
            ScalePercent = Mathf.Clamp(percent, 80, 130);
            Save();
        }

        private const int UiScaleMax = 110;
        public const int UiScaleMin = 80;
        public const int UiScaleMaximum = UiScaleMax;

        public static void SetUiScalePercent(int percent)
        {
            UiScalePercent = Mathf.Clamp(percent, UiScaleMin, UiScaleMax);
            Save();
        }

        public static KeyCode GetActionKey(int action)
        {
            switch (action)
            {
                case 0: return KeyUp;
                case 1: return KeyDown;
                case 2: return KeyLeft;
                case 3: return KeyRight;
                default: return KeyShift;
            }
        }

        public static void SetActionKey(int action, KeyCode key)
        {
            if (key == KeyCode.None) return;
            // Если клавиша уже занята другим действием — меняем назначения местами.
            for (int i = 0; i < 5; i++)
            {
                if (i == action || GetActionKey(i) != key) continue;
                KeyCode previous = GetActionKey(action);
                switch (i)
                {
                    case 0: KeyUp = previous; break;
                    case 1: KeyDown = previous; break;
                    case 2: KeyLeft = previous; break;
                    case 3: KeyRight = previous; break;
                    default: KeyShift = previous; break;
                }
                break;
            }
            switch (action)
            {
                case 0: KeyUp = key; break;
                case 1: KeyDown = key; break;
                case 2: KeyLeft = key; break;
                case 3: KeyRight = key; break;
                default: KeyShift = key; break;
            }
            Save();
        }
    }
}
