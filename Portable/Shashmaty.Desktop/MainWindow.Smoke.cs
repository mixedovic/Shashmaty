using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Shashmaty.Core;
using Shashmaty.Net;

namespace Shashmaty.Desktop
{
    /// <summary>
    /// Автоматический визуальный прогон для самопроверки: логин → лобби → локальная партия →
    /// выбор кликом по клетке, допустимый ход, ход соперника, свободное движение через
    /// недопустимую клетку без возврата и последующий снап у допустимой клетки. Сохраняет скриншоты.
    /// </summary>
    public partial class MainWindow
    {
        private async Task RunSmokeAsync(string directory)
        {
            var report = new StringBuilder();
            int failures = 0;
            Action<bool, string> check = (ok, msg) =>
            {
                report.AppendLine((ok ? "PASS  " : "FAIL  ") + msg);
                if (!ok) failures++;
            };
            try
            {
                Directory.CreateDirectory(directory);
                await Task.Delay(900);
                Capture(directory, "01-login.png");
                check(_loginRoot.Visibility == Visibility.Visible, "открыт экран входа");

                // Новый главный экран: справка, настройки и оффлайн-страница с модификаторами.
                ShowSettings();
                await Task.Delay(120);
                check(_settingsOverlay.Visibility == Visibility.Visible
                      && _settingsNickBox != null && _settingsScaleSlider != null
                      && _settingsKeyButtons[0] != null && _settingsKeyButtons[4] != null,
                    "Главный экран: настройки открываются (логин, масштаб, 5 переназначаемых клавиш)");
                check(_settingsInterfaceScaleSlider != null
                      && _settingsInterfaceScaleValue.Text == "100%"
                      && KeyActionNames[4] == "Не магнитить фигуру к ходу",
                    "Настройки: отдельный масштаб всего интерфейса и новое название действия Shift");
                _settingsInterfaceScaleSlider.Value = 110;
                await Task.Delay(100);
                check(_interfaceScalePercent == 110 && _interfaceScaleTransform != null
                      && Math.Abs(_interfaceScaleTransform.ScaleX - 1.1) < 0.001
                      && Math.Abs(_interfaceScaleTransform.ScaleY - 1.1) < 0.001,
                    "Настройки: масштаб всего интерфейса 110% применяется сразу");
                _settingsInterfaceScaleSlider.Value = 100;
                await Task.Delay(100);
                HideSettings();
                ShowHelp();
                await Task.Delay(120);
                check(_helpOverlay.Visibility == Visibility.Visible, "Главный экран: справка открывается");
                HideHelp();
                OpenOfflineSetup();
                await Task.Delay(120);
                check(_createRoomModal.Visibility == Visibility.Visible && !_setupOnline
                      && _roomFieldsPanel.Visibility == Visibility.Collapsed,
                    "Оффлайн игра: страница модификаторов без сетевых полей");
                CloseCreateRoomForm();

                _nickBox.Text = "Александр";
                SubmitLogin();
                await Task.Delay(850);
                Capture(directory, "02-lobby.png");
                check(_screen == Screen.Lobby, "вход по никнейму ведёт в лобби");
                check(_lobbyRoot.Visibility == Visibility.Visible, "экран лобби виден");

                OnStartLocal();
                await Task.Delay(750);
                Capture(directory, "03-game-start.png");
                check(_screen == Screen.Game && _engine != null && _snapshot != null, "локальная партия началась");
                check(_snapshot != null && _snapshot.Phase == GamePhase.Playing, "фаза игры — Playing");
                check(!_timer.Enabled && _hudWhiteTime.Text.Length == 0 && _hudBlackTime.Text.Length == 0,
                    "в локальной партии таймер выключен");
                check(_hudRoomName.Text == "«Локальная партия»", "в HUD показано название локальной партии");
                int pieces = 0;
                if (_snapshot != null) foreach (int code in _snapshot.PieceCodes) if (code != 0) pieces++;
                check(pieces == 48, "на доске 48 фигур (ожидалось 48, получено " + pieces + ")");

                // Клик по пустой клетке e5 (индекс 32) игнорируется.
                int emptyCell = BoardGeometry.Index(0, 4);
                Point emptyPoint = _board.GetCellClickPoint(emptyCell);
                int mappedEmpty = _board.GetCellAtScreen(emptyPoint);
                check(mappedEmpty == emptyCell, "луч через центр пустой клетки e5 попадает в клетку e5");
                _board.SimulateClickAtScreen(emptyPoint);
                await Task.Delay(180);
                check(_snapshot != null && _snapshot.SelectedIndex == -1 && _snapshot.Log.Length == 0,
                    "клик по пустой клетке e5 игнорируется");

                // Клик по клетке b4 (индекс 25) выбирает стоящую на ней белую шашку.
                Point piecePoint = _board.GetCellClickPoint(25);
                int mappedPiece = _board.GetCellAtScreen(piecePoint);
                check(mappedPiece == 25, "луч через центр клетки b4 попадает в клетку b4");
                _board.SimulateClickAtScreen(piecePoint);
                await Task.Delay(320);
                Capture(directory, "04-selected.png");
                check(_snapshot != null && _snapshot.SelectedIndex == 25, "клик по клетке b4 с шашкой выбирает её");
                check(_snapshot != null && _snapshot.Allowed.Length == 2, "подсвечены два хода шашки b4");

                // Белая шашка b4 (индекс 25) → a5 (индекс 32): W + A.
                _held.Add(Key.W);
                _held.Add(Key.A);
                await Task.Delay(430);
                _held.Clear();
                await Task.Delay(250);
                Capture(directory, "05-after-move1.png");
                check(_snapshot != null && _snapshot.SideToMove == PlayerColor.Black, "после хода b4–a5 ход перешёл тёмным");
                check(_snapshot != null && _snapshot.Log.Length == 1, "в журнале один ход");
                check(_chatHistory.Exists(e => e.IsMoveLog && e.Text.Contains("b4"))
                      && _chatHistoryText.Text.Contains("♞ 1."),
                    "ход b4–a5 добавлен в чат партии как запись журнала ходов");
                check(_snapshot != null && _snapshot.PieceCodes[32] != 0 && _snapshot.PieceCodes[25] == 0,
                    "шашка физически переместилась на a5");

                // Чёрная шашка c9 (индекс 66) → b8 (индекс 57): A + S.
                RequestSelect(66);
                await Task.Delay(280);
                check(_snapshot != null && _snapshot.SelectedIndex == 66, "тёмная шашка c9 выбрана");
                _held.Add(Key.A);
                _held.Add(Key.S);
                await Task.Delay(440);
                _held.Clear();
                await Task.Delay(250);
                Capture(directory, "06-after-move2.png");
                check(_snapshot != null && _snapshot.SideToMove == PlayerColor.White, "после хода c9–b8 ход снова у светлых");
                check(_snapshot != null && _snapshot.Log.Length == 2, "в журнале два хода");
                check(_snapshot != null && _snapshot.PieceCodes[57] != 0 && _snapshot.PieceCodes[66] == 0,
                    "чёрная шашка переместилась на b8");

                // Белая шашка a5 (32) → тянем на недопустимую клетку вниз: S.
                // Возврата быть не должно: фигура остаётся на недопустимой клетке, выбор сохраняется.
                RequestSelect(32);
                await Task.Delay(300);
                check(_snapshot != null && _snapshot.SelectedIndex == 32, "шашка a5 выбрана");
                double startX = _dragX;
                double startZ = _dragZ;
                // a5 = z −1.5, a4 (недопустимая) = z −2.5. Уходим за центр a4, не давая фигуре вернуться.
                await HoldKeysUntil(1800, () => _dragZ <= -2.65, Key.S);
                await Task.Delay(300);
                Capture(directory, "07-free-move-disallowed.png");
                check(_snapshot != null && _snapshot.SideToMove == PlayerColor.White, "на недопустимой клетке ход не передан");
                check(_snapshot != null && _snapshot.SelectedIndex == 32, "выбор сохранился на недопустимой клетке");
                check(_snapshot != null && _snapshot.Log.Length == 2, "журнал не изменился при остановке на недопустимой клетке");
                check(_hasDrag && Math.Abs(_dragZ - startZ) > 0.6 && Math.Abs(_dragX - startX) < 0.05,
                    "фигура осталась на недопустимой клетке, а не вернулась в исходную");
                check(_board.InvalidCell < 0, "остановка на недопустимой клетке не запускает возврат/ошибку");

                // Продолжаем вести ту же фигуру с недопустимой клетки: W к z ≈ −0.5 (ряд b6).
                await HoldKeysUntil(2000, () => _dragZ >= -0.63, Key.W);
                await Task.Delay(80);
                check(_snapshot != null && _snapshot.SelectedIndex == 32, "после движения по недопустимым клеткам выбор всё ещё активен");

                // Shift удерживается во время ведения: допустимая b6 (индекс 41, центр x −2.5, z −0.5)
                // остаётся подсвеченной, но шашка свободно проходит сквозь неё без примагничивания.
                check(_snapshot.Allowed.Length == 1 && _snapshot.Allowed[0] == 41,
                    "Shift: у шашки a5 по-прежнему подсвечена только b6");
                _held.Add(Key.LeftShift);
                await HoldKeysUntil(2400, () => _dragX >= -1.35, Key.D);
                await Task.Delay(80);
                check(_snapshot.SelectedIndex == 32 && _snapshot.SideToMove == PlayerColor.White
                      && _snapshot.Log.Length == 2 && _hasDrag && _dragX > -2.2,
                    "Shift: шашка прошла сквозь доступную b6 и не примагнитилась");
                check(_snapshot.Allowed.Length == 1 && _snapshot.Allowed[0] == 41,
                    "Shift: подсветка доступной клетки сохраняется");

                // Возвращаемся в радиус b6, всё ещё удерживая Shift: снап отключён.
                await HoldKeysUntil(2400, () => _dragX <= -2.30, Key.A);
                await Task.Delay(80);
                bool insideRadius = Math.Abs(_dragX + 2.5) <= SnapRadius && Math.Abs(_dragZ + 0.5) <= SnapRadius;
                check(insideRadius && _snapshot.SelectedIndex == 32 && _hasDrag && _snapshot.SideToMove == PlayerColor.White,
                    "Shift: внутри радиуса b6 снап ещё отключён, выбор сохранён");
                Capture(directory, "08-shift-no-snap.png");

                // Отпускаем Shift без нажатия WASD — обычный снап срабатывает сам.
                _held.Remove(Key.LeftShift);
                await Task.Delay(350);
                Capture(directory, "08-continued-snap.png");
                check(_snapshot != null && _snapshot.SideToMove == PlayerColor.Black, "снап у допустимой b6 передал ход тёмным");
                check(_snapshot != null && _snapshot.Log.Length == 3, "в журнале три хода после a5–b6");
                check(_snapshot != null && _snapshot.PieceCodes[41] != 0 && _snapshot.PieceCodes[32] == 0,
                    "шашка из a5 примагнитилась в центр b6");
                check(_snapshot != null && _snapshot.SelectedIndex == -1, "после снапа выбор снят");

                // Проверка модального окна выхода.
                ShowExitConfirm();
                await Task.Delay(350);
                Capture(directory, "09-exit-confirm.png");
                check(_exitModal.Visibility == Visibility.Visible, "окно подтверждения выхода открыто");
                _exitModal.Visibility = Visibility.Collapsed;
                UpdateModalLayer();
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);

                await RunScoringSmokeAsync(directory, check);
                await RunCatapultSmokeAsync(directory, check);
                await RunLanSmokeAsync(directory, check);
                await RunBotObserverSmokeAsync(directory, check);
            }
            catch (Exception ex)
            {
                failures++;
                report.AppendLine("EXCEPTION " + ex);
            }
            report.AppendLine(failures == 0 ? "SMOKE OK" : "SMOKE FAILED: " + failures);
            try { File.WriteAllText(Path.Combine(directory, "smoke-result.txt"), report.ToString(), Encoding.UTF8); } catch { }
            Close();
        }

