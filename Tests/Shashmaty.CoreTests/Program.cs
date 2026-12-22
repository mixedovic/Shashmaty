using System;
using System.Collections.Generic;
using System.Linq;
using Shashmaty.Core;

namespace Shashmaty.CoreTests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;
        private static readonly List<string> Failures = new List<string>();
        private const PlayerColor W = PlayerColor.White;
        private const PlayerColor B = PlayerColor.Black;
        private const PieceType Pn = PieceType.Pawn;
        private const PieceType Kn = PieceType.Knight;
        private const PieceType Bi = PieceType.Bishop;
        private const PieceType Rk = PieceType.Rook;
        private const PieceType Qn = PieceType.Queen;
        private const PieceType Kg = PieceType.King;
        private const PieceType Ck = PieceType.Checker;
        private const PieceType Dm = PieceType.Damka;

        private static int I(int x, int y)
        {
            return BoardGeometry.Index(x, y);
        }

        private static PiecePlacement P(int x, int y, PieceType t, PlayerColor o)
        {
            return new PiecePlacement(x, y, t, o);
        }

        private static GameEngine Make(PlayerColor side, params PiecePlacement[] pieces)
        {
            return new GameEngine(pieces, side);
        }

        private static GameEngine MakeCatapult(PlayerColor side, params PiecePlacement[] pieces)
        {
            return new GameEngine(pieces, side, 0, 0, true);
        }

        private static void Check(bool condition, string message)
        {
            if (condition)
            {
                _passed++;
            }
            else
            {
                _failed++;
                Failures.Add(message);
                Console.WriteLine("  FAIL: " + message);
            }
        }

        private static void Eq<T>(T actual, T expected, string message)
        {
            Check(EqualityComparer<T>.Default.Equals(actual, expected),
                message + " (ожидалось " + expected + ", получено " + actual + ")");
        }

        private static void True(bool v, string message)
        {
            Check(v, message);
        }

        private static void False(bool v, string message)
        {
            Check(!v, message);
        }

        private static void SameSet(IEnumerable<int> actual, int[] expected, string message)
        {
            int[] a = actual.OrderBy(v => v).ToArray();
            int[] e = expected.OrderBy(v => v).ToArray();
            Check(a.SequenceEqual(e), message + " (ожидалось [" + string.Join(",", e)
                  + "], получено [" + string.Join(",", a) + "])");
        }

        private static int SelectOk(GameEngine e, int sq)
        {
            bool ok = e.Select(sq);
            Check(ok, "выбор клетки " + BoardGeometry.SquareName(sq) + " должен быть разрешён");
            return sq;
        }

        private static void Run(string name, Action test)
        {
            Console.WriteLine("• " + name);
            try
            {
                test();
            }
            catch (Exception ex)
            {
                _failed++;
                Failures.Add(name + ": исключение " + ex);
                Console.WriteLine("  EXCEPTION: " + ex);
            }
        }

        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.WriteLine("=== Shashmaty Core tests ===");
            Run("Стартовая расстановка 8×12", TestInitialPosition);
            Run("Начальные ходы и блокировки", TestInitialMoves);
            Run("Перекрёстные взятия запрещены, блокировка линии", TestCrossCaptureBlocking);
            Run("Конь перепрыгивает шашку, но не берёт её", TestKnightJumpsChecker);
            Run("Обязательное взятие шашкой", TestMandatoryCapture);
            Run("Шахматные фигуры ходят при обязательном взятии шашкой", TestChessMovesWithCheckerCapture);
            Run("Шашка не может открыть шах своему королю; безопасная блокировка разрешена", TestCheckerObservesCheck);
            Run("Пешка идёт вперёд при шашке на диагонали", TestPawnIgnoresCheckerOnDiagonal);
            Run("Пешка перепрыгивает шашку только с исходного ряда", TestPawnJumpRules);
            Run("Катапульта: заряжание, выстрел и захват", TestCatapultRules);
            Run("Катапульта: своя фигура, дальность и запреты", TestCatapultLimits);
            Run("Захват фигур ведёт книгу трофеев", TestCapturedBookkeeping);
            Run("Множественное взятие и продолжение серии", TestMultiCapture);
            Run("Несколько вариантов взятия", TestCaptureChoice);
            Run("Летучая дамка: взятие с дистанции", TestDamkaFlying);
            Run("Дамка не бьёт одну шашку дважды", TestTurkishStrike);
            Run("Дамка бьёт шахматные фигуры; обычная шашка — только шашки", TestDamkaCapturesChess);
            Run("Дамка может снова зарядиться в катапульту", TestDamkaCatapultReuse);
            Run("Превращение шашки в дамку", TestCheckerPromotion);
            Run("Превращение в дамку во время серии", TestCheckerPromotionDuringCapture);
            Run("Пешка: ход, двойной ход, взятие на проходе", TestPawnAndEnPassant);
            Run("Превращение пешки по выбору", TestPawnPromotion);
            Run("Мат при 0:0 даёт очко и новый раунд; шашки не мешают", TestCheckmate);
            Run("Пат — ничья", TestStalemate);
            Run("Потеря короля: +1 очко оставшемуся королю; 2:0 победа, 1:1 ничья", TestKingFallScoring);
            Run("Шашка и дамка при шахе: блокировка разрешена, открытие шаха — нет", TestCheckerBlocksCheck);
            Run("Шах ограничивает ходы; король не идёт под бой", TestCheckRestrictsMoves);
            Run("Дамка даёт шах; обычная шашка короля не атакует", TestDamkaCheck);
            Run("Катапульта подчиняется шаху: заряжание только с безопасным выстрелом", TestCatapultRespectsCheck);
            Run("Рокировка", TestCastling);
            Run("Нельзя отменить выбор; недопустимый шаг не меняет состояние", TestSelectionLocks);
            Run("Снимок партии", TestSnapshot);
            Run("Очки: за шашки (≥1 против нуля), мат, победа по очкам и ничья 1:1", TestScoringOutcomes);
            Run("Очки за шашки: нескольких шашек достаточно", TestCheckerPointMultiple);
            Run("Очки: мат при счёте 1:0 и 0:1 завершает партию", TestCheckmateAtMatchPoint);
            Run("Модификатор «Таймер»: часы игроков и ничья по времени", TestTimerModifier);
            Run("Случайные партии: инварианты и отсутствие тупиков", TestRandomGames);
            _failed += NetworkTests.RunAll();
            _passed += NetworkTests.Passed;

            Console.WriteLine();
            Console.WriteLine("Пройдено проверок: " + _passed + ", провалено: " + _failed);
            if (_failed > 0)
            {
                return 1;
            }
            Console.WriteLine("ALL CORE TESTS PASSED");
            return 0;
        }

        private static void TestInitialPosition()
        {
            var e = new GameEngine();
            int wc = 0, bc = 0, wch = 0, bch = 0;
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                Piece? p = e.GetPiece(i);
                if (!p.HasValue) continue;
                if (p.Value.Owner == W) { if (p.Value.IsChess) wc++; else wch++; }
                else { if (p.Value.IsChess) bc++; else bch++; }
            }
            Eq(wc, 16, "у светлых 16 шахматных фигур");
            Eq(bc, 16, "у тёмных 16 шахматных фигур");
            Eq(wch, 8, "у светлых 8 шашек");
            Eq(bch, 8, "у тёмных 8 шашек");
            Eq(e.GetPiece(I(3, 0)).Value.Type, Qn, "белый ферзь на d1");
            Eq(e.GetPiece(I(4, 0)).Value.Type, Kg, "белый король на e1");
            Eq(e.GetPiece(I(0, 0)).Value.Type, Rk, "белая ладья на a1");
            Eq(e.GetPiece(I(3, 11)).Value.Type, Qn, "чёрный ферзь на d12");
            Eq(e.GetPiece(I(4, 11)).Value.Type, Kg, "чёрный король на e12");
            Eq(e.GetPiece(I(0, 11)).Value.Type, Rk, "чёрная ладья на a12");
            for (int x = 0; x < 8; x++)
            {
                Eq(e.GetPiece(I(x, 1)).Value.Type, Pn, "белая пешка во 2-м ряду");
                Eq(e.GetPiece(I(x, 10)).Value.Type, Pn, "чёрная пешка в 11-м ряду");
            }
            int[] darkCounts = new int[12];
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 8; x++)
                    if (e.GetPiece(I(x, y)).HasValue && e.GetPiece(I(x, y)).Value.IsChecker)
                    {
                        True(BoardGeometry.IsDark(x, y), "шашка стоит на тёмной клетке");
                        darkCounts[y]++;
                    }
            Eq(darkCounts[2], 4, "в 3-м ряду 4 светлые шашки");
            Eq(darkCounts[3], 4, "в 4-м ряду 4 светлые шашки");
            Eq(darkCounts[8], 4, "в 9-м ряду 4 тёмные шашки");
            Eq(darkCounts[9], 4, "в 10-м ряду 4 тёмные шашки");
            for (int y = 4; y <= 7; y++)
                for (int x = 0; x < 8; x++)
                    False(e.GetPiece(I(x, y)).HasValue, "ряды 5–8 пусты");
            Eq(e.SideToMove, W, "первыми ходят светлые");
            Eq(e.Phase, GamePhase.Playing, "игра продолжается");
            False(e.IsInCheck, "на старте шаха нет");
        }

        private static void TestInitialMoves()
        {
            var e = new GameEngine();
            // Пешка b2 может пойти только на b3: c3 занята шашкой? Нет, b3 (1,2) пустая,
            // а b4 (1,3) занята собственной шашкой.
            True(e.Select(I(1, 1)), "пешка b2 выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(1, 2) }, "у пешки b2 только b3");
            // Пешка e2 на исходном ряду может перепрыгнуть свою шашку e3 (4,2)
            // двойным ходом на e4 (4,3); поля a3..h3 с шашками больше не блокируют
            // двойной ход пешки с исходной позиции.
            var e2 = new GameEngine();
            True(e2.Select(I(4, 1)), "пешка e2 выбирается для прыжка через шашку e3");
            SameSet(e2.GetAllowedDestinations(), new[] { I(4, 3) },
                "пешка e2 может пойти только двойным ходом на e4 через шашку e3");
            // Шашка на c3 (2,2) может пойти на b4 (1,3)? Там своя шашка, на d4 (3,3) — своя.
            // А шашка на b4 (1,3) имеет ход на a5 (0,4) или c5 (2,4).
            var e3 = new GameEngine();
            True(e3.Select(I(1, 3)), "шашка b4 выбирается");
            SameSet(e3.GetAllowedDestinations(), new[] { I(0, 4), I(2, 4) }, "шашка b4 идёт на a5 или c5");
            StepResult r = e3.TryStep(I(1, 3), I(0, 4));
            Eq(r, StepResult.TurnEnded, "ход шашкой завершает ход");
            Eq(e3.SideToMove, B, "ход перешёл к тёмным");
            Eq(e3.GetPiece(I(0, 4)).Value.Type, Ck, "шашка переместилась");
            False(e3.GetPiece(I(1, 3)).HasValue, "исходная клетка пуста");
        }

        private static void TestCrossCaptureBlocking()
        {
            // Ладья упирается в шашку и не может её взять или пройти дальше.
            var e = Make(W,
                P(0, 0, Kg, W), P(0, 1, Rk, W), P(0, 5, Ck, B),
                P(7, 11, Kg, B));
            True(e.Select(I(0, 1)), "ладья выбирается");
            SameSet(e.GetAllowedDestinations(), new[]
                {
                    I(0, 2), I(0, 3), I(0, 4),
                    I(1, 1), I(2, 1), I(3, 1), I(4, 1), I(5, 1), I(6, 1), I(7, 1)
                },
                "ладья не может взять шашку и не проходит сквозь неё");
            False(e.GetAllowedDestinations().Contains(I(0, 5)), "шашка не является целью ладьи");
            False(e.GetAllowedDestinations().Contains(I(0, 6)), "за шашкой клетки недоступны");

            // Пешка не может взять шашку по диагонали.
            var e2 = Make(W,
                P(0, 0, Kg, W), P(4, 4, Pn, W), P(5, 5, Ck, B), P(7, 11, Kg, B));
            True(e2.Select(I(4, 4)), "пешка выбирается");
            False(e2.GetAllowedDestinations().Contains(I(5, 5)), "пешка не бьёт шашку");
            SameSet(e2.GetAllowedDestinations(), new[] { I(4, 5) }, "пешка может идти прямо, если путь свободен");

            // Шашка не может бить шахматную фигуру и перепрыгивать её.
            var e3 = Make(W,
                P(0, 0, Kg, W), P(2, 2, Ck, W), P(3, 3, Pn, B), P(7, 11, Kg, B));
            True(e3.Select(I(2, 2)), "шашка выбирается, пока нет взятий");
            SameSet(e3.GetAllowedDestinations(), new[] { I(1, 3) }, "шашка обходит пешку, но не бьёт её");
            False(e3.GetAllowedDestinations().Contains(I(4, 4)), "прыжок через шахматную фигуру запрещён");
        }

        private static void TestKnightJumpsChecker()
        {
            // Конь b4 (1,3) идёт на d5 (3,4); на b5 (1,4) и a6 (0,5) стоят свои шашки.
            // По стандартным шахматным правилам конь перепрыгивает фигуры.
            var e = Make(W,
                P(0, 0, Kg, W), P(1, 3, Kn, W), P(1, 4, Ck, W), P(0, 5, Ck, W),
                P(7, 11, Kg, B));
            True(e.Select(I(1, 3)), "конь выбирается");
            True(e.GetAllowedDestinations().Contains(I(3, 4)), "конь перепрыгивает шашку");
            True(e.GetAllowedDestinations().Contains(I(2, 5)), "конь может уйти на c6");
            False(e.GetAllowedDestinations().Contains(I(0, 5)), "занятые свои клетки недоступны");
        }

        private static void TestMandatoryCapture()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W),           // c3 — может бить
                P(3, 3, Ck, B),           // d4 — под боем, приземление e5 (4,4)
                P(0, 2, Ck, W),           // a3 — могла бы тихо пойти на b4 (1,3)
                P(2, 4, Kn, W));          // конь c5 — мог бы пойти, но действует взятие
            True(e.GetPiece(I(2, 4)).HasValue, "конь на месте");
            True(e.Select(I(2, 4)), "конь c5 выбирается, хотя у шашки c3 есть взятие");
            True(e.GetAllowedDestinations().Contains(I(4, 3)),
                "обязательное взятие шашкой не блокирует ход коня на e4");
            True(e.GetAllowedDestinations().Contains(I(1, 6)),
                "у коня остаются и другие законные ходы (b7)");

            var eCapture = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(3, 3, Ck, B), P(0, 2, Ck, W), P(2, 4, Kn, W));
            True(eCapture.Select(I(2, 2)), "шашка, имеющая взятие, выбирается");
            SameSet(eCapture.GetAllowedDestinations(), new[] { I(4, 4) },
                "у шашки с взятием только взятие e5");
            False(eCapture.Select(I(0, 2)), "нельзя переключиться на другую шашку после выбора");

            var eQuiet = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(3, 3, Ck, B), P(0, 2, Ck, W), P(2, 4, Kn, W));
            True(eQuiet.Select(I(0, 2)), "шашка a3 без своего взятия выбирается, хотя шашка c3 обязана бить");
            SameSet(eQuiet.GetAllowedDestinations(), new[] { I(1, 3) },
                "шашка a3 без своего взятия ходит тихо на b4; обязательное взятие c3 её не блокирует");
            // Дамка: та, у которой есть взятие, ограничена им; другая дамка без взятия
            // по-прежнему выбирается и делает тихие ходы.
            var eDamka = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Dm, W), P(3, 3, Ck, B), P(0, 2, Dm, W));
            True(eDamka.Select(I(0, 2)), "дамка a3 без своего взятия выбирается при обязательном взятии дамки c3");
            True(eDamka.GetAllowedDestinations().Contains(I(1, 3)),
                "дамка a3 без своего взятия может тихо идти на b4");
            var eDamkaCapture = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Dm, W), P(3, 3, Ck, B), P(0, 2, Dm, W));
            True(eDamkaCapture.Select(I(2, 2)), "дамка c3 с доступным взятием выбирается");
            True(eDamkaCapture.GetCaptureDestinations().Contains(I(4, 4)),
                "дамка c3 с взятием может бить на e5");
            False(eDamkaCapture.GetAllowedDestinations().Contains(I(1, 3)),
                "дамка c3 с взятием не может ходить тихо на b4");
            StepResult r = eCapture.TryStep(I(2, 2), I(4, 4));
            Eq(r, StepResult.TurnEnded, "одиночное взятие завершает ход");
            False(eCapture.GetPiece(I(3, 3)).HasValue, "взятая шашка снята");
            Eq(eCapture.GetPiece(I(4, 4)).Value.Type, Ck, "шашка встала на e5");
            Eq(eCapture.SideToMove, B, "ход перешёл тёмным");

            var eQuietMove = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(3, 3, Ck, B), P(0, 2, Ck, W));
            True(eQuietMove.Select(I(0, 2)), "тихая шашка a3 выбирается при взятии у c3");
            Eq(eQuietMove.TryStep(I(0, 2), I(1, 3)), StepResult.TurnEnded,
                "тихая шашка a3 ходит на b4, пока шашка c3 обязана бить");
            Eq(eQuietMove.SideToMove, B, "после тихого хода a3 ход передан тёмным");
        }

        private static void TestChessMovesWithCheckerCapture()
        {
            // У белой шашки c3 есть взятие d4 → e5. Обязательное взятие не должно
            // блокировать пешку, коня и ладью: оно ограничивает только тихие ходы шашек.
            PiecePlacement[] pieces =
            {
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(3, 3, Ck, B),
                P(1, 1, Pn, W), P(2, 4, Kn, W), P(0, 3, Rk, W)
            };

            var pawn = Make(W, pieces);
            True(pawn.Select(I(1, 1)), "пешка b2 выбирается при наличии взятия шашкой");
            SameSet(pawn.GetAllowedDestinations(), new[] { I(1, 2), I(1, 3) },
                "пешка b2 может пойти на b3 и на две клетки — b4, обе клетки свободны");

            var knight = Make(W, pieces);
            True(knight.Select(I(2, 4)), "конь c5 выбирается при наличии взятия шашкой");
            True(knight.GetAllowedDestinations().Contains(I(4, 3)), "конь может прыгнуть на e4");
            True(knight.GetAllowedDestinations().Contains(I(1, 6)), "конь может прыгнуть на b7");
            False(knight.GetAllowedDestinations().Contains(I(3, 3)), "конь не может встать на чужую шашку d4");

            var rook = Make(W, pieces);
            True(rook.Select(I(0, 3)), "ладья a4 выбирается при наличии взятия шашкой");
            List<int> rookMoves = rook.GetAllowedDestinations();
            True(rookMoves.Contains(I(1, 3)) && rookMoves.Contains(I(2, 3)),
                "ладья может идти до первой занятой: b4 и c4 доступны");
            False(rookMoves.Contains(I(3, 3)), "ладья не может взять шашку d4");
            False(rookMoves.Contains(I(4, 3)), "ладья не проходит сквозь шашку d4");

            var checker = Make(W, pieces);
            True(checker.Select(I(2, 2)), "шашка c3 с взятием выбирается");
            SameSet(checker.GetAllowedDestinations(), new[] { I(4, 4) },
                "у шашки c3 по-прежнему только взятие e5");
        }

        private static void TestCheckerObservesCheck()
        {
            // Белая шашка e3 прикрывает короля e1 от ладьи e8. Её тихий ход вперёд
            // открывает шах королю, поэтому такой ход нелегален и выбор шашки не
            // должен давать доступных клеток.
            var e = Make(W,
                P(4, 0, Kg, W), P(0, 11, Kg, B), P(4, 7, Rk, B),
                P(4, 2, Ck, W));
            False(e.IsInCheck, "шашка e3 пока перекрывает линию ладьи — шаха нет");
            False(e.Select(I(4, 2)), "прикрывающая короля шашка e3 не выбирается: любой её ход открывает шах");
            Eq(e.SideToMove, W, "нелегальный выбор не меняет сторону хода");

            // Когда король уже под шахом, шашка, которая может его закрыть, —
            // законный ответ; остальные её ходы должны быть отфильтрованы.
            var inCheck = Make(W,
                P(4, 0, Kg, W), P(0, 11, Kg, B), P(4, 7, Rk, B),
                P(3, 2, Ck, W));
            True(inCheck.IsInCheck, "король под шахом ладьи");
            True(inCheck.Select(I(3, 2)), "шашка d3, которая может закрыть шах, выбирается");
            SameSet(inCheck.GetAllowedDestinations(), new[] { I(4, 3) },
                "под шахом у шашки d3 доступен только блокирующий ход e4");
            Eq(inCheck.TryStep(I(3, 2), I(4, 3)), StepResult.TurnEnded,
                "блокировка шашкой при шахе разрешена и снимает его");
            Eq(inCheck.SideToMove, B, "ход передан тёмным");
            False(inCheck.IsInCheck, "после блокировки шах снят");
        }

        private static void TestPawnIgnoresCheckerOnDiagonal()
        {
            // Перед пешкой b2 клетки b3 и b4 свободны. Чёрная шашка c3 стоит на её
            // диагонали: пешка не может её взять (шашка — не шахматная фигура),
            // но это не мешает ходу вперёд и двойному ходу.
            var e = Make(W,
                P(4, 0, Kg, W), P(0, 11, Kg, B),
                P(1, 1, Pn, W), P(0, 0, Ck, W), P(2, 2, Ck, B), P(7, 3, Ck, B));
            Eq(e.Phase, GamePhase.Playing, "партия идёт");
            True(e.Select(I(1, 1)), "пешка b2 выбирается при шашке c3 на диагонали");
            SameSet(e.GetAllowedDestinations(), new[] { I(1, 2), I(1, 3) },
                "пешке доступны b3 и двойной ход на b4; шашка c3 не мешает и не является целью взятия");
            False(e.GetAllowedDestinations().Contains(I(2, 2)), "пешка не бьёт шашку c3");
            Eq(e.TryStep(I(1, 1), I(1, 3)), StepResult.TurnEnded, "двойной ход пешки b2–b4 выполнен");
            Eq(e.GetPiece(I(1, 3)).Value.Type, Pn, "пешка встала на b4");
            Eq(e.PointsWhite, 0, "очков за этот ход не начислено");
            Eq(e.PointsBlack, 0, "очков за этот ход не начислено");
        }

        private static void TestPawnJumpRules()
        {
            // 1. Пешка a2 на исходном ряду, шашка a3, a4 пуста → двойной ход a2–a4 доступен.
            var a2Jump = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(0, 1, Pn, W), P(0, 2, Ck, W), P(7, 3, Ck, B));
            Eq(a2Jump.Phase, GamePhase.Playing, "партия идёт");
            True(a2Jump.Select(I(0, 1)), "пешка a2 на исходном ряду выбирается");
            SameSet(a2Jump.GetAllowedDestinations(), new[] { I(0, 3) },
                "доступен только двойной ход a2–a4 через шашку a3; одиночный a3 занят");
            Eq(a2Jump.TryStep(I(0, 1), I(0, 3)), StepResult.TurnEnded, "прыжок пешки через шашку выполнен");
            Eq(a2Jump.GetPiece(I(0, 3)).Value.Type, Pn, "пешка встала на a4");
            Eq(a2Jump.GetPiece(I(0, 2)).Value.Type, Ck, "шашка a3 осталась на месте — пешка её не взяла");
            Eq(a2Jump.SideToMove, B, "ход передан тёмным");

            // 2. Пешка a3 уже не на исходном ряду, шашка a4 → ход вперёд запрещён.
            var nonStart = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(0, 2, Pn, W), P(0, 3, Ck, B), P(7, 1, Ck, W));
            Eq(nonStart.Phase, GamePhase.Playing, "партия идёт");
            False(nonStart.Select(I(0, 2)),
                "пешка a3 с не исходного ряда не ходит вперёд: шашка a4 блокирует, прыжок недоступен");

            // 3. Пешка a2, шашка a3, но a4 занята своей ладьёй → двойной ход запрещён.
            var occupiedTarget = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(0, 1, Pn, W), P(0, 2, Ck, W), P(0, 3, Rk, W), P(7, 3, Ck, B));
            False(occupiedTarget.Select(I(0, 1)), "ход a2–a4 запрещён: клетка приземления a4 занята");

            // 4. Пешка a2, на a3 стоит шахматный конь → перепрыгивать шахматную фигуру нельзя.
            var chessBlocker = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(0, 1, Pn, W), P(0, 2, Kn, W), P(7, 1, Ck, W), P(7, 3, Ck, B));
            False(chessBlocker.Select(I(0, 1)), "прыжок пешки через шахматного коня a3 запрещён");

            // 5. Симметрично для чёрных: пешка a11, шашка a10, a9 пуста → двойной ход a11–a9.
            var blackJump = Make(B,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(0, 10, Pn, B), P(0, 9, Ck, W), P(4, 4, Ck, B));
            True(blackJump.Select(I(0, 10)), "чёрная пешка a11 на исходном ряду выбирается");
            SameSet(blackJump.GetAllowedDestinations(), new[] { I(0, 8) },
                "чёрная пешка a11 может прыгнуть через шашку a10 только двойным ходом на a9");
            Eq(blackJump.TryStep(I(0, 10), I(0, 8)), StepResult.TurnEnded, "прыжок чёрной пешки выполнен");
            Eq(blackJump.GetPiece(I(0, 8)).Value.Type, Pn, "чёрная пешка встала на a9");
        }

        private static void TestCatapultRules()
        {
            // Без модификатора катапульта недоступна.
            var off = new GameEngine();
            False(off.CatapultEnabled, "без модификатора катапульта выключена");

            // Заряжание своей шашки, выстрел в пустую клетку, однократность.
            var e = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(7, 3, Ck, B));
            Eq(e.Phase, GamePhase.Playing, "партия с катапультой идёт");
            True(e.Select(I(2, 2)), "шашка c3 выбирается для заряжания");
            True(e.CanLoadCatapult(I(2, 2)), "свою шашку можно зарядить в свою катапульту");
            int checkerId = e.GetPiece(I(2, 2)).Value.Id;
            True(e.LoadCatapult(I(2, 2)), "заряжание выполнено");
            False(e.GetPiece(I(2, 2)).HasValue, "заряженная шашка исчезает с поля");
            True(e.GetCatapultLoaded(W).HasValue && e.GetCatapultLoaded(W).Value.Id == checkerId,
                "шашка находится в катапульте светлых");
            Eq(e.SideToMove, W, "после заряжания ход не передан — это часть одного хода");
            Eq(e.GetAllowedDestinations().Count, 0, "пока шашка заряжена, обычных действий нет");
            False(e.Select(I(2, 2)), "выбранную шашку нельзя вести по полю после заряжания");
            True(e.CatapultUsedIds.Contains(checkerId), "шашка отмечена как использовавшая катапульту");
            GameSnapshot loadedSnap = GameSnapshot.FromEngine(e);
            True(loadedSnap.CatapultEnabled && loadedSnap.CatapultLoadedWhiteCode != 0
                 && loadedSnap.CatapultLoadedWhiteId == checkerId,
                "снимок передаёт заряженную шашку и модификатор");
            int landing;
            False(e.TryResolveCatapultTarget(I(0, 11), out landing), "цель a12 вне дальности 8 клеток");
            Eq(e.FireCatapult(I(0, 11)), StepResult.Invalid, "выстрел вне дальности отклонён");
            True(e.GetCatapultLoaded(W).HasValue, "после отклонённого выстрела шашка остаётся заряженной");
            int target = I(3, 4);
            True(e.TryResolveCatapultTarget(target, out landing) && landing == target,
                "прицел в пустую клетку d5 разрешён");
            Eq(e.FireCatapult(target), StepResult.TurnEnded, "выстрел в пустую клетку завершает ход");
            Eq(e.SideToMove, B, "ход передан тёмным");
            Eq(e.GetPiece(target).Value.Type, Ck, "шашка приземлилась в d5");
            Eq(e.GetPiece(target).Value.Id, checkerId, "приземлилась та же шашка");
            Eq(e.CapturedCodes(W).Count, 0, "выстрел в пустую клетку никого не захватил");
            False(e.GetCatapultLoaded(W).HasValue, "катапульта пуста после выстрела");
            True(CatapultRules.IsUsed(GameSnapshot.FromEngine(e), checkerId),
                "после выстрела шашка помечена использовавшей катапульту (запылённая)");

            // Ход тёмных возвращает очередь светлым; использованную шашку зарядить уже нельзя.
            True(e.Select(I(7, 3)), "чёрная шашка h4 выбирается");
            Eq(e.TryStep(I(7, 3), I(6, 2)), StepResult.TurnEnded, "чёрная шашка h4–g3");
            Eq(e.SideToMove, W, "снова ход светлых");
            True(e.Select(target), "вернувшаяся с неба шашка d5 выбирается как обычная");
            False(e.CanLoadCatapult(target), "использованную шашку повторно зарядить нельзя");
            False(e.LoadCatapult(target), "повторное заряжание отклонено");
            True(e.GetPiece(target).HasValue, "после отказа шашка остаётся на поле");
            Eq(e.FireCatapult(target), StepResult.Invalid, "выстрел без заряжания отклонён");

            // Выстрел в фигуру противника: уничтожаются обе, книга трофеев пополняется у обоих.
            var e2 = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(6, 3, Kn, B));
            True(e2.Select(I(2, 2)), "шашка c3 выбирается при коне g4 на поле");
            True(e2.LoadCatapult(I(2, 2)), "заряжание перед выстрелом по коню");
            int projectileId = e2.GetCatapultLoaded(W).Value.Id;
            Eq(e2.FireCatapult(I(6, 3)), StepResult.TurnEnded, "выстрел по коню g4 выполнен");
            False(e2.GetPiece(I(6, 3)).HasValue, "конь противника уничтожен");
            False(e2.GetPiece(I(2, 2)).HasValue, "шашка-снаряд уничтожена вместе с конём");
            Eq(e2.SideToMove, B, "после выстрела ход у тёмных");
            Eq(e2.CapturedCodes(W).Count, 1, "у стрелявшего один трофей");
            Eq(e2.CapturedCodes(W)[0], 8 + 2, "захваченный конь тёмных записан в трофеи светлых");
            Eq(e2.CapturedCodes(B).Count, 1, "у соперника один трофей — уничтоженный снаряд");
            Eq(e2.CapturedCodes(B)[0], 7, "шашка светлых записана в трофеи тёмных");
            GameSnapshot hitSnap = GameSnapshot.FromEngine(e2);
            Eq(hitSnap.CapturedByWhite.Length, 1, "снимок передаёт трофеи светлых");
            Eq(hitSnap.CapturedByBlack.Length, 1, "снимок передаёт трофеи тёмных");
            True(Array.IndexOf(hitSnap.CatapultUsedIds, projectileId) >= 0,
                "ID уничтоженного снаряда также помечен использовавшим катапульту");

            // Симметрично для тёмных: свой ход, своя катапульта, выстрел в пустую клетку.
            var black = MakeCatapult(B,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(7, 8, Ck, B));
            True(black.Select(I(7, 8)), "чёрная шашка h9 выбирается");
            True(black.LoadCatapult(I(7, 8)), "тёмные заряжают свою шашку в свою катапульту");
            True(black.TryResolveCatapultTarget(I(3, 7), out landing) && landing == I(3, 7),
                "тёмные целятся в пустую клетку d8");
            Eq(black.FireCatapult(I(3, 7)), StepResult.TurnEnded, "выстрел тёмных в d8 выполнен");
            Eq(black.GetPiece(I(3, 7)).Value.Owner, B, "в d8 приземлилась чёрная шашка");
            Eq(black.SideToMove, W, "ход передан светлым");
        }

        private static void TestCatapultLimits()
        {
            // Своя фигура на цели: приземление на ближайшую свободную клетку перед ней (h4).
            var own = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(6, 3, Pn, W), P(7, 7, Ck, B));
            True(own.Select(I(2, 2)), "шашка c3 выбирается при своей пешке g4");
            True(own.LoadCatapult(I(2, 2)), "заряжание перед выстрелом в свою пешку");
            int ownLanding;
            True(own.TryResolveCatapultTarget(I(6, 3), out ownLanding) && BoardGeometry.InBounds(ownLanding)
                 && ownLanding != I(6, 3) && !own.GetPiece(ownLanding).HasValue,
                "при цели в свою пешку g4 шашка приземлится на свободную клетку перед ней (ближе к катапульте)");
            Eq(own.FireCatapult(I(6, 3)), StepResult.TurnEnded, "выстрел в свою пешку превращается в безопасное приземление");
            True(own.GetPiece(I(6, 3)).HasValue && own.GetPiece(I(6, 3)).Value.Type == Pn,
                "своя пешка g4 не уничтожена");
            True(own.GetPiece(ownLanding).HasValue && own.GetPiece(ownLanding).Value.Type == Ck,
                "шашка приземлилась на выбранную свободную клетку перед своей фигурой");
            True(own.CapturedCodes(W).Count == 0 && own.CapturedCodes(B).Count == 0,
                "при приземлении перед своей фигурой никто не захвачен");

            // Цель вне дальности 8 клеток.
            int landing;
            var far = MakeCatapult(W, P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(7, 3, Ck, B));
            True(far.Select(I(2, 2)) && far.LoadCatapult(I(2, 2)), "заряжание для проверки дальности");
            False(far.TryResolveCatapultTarget(I(0, 11), out landing), "a12 дальше 8 клеток от катапульты светлых");
            False(far.TryResolveCatapultTarget(I(7, 11), out landing), "h12 дальше 8 клеток от катапульты светлых");

            // Обязательное взятие шашкой запрещает заряжание (существующее правило сохранено).
            var capture = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(3, 3, Ck, B));
            True(capture.Select(I(2, 2)), "шашка c3 выбирается для обязательного взятия");
            True(capture.GetCaptureDestinations().Count > 0, "у шашки c3 есть обязательное взятие");
            False(capture.CanLoadCatapult(I(2, 2)), "при обязательном взятии заряжание запрещено");
            False(capture.LoadCatapult(I(2, 2)), "заряжание при обязательном взятии отклонено");
            var quietWhileCapture = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(3, 3, Ck, B), P(0, 2, Ck, W));
            True(quietWhileCapture.Select(I(0, 2)), "шашка a3 без своего взятия выбирается при взятии у c3");
            True(quietWhileCapture.GetAllowedDestinations().Contains(I(1, 3)),
                "шашка a3 может тихо идти на b4, пока c3 обязана бить");
            True(CatapultRules.CanLoadFromSnapshot(GameSnapshot.FromEngine(quietWhileCapture), W),
                "снимок разрешает зарядить шашку a3: у неё самой взятия нет");
            True(quietWhileCapture.CanLoadCatapult(I(0, 2)),
                "другую шашку без своего взятия можно зарядить в катапульту");
            True(quietWhileCapture.LoadCatapult(I(0, 2)), "заряжание шашки a3 выполнено");

            // Шахматные фигуры (не шашки) заряжать нельзя.
            var chess = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(0, 1, Pn, W), P(2, 2, Ck, W), P(7, 3, Ck, B));
            True(chess.Select(I(0, 1)), "пешка a2 выбирается");
            False(chess.CanLoadCatapult(I(0, 1)), "пешку заряжать нельзя — только шашку");
            False(chess.CanLoadCatapult(I(2, 2)), "чужую/невыбранную шашку зарядить нельзя");

            // Катапульта выключена — заряжание недоступно даже для выбранной шашки.
            var off = new GameEngine(new[]
            {
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(7, 3, Ck, B)
            }, W);
            True(off.Select(I(2, 2)), "шашка c3 выбирается в партии без катапульты");
            False(off.CanLoadCatapult(I(2, 2)), "без модификатора заряжание недоступно");
            False(off.LoadCatapult(I(2, 2)), "без модификатора LoadCatapult отклонён");

            // Снаряд, попавший в короля противника, уничтожает его. Светлые получают
            // +1 за короля, но их последняя шашка тоже исчезла — у тёмных осталась h8,
            // поэтому тёмные получают +1 за шашки. Итог 1:1 — ничья.
            var kingHit = MakeCatapult(W,
                P(4, 0, Kg, W), P(6, 3, Kg, B), P(2, 2, Ck, W), P(7, 7, Ck, B));
            True(kingHit.Select(I(2, 2)), "шашка c3 выбирается при короле g4");
            True(kingHit.LoadCatapult(I(2, 2)), "заряжание перед выстрелом по королю");
            StepResult kingResult = kingHit.FireCatapult(I(6, 3));
            Eq(kingResult, StepResult.GameOver, "взаимные очки за короля и шашки завершают партию");
            Eq(kingHit.Phase, GamePhase.PointsDraw, "после уничтожения короля и последней шашки — 1:1");
            Eq(kingHit.PointsWhite, 1, "светлые получили очко за короля");
            Eq(kingHit.PointsBlack, 1, "тёмные получили очко за шашки");
            Eq(kingHit.Winner, (PlayerColor?)null, "при 1:1 победителя нет");
            False(kingHit.GetPiece(I(6, 3)).HasValue, "король тёмных уничтожен вместе с снарядом");
        }

        private static void TestCapturedBookkeeping()
        {
            // Обычное шахматное взятие: трофей записывается захватившему.
            var chess = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(0, 3, Rk, W), P(0, 5, Pn, B));
            True(chess.Select(I(0, 3)), "ладья a4 выбирается");
            Eq(chess.TryStep(I(0, 3), I(0, 5)), StepResult.TurnEnded, "ладья берёт пешку a6");
            Eq(chess.CapturedCodes(W).Count, 1, "пешка записана в трофеи светлых");
            Eq(chess.CapturedCodes(W)[0], 8 + 1, "код захваченной чёрной пешки");
            Eq(chess.CapturedCodes(B).Count, 0, "у тёмных трофеев нет");

            // Взятие шашкой: трофей также записывается.
            var checkers = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(2, 2, Ck, W), P(3, 3, Ck, B));
            True(checkers.Select(I(2, 2)), "шашка c3 выбирается");
            Eq(checkers.TryStep(I(2, 2), I(4, 4)), StepResult.TurnEnded, "шашка c3 берёт шашку d4");
            Eq(checkers.CapturedCodes(W).Count, 1, "шашка противника записана в трофеи");
            Eq(checkers.CapturedCodes(W)[0], 8 + 7, "код захваченной чёрной шашки");
            False(checkers.GetPiece(I(3, 3)).HasValue, "захваченная шашка убрана с поля");
        }

        private static void TestMultiCapture()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W),
                P(3, 3, Ck, B), P(5, 5, Ck, B));
            True(e.Select(I(2, 2)), "шашка выбирается для серии");
            SameSet(e.GetAllowedDestinations(), new[] { I(4, 4) }, "первый прыжок только на e5");
            StepResult r1 = e.TryStep(I(2, 2), I(4, 4));
            Eq(r1, StepResult.TurnContinues, "серия продолжается");
            Eq(e.SideToMove, W, "ход не перешёл сопернику");
            Eq(e.SelectedIndex, I(4, 4), "выбор переехал на e5");
            False(e.GetPiece(I(3, 3)).HasValue, "первая взятая шашка снята");
            SameSet(e.GetAllowedDestinations(), new[] { I(6, 6) }, "второй прыжок на g7");
            Eq(e.TryStep(I(2, 2), I(6, 6)), StepResult.Invalid, "нельзя прыгнуть с исходной клетки");
            StepResult r2 = e.TryStep(I(4, 4), I(6, 6));
            Eq(r2, StepResult.TurnEnded, "серия завершена");
            Eq(e.SideToMove, B, "ход перешёл тёмным");
            Eq(e.GetPiece(I(6, 6)).Value.Type, Ck, "шашка на g7");
            False(e.GetPiece(I(5, 5)).HasValue, "вторая шашка снята");
            True(e.MoveLog.Count == 1 && e.MoveLog[0].Contains("×e5×g7"), "в журнале вся серия: " + (e.MoveLog.Count > 0 ? e.MoveLog[0] : "—"));
        }

        private static void TestCaptureChoice()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(4, 2, Ck, W),
                P(3, 3, Ck, B), P(5, 3, Ck, B));
            True(e.Select(I(2, 2)), "первая шашка может бить");
            SameSet(e.GetAllowedDestinations(), new[] { I(4, 4) }, "первая шашка бьёт на e5");
            // Для проверки второй шашки создаём отдельную позицию.
            var e2 = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(4, 2, Ck, W),
                P(3, 3, Ck, B), P(5, 3, Ck, B));
            True(e2.Select(I(4, 2)), "вторая шашка тоже может бить");
            SameSet(e2.GetAllowedDestinations(), new[] { I(2, 4), I(6, 4) },
                "вторая шашка может взять d4 или f4");
        }

        private static void TestDamkaFlying()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(0, 11, Kg, B),
                P(2, 2, Dm, W), P(5, 5, Ck, B));
            True(e.Select(I(2, 2)), "дамка выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(6, 6), I(7, 7) },
                "дамка бьёт шашку и садится на любую свободную клетку за ней");
            StepResult r = e.TryStep(I(2, 2), I(7, 7));
            Eq(r, StepResult.TurnEnded, "одиночное взятие дамки завершает ход");
            False(e.GetPiece(I(5, 5)).HasValue, "шашка снята");
            Eq(e.GetPiece(I(7, 7)).Value.Type, Dm, "дамка на h8");
            Eq(e.SideToMove, B, "ход передан");
        }

        private static void TestTurkishStrike()
        {
            // После прыжка через d4 (3,3) на e5 (4,4) дамка не может снова бить d4.
            var e = Make(W,
                P(0, 0, Kg, W), P(0, 11, Kg, B),
                P(2, 2, Dm, W), P(4, 4, Ck, B));
            True(e.Select(I(2, 2)), "дамка выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(5, 5), I(6, 6), I(7, 7) },
                "три варианта приземления за d4");
            StepResult r = e.TryStep(I(2, 2), I(5, 5));
            Eq(r, StepResult.TurnEnded, "повторно бить уже взятую шашку нельзя — серия закончена");
            Eq(e.SideToMove, B, "ход перешёл");
            True(e.MoveLog[0] == "Дамка c3×f6", "в журнале один прыжок: " + e.MoveLog[0]);
        }

        private static void TestDamkaCapturesChess()
        {
            // Дамка бьёт шахматного коня и садится на свободную клетку за ним.
            var e = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Dm, W), P(3, 3, Kn, B), P(7, 7, Ck, B));
            Eq(e.Phase, GamePhase.Playing, "партия с дамкой и конём идёт");
            True(e.Select(I(2, 2)), "дамка c3 выбирается при коне d4");
            True(e.GetCaptureDestinations().Count > 0, "у дамки есть взятие шахматного коня d4");
            True(e.GetAllowedDestinations().Contains(I(4, 4)), "дамка может перепрыгнуть коня d4 и сесть на e5");
            False(e.GetAllowedDestinations().Contains(I(3, 3)), "дамка не встаёт на занятую клетку коня");
            Eq(e.TryStep(I(2, 2), I(4, 4)), StepResult.TurnEnded, "дамка c3 бьёт коня d4 и садится на e5");
            False(e.GetPiece(I(3, 3)).HasValue, "конь d4 снят с поля");
            Eq(e.GetPiece(I(4, 4)).Value.Type, Dm, "на e5 стоит дамка");
            Eq(e.CapturedCodes(W).Count, 1, "конь записан в трофеи светлых");
            Eq(e.CapturedCodes(W)[0], 8 + 2, "код захваченного чёрного коня");
            Eq(e.Phase, GamePhase.Playing, "взятие дамкой не завершает партию при 1:1 по шашкам");

            // Обычная шашка по-прежнему не бьёт шахматную фигуру и не перепрыгивает её.
            var c = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(3, 3, Kn, B), P(7, 7, Ck, B));
            True(c.Select(I(2, 2)), "обычная шашка c3 выбирается (есть тихий ход на b4)");
            Eq(c.GetCaptureDestinations().Count, 0, "у обычной шашки нет взятия шахматного коня d4");
            False(c.GetAllowedDestinations().Contains(I(4, 4)), "обычная шашка не перепрыгивает шахматного коня");
            False(c.GetAllowedDestinations().Contains(I(3, 3)), "обычная шашка не встаёт на клетку коня");
        }

        private static void TestDamkaCatapultReuse()
        {
            // Запылённая шашка b10 стреляет в c7, затем доходит до последнего ряда и становится дамкой.
            var e = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(1, 9, Ck, W), P(7, 7, Ck, B));
            True(e.Select(I(1, 9)), "шашка b10 выбирается");
            True(e.LoadCatapult(I(1, 9)), "шашка b10 заряжена в катапульту");
            int pieceId = e.GetCatapultLoaded(W).Value.Id;
            Eq(e.FireCatapult(I(2, 6)), StepResult.TurnEnded, "выстрел в пустую c7 завершает ход");
            Eq(e.SideToMove, B, "после выстрела ход у тёмных");
            True(e.CatapultUsedIds.Contains(pieceId) && e.GetPiece(I(2, 6)).Value.Type == Ck,
                "запылённая шашка приземлилась на c7");

            // Ведём её вверх по диагонали: c7→d8→c9→d10→c11→d12 (превращение в дамку).
            // Король тёмных ходит h12↔g12, чтобы передавать ход белым.
            int[] whiteFrom = { I(2, 6), I(3, 7), I(2, 8), I(3, 9), I(2, 10) };
            int[] whiteTo = { I(3, 7), I(2, 8), I(3, 9), I(2, 10), I(3, 11) };
            int king = I(7, 11);
            for (int i = 0; i < whiteFrom.Length; i++)
            {
                int kingTo = king == I(7, 11) ? I(6, 11) : I(7, 11);
                True(e.Select(king), "король тёмных выбирается для передачи хода");
                Eq(e.TryStep(king, kingTo), StepResult.TurnEnded, "король тёмных делает ход");
                king = kingTo;
                True(e.Select(whiteFrom[i]), "шашка выбирается для шага к последнему ряду");
                if (i == 0)
                {
                    False(e.CanLoadCatapult(I(2, 6)),
                        "запылённую ОБЫЧНУЮ шашку повторно зарядить по-прежнему нельзя");
                }
                Eq(e.TryStep(whiteFrom[i], whiteTo[i]), StepResult.TurnEnded, "шашка идёт к последнему ряду");
            }
            Eq(e.SideToMove, B, "после превращения ход у тёмных");
            int finalKingTo = king == I(7, 11) ? I(6, 11) : I(7, 11);
            True(e.Select(king), "король тёмных выбирается для последней передачи хода");
            Eq(e.TryStep(king, finalKingTo), StepResult.TurnEnded, "король тёмных уступает очередь дамке");

            Piece? promoted = e.GetPiece(I(3, 11));
            True(promoted.HasValue && promoted.Value.Type == Dm && promoted.Value.Id == pieceId,
                "использовавшая катапульту шашка стала дамкой на d12");
            Eq(e.Phase, GamePhase.Playing, "превращение не завершило партию");
            True(e.Select(I(3, 11)), "дамка d12 выбирается");
            GameSnapshot snap = GameSnapshot.FromEngine(e);
            True(CatapultRules.IsUsed(snap, pieceId) && CatapultRules.CanLoadFromSnapshot(snap, W),
                "снимок считает дамку запылённой, но разрешает зарядить её снова");
            True(e.CanLoadCatapult(I(3, 11)), "дамка может снова зарядиться в катапульту");
            True(e.LoadCatapult(I(3, 11)), "повторное заряжание дамки выполнено");
            True(e.GetCatapultLoaded(W).HasValue && e.GetCatapultLoaded(W).Value.Type == Dm,
                "дамка находится в катапульте");
        }

        private static void TestCheckerPointMultiple()
        {
            // У светлых ДВЕ шашки; после взятия последней шашки тёмных всё равно начисляется очко.
            var e = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(6, 4, Ck, W), P(3, 3, Ck, B));
            Eq(e.PointsWhite, 0, "на старте очков нет: шашки есть у обеих сторон");
            True(e.Select(I(2, 2)), "шашка c3 выбирается для обязательного взятия");
            True(e.GetAllowedDestinations().Contains(I(4, 4)), "взятие c3–e5 доступно");
            Eq(e.TryStep(I(2, 2), I(4, 4)), StepResult.TurnEnded, "светлые берут последнюю шашку тёмных d4");
            Eq(e.GetPiece(I(4, 4)).Value.Type, Ck, "после взятия у светлых две шашки: e5 и g5");
            True(e.GetPiece(I(6, 4)).HasValue && e.GetPiece(I(6, 4)).Value.IsChecker,
                "вторая шашка g5 осталась на поле");
            Eq(e.PointsWhite, 1, "очко за шашки начислено, хотя своих шашек больше одной");
            Eq(e.PointsBlack, 0, "у тёмных очков нет");
            Eq(e.Phase, GamePhase.Playing, "при счёте 1:0 партия продолжается");
        }

        private static void TestCheckerPromotion()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(0, 11, Kg, B),
                P(2, 10, Ck, W));
            True(e.Select(I(2, 10)), "шашка на c11 выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(1, 11), I(3, 11) }, "ходы на b12 и d12");
            StepResult r = e.TryStep(I(2, 10), I(3, 11));
            Eq(r, StepResult.TurnEnded, "ход завершён");
            Eq(e.GetPiece(I(3, 11)).Value.Type, Dm, "шашка стала дамкой на последнем ряду");
            Eq(e.SideToMove, B, "ход передан");
            True(e.MoveLog[0].Contains("(дамка)"), "в журнале отмечено превращение");
        }

        private static void TestCheckerPromotionDuringCapture()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(0, 11, Kg, B),
                P(2, 9, Ck, W),
                P(3, 10, Ck, B), P(5, 10, Ck, B));
            True(e.Select(I(2, 9)), "шашка c10 выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(4, 11) }, "прыжок через d11 на e12");
            StepResult r1 = e.TryStep(I(2, 9), I(4, 11));
            Eq(r1, StepResult.TurnContinues, "дамка обязана продолжить взятие");
            Eq(e.GetPiece(I(4, 11)).Value.Type, Dm, "прямо на последнем ряду шашка стала дамкой");
            SameSet(e.GetAllowedDestinations(), new[] { I(6, 9), I(7, 8) },
                "дамка бьёт f11 и садится на g10 или h9");
            StepResult r2 = e.TryStep(I(4, 11), I(6, 9));
            Eq(r2, StepResult.TurnEnded, "серия завершена");
            Eq(e.GetPiece(I(6, 9)).Value.Type, Dm, "дамка остаётся дамкой");
            False(e.GetPiece(I(3, 10)).HasValue, "первая шашка снята");
            False(e.GetPiece(I(5, 10)).HasValue, "вторая шашка снята");
            Eq(e.SideToMove, B, "ход передан");
        }

        private static void TestPawnAndEnPassant()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(4, 1, Pn, W), P(3, 3, Pn, B));
            True(e.Select(I(4, 1)), "белая пешка e2 выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(4, 2), I(4, 3) }, "пешка может пойти на e3 или e4");
            Eq(e.TryStep(I(4, 1), I(4, 3)), StepResult.TurnEnded, "двойной шаг");
            Eq(e.SideToMove, B, "ход у тёмных");
            True(e.Select(I(3, 3)), "чёрная пешка d4 выбирается");
            List<int> allowed = e.GetAllowedDestinations();
            True(allowed.Contains(I(4, 2)), "доступно взятие на проходе на e3");
            Eq(e.TryStep(I(3, 3), I(4, 2)), StepResult.TurnEnded, "взятие на проходе");
            False(e.GetPiece(I(4, 3)).HasValue, "белая пешка снята с e4");
            Eq(e.GetPiece(I(4, 2)).Value.Type, Pn, "чёрная пешка встала на e3");
            Eq(e.SideToMove, W, "ход у светлых");

            // Взятие на проходе исчезает, если им не воспользовались.
            var e2 = Make(W,
                P(0, 0, Kg, W), P(7, 11, Kg, B),
                P(4, 1, Pn, W), P(3, 3, Pn, B), P(0, 10, Ck, B));
            True(e2.Select(I(4, 1)), "e2 выбирается");
            Eq(e2.TryStep(I(4, 1), I(4, 3)), StepResult.TurnEnded, "e2–e4");
            // Тёмные вместо взятия двигают дальнюю шашку (нет взятий — можно).
            True(e2.Select(I(0, 10)), "дальняя шашка выбирается");
            Eq(e2.TryStep(I(0, 10), I(1, 9)), StepResult.TurnEnded, "тёмные сыграли шашкой");
            True(e2.Select(I(4, 3)), "белая пешка e4 выбирается");
            Eq(e2.TryStep(I(4, 3), I(4, 4)), StepResult.TurnEnded, "e4–e5");
            True(e2.Select(I(3, 3)), "чёрная пешка d4 выбирается");
            False(e2.GetAllowedDestinations().Contains(I(4, 3)), "взятие на проходе уже недоступно");
        }

        private static void TestPawnPromotion()
        {
            var e = Make(W,
                P(0, 0, Kg, W), P(7, 0, Kg, B),
                P(4, 10, Pn, W));
            True(e.Select(I(4, 10)), "пешка перед последним рядом выбирается");
            SameSet(e.GetAllowedDestinations(), new[] { I(4, 11) }, "только вперёд на e12");
            StepResult r = e.TryStep(I(4, 10), I(4, 11));
            Eq(r, StepResult.AwaitingPromotion, "сначала выбор фигуры превращения");
            Eq(e.PromotionSquare, I(4, 11), "клетка превращения e12");
            Eq(e.GetPiece(I(4, 11)).Value.Type, Pn, "до выбора пешка остаётся пешкой");
            Eq(e.SideToMove, W, "ход ещё не передан");
            False(e.Promote(PieceType.King), "нельзя превратить в короля");
            False(e.Promote(PieceType.Checker), "нельзя превратить в шашку");
            True(e.Promote(PieceType.Knight), "выбор коня принимается");
            Eq(e.GetPiece(I(4, 11)).Value.Type, Kn, "пешка стала конём");
            Eq(e.PromotionSquare, -1, "превращение завершено");
            Eq(e.SideToMove, B, "ход передан тёмным");
            True(e.MoveLog[0].Contains("Конь"), "в журнале превращение: " + e.MoveLog[0]);
        }

        private static void TestCheckmate()
        {
            // Мат по правилам движения: чёрный король a12 заперт шашками, конь b9 → c11 даёт шах.
            // У обеих сторон есть шашки (у тёмных — неподвижная h1), поэтому очка за шашки на старте нет.
            var e = Make(W, MateInOneBoard());
            Eq(e.Phase, GamePhase.Playing, "до мата партия идёт");
            Eq(e.PointsWhite, 0, "до мата у светлых 0 очков");
            Eq(e.PointsBlack, 0, "до мата у тёмных 0 очков");
            StepResult result = PlayMateInOne(e);
            Eq(result, StepResult.TurnEnded, "мат при 0:0 не завершает партию — начинается новый раунд");
            Eq(e.Phase, GamePhase.Playing, "после мата при 0:0 партия продолжается в новом раунде");
            Eq(e.Winner, (PlayerColor?)null, "победителя ещё нет");
            Eq(e.PointsWhite, 1, "мат ходом приносит светлым очко за мат");
            Eq(e.PointsBlack, 0, "у тёмных очков нет");
            Eq(e.Round, 2, "после мата при 0:0 открыт раунд 2");
            Eq(e.SideToMove, W, "в новом раунде снова ходят светлые");
            False(e.IsInCheck, "в новом раунде шаха нет");
            False(e.IsGameOver, "партия не окончена, счёт 1:0");
            True(e.LastScoreEvent.Contains("Мат!") && e.LastScoreEvent.Contains("Счёт 1: 0")
                 && e.LastScoreEvent.Contains("Новый раунд."),
                "событие мата: " + e.LastScoreEvent);
            True(e.MoveLog[e.MoveLog.Count - 1].EndsWith("#"), "мат записан в журнал с #");
            Eq(e.GetPiece(I(4, 11)).Value.Type, Kg, "в новом раунде чёрный король на e12");
            Eq(e.GetPiece(I(4, 11)).Value.Owner, B, "чёрный король принадлежит тёмным");
            Eq(e.GetPiece(I(0, 11)).Value.Type, Rk, "в новом раунде на a12 стоит чёрная ладья");
            Eq(e.GetPiece(I(1, 3)).Value.Type, Ck, "светлые шашки вернулись на стартовые поля");
            int afterRoundPieces = 0;
            for (int i = 0; i < BoardGeometry.Size; i++) if (e.GetPiece(i).HasValue) afterRoundPieces++;
            Eq(afterRoundPieces, 48, "новый раунд начинается со стандартной расстановки — 48 фигур");
            True(e.Select(I(1, 3)), "в новом раунде можно снова выбирать шашку b4");

            // Шах сам по себе партию не завершает, но требует ответа: дамка закрывает линию.
            var withBlock = new List<PiecePlacement>
            {
                P(4, 0, Kg, W),
                P(0, 11, Kg, B), P(4, 7, Rk, B),
                P(6, 4, Dm, W), // g5: дамка может уйти на e7 (4,6)
            };
            // g5 -> e7 (4,6) перекрывает вертикаль e между ладьёй e8 и королём e1.
            var e3 = Make(W, withBlock.ToArray());
            Eq(e3.Phase, GamePhase.Playing, "шах без мата не завершает партию");
            True(e3.IsInCheck, "белый король под шахом");
            True(e3.Select(I(6, 4)), "дамка выбирается при шахе");
            True(e3.GetAllowedDestinations().Contains(I(4, 6)), "дамка может встать на e7 и закрыть шах");
            Eq(e3.TryStep(I(6, 4), I(4, 6)), StepResult.TurnEnded, "ход под шахом разрешён и снимает шах");
            Eq(e3.SideToMove, B, "ход передан тёмным");
        }

        private static void TestStalemate()
        {
            // Чёрный король a12 заперт белыми шашками на a11, b11 и b12 (шахматный король их не берёт).
            // Шашки короля не атакуют — это не шах, но у чёрных нет ни одного хода по правилам движения.
            var e = Make(B,
                P(4, 0, Kg, W),
                P(0, 10, Ck, W), P(1, 10, Ck, W), P(1, 11, Ck, W),
                P(0, 11, Kg, B));
            False(e.IsInCheck, "при пате шаха нет");
            Eq(e.Phase, GamePhase.Stalemate, "пат распознан");
            False(e.Winner.HasValue, "пат — ничья, победителя нет");
            True(e.IsGameOver, "пат завершает партию");
        }

        private static void TestKingFallScoring()
        {
            // Король тёмных g4 уничтожен катапультой. У светлых остаётся вторая шашка a3,
            // поэтому очко за шашки не начисляется — только +1 светлым за короля.
            PiecePlacement[] board =
            {
                P(4, 0, Kg, W), P(6, 3, Kg, B),
                P(2, 2, Ck, W), P(7, 7, Ck, B), P(0, 2, Ck, W)
            };

            // 0:0 → 1:0, новый раунд. Это не немедленное поражение.
            var first = new GameEngine(board, W, 0, 0, true);
            True(first.Select(I(2, 2)), "шашка c3 выбирается перед выстрелом по королю");
            True(first.LoadCatapult(I(2, 2)), "заряжание перед выстрелом по королю");
            StepResult firstResult = first.FireCatapult(I(6, 3));
            Eq(firstResult, StepResult.TurnEnded, "первое очко за короля запускает новый раунд");
            Eq(first.Phase, GamePhase.Playing, "после первого очка за короля партия продолжается");
            Eq(first.PointsWhite, 1, "светлые получили +1 очко за короля");
            Eq(first.PointsBlack, 0, "тёмные очков не получили");
            Eq(first.Round, 2, "после очка за короля при 0:0 открыт раунд 2");
            Eq(first.Winner, (PlayerColor?)null, "победителя ещё нет");
            Eq(first.GetPiece(I(4, 11)).Value.Type, Kg, "в новом раунде король тёмных на e12");
            True(first.LastScoreEvent.Contains("Король пал!") && first.LastScoreEvent.Contains("Счёт 1: 0")
                 && first.LastScoreEvent.Contains("Новый раунд."),
                "событие потери короля: " + first.LastScoreEvent);

            // 1:0 + очко за короля → 2:0, победа светлых.
            var win = new GameEngine(board, W, 1, 0, true);
            True(win.Select(I(2, 2)), "шашка c3 выбирается при счёте 1:0");
            True(win.LoadCatapult(I(2, 2)), "заряжание при счёте 1:0");
            Eq(win.FireCatapult(I(6, 3)), StepResult.GameOver, "второе очко за короля завершает партию");
            Eq(win.Phase, GamePhase.PointsWin, "при 2:0 — победа по очкам");
            Eq(win.Winner, (PlayerColor?)W, "победа светлых");
            Eq(win.PointsWhite, 2, "у светлых 2 очка");
            Eq(win.Round, 1, "без нового раунда");
            True(win.LastScoreEvent.Contains("Король пал!") && win.LastScoreEvent.Contains("Счёт 2: 0"),
                "событие победы по очкам: " + win.LastScoreEvent);

            // 0:1 + очко за короля → 1:1, ничья.
            var draw = new GameEngine(board, W, 0, 1, true);
            True(draw.Select(I(2, 2)), "шашка c3 выбирается при счёте 0:1");
            True(draw.LoadCatapult(I(2, 2)), "заряжание при счёте 0:1");
            Eq(draw.FireCatapult(I(6, 3)), StepResult.GameOver, "очко за короля при 0:1 даёт ничью");
            Eq(draw.Phase, GamePhase.PointsDraw, "при 1:1 — ничья по очкам");
            Eq(draw.Winner, (PlayerColor?)null, "у ничьей нет победителя");
            Eq(draw.PointsWhite, 1, "у светлых 1 очко");
            Eq(draw.PointsBlack, 1, "у тёмных 1 очко");

            // Отсутствие короля в стартовой позиции тоже считается очком, а не поражением.
            var noKing = Make(W,
                P(2, 2, Ck, W), P(3, 3, Ck, B),
                P(7, 11, Kg, B));
            Eq(noKing.Phase, GamePhase.Playing, "после очка за отсутствующего короля начался раунд 2");
            Eq(noKing.Round, 2, "новый раунд после очка за короля");
            Eq(noKing.PointsBlack, 1, "тёмные получили +1 за короля");
            Eq(noKing.Winner, (PlayerColor?)null, "единственное очко ещё не победа");

            // Король есть, но шахматных фигур кроме него нет — этого достаточно.
            var onlyKing = Make(W, P(0, 0, Kg, W), P(7, 11, Kg, B));
            Eq(onlyKing.Phase, GamePhase.Playing, "один король — ещё не поражение");

            // Если нет короля, но остались другие шахматные фигуры: +1 за короля
            // и +1 за шашки дают 1:1 — ничью, а не немедленное поражение.
            var noKingButChecker = Make(W,
                P(0, 0, Rk, W), P(2, 2, Ck, W), P(7, 11, Kg, B));
            Eq(noKingButChecker.Phase, GamePhase.PointsDraw, "очко за короля и очко за шашки дают 1:1");
            Eq(noKingButChecker.PointsWhite, 1, "светлые получили очко за шашки");
            Eq(noKingButChecker.PointsBlack, 1, "тёмные получили очко за короля");
            Eq(noKingButChecker.Winner, (PlayerColor?)null, "ничья без победителя");
        }

        private static void TestCheckerBlocksCheck()
        {
            // Белая шашка e3 (4,2) прикрывает короля e1 от ладьи e8. Взятие f4 → g5
            // уводит шашку с e-линии и открывает шах — действие нелегально.
            var e = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(4, 7, Rk, B),
                P(4, 2, Ck, W), P(5, 3, Ck, B));
            False(e.IsInCheck, "шашка на e3 перекрывает линию ладьи — шаха нет");
            False(e.Select(I(4, 2)), "шашку e3 нельзя выбрать: взятие f4 → g5 открывает шах королю");
            Eq(e.SideToMove, W, "сторона хода не изменилась");

            // При шахе дамка может прийти на линию и закрыть шах.
            var e2 = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(4, 7, Rk, B),
                P(6, 2, Dm, W));
            True(e2.IsInCheck, "король под шахом ладьи");
            True(e2.Select(I(6, 2)), "дамка может спасти короля");
            True(e2.GetAllowedDestinations().Contains(I(4, 4)), "дамка встаёт на e5 между ладьёй и королём");
            Eq(e2.TryStep(I(6, 2), I(4, 4)), StepResult.TurnEnded, "блокировка шахом засчитана как ход");
            False(e2.IsInCheck, "новый король (тёмный) не под шахом; белый спасён");
            Eq(e2.Phase, GamePhase.Playing, "игра продолжается");
        }

        private static void TestCheckRestrictsMoves()
        {
            // Белый король e1 под шахом ладьи e8. У белой шашки c3 есть взятие b4
            // с приземлением на a5. Оно не закрывает линию e и не бьёт ладью,
            // поэтому при шахе такой выбор нелеген: шашка остаётся недоступной.
            var e = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(4, 7, Rk, B),
                P(2, 2, Ck, W), P(1, 3, Ck, B));
            True(e.IsInCheck, "шах налицо");
            False(e.Select(I(2, 2)), "шашка с взятием, не снимающим шах, не выбирается");
            Eq(e.SideToMove, W, "сторона хода не изменилась после отклонённого выбора");

            // Другая позиция: у шашки c3 нет взятия, но её тихие ходы b4/d4 не
            // закрывают линию шахующей ладьи e8 — значит, выбрать её тоже нельзя.
            var quiet = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(4, 7, Rk, B),
                P(2, 2, Ck, W));
            True(quiet.IsInCheck, "тихая шашка не отменяет шах");
            False(quiet.Select(I(2, 2)), "тихие ходы шашки, не снимающие шах, недоступны");

            // Король под шахом выбирается, но не может пойти на e2 — поле всё ещё
            // под боем той же ладьи. Безопасные отходы на d1/f1/d2/f2 остаются.
            var king = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(4, 7, Rk, B),
                P(2, 2, Ck, W), P(1, 3, Ck, B));
            True(king.Select(I(4, 0)), "король под шахом выбирается");
            int[] kingMoves = king.GetAllowedDestinations().ToArray();
            False(kingMoves.Contains(I(4, 1)), "король не может пойти на e2 — поле под боем ладьи");
            True(kingMoves.Contains(I(3, 0)), "у короля остаётся безопасный отход d1");
            True(kingMoves.Contains(I(5, 0)), "у короля остаётся безопасный отход f1");
            Eq(king.TryStep(I(4, 0), I(3, 0)), StepResult.TurnEnded, "король уходит с шахованной линии");
            Eq(king.SideToMove, B, "ход передан тёмным");

            // Король не может встать и под другую фигуру: поле d1 держит чёрный конь.
            var knightGuard = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B), P(4, 7, Rk, B),
                P(1, 1, Kn, B));
            True(knightGuard.IsInCheck, "король под шахом ладьи");
            True(knightGuard.Select(I(4, 0)), "король под шахом выбирается");
            False(knightGuard.GetAllowedDestinations().Contains(I(3, 0)),
                "d1 под боем коня b2 — король туда не идёт");
            True(knightGuard.GetAllowedDestinations().Contains(I(5, 0)),
                "f1 конь b2 не держит — отход остаётся");
        }

        private static void TestDamkaCheck()
        {
            // Чёрная дамка c4 бьёт белого короля e2 через d3; за королём есть
            // свободная клетка f1, поэтому это настоящий шах.
            var e = Make(W,
                P(4, 1, Kg, W), P(7, 11, Kg, B),
                P(2, 3, Dm, B), P(0, 2, Ck, W));
            True(e.IsInCheck, "дамка c4 даёт шах королю e2");
            True(e.Select(I(4, 1)), "король под шахом дамки выбирается");
            List<int> moves = e.GetAllowedDestinations();
            False(moves.Contains(I(3, 2)), "король не может пойти на d3 — дамка побьёт его с приземлением e2");
            True(moves.Contains(I(3, 0)), "безопасный отход на d1 доступен");
            True(moves.Contains(I(4, 0)), "безопасный отход на e1 доступен");
            True(moves.Contains(I(5, 1)), "безопасный отход на f2 доступен");
            Eq(e.TryStep(I(4, 1), I(3, 0)), StepResult.TurnEnded, "король уходит из-под шаха дамки");
            Eq(e.SideToMove, B, "ход передан тёмным");

            // Обычная шашка d2 рядом с королём e1 не даёт шаха: она не бьёт
            // шахматные фигуры, а король не может её взять — клетка просто занята.
            var c = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(3, 1, Ck, B), P(0, 2, Ck, W));
            False(c.IsInCheck, "обычная шашка d2 не атакует короля e1");
            True(c.Select(I(4, 0)), "король выбирается, несмотря на шашку d2");
            False(c.GetAllowedDestinations().Contains(I(3, 1)), "король не может встать на занятую шашкой d2");

            // На краю доски за королём нет клетки приземления — взятие дамкой
            // невозможно, поэтому сам по себе такой дамки недостаточно для шаха.
            var edge = Make(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Dm, B), P(0, 2, Ck, W));
            False(edge.IsInCheck, "дамка c3 на диагонали c3–d2–e1 без клетки приземления f0 не даёт шаха");
        }

        private static void TestCatapultRespectsCheck()
        {
            // Белая шашка e3 прикрывает короля e1 от ладьи e5 и сама не может
            // безопасно пойти — её тихие ходы открывают шах. Но заряжание в катапульту
            // возможно: выстрел e5 уничтожает ладью и снимает шах. Это особая
            // допустимая возможность, поэтому шашку нужно разрешить выбрать.
            var e = MakeCatapult(W,
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(4, 4, Rk, B), P(4, 2, Ck, W));
            False(e.IsInCheck, "пока шашка e3 прикрывает короля, шаха нет");
            True(e.Select(I(4, 2)), "прикрывающую шашку e3 можно выбрать для заряжания, если есть безопасный выстрел");
            Eq(e.GetAllowedDestinations().Count, 0, "обычных безопасных ходов у шашки e3 нет");
            True(e.CanLoadCatapult(I(4, 2)), "заряжание e3 разрешено: выстрелом можно снять шах");
            True(e.LoadCatapult(I(4, 2)), "шашка e3 заряжена в катапульту");
            True(e.IsInCheck, "после снятия шашки e3 с линии король под шахом ладьи e5");

            int landing;
            False(e.TryResolveCatapultTarget(I(0, 3), out landing),
                "выстрел в a4 не закрывает линию e и оставляет короля под шахом — цель запрещена");
            True(e.TryResolveCatapultTarget(I(4, 4), out landing) && landing == I(4, 4),
                "выстрел в ладью e5 допустим: он снимает шах");
            Eq(e.FireCatapult(I(0, 3)), StepResult.Invalid, "нелегальный выстрел a4 отклонён");
            True(e.IsInCheck, "после отклонённого выстрела шах сохраняется");
            Eq(e.FireCatapult(I(4, 4)), StepResult.TurnEnded, "выстрел в ладью e5 завершает ход");
            Eq(e.SideToMove, B, "после выстрела ход передан тёмным");
            False(e.GetPiece(I(4, 4)).HasValue, "ладью e5 уничтожил выстрел");
        }

        private static void TestCastling()
        {
            var e = Make(W,
                P(4, 0, Kg, W), P(7, 0, Rk, W), P(7, 11, Kg, B));
            True(e.Select(I(4, 0)), "король выбирается");
            True(e.GetAllowedDestinations().Contains(I(6, 0)), "короткая рокировка доступна");
            Eq(e.TryStep(I(4, 0), I(6, 0)), StepResult.TurnEnded, "рокировка сделана");
            Eq(e.GetPiece(I(6, 0)).Value.Type, Kg, "король на g1");
            Eq(e.GetPiece(I(5, 0)).Value.Type, Rk, "ладья на f1");
            False(e.GetPiece(I(7, 0)).HasValue, "h1 пуста");
            True(e.MoveLog[0].Contains("0–0"), "в журнале 0–0");

            // Длинная рокировка.
            var eLong = Make(W,
                P(4, 0, Kg, W), P(0, 0, Rk, W), P(7, 11, Kg, B));
            True(eLong.Select(I(4, 0)), "король выбирается для длинной рокировки");
            True(eLong.GetAllowedDestinations().Contains(I(2, 0)), "длинная рокировка доступна");
            Eq(eLong.TryStep(I(4, 0), I(2, 0)), StepResult.TurnEnded, "длинная рокировка сделана");
            Eq(eLong.GetPiece(I(2, 0)).Value.Type, Kg, "король на c1");
            Eq(eLong.GetPiece(I(3, 0)).Value.Type, Rk, "ладья на d1");

            // Рокировка через битое поле запрещена: чёрная ладья f11 держит f1.
            var eAttacked = Make(W,
                P(4, 0, Kg, W), P(7, 0, Rk, W),
                P(5, 10, Rk, B), P(0, 11, Kg, B));
            False(eAttacked.IsInCheck, "сам король e1 пока не под шахом");
            True(eAttacked.Select(I(4, 0)), "король выбирается");
            False(eAttacked.GetAllowedDestinations().Contains(I(6, 0)),
                "рокировка через атакованное f1 запрещена");
            Eq(eAttacked.TryStep(I(4, 0), I(6, 0)), StepResult.Invalid,
                "попытка рокировки через битое поле отклонена");
            Eq(eAttacked.GetPiece(I(4, 0)).Value.Type, Kg, "король остался на e1");
            Eq(eAttacked.SideToMove, W, "ход не передан");

            // Из-под шаха рокировка тоже запрещена, хотя король выбирается.
            var eCheck = Make(W,
                P(4, 0, Kg, W), P(7, 0, Rk, W),
                P(4, 7, Rk, B), P(0, 11, Kg, B));
            True(eCheck.IsInCheck, "король под шахом");
            True(eCheck.Select(I(4, 0)), "король под шахом выбирается");
            False(eCheck.GetAllowedDestinations().Contains(I(6, 0)),
                "в шахе рокировка запрещена");
            Eq(eCheck.TryStep(I(4, 0), I(6, 0)), StepResult.Invalid,
                "попытка рокировки из-под шаха отклонена");
            True(eCheck.IsInCheck, "король остался под шахом — индикатор не пропал");

            // Рокировка в атакованную клетку назначения запрещена: ладья g11 держит g1.
            var eDestAttacked = Make(W,
                P(4, 0, Kg, W), P(7, 0, Rk, W),
                P(6, 10, Rk, B), P(0, 11, Kg, B));
            False(eDestAttacked.IsInCheck, "король e1 не под шахом");
            True(eDestAttacked.Select(I(4, 0)), "король выбирается");
            False(eDestAttacked.GetAllowedDestinations().Contains(I(6, 0)),
                "король не может рокироваться на g1 под боем ладьи g11");

            // После хода ладьёй и возвращения права на рокировку теряются.
            var eMoved = Make(W,
                P(4, 0, Kg, W), P(7, 0, Rk, W),
                P(0, 11, Kg, B), P(1, 10, Kn, B));
            True(eMoved.Select(I(7, 0)), "ладья h1 выбирается");
            Eq(eMoved.TryStep(I(7, 0), I(7, 1)), StepResult.TurnEnded, "ладья h1–h2");
            True(eMoved.Select(I(1, 10)), "чёрный конь b11 выбирается");
            Eq(eMoved.TryStep(I(1, 10), I(3, 9)), StepResult.TurnEnded, "конь b11–d10");
            True(eMoved.Select(I(7, 1)), "ладья h2 выбирается");
            Eq(eMoved.TryStep(I(7, 1), I(7, 0)), StepResult.TurnEnded, "ладья вернулась на h1");
            True(eMoved.Select(I(3, 9)), "чёрный конь d10 выбирается");
            Eq(eMoved.TryStep(I(3, 9), I(1, 10)), StepResult.TurnEnded, "конь d10–b11");
            True(eMoved.Select(I(4, 0)), "король выбирается");
            False(eMoved.GetAllowedDestinations().Contains(I(6, 0)), "после хода ладьёй рокировка потеряна");
        }

        private static void TestSelectionLocks()
        {
            var e = new GameEngine();
            int pawn = I(1, 1);
            int[] before = SnapshotCodes(e);
            True(e.Select(pawn), "пешка выбирается");
            False(e.Select(I(1, 0)), "повторный выбор другой фигуры запрещён");
            False(e.Select(-1), "некорректный индекс отклонён");
            Eq(e.TryStep(pawn, I(1, 3)), StepResult.Invalid, "недопустимый шаг отклонён");
            Eq(e.SideToMove, W, "сторона не изменилась");
            Eq(e.SelectedIndex, pawn, "выбор сохранился");
            True(before.SequenceEqual(SnapshotCodes(e)), "доска не изменилась после недопустимого шага");
            Eq(e.TryStep(pawn, I(1, 2)), StepResult.TurnEnded, "допустимый шаг срабатывает");
            False(e.Select(I(1, 3)), "после завершения хода выбор снят, но чужой фигурой ходить нельзя");
        }

        private static int[] SnapshotCodes(GameEngine e)
        {
            int[] codes = new int[BoardGeometry.Size];
            for (int i = 0; i < codes.Length; i++)
            {
                Piece? p = e.GetPiece(i);
                codes[i] = p.HasValue ? GameSnapshot.EncodePiece(p.Value) : 0;
            }
            return codes;
        }

        private static void TestSnapshot()
        {
            var e = new GameEngine();
            GameSnapshot s = GameSnapshot.FromEngine(e);
            Eq(s.Revision, 0, "начальная ревизия");
            Eq(s.SideToMove, W, "снимок: ход светлых");
            Eq(s.Allowed.Length, 0, "снимок без выбора: клеток нет");
            True(e.Select(I(1, 1)), "выбор пешки");
            GameSnapshot s2 = GameSnapshot.FromEngine(e);
            Eq(s2.SelectedIndex, I(1, 1), "снимок: выбранная клетка");
            SameSet(s2.Allowed, new[] { I(1, 2) }, "снимок: доступные клетки");
            int nonEmpty = 0;
            int[] seenIds = new int[100];
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                if (s2.PieceCodes[i] != 0)
                {
                    nonEmpty++;
                    int id = s2.PieceIds[i];
                    True(id > 0 && id < seenIds.Length, "id фигуры корректен");
                    False(seenIds[id] != 0, "id фигур уникальны");
                    seenIds[id] = 1;
                    Piece p = GameSnapshot.DecodePiece(s2.PieceCodes[i], id);
                    Eq(p.Type, e.GetPiece(i).Value.Type, "код типа декодируется");
                    Eq(p.Owner, e.GetPiece(i).Value.Owner, "код владельца декодируется");
                }
            }
            Eq(nonEmpty, 48, "на старте 48 фигур");
            Eq(s2.Log.Length, 0, "журнал пуст");
        }

        private static void TestRandomGames()
        {
            int finished = 0, checkmates = 0, stalemates = 0, noChess = 0, pointsWins = 0, pointsDraws = 0, totalPlies = 0;
            for (int seed = 1; seed <= 24; seed++)
            {
                var rng = new Random(seed * 7919);
                var e = new GameEngine();
                int plies = 0;
                while (!e.IsGameOver && plies < 320)
                {
                    PlayerColor mover = e.SideToMove;
                    // Пробуем клетки в случайном порядке. Неудачный выбор не меняет состояние,
                    // а первый успешный сразу фиксируется (отменить выбор нельзя).
                    int chosenSquare = -1;
                    var candidates = Enumerable.Range(0, BoardGeometry.Size).OrderBy(v => rng.Next()).ToList();
                    foreach (int i in candidates)
                    {
                        if (e.Select(i))
                        {
                            if (e.SelectedIndex != i)
                                throw new Exception("после успешного выбора SelectedIndex не совпадает");
                            chosenSquare = i;
                            break;
                        }
                    }
                    if (chosenSquare == -1 || e.SelectedIndex == -1)
                        throw new Exception("Нет выбираемой фигуры в незавершённой партии, seed=" + seed);
                    int cur = e.SelectedIndex;
                    int guard = 0;
                    while (true)
                    {
                        guard++;
                        if (guard > 30) throw new Exception("Слишком длинная серия взятий, seed=" + seed);
                        List<int> dests = e.GetAllowedDestinations();
                        if (dests.Count == 0) throw new Exception("Выбрана фигура без доступных клеток");
                        int to = dests[rng.Next(dests.Count)];
                        Piece? beforeMove = e.GetPiece(cur);
                        StepResult r = e.TryStep(cur, to);
                        if (r == StepResult.AwaitingPromotion)
                        {
                            PieceType[] promos = { Qn, Rk, Bi, Kn };
                            if (!e.Promote(promos[rng.Next(promos.Length)]))
                                throw new Exception("Не удалось превратить пешку");
                            break;
                        }
                        if (r == StepResult.Invalid) throw new Exception("Сгенерирован недопустимый шаг");
                        if (r == StepResult.TurnContinues)
                        {
                            cur = to;
                            continue;
                        }
                        break;
                    }
                    plies++;
                    if (e.IsGameOver) break;
                    PlayerColor next = e.SideToMove;
                    int kings = 0;
                    for (int i = 0; i < BoardGeometry.Size; i++)
                    {
                        Piece? p = e.GetPiece(i);
                        if (p.HasValue && p.Value.Owner == next && p.Value.Type == Kg) kings++;
                    }
                    if (kings != 1) throw new Exception("У стороны без поражения не один король, seed=" + seed);
                    if (e.Phase == GamePhase.Playing && e.IsInCheck == false)
                    {
                        // Ничего не проверяем дополнительно: статус уже вычислен движком.
                    }
                }
                totalPlies += plies;
                if (e.IsGameOver)
                {
                    finished++;
                    if (e.Phase == GamePhase.Checkmate) checkmates++;
                    else if (e.Phase == GamePhase.Stalemate) stalemates++;
                    else if (e.Phase == GamePhase.NoChessPieces) noChess++;
                    else if (e.Phase == GamePhase.PointsWin) pointsWins++;
                    else if (e.Phase == GamePhase.PointsDraw) pointsDraws++;
                }
                // В любой позиции число фигур не превышает стартовые 48.
                int pieces = 0;
                for (int i = 0; i < BoardGeometry.Size; i++) if (e.GetPiece(i).HasValue) pieces++;
                True(pieces <= 48, "число фигур не растёт");
            }
            Console.WriteLine("  случайные партии: завершено " + finished + "/24, матов " + checkmates
                              + ", патов " + stalemates + ", без шахматных фигур " + noChess
                              + ", побед по очкам " + pointsWins + ", ничьих 1:1 " + pointsDraws
                              + ", полуходов " + totalPlies);
            True(totalPlies > 100, "случайные партии реально игрались");
        }

        private static void TestTimerModifier()
        {
            var timer = new GameTimer();
            timer.Configure(5 * 60 * 1000);
            True(timer.Enabled, "таймер включён после Configure");
            Eq(timer.TotalMs, 300000, "таймер комнаты — 5 минут");
            Eq(timer.WhiteMs, 300000.0, "у светлых полный запас");
            Eq(timer.BlackMs, 300000.0, "у тёмных полный запас");

            Check(timer.Tick(W, 299999.0) == null, "время ещё не вышло");
            Eq(timer.WhiteMs, 1.0, "часы ходящего списали время");
            Eq(timer.BlackMs, 300000.0, "часы соперника не идут");
            Eq(timer.Tick(W, 1.0), (PlayerColor?)W, "на нуле светлых таймер сообщает о истечении времени светлых");

            timer.Reset();
            Eq(timer.WhiteMs, 300000.0, "реванш возвращает полный запас светлым");
            Eq(timer.BlackMs, 300000.0, "реванш возвращает полный запас тёмным");
            timer.Tick(B, 1234.0);
            Eq(timer.WhiteMs, 300000.0, "на ходу тёмных часы светлых стоят");
            Eq(timer.BlackMs, 300000.0 - 1234.0, "на ходу тёмных идут их часы");

            timer.Configure(0);
            False(timer.Enabled, "Configure(0) выключает таймер");
            Check(timer.Tick(W, 5000.0) == null, "выключенный таймер не присуждает поражение");

            // Внештатная синхронизация: оба нуля. Таймер сообщает о ходящей стороне; исход — ничья.
            timer.Configure(1000);
            timer.SetRemaining(0.0, 0.0);
            Eq(timer.Tick(W, 16.0), (PlayerColor?)W, "оба нуля, ход светлых — сигнал истечения времени светлых");
            timer.SetRemaining(0.0, 0.0);
            Eq(timer.Tick(B, 16.0), (PlayerColor?)B, "оба нуля, ход тёмных — сигнал истечения времени тёмных");

            var engine = new GameEngine();
            int revision = engine.Revision;
            True(engine.FinishByTimeout(W), "FinishByTimeout завершает партию");
            Eq(engine.Phase, GamePhase.Timeout, "фаза — Timeout");
            Eq(engine.Winner, (PlayerColor?)null, "истечение времени — ничья, победителя нет");
            Eq(engine.Revision, revision + 1, "снимок таймаута получает новую ревизию");
            True(engine.IsGameOver, "партия после таймаута окончена");
            True(engine.MoveLog.Count == 1 && engine.MoveLog[0].Contains("Время вышло"), "таймаут записан в журнал");
            False(engine.FinishByTimeout(W), "повторный таймаут не меняет завершённую партию");
            GameSnapshot snap = GameSnapshot.FromEngine(engine);
            Eq(snap.Phase, GamePhase.Timeout, "снимок отражает фазу Timeout");
            Eq(snap.Winner, -1, "снимок отражает ничью по времени (Winner = -1)");
        }

        private static void PlayCaptureLastChecker(GameEngine e)
        {
            True(e.Select(I(2, 2)), "одиночная шашка выбирается ради взятия последней шашки");
            True(e.GetAllowedDestinations().Contains(I(0, 4)), "взятие b4 ведёт на a5");
            e.TryStep(I(2, 2), I(0, 4));
        }

        private static void TestScoringOutcomes()
        {
            PiecePlacement[] board =
            {
                P(4, 0, Kg, W), P(7, 11, Kg, B),
                P(2, 2, Ck, W), P(1, 3, Ck, B)
            };

            // 0:0 → очко за шашки. Доска не сбрасывается, партия продолжается.
            var e = Make(W, board);
            PlayCaptureLastChecker(e);
            Eq(e.Phase, GamePhase.Playing, "после первого очка за шашки партия продолжается");
            Eq(e.PointsWhite, 1, "светлые получили 1 очко за шашки");
            Eq(e.PointsBlack, 0, "у тёмных очков нет");
            Eq(e.Round, 1, "раунд не меняется после очка за шашки");
            Eq(e.SideToMove, B, "ход передан тёмным");
            False(e.IsGameOver, "очко за шашки само по себе не завершает партию");
            True(e.LastScoreEvent.Contains("за шашки") && e.LastScoreEvent.Contains("Счёт 1: 0"),
                "HUD получает описание очка за шашки: " + e.LastScoreEvent);
            False(e.GetPiece(I(1, 3)).HasValue, "последняя шашка тёмных снята");
            True(e.GetPiece(I(0, 4)).HasValue && e.GetPiece(I(0, 4)).Value.IsChecker,
                "у светлых осталась ровно одна шашка");

            // Продолжаем партию: очко за шашки повторно не начисляется.
            True(e.Select(I(7, 11)), "ход тёмного короля доступен");
            True(e.GetAllowedDestinations().Contains(I(7, 10)), "король h12 может пойти на h11");
            Eq(e.TryStep(I(7, 11), I(7, 10)), StepResult.TurnEnded, "ответный ход королём");
            Eq(e.PointsWhite, 1, "повторно очко за шашки не начислено");
            Eq(e.Phase, GamePhase.Playing, "партия всё ещё идёт");
            True(e.Select(I(0, 4)), "одиночная шашка выбирается для обычного хода");
            True(e.GetAllowedDestinations().Contains(I(1, 5)), "шашка a5 может пойти на b6");
            Eq(e.TryStep(I(0, 4), I(1, 5)), StepResult.TurnEnded, "одиночная шашка делает ход");
            Eq(e.PointsWhite, 1, "очко за шашки начисляется однократно");
            Eq(e.Round, 1, "без мата раунд остаётся первым");

            // 1:0 + очко за шашки → 2:0, победа светлых.
            var win = new GameEngine(board, W, 1, 0);
            PlayCaptureLastChecker(win);
            Eq(win.Phase, GamePhase.PointsWin, "второе очко за шашки — победа по очкам");
            Eq(win.Winner, (PlayerColor?)W, "победа светлых");
            Eq(win.PointsWhite, 2, "у светлых 2 очка");
            Eq(win.Round, 1, "раунд не менялся");
            True(win.LastScoreEvent.Contains("Счёт 2: 0"), "счёт в событии 2:0: " + win.LastScoreEvent);

            // 0:1 + очко за шашки → 1:1, ничья.
            var draw = new GameEngine(board, W, 0, 1);
            PlayCaptureLastChecker(draw);
            Eq(draw.Phase, GamePhase.PointsDraw, "при 1:1 — ничья по очкам");
            False(draw.Winner.HasValue, "у ничьей нет победителя");
            Eq(draw.PointsWhite, 1, "у светлых 1 очко");
            Eq(draw.PointsBlack, 1, "у тёмных 1 очко");
            True(draw.LastScoreEvent.Contains("Счёт 1: 1"), "счёт в событии 1:1: " + draw.LastScoreEvent);
        }

        private static PiecePlacement[] MateInOneBoard()
        {
            // Чёрный король a12 заперт тремя белыми шашками (a11, b11, b12): шахматный король
            // не может их взять. Конь b9 ходом на c11 даёт шах, при котором у чёрных нет
            // ни одного легального хода — это настоящий мат.
            return new[]
            {
                P(4, 0, Kg, W), P(1, 8, Kn, W),
                P(0, 10, Ck, W), P(1, 10, Ck, W), P(1, 11, Ck, W),
                P(0, 11, Kg, B), P(7, 0, Ck, B)
            };
        }

        private static StepResult PlayMateInOne(GameEngine e)
        {
            True(e.Select(I(1, 8)), "конь b9 выбирается для мата");
            True(e.GetAllowedDestinations().Contains(I(2, 10)), "конь может пойти на c11");
            return e.TryStep(I(1, 8), I(2, 10));
        }

        private static void TestCheckmateAtMatchPoint()
        {
            var win = new GameEngine(MateInOneBoard(), W, 1, 0);
            PlayMateInOne(win);
            Eq(win.Phase, GamePhase.PointsWin, "мат при счёте 1:0 приносит второе очко и победу");
            Eq(win.Winner, (PlayerColor?)W, "победа светлых по очкам");
            Eq(win.PointsWhite, 2, "у светлых 2 очка");
            Eq(win.Round, 1, "без нового раунда");
            True(win.LastScoreEvent.Contains("Мат!") && win.LastScoreEvent.Contains("Счёт 2: 0"),
                "событие матча: " + win.LastScoreEvent);

            var draw = new GameEngine(MateInOneBoard(), W, 0, 1);
            PlayMateInOne(draw);
            Eq(draw.Phase, GamePhase.PointsDraw, "мат при счёте 0:1 даёт 1:1 и ничью");
            False(draw.Winner.HasValue, "у ничьей нет победителя");
            Eq(draw.PointsWhite, 1, "у светлых 1 очко");
            Eq(draw.PointsBlack, 1, "у тёмных 1 очко");
            Eq(draw.Round, 1, "раунд не менялся");
            True(draw.LastScoreEvent.Contains("Счёт 1: 1"), "счёт в событии 1:1: " + draw.LastScoreEvent);
        }

    }
}
