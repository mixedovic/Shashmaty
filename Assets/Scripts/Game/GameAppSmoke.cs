using System;
using System.Collections;
using System.IO;
using System.Text;
using Shashmaty.Core;
using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>
    /// Необязательный автоматический прогон Unity-билда: Shashmaty.exe -smoke &lt;папка&gt;.
    /// Проверяет экраны, старт партии, выбор, два хода и журнал, сохраняет скриншоты и отчёт.
    /// Не влияет на обычный запуск — код выполняется только при наличии аргумента -smoke.
    /// </summary>
    public sealed partial class GameApp
    {
        private string _smokeDirectory;

        private void StartSmokeIfRequested()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-smoke", StringComparison.OrdinalIgnoreCase))
                {
                    _smokeDirectory = args[i + 1];
                    StartCoroutine(RunSmokeRoutine());
                    return;
                }
            }
        }

        /// <summary>
        /// В C# нельзя использовать yield внутри try/catch, поэтому вложенный итератор
        /// прокручивается вручную, а ошибки перехватываются снаружи.
        /// </summary>
        private IEnumerator RunSmokeRoutine()
        {
            var report = new StringBuilder();
            int failures = 0;
            Action<bool, string> check = (ok, message) =>
            {
                report.AppendLine((ok ? "PASS  " : "FAIL  ") + message);
                if (!ok) failures++;
            };
            try
            {
                Directory.CreateDirectory(_smokeDirectory);
            }
            catch (Exception ex)
            {
                failures++;
                report.AppendLine("EXCEPTION " + ex);
            }
            IEnumerator steps = RunSmokeSteps(check);
            while (failures == 0)
            {
                bool moved;
                try
                {
                    moved = steps.MoveNext();
                }
                catch (Exception ex)
                {
                    failures++;
                    report.AppendLine("EXCEPTION " + ex);
                    break;
                }
                if (!moved) break;
                yield return steps.Current;
            }
            report.AppendLine(failures == 0 ? "UNITY SMOKE OK" : "UNITY SMOKE FAILED: " + failures);
            try
            {
                File.WriteAllText(Path.Combine(_smokeDirectory, "unity-smoke-result.txt"), report.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Smoke report write failed: " + ex.Message);
            }
            Debug.Log("Shashmaty Unity smoke: " + (failures == 0 ? "OK" : failures + " failure(s)"));
            Application.Quit(failures == 0 ? 0 : 1);
        }

        private IEnumerator RunSmokeSteps(Action<bool, string> check)
        {
            _hud.ShowToast("Автопроверка Unity-сборки…", false, 0.4f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return CaptureSmoke("u01-login.png");
            check(_screen == AppScreen.Login, "открыт экран входа");
            check(_login != null && _stage != null && _board != null, "3D-сцена и UI созданы");

            OnLoginSubmit("Александр");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return CaptureSmoke("u02-lobby.png");
            check(_screen == AppScreen.Lobby, "вход по никнейму ведёт в лобби");
            check(_nickname == "Александр", "никнейм нормализован и сохранён");

            OnStartLocal();
            yield return new WaitForSecondsRealtime(0.7f);
            yield return CaptureSmoke("u03-game-start.png");
            check(_screen == AppScreen.Game && _engine != null && _snapshot != null, "локальная партия началась");
            int pieces = 0;
            if (_snapshot != null)
            {
                for (int i = 0; i < BoardGeometry.Size; i++)
                {
                    if (_snapshot.PieceCodes[i] != 0) pieces++;
                }
            }
            check(pieces == 48, "на доске 48 фигур (получено " + pieces + ")");
            check(_snapshot != null && _snapshot.SideToMove == PlayerColor.White, "первый ход — за светлыми");

            // Клик по пустой клетке e5 (индекс 32) игнорируется: выбора нет, запрос не уходит.
            RequestSelect(32);
            yield return null;
            check(_snapshot != null && _snapshot.SelectedIndex == -1, "выбор пустой клетки игнорируется");

            // Белая шашка b4 (x=1, y=3 → индекс 25) идёт на a5 (x=0, y=4 → индекс 32).
            RequestSelect(25);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return CaptureSmoke("u04-selected.png");
            check(_snapshot != null && _snapshot.SelectedIndex == 25, "шашка b4 выбрана");
            check(_snapshot != null && _snapshot.Allowed.Length == 2, "подсвещены два законных хода b4");
            int pieceId = _snapshot != null && _snapshot.SelectedIndex >= 0 ? _snapshot.PieceIds[_snapshot.SelectedIndex] : -1;
            check(pieceId > 0, "у выбранной шашки есть сетевой id");
            bool stepped = RequestStep(25, 32, pieceId);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return CaptureSmoke("u05-after-move1.png");
            check(stepped, "шаг b4–a5 принят движком");
            check(_snapshot != null && _snapshot.SideToMove == PlayerColor.Black, "ход перешёл тёмным");
            check(_snapshot != null && _snapshot.Log.Length == 1, "в журнале один ход");
            check(_snapshot != null && _snapshot.PieceCodes[32] != 0 && _snapshot.PieceCodes[25] == 0,
                "шашка переместилась на a5");

            // Чёрная шашка c9 (x=2, y=8 → индекс 66) идёт на b8 (x=1, y=7 → индекс 57).
            RequestSelect(66);
            yield return new WaitForSecondsRealtime(0.3f);
            check(_snapshot != null && _snapshot.SelectedIndex == 66, "тёмная шашка c9 выбрана");
            int blackId = _snapshot != null && _snapshot.SelectedIndex >= 0 ? _snapshot.PieceIds[_snapshot.SelectedIndex] : -1;
            bool steppedBlack = RequestStep(66, 57, blackId);
            yield return new WaitForSecondsRealtime(0.45f);
            yield return CaptureSmoke("u06-after-move2.png");
            check(steppedBlack, "шаг c9–b8 принят движком");
            check(_snapshot != null && _snapshot.SideToMove == PlayerColor.White, "ход снова у светлых");
            check(_snapshot != null && _snapshot.Log.Length == 2, "в журнале два хода");
            check(_snapshot != null && _snapshot.PieceCodes[57] != 0 && _snapshot.PieceCodes[66] == 0,
                "чёрная шашка переместилась на b8");
            check(_snapshot != null && _snapshot.SelectedIndex == -1, "после хода выбор снят");

            // Проверка обработки недопустимого шага (тот же путь, что использует ввод при неверной клетке).
            bool invalidRejected = !RequestStep(66, 25, blackId);
            check(invalidRejected, "недопустимый шаг отклонён");
            check(_snapshot != null && _snapshot.Log.Length == 2 && _snapshot.SideToMove == PlayerColor.White,
                "состояние партии не изменилось после недопустимого шага");
        }

        private IEnumerator CaptureSmoke(string fileName)
        {
            string path = Path.Combine(_smokeDirectory, fileName);
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            // Даём кадру отрендериться и файлу — записаться.
            yield return new WaitForEndOfFrame();
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }
}