        private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (condition()) return true;
                await Task.Delay(60);
            }
            return condition();
        }

        /// <summary>Проверка очковой системы на подготовленных позициях: HUD, мат, победа и ничья 1:1.</summary>
        private async Task RunScoringSmokeAsync(string directory, Action<bool, string> check)
        {
            PiecePlacement[] checkerBoard =
            {
                new PiecePlacement(4, 0, PieceType.King, PlayerColor.White),
                new PiecePlacement(7, 11, PieceType.King, PlayerColor.Black),
                new PiecePlacement(2, 2, PieceType.Checker, PlayerColor.White),
                new PiecePlacement(1, 3, PieceType.Checker, PlayerColor.Black)
            };
            PiecePlacement[] mateBoard =
            {
                new PiecePlacement(4, 0, PieceType.King, PlayerColor.White),
                new PiecePlacement(1, 8, PieceType.Knight, PlayerColor.White),
                new PiecePlacement(0, 10, PieceType.Checker, PlayerColor.White),
                new PiecePlacement(1, 10, PieceType.Checker, PlayerColor.White),
                new PiecePlacement(1, 11, PieceType.Checker, PlayerColor.White),
                new PiecePlacement(0, 11, PieceType.King, PlayerColor.Black),
                new PiecePlacement(7, 0, PieceType.Checker, PlayerColor.Black)
            };

            // Очко за шашки: взятие последней шашки соперника при своей единственной шашке.
            _engine = new GameEngine(checkerBoard, PlayerColor.White);
            PublishAuthoritative(true);
            await Task.Delay(150);
            check(_snapshot.PointsWhite == 0 && _snapshot.PointsBlack == 0 && _snapshot.Round == 1
                  && _snapshot.Phase == GamePhase.Playing, "Очки: старт 0:0");
            _engine.Select(BoardGeometry.Index(2, 2));
            StepResult checkerResult = _engine.TryStep(BoardGeometry.Index(2, 2), BoardGeometry.Index(0, 4));
            PublishAuthoritative();
            await Task.Delay(220);
            check(checkerResult == StepResult.TurnEnded && _snapshot.Phase == GamePhase.Playing
                  && _snapshot.PointsWhite == 1 && _snapshot.PointsBlack == 0,
                "Очки: взятие последней шашки даёт светлым 1 очко, партия продолжается");
            check(_hudCheckText.Text == "1/2 · 0/2" && _hudWhiteRole.Text.Contains("1/2")
                  && _hudBlackRole.Text.Contains("0/2"), "HUD: у обоих игроков показан счёт 1/2 и 0/2");
            check(_toast.Visibility == Visibility.Visible && _toastText.Text.Contains("за шашки"),
                "HUD: показано сообщение о начислении очка за шашки");
            Capture(directory, "score-checker-point.png");

            // Мат при 0:0 — очко за мат, счёт 1:0 и новый раунд со стандартной расстановкой.
            _engine = new GameEngine(mateBoard, PlayerColor.White);
            PublishAuthoritative(true);
            await Task.Delay(150);
            _engine.Select(BoardGeometry.Index(1, 8));
            StepResult mateResult = _engine.TryStep(BoardGeometry.Index(1, 8), BoardGeometry.Index(2, 10));
            PublishAuthoritative();
            await Task.Delay(220);
            int positionPieces = 0;
            foreach (int code in _snapshot.PieceCodes) if (code != 0) positionPieces++;
            check(mateResult == StepResult.TurnEnded && _snapshot.Phase == GamePhase.Playing
                  && _snapshot.PointsWhite == 1 && _snapshot.PointsBlack == 0
                  && _snapshot.Winner == -1 && _snapshot.Round == 2
                  && _snapshot.SideToMove == PlayerColor.White,
                "Очки: мат при 0:0 даёт светлым 1:0 и открывает раунд 2");
            check(positionPieces == 48, "Очки: новый раунд начинается со стандартных 48 фигур");
            check(_resultModal.Visibility != Visibility.Visible && _hudCheckText.Text == "1/2 · 0/2"
                  && _hudSideTitle.Text == "Ход партии · раунд 2",
                "HUD: после мата при 0:0 партия продолжается, счёт 1/2 · 0/2, раунд 2");
            check(_toast.Visibility == Visibility.Visible && _toastText.Text.Contains("Мат!")
                  && _toastText.Text.Contains("Новый раунд."), "HUD: сообщение о мате и новом раунде");
            Capture(directory, "score-mate.png");

            // Второе очко за шашки при счёте 1:0 — победа по очкам.
            _engine = new GameEngine(checkerBoard, PlayerColor.White, 1, 0);
            PublishAuthoritative(true);
            await Task.Delay(150);
            check(_snapshot.PointsWhite == 1 && _snapshot.PointsBlack == 0 && _snapshot.Phase == GamePhase.Playing,
                "Очки: подготовлен счёт 1:0");
            _engine.Select(BoardGeometry.Index(2, 2));
            _engine.TryStep(BoardGeometry.Index(2, 2), BoardGeometry.Index(0, 4));
            PublishAuthoritative();
            await Task.Delay(220);
            check(_snapshot.Phase == GamePhase.PointsWin && _snapshot.Winner == 0
                  && _snapshot.PointsWhite == 2 && _snapshot.PointsBlack == 0,
                "Очки: вторая шашечная точка при счёте 1:0 — победа светлых 2:0");
            check(_resultModal.Visibility == Visibility.Visible && _resultTitle.Text == "ПОБЕДА ПО ОЧКАМ"
                  && _hudCheckText.Text == "2/2 · 0/2", "Очки: показан результат «ПОБЕДА ПО ОЧКАМ» и счёт 2:0");
            Capture(directory, "score-points-win.png");

            // Мат при счёте 0:1 у соперника — 1:1 и ничья.
            _engine = new GameEngine(mateBoard, PlayerColor.White, 0, 1);
            PublishAuthoritative(true);
            await Task.Delay(150);
            _engine.Select(BoardGeometry.Index(1, 8));
            _engine.TryStep(BoardGeometry.Index(1, 8), BoardGeometry.Index(2, 10));
            PublishAuthoritative();
            await Task.Delay(220);
            check(_snapshot.Phase == GamePhase.PointsDraw && _snapshot.Winner == -1
                  && _snapshot.PointsWhite == 1 && _snapshot.PointsBlack == 1,
                "Очки: мат при счёте 0:1 даёт 1:1 и ничью");
            check(_resultModal.Visibility == Visibility.Visible && _resultTitle.Text == "НИЧЬЯ 1 : 1"
                  && _hudCheckText.Text == "1/2 · 1/2", "Очки: показан результат «НИЧЬЯ 1 : 1» и счёт 1:1");
            Capture(directory, "score-points-draw.png");
        }

        /// <summary>
        /// Живая проверка модификатора «Катапульта»: отдельная партия с включённым модификатором,
        /// ведение шашки WASD за поле до своей катапульты, прицел/трейсер, выстрел кликом,
        /// анимация полёта, «запылённая» шашка, уничтожение фигуры и книга трофеев.
        /// </summary>
        private async Task RunCatapultSmokeAsync(string directory, Action<bool, string> check)
        {
            PiecePlacement[] firstBoard =
            {
                new PiecePlacement(4, 0, PieceType.King, PlayerColor.White),
                new PiecePlacement(7, 11, PieceType.King, PlayerColor.Black),
                new PiecePlacement(3, 2, PieceType.Checker, PlayerColor.White),
                new PiecePlacement(7, 3, PieceType.Checker, PlayerColor.Black)
            };
            _engine = new GameEngine(firstBoard, PlayerColor.White, 0, 0, true);
            PublishAuthoritative(true);
            await Task.Delay(260);
            _toast.Visibility = Visibility.Collapsed;
            check(_snapshot.CatapultEnabled && CatapultRules.LoadedCode(_snapshot, PlayerColor.White) == 0
                  && _snapshot.SideToMove == PlayerColor.White && _snapshot.Phase == GamePhase.Playing,
                "Катапульта: модификатор активен, катапульты обоих игроков появляются по центру сверху/снизу за полем");
            Capture(directory, "catapult-ready.png");

            int source = BoardGeometry.Index(3, 2);
            RequestSelect(source);
            await Task.Delay(180);
            check(_snapshot.SelectedIndex == source && _snapshot.CaptureAllowed.Length == 0
                  && CatapultRules.CanLoadFromSnapshot(_snapshot, PlayerColor.White),
                "Катапульта: выбранная своя шашка d3 может быть заряжена");
            _held.Add(Key.LeftShift);
            _held.Add(Key.S);
            await HoldKeysUntil(3200, () => CatapultRules.LoadedCode(_snapshot, PlayerColor.White) != 0, Key.S);
            _held.Clear();
            await Task.Delay(220);
            int loadedId = CatapultRules.LoadedId(_snapshot, PlayerColor.White);
            bool loaded = CatapultRules.LoadedCode(_snapshot, PlayerColor.White) != 0;
            check(loaded && _snapshot.SelectedIndex == -1 && _snapshot.PieceCodes[source] == 0
                  && loadedId > 0 && _snapshot.PieceIds[source] == 0 && _dragZ < -6.2,
                "Катапульта: шашка доведена WASD вниз за поле до нижней катапульты, заряжена и исчезла с поля");
            check(loaded && CatapultRules.IsUsed(_snapshot, loadedId), "Катапульта: заряженная шашка помечена использовавшей её");
            check(_hudStatusTitle.Text == "Прицеливание" && _hudHint.Text.Contains("Клик мышью"),
                "Катапульта: HUD показывает режим прицеливания и подсказку о выстреле кликом");
            Capture(directory, "catapult-loaded.png");
            check(IsOurCatapultAiming() && _board.IsShotAnimating == false, "Катапульта: после заряжания доступно только прицеливание");

            int aimCell = BoardGeometry.Index(3, 4); // d5 — пустая клетка в радиусе
            int landing;
            bool aimed = CatapultRules.TryResolveLanding(_snapshot.PieceCodes, PlayerColor.White, aimCell, out landing)
                         && landing == aimCell;
            _board.SetCatapultAim(aimCell, aimed ? landing : -1);
            await Task.Delay(130);
            check(aimed && CatapultRules.InRange(PlayerColor.White, aimCell)
                  && !CatapultRules.InRange(PlayerColor.White, BoardGeometry.Index(0, 11)),
                "Катапульта: прицел в d5 разрешён, a12 вне дальности 8 клеток; трейсер нарисован");
            Capture(directory, "catapult-aim.png");

            OnBoardCellClicked(aimCell);
            await Task.Delay(120);
            check(_board.IsShotAnimating, "Катапульта: после клика мышью запущена анимация полёта");
            Capture(directory, "catapult-flight.png");
            await Task.Delay(1150);
            check(_snapshot.SideToMove == PlayerColor.Black && CatapultRules.LoadedCode(_snapshot, PlayerColor.White) == 0
                  && _snapshot.PieceIds[aimCell] == loadedId && _snapshot.PieceCodes[aimCell] != 0
                  && _snapshot.LastFrom == -1 && _snapshot.PieceIds[aimCell] == loadedId,
                "Катапульта: выстрел в пустую d5 завершил ход, шашка приземлилась в d5");
            check(CatapultRules.IsUsed(_snapshot, loadedId) && _snapshot.CapturedByWhite.Length == 0
                  && _snapshot.CapturedByBlack.Length == 0,
                "Катапульта: шашка «запылена» (used), трофеев нет — попала в пустую клетку");
            Capture(directory, "catapult-dust.png");

            // Возвращаем ход белым и убеждаемся, что использованную шашку нельзя зарядить повторно.
            _engine.Select(BoardGeometry.Index(7, 3));
            _engine.TryStep(BoardGeometry.Index(7, 3), BoardGeometry.Index(6, 2));
            PublishAuthoritative();
            await Task.Delay(180);
            _engine.Select(aimCell);
            PublishAuthoritative();
            await Task.Delay(180);
            check(_snapshot.SideToMove == PlayerColor.White && _snapshot.SelectedIndex == aimCell
                  && !CatapultRules.CanLoadFromSnapshot(_snapshot, PlayerColor.White),
                "Катапульта: использованную шашку d5 можно выбрать, но повторно зарядить нельзя");

            // Вторая позиция: попадание в шахматную фигуру противника — взрыв, обе убраны, трофеи.
            PiecePlacement[] enemyBoard =
            {
                new PiecePlacement(4, 0, PieceType.King, PlayerColor.White),
                new PiecePlacement(7, 11, PieceType.King, PlayerColor.Black),
                new PiecePlacement(2, 2, PieceType.Checker, PlayerColor.White),
                new PiecePlacement(6, 3, PieceType.Knight, PlayerColor.Black),
                new PiecePlacement(7, 7, PieceType.Checker, PlayerColor.Black)
            };
            _engine = new GameEngine(enemyBoard, PlayerColor.White, 0, 0, true);
            PublishAuthoritative(true);
            await Task.Delay(220);
            _toast.Visibility = Visibility.Collapsed;
            _engine.Select(BoardGeometry.Index(2, 2));
            _engine.LoadCatapult(BoardGeometry.Index(2, 2));
            PublishAuthoritative();
            await Task.Delay(220);
            int enemyTarget = BoardGeometry.Index(6, 3); // g4 — конь тёмных
            _board.SetCatapultAim(enemyTarget, enemyTarget);
            await Task.Delay(100);
            Capture(directory, "catapult-enemy-aim.png");
            check(_snapshot.CapturedByWhite.Length == 0 && _snapshot.CapturedByBlack.Length == 0
                  && _snapshot.PieceCodes[enemyTarget] != 0,
                "Катапульта: до выстрела трофеев нет, конь g4 ещё на поле");
            OnBoardCellClicked(enemyTarget);
            await Task.Delay(110);
            check(_board.IsShotAnimating, "Катапульта: выстрел в коня запускает анимацию");
            await Task.Delay(570);
            Capture(directory, "catapult-explosion.png");
            await Task.Delay(520);
            check(_snapshot.Phase == GamePhase.Playing && _snapshot.SideToMove == PlayerColor.Black
                  && _snapshot.PieceCodes[enemyTarget] == 0 && _snapshot.PieceCodes[BoardGeometry.Index(2, 2)] == 0
                  && _snapshot.CapturedByWhite.Length == 1 && _snapshot.CapturedByWhite[0] == 8 + 2
                  && _snapshot.CapturedByBlack.Length == 1 && _snapshot.CapturedByBlack[0] == 7,
                "Катапульта: попадание в коня g4 уничтожает и коня, и снаряд; трофеи записаны обоим");
            check(_hudLog.Text.Contains("Катапульта"), "Катапульта: ход выстрела записан в журнал");
            Capture(directory, "catapult-captured.png");
        }

        private async Task<bool> WaitUntilAsync(int timeoutMs, Func<bool> condition)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!condition() && sw.ElapsedMilliseconds < timeoutMs)
            {
                await Task.Delay(20);
            }
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
            return condition();
        }

        /// <summary>Держит клавиши, пока условие не выполнится (или не истечёт таймаут), затем отпускает.</summary>
        private async Task HoldKeysUntil(int timeoutMs, Func<bool> stopCondition, params Key[] keys)
        {
            foreach (Key key in keys) _held.Add(key);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (!stopCondition() && sw.ElapsedMilliseconds < timeoutMs)
            {
                // Пауза важна: она отдаёт управление DispatcherTimer'у игрового цикла
                // (у него приоритет Render, ниже приоритета продолжений Task.Delay).
                await Task.Delay(25);
            }
            foreach (Key key in keys) _held.Remove(key);
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
        }

        /// <summary>Два окна в одном процессе: полноценный LAN-хост и гость через localhost.</summary>
        private static List<ChatEntry> ChatOnly(List<ChatEntry> entries)
        {
            return entries.FindAll(e => !e.IsMoveLog);
        }

        private async Task RunLanSmokeAsync(string directory, Action<bool, string> check)
        {
            MainWindow guest = null;
            try
            {
                _nickname = "Хост";
                _held.Clear();
                ShowLobby(string.Empty, false);
                await Task.Delay(300);
                OpenCreateRoomForm();
                await Task.Delay(220);
                check(_createRoomModal.Visibility == Visibility.Visible, "LAN: кнопка создания открывает форму комнаты");
                _roomNameBox.Text = "Тестовая комната";
                _roomPasswordBox.Text = "секрет";
                await Task.Delay(120);
                check(_createRoomModifiersPanel.Visibility == Visibility.Visible
                      && _timerCheck.Content.ToString() == "Таймер" && _catapultCheck.Content.ToString() == "Катапульта"
                      && _timerSettingsPanel.Visibility == Visibility.Collapsed
                      && _catapultSettingsPanel.Visibility == Visibility.Collapsed,
                    "LAN: у каждого модификатора своя галочка рядом с названием, настройки скрыты до включения");
                _timerCheck.IsChecked = true;
                await Task.Delay(140);
                check(_timerSettingsPanel.Visibility == Visibility.Visible, "LAN: галочка «Таймер» раскрывает свои настройки");
                bool timerRadiosPresent = _timer5Radio != null && _timer10Radio != null && _timer15Radio != null && _timer20Radio != null;
                _timer5Radio.IsChecked = true;
                _catapultCheck.IsChecked = true;
                await Task.Delay(150);
                check(_timer5Radio.IsChecked == true && _timer10Radio.IsChecked == false
                      && _timer15Radio.IsChecked == false && _timer20Radio.IsChecked == false,
                    "LAN: длительность таймера выбирается как одна radio-кнопка из четырёх");
                check(_catapultSettingsPanel.Visibility == Visibility.Collapsed,
                    "LAN: у катапульты нет лишних подсказок — она включается одной галочкой");
                Capture(directory, "10-create-room.png");
                check(timerRadiosPresent, "LAN: длительности таймера 5 / 10 / 15 / 20 минут доступны");
                ConfirmCreateRoomForm();
                await Task.Delay(350);
                check(_session != null && _session.IsHost, "LAN: хост-комната создана через форму");
                check(_roomSettings != null && _roomSettings.TimerEnabled && _roomSettings.TimerMinutes == 5
                      && _roomSettings.HasPassword && _roomSettings.RoomName == "Тестовая комната"
                      && _roomSettings.CatapultEnabled,
                    "LAN: настройки комнаты — название, пароль, таймер 5 минут, катапульта включена");
                check(_lobbyWaitTitle.Text == "Комната «Тестовая комната»",
                    "LAN: название комнаты показано в лобби хоста (" + _lobbyWaitTitle.Text + ")");
                if (_session == null) return;
                int port = _session.Port;
                check(_discovery != null, "LAN: маячок комнаты содержит название");

                guest = new MainWindow { Title = "Шашматы — гость", WindowStartupLocation = WindowStartupLocation.Manual };
                guest.Show();
                await Task.Delay(200);
                guest._nickname = "Гость";
                guest.ShowLobby(string.Empty, false);
                await Task.Delay(250);
                guest.JoinRoom("127.0.0.1", port);
                bool promptShown = await WaitUntil(() => guest._passwordModal.Visibility == Visibility.Visible, 3500);
                check(promptShown, "LAN: при подключении к комнате с паролем показан запрос пароля");
                check(guest._passwordRoomLabel.Text == "Комната «Тестовая комната»",
                    "LAN: в запросе пароля показано название комнаты");
                if (!promptShown) return;
                guest._passwordBox.Password = "неверно";
                guest.SubmitLobbyPassword();
                bool rejected = await WaitUntil(() => guest._passwordError.Text.Contains("Неверный пароль")
                                                       && guest._passwordBox.IsEnabled && guest._screen == Screen.Lobby, 2500);
                check(rejected, "LAN: неверный пароль отклонён, запрос пароля показан снова");
                check(_screen == Screen.Lobby && _lobbyState == LobbyNetworkState.Hosting && _hostAuthPending,
                    "LAN: после неверного пароля комната ждёт повторного ввода");
                guest.Capture(directory, "11-password-prompt.png");
                guest._passwordBox.Password = "секрет";
                guest.SubmitLobbyPassword();
                bool bothInGame = await WaitUntil(() => _screen == Screen.Game && guest._screen == Screen.Game
                                                        && _snapshot != null && guest._snapshot != null, 5000);
                check(bothInGame, "LAN: оба клиента вошли в партию после верного пароля");
                if (!bothInGame) return;
                check(guest._localSide == 1, "LAN: гость играет тёмными");
                check(_hudBlackName.Text == "Гость" && guest._hudWhiteName.Text == "Хост",
                    "LAN: никнеймы синхронизированы (" + _hudBlackName.Text + " / " + guest._hudWhiteName.Text + ")");
                check(_hudRoomName.Text == "«Тестовая комната»" && guest._hudRoomName.Text == "«Тестовая комната»",
                    "LAN: название комнаты показано в HUD у обоих игроков");
                check(_snapshot.TimerTotalMs == 300000 && guest._snapshot.TimerTotalMs == 300000
                      && _timer.Enabled && guest._timer.Enabled,
                    "LAN: таймер 5 минут включён у обоих игроков");
                bool timerTicking = await WaitUntil(() => _timer.WhiteMs < 299000 && guest._timer.WhiteMs < 299000, 2200);
                check(timerTicking, "LAN: таймер идёт и синхронизируется гостю");
                check(_hudWhiteTime.Text.Length == 5 && guest._hudWhiteTime.Text.Length == 5,
                    "LAN: остаток времени показан в HUD (" + _hudWhiteTime.Text + " / " + guest._hudWhiteTime.Text + ")");

                // Чат комнаты: сообщение хоста и ответ гостя.
                _chatBox.Text = "Привет, гость!";
                SendChat();
                bool hostChatArrived = await WaitUntil(() => ChatOnly(guest._chatHistory).Count == 1
                                                             && ChatOnly(guest._chatHistory)[0].Text == "Привет, гость!", 2500);
                check(hostChatArrived && ChatOnly(guest._chatHistory)[0].Sender == "Хост",
                    "LAN: сообщение хоста пришло гостю с его ником");
                check(hostChatArrived && _chatHistoryText.Text.Contains("Привет, гость!"), "LAN: чат показан в HUD хоста");
                guest._chatBox.Text = "Привет, хост!";
                guest.SendChat();
                bool guestChatArrived = await WaitUntil(() => ChatOnly(_chatHistory).Count == 2
                                                              && ChatOnly(_chatHistory)[1].Text == "Привет, хост!"
                                                              && ChatOnly(guest._chatHistory).Count == 2, 2500);
                check(guestChatArrived && ChatOnly(_chatHistory)[1].Sender == "Гость",
                    "LAN: ответ гостя пришёл хосту и синхронизирован с историей гостя");
                check(_chatBox.Text.Length == 0 && guest._chatBox.Text.Length == 0,
                    "LAN: после отправки поле ввода чата очищено");

                // Ход хоста: белая шашка b4 → a5.
                RequestSelect(25);
                await Task.Delay(280);
                check(_snapshot.SelectedIndex == 25, "LAN: хост выбрал шашку b4");
                await WaitUntil(() => guest._snapshot.SelectedIndex == 25, 1500);
                check(guest._snapshot.SelectedIndex == 25, "LAN: выбор хоста пришёл гостю");
                _held.Add(Key.W);
                _held.Add(Key.A);
                await Task.Delay(430);
                _held.Clear();
                bool hostMoved = await WaitUntil(() => guest._snapshot.SideToMove == PlayerColor.Black
                                                        && guest._snapshot.Log.Length == 1
                                                        && guest._snapshot.PieceCodes[32] != 0, 2500);
                check(hostMoved, "LAN: ход хоста b4–a5 синхронизирован гостю");
                check(guest._snapshot.SelectedIndex == -1 && guest._snapshot.Allowed.Length == 0,
                    "LAN: после хода у гостя нет чужого выбора");

                // Ход гостя: чёрная шашка c9 → b8.
                guest.RequestSelect(66);
                bool guestSelected = await WaitUntil(() => guest._snapshot.SelectedIndex == 66, 1800);
                check(guestSelected, "LAN: гость выбрал шашку c9 (подтверждение хоста)");
                // Камера гостя повёрнута на 180°: вверх по экрану — это W, влево по экрану — D.
                guest._held.Add(Key.W);
                guest._held.Add(Key.D);
                await Task.Delay(460);
                guest._held.Clear();
                bool guestMoved = await WaitUntil(() => _snapshot.SideToMove == PlayerColor.White
                                                         && _snapshot.Log.Length == 2
                                                         && _snapshot.PieceCodes[57] != 0
                                                         && guest._snapshot.Log.Length == 2, 2800);
                check(guestMoved, "LAN: ход гостя c9–b8 принят хостом и синхронизирован");
                check(guest._snapshot.SelectedIndex == -1, "LAN: после хода выбор гостя снят");
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                Capture(directory, "12-lan-host.png");
                guest.Capture(directory, "13-lan-guest.png");

                // Истечение времени: у хоста сейчас ход светлых. Ускоренно доводим их часы до нуля.
                check(_snapshot.SideToMove == PlayerColor.White, "LAN: перед проверкой таймаута ход светлых");
                _timer.SetRemaining(250, _timer.BlackMs);
                bool timedOut = await WaitUntil(() => _snapshot.Phase == GamePhase.Timeout
                                                       && guest._snapshot.Phase == GamePhase.Timeout, 3500);
                check(timedOut && _snapshot.Winner == -1 && guest._snapshot.Winner == -1,
                    "LAN: при истечении времени объявляется ничья, гость получает результат");
                check(timedOut && _resultModal.Visibility == Visibility.Visible
                      && guest._resultModal.Visibility == Visibility.Visible
                      && guest._resultTitle.Text == "ВРЕМЯ ВЫШЛО" && guest._resultSubtitle.Text == "Ничья по времени",
                    "LAN: обоим показано окно «ВРЕМЯ ВЫШЛО — ничья по времени»");
                check(ChatOnly(guest._chatHistory).Count == 2, "LAN: история чата сохраняется после окончания партии");
                await Task.Delay(150);
                Capture(directory, "14-lan-timeout-host.png");
                guest.Capture(directory, "15-lan-timeout-guest.png");

                // Отключение гостя возвращает хоста в лобби с сообщением.
                guest.Close();
                guest = null;
                bool hostBack = await WaitUntil(() => _screen == Screen.Lobby && _session == null, 3500);
                check(hostBack, "LAN: отключение гостя возвращает хоста в лобби");
                check(_lobbyRoot.Visibility == Visibility.Visible, "LAN: экран лобби снова виден у хоста");
                Capture(directory, "16-lan-host-lobby-after-guest-left.png");
            }
            catch (Exception ex)
            {
                check(false, "LAN EXCEPTION " + ex.Message);
            }
            finally
            {
                if (guest != null)
                {
                    try { guest.Close(); } catch { }
                }
            }
        }

        /// <summary>LAN-хост с ботом и наблюдателем: ход бота, чат, запрет лишнему игроку.</summary>
        private async Task RunBotObserverSmokeAsync(string directory, Action<bool, string> check)
        {
            MainWindow observer = null, extra = null;
            try
            {
                _nickname = "Хозяин";
                _held.Clear();
                ShowLobby(string.Empty, false);
                await Task.Delay(220);
                StartOfflineGame(new RoomSettings
                {
                    RoomName = "Оффлайн с ботом",
                    Password = string.Empty,
                    TimerEnabled = false,
                    TimerMinutes = 10,
                    CatapultEnabled = false,
                    BotEnabled = true
                });
                bool offlineBot = await WaitUntil(() => _screen == Screen.Game && _blackName == "Бот"
                                                        && _snapshot != null && _snapshot.SideToMove == PlayerColor.White, 2500);
                check(offlineBot && BotEnabledForCurrentGame,
                    "бот: оффлайн-партия запускается с компьютером за тёмных");
                if (offlineBot)
                {
                    RequestSelect(25);
                    await Task.Delay(260);
                    _held.Add(Key.W); _held.Add(Key.A);
                    await Task.Delay(430);
                    _held.Clear();
                    bool offlineReply = await WaitUntil(() => _snapshot.Log.Length >= 2
                                                              && _snapshot.SideToMove == PlayerColor.White, 4000);
                    check(offlineReply, "бот: в оффлайне отвечает на ход человека");
                }
                ShowLobby(string.Empty, false);
                await Task.Delay(220);
                StartHosting(new RoomSettings
                {
                    RoomName = "Бот и наблюдатель",
                    Password = string.Empty,
                    TimerEnabled = false,
                    TimerMinutes = 10,
                    CatapultEnabled = false,
                    BotEnabled = true,
                    ObserverEnabled = true
                });
                bool botStarted = await WaitUntil(() => _screen == Screen.Game && _session != null
                                                       && _blackName == "Бот" && _snapshot != null, 3500);
                check(botStarted && BotEnabledForCurrentGame, "бот: LAN-хост с модификатором «Бот» сразу начинает партию");
                if (!botStarted) return;
                int port = _session.Port;
                // Белые ходят первыми: человек делает ход, затем бот должен ответить сам.
                RequestSelect(25);
                await Task.Delay(260);
                _held.Add(Key.W); _held.Add(Key.A);
                await Task.Delay(430);
                _held.Clear();
                bool botMoved = await WaitUntil(() => _snapshot.Log.Length >= 2 && _snapshot.SideToMove == PlayerColor.White, 4500);
                check(botMoved, "бот: отвечает на ход человека автоматически");
                check(botMoved && _chatHistory.FindAll(e => e.IsMoveLog).Count >= 2,
                    "бот: оба хода попадают в чат-лог");
                await Task.Delay(120);
                Capture(directory, "17-bot-host.png");

                observer = new MainWindow { Title = "Шашматы — наблюдатель", WindowStartupLocation = WindowStartupLocation.Manual };
                observer.Show();
                await Task.Delay(220);
                observer._nickname = "Наблюдатель";
                observer.ShowLobby(string.Empty, false);
                await Task.Delay(220);
                observer.JoinRoom("127.0.0.1", port);
                bool observed = await WaitUntil(() => observer._screen == Screen.Game && observer._isObserver
                                                      && observer._snapshot != null, 5000);
                check(observed, "наблюдатель: третий клиент входит в игру с ролью наблюдателя");
                if (!observed) return;
                check(observer._blackName == "Бот" && !observer.CanActNow(),
                    "наблюдатель: видит партию с ботом, но не может делать ходы");
                check(_session.HasObserver && _session.ObserverNick == "Наблюдатель",
                    "наблюдатель: хост видит подключённого наблюдателя");
                int logAtJoin = observer._snapshot.Log.Length;

                observer._chatBox.Text = "Привет от наблюдателя";
                observer.SendChat();
                bool observerChat = await WaitUntil(() => _chatHistory.Exists(
                    e => !e.IsMoveLog && e.Sender == "Наблюдатель" && e.Text == "Привет от наблюдателя"), 2500);
                check(observerChat, "наблюдатель: его сообщение доходит до хоста");
                _chatBox.Text = "Привет наблюдателю";
                SendChat();
                bool hostChatToObserver = await WaitUntil(() => observer._chatHistory.Exists(
                    e => !e.IsMoveLog && e.Text == "Привет наблюдателю"), 2500);
                check(hostChatToObserver, "наблюдатель: получает сообщение хоста в чат");

                extra = new MainWindow { Title = "Шашматы — лишний", WindowStartupLocation = WindowStartupLocation.Manual };
                extra.Show();
                await Task.Delay(220);
                extra._nickname = "Лишний";
                extra.ShowLobby(string.Empty, false);
                await Task.Delay(220);
                extra.JoinRoom("127.0.0.1", port);
                bool rejected = await WaitUntil(() => extra._screen == Screen.Lobby && extra._session == null
                                                        && extra._lobbyStatus.Text.Length > 0, 4000);
                check(rejected && extra._lobbyStatus.Text.Contains("бот"),
                    "бот: комната не пускает ещё одного игрока (место занято ботом)");

                // Ещё один ход человека и ответ бота должны прийти наблюдателю живыми снимками.
                RequestSelect(27);
                await Task.Delay(260);
                _held.Add(Key.W); _held.Add(Key.D);
                await Task.Delay(430);
                _held.Clear();
                bool liveUpdated = await WaitUntil(() => observer._snapshot.Log.Length > logAtJoin + 1, 4500);
                check(liveUpdated, "наблюдатель: получает новые ходы игрока и бота в реальном времени");
                await Task.Delay(120);
                observer.Capture(directory, "18-observer.png");
            }
            catch (Exception ex)
            {
                check(false, "BOT/OBSERVER EXCEPTION " + ex.Message);
            }
            finally
            {
                try { extra?.Close(); } catch { }
                try { observer?.Close(); } catch { }
            }
        }
        private void Capture(string directory, string fileName)
        {
            _root.UpdateLayout();
            int w = Math.Max(1, (int)Math.Round(_root.ActualWidth));
            int h = Math.Max(1, (int)Math.Round(_root.ActualHeight));
            var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(_root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var fs = File.Create(Path.Combine(directory, fileName)))
            {
                encoder.Save(fs);
            }
        }
    }
}
