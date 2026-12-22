using System;
using System.Collections.Generic;
using System.Linq;

namespace Shashmaty.Core
{
    /// <summary>
    /// Вся логика «Шашмат» без зависимости от Unity.
    ///
    /// Ключевые договорённости гибрида:
    ///  • шахматные фигуры бьют только шахматные; обычные шашки — только шашки,
    ///    а дамка бьёт и шашки, и шахматные фигуры (летучая, ходит по диагонали на любое расстояние);
    ///  • любая фигура занимает клетку и блокирует движение (конь, как в шахматах, перепрыгивает);
    ///  • ходы, серии взятий, заряжание+выстрел катапульты и рокировка допустимы, только если
    ///    после них свой король не под боем; под шахом нужно ответить, отойти или закрыться;
    ///  • если у конкретной шашки/дамки есть безопасное взятие, её собственные тихие ходы запрещены;
    ///    остальные шашки и все шахматные фигуры выбираются и ходят как обычно;
    ///  • шах сам по себе партию не завершает; очко за короля получает сторона, у которой
    ///    король остался, а король соперника погиб (взят дамкой/катапультой или получил мат);
    ///  • очко за шашки получает сторона, у которой остались шашки, а у соперника их не осталось;
    ///  • победа — 2 очка; у обоих по 1 очку — ничья; после очка за короля при 0:0 начинается новый раунд;
    ///  • взятие шашкой продолжается, пока есть продолжение (русские шашки, дамка летучая);
    ///  • пешка превращается по выбору игрока, рокировка и взятие на проходе поддерживаются.
    /// </summary>
    public sealed class GameEngine
    {
        private readonly Piece?[] _cells = new Piece?[BoardGeometry.Size];
        private readonly List<string> _moveLog = new List<string>();
        private int _nextId;
        private readonly int[] _points = new int[2];
        private readonly bool[] _checkerPointAwarded = new bool[2];
        private readonly bool[] _kingPointAwarded = new bool[2];
        private bool _catapultEnabled;
        private readonly Piece?[] _catapultLoaded = new Piece?[2];
        private readonly HashSet<int> _catapultUsedIds = new HashSet<int>();
        private readonly List<int> _capturedByWhite = new List<int>();
        private readonly List<int> _capturedByBlack = new List<int>();
        // Номер раунда: увеличивается после очка за короля при 0:0 и начала нового раунда.
        private int _round = 1;
        private string _lastScoreEvent = string.Empty;

        private readonly bool[] _kingMoved = new bool[2];
        // [сторона, 0 — ладья на линии a, 1 — ладья на линии h]
        private readonly bool[,] _rookMoved = new bool[2, 2];
        private int _enPassantTarget = -1;

        // Состояние выбора. Пока идёт серия взятий, _selectedIndex переезжает вместе с шашкой.
        private List<TurnAction> _activeActions = new List<TurnAction>();
        private int _progress;
        private bool _activeIsChecker;
        private int _selectionOrigin = -1;
        private int _selectedIndex = -1;

        private TurnAction _pendingPromotionAction;
        private PieceType _pendingPromotionFrom = PieceType.Pawn;

        public PlayerColor SideToMove { get; private set; }
        public GamePhase Phase { get; private set; }
        public PlayerColor? Winner { get; private set; }
        public bool IsInCheck { get; private set; }
        public int PromotionSquare { get; private set; } = -1;
        public int LastMoveFrom { get; private set; } = -1;
        public int LastMoveTo { get; private set; } = -1;
        public int SelectedIndex { get { return _selectedIndex; } }
        public int SelectionOrigin { get { return _selectionOrigin; } }
        public bool IsGameOver { get { return Phase != GamePhase.Playing; } }
        public IReadOnlyList<string> MoveLog { get { return _moveLog; } }
        public int Revision { get; private set; }
        public const int PointsToWin = 2;
        public int PointsWhite { get { return _points[(int)PlayerColor.White]; } }
        public int PointsBlack { get { return _points[(int)PlayerColor.Black]; } }
        public int Round { get { return _round; } }
        public string LastScoreEvent { get { return _lastScoreEvent; } }
        public bool CatapultEnabled { get { return _catapultEnabled; } }

        /// <summary>Заряженная шашка в катапульте стороны (или null, если катапульта пуста/выключена).</summary>
        public Piece? GetCatapultLoaded(PlayerColor side)
        {
            return _catapultLoaded[(int)side];
        }

        /// <summary>ID фигур, уже использовавших катапульту (заряжались в неё; повторно нельзя).</summary>
        public IEnumerable<int> CatapultUsedIds { get { return _catapultUsedIds; } }

        /// <summary>Закодированные типы фигур, захваченных указанной стороной (для панели трофеев).</summary>
        public IReadOnlyList<int> CapturedCodes(PlayerColor capturer)
        {
            return capturer == PlayerColor.White ? (IReadOnlyList<int>)_capturedByWhite : _capturedByBlack;
        }

        public int Points(PlayerColor side)
        {
            return _points[(int)side];
        }

        public Piece? GetPiece(int index)
        {
            if (!BoardGeometry.InBounds(index))
            {
                return null;
            }
            return _cells[index];
        }

        public static PlayerColor Opponent(PlayerColor color)
        {
            return color == PlayerColor.White ? PlayerColor.Black : PlayerColor.White;
        }

        public GameEngine()
            : this(StandardPlacement(), PlayerColor.White)
        {
        }

        /// <summary>Конструктор для нестандартных/тестовых позиций. Права на рокировку считаются сохранёнными.</summary>
        public GameEngine(IEnumerable<PiecePlacement> placements, PlayerColor sideToMove,
            int initialWhitePoints = 0, int initialBlackPoints = 0, bool catapultEnabled = false)
        {
            if (placements == null)
            {
                throw new ArgumentNullException("placements");
            }
            if (initialWhitePoints < 0 || initialWhitePoints > PointsToWin
                || initialBlackPoints < 0 || initialBlackPoints > PointsToWin)
            {
                throw new ArgumentOutOfRangeException("initialPoints", "Очки должны быть в диапазоне 0–2.");
            }
            _points[0] = initialWhitePoints;
            _points[1] = initialBlackPoints;
            _catapultEnabled = catapultEnabled;
            SideToMove = sideToMove;
            _nextId = 1;
            foreach (PiecePlacement p in placements)
            {
                if (!BoardGeometry.InBounds(p.X, p.Y))
                {
                    throw new ArgumentException("Фигура вне поля: " + p.X + "," + p.Y);
                }
                int index = BoardGeometry.Index(p.X, p.Y);
                if (_cells[index].HasValue)
                {
                    throw new ArgumentException("Две фигуры на клетке " + BoardGeometry.SquareName(index));
                }
                if (p.Type == PieceType.None)
                {
                    throw new ArgumentException("Нельзя добавить пустую фигуру");
                }
                _cells[index] = new Piece(p.Type, p.Owner, _nextId++);
            }
            EvaluateInitialStatus();
        }

        public static List<PiecePlacement> StandardPlacement()
        {
            var list = new List<PiecePlacement>();
            PieceType[] back = { PieceType.Rook, PieceType.Knight, PieceType.Bishop, PieceType.Queen,
                                 PieceType.King, PieceType.Bishop, PieceType.Knight, PieceType.Rook };

            // Ряды 1–2: светлые. Король e1, ферзь d1.
            for (int x = 0; x < 8; x++)
            {
                list.Add(new PiecePlacement(x, 0, back[x], PlayerColor.White));
                list.Add(new PiecePlacement(x, 1, PieceType.Pawn, PlayerColor.White));
            }
            // Ряды 3–4: восемь светлых шашек на тёмных клетках.
            for (int y = 2; y <= 3; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    if (BoardGeometry.IsDark(x, y))
                    {
                        list.Add(new PiecePlacement(x, y, PieceType.Checker, PlayerColor.White));
                    }
                }
            }
            // Ряды 9–10: восемь тёмных шашек.
            for (int y = 8; y <= 9; y++)
            {
                for (int x = 0; x < 8; x++)
                {
                    if (BoardGeometry.IsDark(x, y))
                    {
                        list.Add(new PiecePlacement(x, y, PieceType.Checker, PlayerColor.Black));
                    }
                }
            }
            // Ряды 11–12: тёмные, зеркально светлым (пешки в ряду 11, парадный ряд в ряду 12).
            for (int x = 0; x < 8; x++)
            {
                list.Add(new PiecePlacement(x, 10, PieceType.Pawn, PlayerColor.Black));
                list.Add(new PiecePlacement(x, 11, back[x], PlayerColor.Black));
            }
            return list;
        }

        // ───────────────────────── Выбор фигуры и ходы ─────────────────────────

        /// <summary>
        /// Выбирает фигуру. Отменить выбор нельзя; нельзя выбрать и фигуру без единого
        /// законного действия, иначе игрок оказался бы в тупике.
        /// </summary>
        public bool Select(int index)
        {
            if (IsGameOver || _selectedIndex != -1 || PromotionSquare != -1)
            {
                return false;
            }
            if (!BoardGeometry.InBounds(index))
            {
                return false;
            }
            Piece? piece = _cells[index];
            if (!piece.HasValue || piece.Value.Owner != SideToMove)
            {
                return false;
            }

            List<TurnAction> all = GetAllLegalActions(SideToMove);
            List<TurnAction> mine = all.Where(a => a.From == index).ToList();
            if (mine.Count == 0)
            {
                // Особая возможность «Катапульты»: выбранная шашка может быть
                // заряжена и выстрелом снять шах/не подставить короля. Она может
                // не иметь безопасных обычных ходов, но обязана оставаться выбираемой.
                if (!CanLoadCatapultCandidate(index)) return false;
            }

            _selectionOrigin = index;
            _selectedIndex = index;
            _activeActions = mine;
            _progress = 0;
            _activeIsChecker = mine.Count > 0 ? mine[0].IsChecker : true;
            return true;
        }

        /// <summary>Клетки, в которые на следующем шаге можно приехать выбранной фигурой.</summary>
        public List<int> GetAllowedDestinations()
        {
            var result = new List<int>();
            foreach (TurnAction action in _activeActions)
            {
                if (_progress < action.Landings.Count)
                {
                    int cell = action.Landings[_progress];
                    if (!result.Contains(cell))
                    {
                        result.Add(cell);
                    }
                }
            }
            return result;
        }

        /// <summary>Подмножество разрешённых клеток, приход в которые означает взятие.</summary>
        public List<int> GetCaptureDestinations()
        {
            var result = new List<int>();
            foreach (TurnAction action in _activeActions)
            {
                if (_progress < action.Captures.Count && action.Captures[_progress] >= 0)
                {
                    int cell = action.Landings[_progress];
                    if (!result.Contains(cell))
                    {
                        result.Add(cell);
                    }
                }
            }
            return result;
        }

        /// <summary>Совершает очередной шаг выбранной фигуры (после магнита на клетке).</summary>
        public StepResult TryStep(int fromIndex, int toIndex)
        {
            if (IsGameOver || PromotionSquare != -1 || _selectedIndex == -1 || fromIndex != _selectedIndex)
            {
                return StepResult.Invalid;
            }
            if (!GetAllowedDestinations().Contains(toIndex))
            {
                return StepResult.Invalid;
            }

            if (!_activeIsChecker)
            {
                return ApplyChessStep(toIndex);
            }
            return ApplyCheckerStep(toIndex);
        }

        private StepResult ApplyChessStep(int toIndex)
        {
            TurnAction action = _activeActions.FirstOrDefault(a => _progress < a.Landings.Count
                                                                    && a.Landings[_progress] == toIndex);
            if (action == null)
            {
                return StepResult.Invalid;
            }

            Piece moving = _cells[_selectedIndex].Value;
            int capturedSquare = action.Captures.Count > 0 ? action.Captures[0] : -1;
            Piece? capturedPiece = capturedSquare >= 0 ? _cells[capturedSquare] : null;
            if (capturedPiece.HasValue)
            {
                RecordCaptured(moving.Owner, capturedPiece.Value);
            }

            ApplyActionToBoard(_cells, action, false);
            UpdateCastlingRightsAfterMove(action, moving, capturedPiece, capturedSquare);

            _selectedIndex = -1;
            _selectionOrigin = -1;
            _activeActions.Clear();
            _progress = 0;

            if (action.PromotesPawn)
            {
                // Ход ещё не завершён: сначала игрок выбирает фигуру превращения.
                _pendingPromotionAction = action;
                _pendingPromotionFrom = moving.Type;
                PromotionSquare = toIndex;
                return StepResult.AwaitingPromotion;
            }

            return CompleteTurn(action, moving.Type, null);
        }

        private StepResult ApplyCheckerStep(int toIndex)
        {
            List<TurnAction> matching = _activeActions
                .Where(a => _progress < a.Landings.Count && a.Landings[_progress] == toIndex).ToList();
            if (matching.Count == 0)
            {
                return StepResult.Invalid;
            }

            // Для одного и того же прыжка клетка взятия однозначна.
            int over = matching[0].Captures[_progress];
            Piece moving = _cells[_selectedIndex].Value;
            _cells[_selectedIndex] = null;
            if (over >= 0)
            {
                if (_cells[over].HasValue)
                {
                    RecordCaptured(moving.Owner, _cells[over].Value);
                }
                _cells[over] = null;
            }
            if (moving.Type == PieceType.Checker && IsPromotionRow(moving.Owner, toIndex))
            {
                moving = moving.WithType(PieceType.Damka);
            }
            _cells[toIndex] = moving;
            _progress++;
            _selectedIndex = toIndex;
            _activeActions = matching;

            bool continues = _activeActions.Any(a => _progress < a.Landings.Count);
            if (continues)
            {
                return StepResult.TurnContinues;
            }

            TurnAction completed = _activeActions[0];
            return CompleteTurn(completed, moving.Type, null);
        }

        /// <summary>Выбор фигуры превращения пешки: ферзь, ладья, слон или конь.</summary>
        public bool Promote(PieceType choice)
        {
            if (PromotionSquare < 0 || _pendingPromotionAction == null)
            {
                return false;
            }
            if (choice != PieceType.Queen && choice != PieceType.Rook
                && choice != PieceType.Bishop && choice != PieceType.Knight)
            {
                return false;
            }
            int square = PromotionSquare;
            Piece pawn = _cells[square].Value;
            _cells[square] = pawn.WithType(choice);
            PromotionSquare = -1;
            TurnAction action = _pendingPromotionAction;
            _pendingPromotionAction = null;
            CompleteTurn(action, _pendingPromotionFrom, choice);
            return true;
        }

        private StepResult CompleteTurn(TurnAction action, PieceType finalPieceType, PieceType? promotionChoice)
        {
            _selectedIndex = -1;
            _selectionOrigin = -1;
            _activeActions.Clear();
            _progress = 0;
            _pendingPromotionAction = null;
            PromotionSquare = -1;

            // Взятие на проходе живёт ровно один ход.
            if (!action.IsChecker && action.IsDoublePawnPush)
            {
                _enPassantTarget = EnPassantSquareBehind(action.From, action.Landings[0]);
            }
            else
            {
                _enPassantTarget = -1;
            }

            LastMoveFrom = action.From;
            LastMoveTo = action.Landings[action.Landings.Count - 1];
            SideToMove = Opponent(SideToMove);
            PlayerColor mover = Opponent(SideToMove);
            string notation = FormatNotation(action, finalPieceType, promotionChoice);
            return EvaluateAfterAction(mover, notation);
        }

        /// <summary>
        /// Общий разбор завершённого действия (обычного хода или выстрела катапульты):
        /// шах/мат, очки за шашки и короля, пат, запись журнала.
        /// К этому моменту доска уже изменена, а SideToMove передан сопернику.
        /// </summary>
        private StepResult EvaluateAfterAction(PlayerColor mover, string notation)
        {
            IsInCheck = IsKingInCheck(_cells, SideToMove);
            bool kingFell = FindKing(_cells, SideToMove) < 0;
            // 1. Если король стороны, обязанной ходить, погиб, очко получает сторона,
            //    у которой король остался. Это не поражение сразу — действует общий счёт до 2 очков.
            List<TurnAction> legalMoves = kingFell ? new List<TurnAction>() : GetAllLegalActions(SideToMove);
            bool hasLegalMoves = !kingFell && (legalMoves.Count > 0
                                               || HasAnyLegalCatapultAction(SideToMove, legalMoves));
            bool checkmate = !kingFell && !hasLegalMoves && IsInCheck;
            bool stalemate = !kingFell && !hasLegalMoves && !IsInCheck;
            if (checkmate) notation += "#";
            else if (IsInCheck) notation += "+";

            // 2. Очки за шашки: у стороны осталась хотя бы одна шашка (простая или дамка),
            //    а у соперника шашек нет. Условие проверяется после завершённого хода/серии
            //    взятий; очко за шашки начисляется однократно за раунд каждой стороне.
            var scoreEvents = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                PlayerColor side = (PlayerColor)i;
                if (_checkerPointAwarded[i] || !HasCheckerPointCondition(side)) continue;
                _checkerPointAwarded[i] = true;
                if (AwardPoint(side))
                {
                    scoreEvents.Add(SideName(side) + " получают +1 очко за шашки: у соперника не осталось шашек.");
                }
            }

            // 3. Очко за короля получает сторона, у которой король остался, если король
            //    соперника погиб (взят дамкой/катапультой) или получил мат. Все очки этого
            //    хода сначала начисляются вместе, и только потом проверяется итог партии:
            //    ход может одновременно принести очко за шашки и очко за короля.
            PlayerColor kingScorer = Opponent(SideToMove);
            if ((kingFell || checkmate) && !_kingPointAwarded[(int)kingScorer])
            {
                _kingPointAwarded[(int)kingScorer] = true;
                if (AwardPoint(kingScorer))
                {
                    scoreEvents.Add((kingFell ? "Король пал! " : "Мат! ") + SideName(kingScorer)
                                    + " получают +1 очко за короля.");
                }
            }

            bool scored = scoreEvents.Count > 0;
            if (scored)
            {
                _lastScoreEvent = string.Join(" ", scoreEvents) + " Счёт " + _points[0] + ": " + _points[1] + ".";
            }

            // 4. Победа — 2 очка. Если у обоих по 1 очку — ничья. Эти исходы проверяются
            //    после начисления всех очков хода.
            if (scored && TryFinishByPoints())
            {
                _moveLog.Add(notation);
                Revision++;
                return StepResult.GameOver;
            }

            // 5. Очко за короля начислено, но партия ещё не окончена: после первого такого
            //    очка при 0:0 счёт стал 1:0. Начинаем новый раунд со стандартной расстановки;
            //    очки сохраняются, очки за шашки/короля в новом раунде снова доступны однократно.
            //    Если же очко за короля сразу дало 2 очка или 1:1 — TryFinishByPoints уже завершил партию.
            if (kingFell || checkmate)
            {
                scoreEvents.Add("Новый раунд.");
                _lastScoreEvent = string.Join(" ", scoreEvents) + " Счёт " + _points[0] + ": " + _points[1] + ".";
                _moveLog.Add(notation);
                StartNextRoundAfterKingPoint();
                Revision++;
                return StepResult.TurnEnded;
            }

            // 6. Пат остаётся ничьей (существующая механика). Начисленные ранее очки сохраняются
            //    в снимке, но итог партии — ничья; проверка очков была выше.
            if (stalemate)
            {
                Phase = GamePhase.Stalemate;
                Winner = null;
                _moveLog.Add(notation);
                Revision++;
                return StepResult.GameOver;
            }

            Phase = GamePhase.Playing;
            Winner = null;
            _moveLog.Add(notation);
            Revision++;
            return StepResult.TurnEnded;
        }

        /// <summary>
        /// Новый раунд после очка за короля (мат или гибель короля), не завершившего партию по очкам: доска сбрасывается к
        /// стандартной расстановке, очки сохраняются, снова ходят светлые. Флаги очков
        /// за раунд, книга трофеев, заряжание/«запылённость» катапульты сбрасываются.
        /// </summary>
        private void StartNextRoundAfterKingPoint()
        {
            _round++;
            Array.Clear(_cells, 0, _cells.Length);
            _nextId = 1;
            foreach (PiecePlacement p in StandardPlacement())
            {
                _cells[BoardGeometry.Index(p.X, p.Y)] = new Piece(p.Type, p.Owner, _nextId++);
            }
            _kingMoved[0] = _kingMoved[1] = false;
            _rookMoved[0, 0] = _rookMoved[0, 1] = _rookMoved[1, 0] = _rookMoved[1, 1] = false;
            _enPassantTarget = -1;
            _selectedIndex = -1;
            _selectionOrigin = -1;
            _activeActions.Clear();
            _progress = 0;
            _activeIsChecker = false;
            _pendingPromotionAction = null;
            _pendingPromotionFrom = PieceType.Pawn;
            PromotionSquare = -1;
            _checkerPointAwarded[0] = _checkerPointAwarded[1] = false;
            _kingPointAwarded[0] = _kingPointAwarded[1] = false;
            _catapultLoaded[0] = null;
            _catapultLoaded[1] = null;
            _catapultUsedIds.Clear();
            _capturedByWhite.Clear();
            _capturedByBlack.Clear();
            SideToMove = PlayerColor.White;
            Phase = GamePhase.Playing;
            Winner = null;
            IsInCheck = IsKingInCheck(_cells, SideToMove);
            LastMoveFrom = -1;
            LastMoveTo = -1;
        }

        // ───────────────────────── Катапульта ─────────────────────────

        private int[] GetBoardCodesForRules()
        {
            int[] codes = new int[BoardGeometry.Size];
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                if (_cells[i].HasValue) codes[i] = GameSnapshot.EncodePiece(_cells[i].Value);
            }
            return codes;
        }

        /// <summary>Проверка прицела текущей стороны: клетка в радиусе 8 и правило своей фигуры.</summary>
        public bool TryResolveCatapultTarget(int aimedCell, out int landingCell)
        {
            landingCell = -1;
            if (!_catapultEnabled || Phase != GamePhase.Playing || !_catapultLoaded[(int)SideToMove].HasValue)
            {
                return false;
            }
            PlayerColor side = SideToMove;
            int landing;
            if (!CatapultRules.TryResolveLanding(GetBoardCodesForRules(), side, aimedCell, out landing))
            {
                return false;
            }
            Piece? target = _cells[landing];
            if (target.HasValue && target.Value.Owner == side) return false;
            if (!CatapultFireLeavesKingSafe(_cells, side, _catapultLoaded[(int)side].Value, landing))
            {
                return false;
            }
            landingCell = landing;
            return true;
        }

        /// <summary>
        /// Можно ли зарядить выбранную шашку в свою катапульту. Только своя шашка (не
        /// шахматная фигура), только в свою пустую катапульту, один раз за партию. Пока у
        /// шашек есть обязательное взятие, заряжание запрещено — русские шашки обязаны взять.
        /// </summary>
         public bool CanLoadCatapult(int cell)
        {
            if (_selectedIndex != cell) return false;
            if (!CanLoadCatapultCandidate(cell)) return false;
            // Обязательное взятие ограничивает только САМУ эту шашку/дамку: если у неё
            // есть безопасное взятие, заряжать её нельзя. Активные действия уже
            // отфильтрованы по безопасности короля.
            for (int i = 0; i < _activeActions.Count; i++)
            {
                if (_activeActions[i].IsCapture) return false;
            }
            return true;
        }

        /// <summary>
        /// Кандидат на заряжание: своя шашка/дамка, катапульта свободна, шашка ещё
        /// не использовалась. Кроме того, после заряжания должен существовать хотя бы
        /// один безопасный для своего короля выстрел — иначе заряжание ведёт в тупик.
        /// </summary>
        private bool CanLoadCatapultCandidate(int cell)
        {
            if (!_catapultEnabled || Phase != GamePhase.Playing || PromotionSquare != -1) return false;
            if (!BoardGeometry.InBounds(cell)) return false;
            PlayerColor side = SideToMove;
            Piece? p = _cells[cell];
            if (!p.HasValue || p.Value.Owner != side || !p.Value.IsChecker) return false;
            if (_catapultLoaded[(int)side].HasValue) return false;
            // Ограничение «один раз» действует на обычную шашку. Дамка может заряжаться
            // снова, даже если пришла в дамки уже использовавшей её шашкой.
            if (p.Value.Type == PieceType.Checker && _catapultUsedIds.Contains(p.Value.Id)) return false;
            return HasLegalCatapultShotAfterLoading(cell);
        }

        private bool HasLegalCatapultShotAfterLoading(int cell)
        {
            PlayerColor side = SideToMove;
            Piece projectile = _cells[cell].Value;
            Piece?[] board = (Piece?[])_cells.Clone();
            board[cell] = null;
            int[] codes = BoardCodes(board);
            for (int aimed = 0; aimed < BoardGeometry.Size; aimed++)
            {
                int landing;
                if (!CatapultRules.TryResolveLanding(codes, side, aimed, out landing)) continue;
                Piece? target = board[landing];
                if (target.HasValue && target.Value.Owner == side) continue;
                if (CatapultFireLeavesKingSafe(board, side, projectile, landing)) return true;
            }
            return false;
        }

        private static int[] BoardCodes(Piece?[] board)
        {
            int[] codes = new int[BoardGeometry.Size];
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                if (board[i].HasValue) codes[i] = GameSnapshot.EncodePiece(board[i].Value);
            }
            return codes;
        }

        /// <summary>Проверяет, что выстрел не оставит короля стрелявшего под боем.</summary>
        private bool CatapultFireLeavesKingSafe(Piece?[] board, PlayerColor side, Piece projectile, int landing)
        {
            Piece?[] simulated = (Piece?[])board.Clone();
            ApplyCatapultFireToCells(simulated, side, projectile, landing);
            return !IsKingInCheck(simulated, side);
        }

        private static void ApplyCatapultFireToCells(Piece?[] cells, PlayerColor shooter, Piece projectile, int landing)
        {
            if (cells[landing].HasValue)
            {
                // Попадание в фигуру: уничтожены и цель, и снаряд.
                cells[landing] = null;
                return;
            }
            Piece landed = projectile;
            if (landed.Type == PieceType.Checker && IsPromotionRow(shooter, landing))
            {
                landed = landed.WithType(PieceType.Damka);
            }
            cells[landing] = landed;
        }

        /// <summary>
        /// Есть ли у стороны легальное действие катапультой: либо безопасный выстрел
        /// уже заряженной шашкой, либо заряжание + хотя бы один безопасный выстрел.
        /// Учитывается при определении мата/пата (обычные TurnAction сюда не входят).
        /// </summary>
        private bool HasAnyLegalCatapultAction(PlayerColor side, List<TurnAction> legalMoves)
        {
            if (!_catapultEnabled || Phase != GamePhase.Playing || PromotionSquare != -1) return false;
            Piece? loaded = _catapultLoaded[(int)side];
            if (loaded.HasValue)
            {
                int[] codes = GetBoardCodesForRules();
                for (int aimed = 0; aimed < BoardGeometry.Size; aimed++)
                {
                    int landing;
                    if (!CatapultRules.TryResolveLanding(codes, side, aimed, out landing)) continue;
                    Piece? target = _cells[landing];
                    if (target.HasValue && target.Value.Owner == side) continue;
                    if (CatapultFireLeavesKingSafe(_cells, side, loaded.Value, landing)) return true;
                }
                return false;
            }
            for (int cell = 0; cell < BoardGeometry.Size; cell++)
            {
                if (!CanLoadCatapultCandidate(cell)) continue;
                bool hasLegalCapture = false;
                for (int i = 0; i < legalMoves.Count; i++)
                {
                    if (legalMoves[i].From == cell && legalMoves[i].IsCapture) { hasLegalCapture = true; break; }
                }
                if (!hasLegalCapture) return true;
            }
            return false;
        }

        /// <summary>
        /// Заряжание: шашка снимается с поля и кладётся в катапульту. Ход НЕ передаётся —
        /// заряжание и последующий выстрел являются одним действием игрока. Сторона после
        /// заряжания обязана выстрелить (обычные ходы недоступны).
        /// </summary>
        public bool LoadCatapult(int cell)
        {
            if (!CanLoadCatapult(cell)) return false;
            PlayerColor side = SideToMove;
            Piece p = _cells[cell].Value;
            _cells[cell] = null;
            _catapultLoaded[(int)side] = p;
            _catapultUsedIds.Add(p.Id);
            _selectedIndex = -1;
            _selectionOrigin = -1;
            _activeActions.Clear();
            _progress = 0;
            _pendingPromotionAction = null;
            _enPassantTarget = -1;
            LastMoveFrom = -1;
            LastMoveTo = -1;
            IsInCheck = IsKingInCheck(_cells, side);
            Revision++;
            return true;
        }

        /// <summary>
        /// Выстрел катапульты (клик мышью по клетке-цели). После выстрела:
        ///  • пустая клетка — шашка приземляется туда (с обычным превращением в дамку на последнем ряду);
        ///  • фигура противника — обе фигуры уничтожаются и попадают в списки захваченных;
        ///  • своя фигура — приземление на ближайшую свободную клетку перед ней (CatapultRules);
        ///  • катапульта противника вне поля не является целью — попасть в неё нельзя.
        /// Выстрел завершает ход; шах/мат и очки оцениваются как после обычного хода.
        /// </summary>
        public StepResult FireCatapult(int targetCell)
        {
            if (!_catapultEnabled || Phase != GamePhase.Playing || PromotionSquare != -1) return StepResult.Invalid;
            PlayerColor shooter = SideToMove;
            Piece? loaded = _catapultLoaded[(int)shooter];
            if (!loaded.HasValue) return StepResult.Invalid;
            int landing;
            if (!TryResolveCatapultTarget(targetCell, out landing)) return StepResult.Invalid;
            Piece? target = _cells[landing];
            if (target.HasValue && target.Value.Owner == shooter) return StepResult.Invalid;

            Piece projectile = loaded.Value;
            _catapultLoaded[(int)shooter] = null;
            _catapultUsedIds.Add(projectile.Id);
            string notation;
            if (target.HasValue)
            {
                // Обе фигуры уничтожены. В списке захваченных у стрелявшего — цель,
                // у соперника — уничтоженная шашка снаряда.
                RecordCaptured(shooter, target.Value);
                RecordCaptured(Opponent(shooter), projectile);
                _cells[landing] = null;
                notation = "Катапульта: " + PieceName(projectile.Type) + " × "
                    + PieceName(target.Value.Type) + " " + BoardGeometry.SquareName(landing);
            }
            else
            {
                Piece landed = projectile;
                if (landed.Type == PieceType.Checker && IsPromotionRow(shooter, landing))
                {
                    landed = landed.WithType(PieceType.Damka);
                }
                _cells[landing] = landed;
                notation = "Катапульта: " + PieceName(projectile.Type) + " → " + BoardGeometry.SquareName(landing);
                if (landed.Type != projectile.Type)
                {
                    notation += " → " + PieceName(landed.Type);
                }
            }

            LastMoveFrom = -1;
            LastMoveTo = landing;
            _enPassantTarget = -1;
            _selectedIndex = -1;
            _selectionOrigin = -1;
            _activeActions.Clear();
            _progress = 0;
            _pendingPromotionAction = null;
            PromotionSquare = -1;
            SideToMove = Opponent(shooter);
            return EvaluateAfterAction(shooter, notation);
        }

        private void RecordCaptured(PlayerColor capturer, Piece victim)
        {
            List<int> list = capturer == PlayerColor.White ? _capturedByWhite : _capturedByBlack;
            list.Add(GameSnapshot.EncodePiece(victim));
        }

        private bool AwardPoint(PlayerColor side)
        {
            int index = (int)side;
            if (_points[index] >= PointsToWin) return false;
            _points[index]++;
            return true;
        }

        private static string SideName(PlayerColor side)
        {
            return side == PlayerColor.White ? "Светлые" : "Тёмные";
        }

        /// <summary>У стороны осталась хотя бы одна шашка (простая или дамка), а у соперника шашек нет.</summary>
        private bool HasCheckerPointCondition(PlayerColor side)
        {
            int own = 0;
            int enemy = 0;
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                Piece? p = _cells[i];
                if (!p.HasValue || !p.Value.IsChecker) continue;
                if (p.Value.Owner == side) own++;
                else enemy++;
            }
            return own >= 1 && enemy == 0;
        }

        /// <summary>
        /// Проверяет исход по очкам: 2 очка — победа, по 1 очку у обоих — ничья.
        /// В штатной партии счёт 1:1 означает одно очко за шашки и одно за короля.
        /// </summary>
        private bool TryFinishByPoints()
        {
            bool whiteWon = _points[0] >= PointsToWin;
            bool blackWon = _points[1] >= PointsToWin;
            if (whiteWon || blackWon)
            {
                if (whiteWon && blackWon)
                {
                    Phase = GamePhase.PointsDraw;
                    Winner = null;
                }
                else
                {
                    Phase = GamePhase.PointsWin;
                    Winner = whiteWon ? PlayerColor.White : PlayerColor.Black;
                }
                return true;
            }
            if (_points[0] >= 1 && _points[1] >= 1)
            {
                Phase = GamePhase.PointsDraw;
                Winner = null;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Немедленно завершает партию по истечении времени (модификатор «Таймер»).
        /// По правилам это НИЧЬЯ: Winner = null, фаза Timeout. Доска не меняется, ход не передаётся.
        /// Параметр loser сохранён для лога/совместимости вызова; победителя нет.
        /// </summary>
        public bool FinishByTimeout(PlayerColor loser)
        {
            if (Phase != GamePhase.Playing)
            {
                return false;
            }
            Phase = GamePhase.Timeout;
            Winner = null;
            SelectedIndexResetForTimeout();
            _moveLog.Add("Время вышло: ничья (у " + (loser == PlayerColor.White ? "светлых" : "тёмных") + " истекло время)");
            Revision++;
            return true;
        }

        private void SelectedIndexResetForTimeout()
        {
            _selectedIndex = -1;
            _selectionOrigin = -1;
            _activeActions.Clear();
            _progress = 0;
            PromotionSquare = -1;
            _pendingPromotionAction = null;
        }

        private static int EnPassantSquareBehind(int from, int to)
        {
            return BoardGeometry.Index(BoardGeometry.X(from), (BoardGeometry.Y(from) + BoardGeometry.Y(to)) / 2);
        }

        // ───────────────────────── Статус партии ─────────────────────────

        /// <summary>
        /// Статус стартовой/тестовой позиции из конструктора. Если условия очков уже выполнены
        /// (например, в тестовой позиции у одной стороны есть шашки, а у другой их нет, или
        /// сторона уже под матом), очки начисляются по тем же правилам, что и после хода.
        /// Для стандартной начальной позиции очков нет, фаза — Playing.
        /// </summary>
        private void EvaluateInitialStatus()
        {
            IsInCheck = IsKingInCheck(_cells, SideToMove);
            if (TryFinishByPoints())
            {
                return;
            }

            bool kingFell = FindKing(_cells, SideToMove) < 0;
            var scoreEvents = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                PlayerColor side = (PlayerColor)i;
                if (_checkerPointAwarded[i] || !HasCheckerPointCondition(side)) continue;
                _checkerPointAwarded[i] = true;
                if (AwardPoint(side))
                {
                    scoreEvents.Add(SideName(side) + " получают +1 очко за шашки: у соперника не осталось шашек.");
                }
            }

            List<TurnAction> legal = kingFell ? new List<TurnAction>() : GetAllLegalActions(SideToMove);
            bool hasLegalMoves = !kingFell && (legal.Count > 0
                                              || HasAnyLegalCatapultAction(SideToMove, legal));
            bool checkmate = !kingFell && !hasLegalMoves && IsInCheck;
            bool stalemate = !kingFell && !hasLegalMoves && !IsInCheck;
            PlayerColor kingScorer = Opponent(SideToMove);
            if ((kingFell || checkmate) && !_kingPointAwarded[(int)kingScorer])
            {
                _kingPointAwarded[(int)kingScorer] = true;
                if (AwardPoint(kingScorer))
                {
                    scoreEvents.Add((kingFell ? "Король пал! " : "Мат! ") + SideName(kingScorer)
                                    + " получают +1 очко за короля.");
                }
            }

            bool scored = scoreEvents.Count > 0;
            if (scored)
            {
                _lastScoreEvent = string.Join(" ", scoreEvents) + " Счёт " + _points[0] + ": " + _points[1] + ".";
                if (TryFinishByPoints()) return;
            }

            if (kingFell || checkmate)
            {
                // Очко за короля не завершило партию по очкам (например, 1:0) — начинаем новый раунд.
                scoreEvents.Add("Новый раунд.");
                _lastScoreEvent = string.Join(" ", scoreEvents) + " Счёт " + _points[0] + ": " + _points[1] + ".";
                StartNextRoundAfterKingPoint();
                return;
            }
            if (stalemate)
            {
                Phase = GamePhase.Stalemate;
                Winner = null;
                return;
            }
            Phase = GamePhase.Playing;
            Winner = null;
        }

        private static bool HasAnyChessPiece(Piece?[] board, PlayerColor side)
        {
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                Piece? p = board[i];
                if (p.HasValue && p.Value.Owner == side && p.Value.IsChess)
                {
                    return true;
                }
            }
            return false;
        }

        private List<TurnAction> GetAllLegalActions(PlayerColor side)
        {
            // Пока шашка заряжена в катапульту, сторона обязана выстрелить: обычные ходы недоступны.
            if (_catapultLoaded[(int)side].HasValue)
            {
                return new List<TurnAction>();
            }

            // Ход допустим, только если после него собственный король не под боем.
            // Это касается и шахматных фигур, и шашек/дамок, и полной серии взятий
            // (серия проверяется целиком, по итоговой позиции). Отдельно рокировка
            // проверяет шах и битые поля на пути в TryAddCastle.
            //
            // Обязательное взятие у конкретной шашки/дамки применяется уже к
            // БЕЗОПАСНЫМ взятиям: если все её взятия оставляли бы короля под боем,
            // она может идти тихо (если такой ход безопасен). Шахматные фигуры
            // этому правилу не подчиняются.
            var result = new List<TurnAction>();
            List<TurnAction> chess = GenerateChessPseudo(side);
            for (int i = 0; i < chess.Count; i++)
            {
                if (LeavesKingSafe(chess[i], side)) result.Add(chess[i]);
            }
            List<TurnAction> checkerCaptures = GenerateCheckerCaptures(side);
            var safeCaptureOrigins = new HashSet<int>();
            for (int i = 0; i < checkerCaptures.Count; i++)
            {
                if (!LeavesKingSafe(checkerCaptures[i], side)) continue;
                result.Add(checkerCaptures[i]);
                safeCaptureOrigins.Add(checkerCaptures[i].From);
            }
            List<TurnAction> checkerQuiet = GenerateCheckerQuiet(side);
            for (int i = 0; i < checkerQuiet.Count; i++)
            {
                if (safeCaptureOrigins.Contains(checkerQuiet[i].From)) continue;
                if (LeavesKingSafe(checkerQuiet[i], side)) result.Add(checkerQuiet[i]);
            }
            return result;
        }

        /// <summary>Доступ к уже отфильтрованным правилам легальным действиям для BotPlayer.</summary>
        internal List<TurnAction> GetLegalActionsForBot(PlayerColor side)
        {
            return GetAllLegalActions(side);
        }

        /// <summary>Итоговая позиция после хода/серии: свой король не атакован.</summary>
        private bool LeavesKingSafe(TurnAction action, PlayerColor side)
        {
            Piece?[] simulated = (Piece?[])_cells.Clone();
            ApplyActionToBoard(simulated, action, true);
            return !IsKingInCheck(simulated, side);
        }

        // ───────────────────────── Генерация шахматных ходов ─────────────────────────

        private List<TurnAction> GenerateChessPseudo(PlayerColor side)
        {
            var result = new List<TurnAction>();
            for (int from = 0; from < BoardGeometry.Size; from++)
            {
                Piece? maybe = _cells[from];
                if (!maybe.HasValue || maybe.Value.Owner != side || !maybe.Value.IsChess)
                {
                    continue;
                }
                Piece piece = maybe.Value;
                int fx = BoardGeometry.X(from);
                int fy = BoardGeometry.Y(from);

                switch (piece.Type)
                {
                    case PieceType.Pawn:
                        GeneratePawnMoves(side, from, fx, fy, result);
                        break;
                    case PieceType.Knight:
                        foreach (int[] off in KnightOffsets)
                        {
                            TryAddChessStep(side, from, fx + off[0], fy + off[1], piece.Type, false, false, result);
                        }
                        break;
                    case PieceType.Bishop:
                        GenerateSliderMoves(side, from, Bishops, piece.Type, result);
                        break;
                    case PieceType.Rook:
                        GenerateSliderMoves(side, from, Rooks, piece.Type, result);
                        break;
                    case PieceType.Queen:
                        GenerateSliderMoves(side, from, AllDirs, piece.Type, result);
                        break;
                    case PieceType.King:
                        foreach (int[] off in AllDirs)
                        {
                            TryAddChessStep(side, from, fx + off[0], fy + off[1], piece.Type, false, false, result);
                        }
                        GenerateCastles(side, from, fx, fy, result);
                        break;
                }
            }
            return result;
        }

        private static readonly int[][] AllDirs =
        {
            new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 },
            new[] { 1, 1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { -1, -1 }
        };
        private static readonly int[][] Rooks = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
        private static readonly int[][] Bishops = { new[] { 1, 1 }, new[] { 1, -1 }, new[] { -1, 1 }, new[] { -1, -1 } };
        private static readonly int[][] KnightOffsets =
        {
            new[] { 1, 2 }, new[] { 2, 1 }, new[] { -1, 2 }, new[] { -2, 1 },
            new[] { 1, -2 }, new[] { 2, -1 }, new[] { -1, -2 }, new[] { -2, -1 }
        };

        private void GeneratePawnMoves(PlayerColor side, int from, int fx, int fy, List<TurnAction> result)
        {
            int dir = side == PlayerColor.White ? 1 : -1;
            int oneY = fy + dir;
            int promoRow = side == PlayerColor.White ? 11 : 0;
            int startRow = side == PlayerColor.White ? 1 : 10;

            bool oneInBounds = BoardGeometry.InBounds(fx, oneY);
            int oneIndex = oneInBounds ? BoardGeometry.Index(fx, oneY) : -1;
            bool oneIsEmpty = oneInBounds && !_cells[oneIndex].HasValue;
            if (oneIsEmpty)
            {
                TurnAction one = NewChessAction(side, from, PieceType.Pawn, oneIndex, -1);
                one.PromotesPawn = oneY == promoRow;
                result.Add(one);
            }

            // Двойной ход возможен только с исходного ряда пешки. Промежуточная клетка
            // должна быть либо пустой, либо занятой ШАШКОЙ (не шахматной фигурой):
            // пешка перепрыгивает шашку на A3, но не может перепрыгнуть шахматную фигуру.
            // Клетка приземления при этом обязана быть полностью пустой.
            if (fy == startRow)
            {
                int twoY = fy + 2 * dir;
                if (BoardGeometry.InBounds(fx, twoY))
                {
                    int twoIndex = BoardGeometry.Index(fx, twoY);
                    bool twoIsEmpty = !_cells[twoIndex].HasValue;
                    bool intermediateAllowsJump = oneIsEmpty
                        || (oneInBounds && _cells[oneIndex].HasValue && _cells[oneIndex].Value.IsChecker);
                    if (twoIsEmpty && intermediateAllowsJump)
                    {
                        TurnAction two = NewChessAction(side, from, PieceType.Pawn, twoIndex, -1);
                        two.IsDoublePawnPush = true;
                        result.Add(two);
                    }
                }
            }

            for (int dx = -1; dx <= 1; dx += 2)
            {
                int tx = fx + dx;
                int ty = oneY;
                if (!BoardGeometry.InBounds(tx, ty))
                {
                    continue;
                }
                int to = BoardGeometry.Index(tx, ty);
                Piece? target = _cells[to];

                if (target.HasValue)
                {
                    if (target.Value.Owner != side && IsCapturableChess(target.Value))
                    {
                        TurnAction capture = NewChessAction(side, from, PieceType.Pawn, to, to);
                        capture.IsCapture = true;
                        capture.PromotesPawn = ty == promoRow;
                        result.Add(capture);
                    }
                    continue;
                }

                // Взятие на проходе: цель стоит позади только что сделавшей двойной шаг пешки.
                if (_enPassantTarget == to)
                {
                    int pawnSquare = BoardGeometry.Index(tx, fy);
                    Piece? victim = _cells[pawnSquare];
                    if (victim.HasValue && victim.Value.Owner != side && victim.Value.Type == PieceType.Pawn)
                    {
                        TurnAction ep = NewChessAction(side, from, PieceType.Pawn, to, pawnSquare);
                        ep.IsCapture = true;
                        ep.IsEnPassant = true;
                        ep.PromotesPawn = ty == promoRow;
                        result.Add(ep);
                    }
                }
            }
        }

        private static bool IsCapturableChess(Piece p)
        {
            // Короля в шахматах не снимают: партия заканчивается матом.
            return p.IsChess && p.Type != PieceType.King;
        }

        private void GenerateSliderMoves(PlayerColor side, int from, int[][] dirs, PieceType type, List<TurnAction> result)
        {
            int fx = BoardGeometry.X(from);
            int fy = BoardGeometry.Y(from);
            foreach (int[] d in dirs)
            {
                int x = fx + d[0];
                int y = fy + d[1];
                while (BoardGeometry.InBounds(x, y))
                {
                    int to = BoardGeometry.Index(x, y);
                    Piece? target = _cells[to];
                    if (!target.HasValue)
                    {
                        result.Add(NewChessAction(side, from, type, to, -1));
                    }
                    else
                    {
                        if (target.Value.Owner != side && IsCapturableChess(target.Value))
                        {
                            TurnAction cap = NewChessAction(side, from, type, to, to);
                            cap.IsCapture = true;
                            result.Add(cap);
                        }
                        // Любая фигура, включая шашку, перекрывает линию.
                        break;
                    }
                    x += d[0];
                    y += d[1];
                }
            }
        }

        private void TryAddChessStep(PlayerColor side, int from, int tx, int ty, PieceType type,
            bool isCastle, bool kingSide, List<TurnAction> result)
        {
            if (!BoardGeometry.InBounds(tx, ty))
            {
                return;
            }
            int to = BoardGeometry.Index(tx, ty);
            Piece? target = _cells[to];
            if (!target.HasValue)
            {
                result.Add(NewChessAction(side, from, type, to, -1));
            }
            else if (target.Value.Owner != side && IsCapturableChess(target.Value))
            {
                TurnAction cap = NewChessAction(side, from, type, to, to);
                cap.IsCapture = true;
                result.Add(cap);
            }
        }

        private TurnAction NewChessAction(PlayerColor side, int from, PieceType type, int to, int captureSquare)
        {
            var action = new TurnAction
            {
                From = from,
                Owner = side,
                PieceTypeAtStart = type,
                IsChecker = false
            };
            action.Landings.Add(to);
            action.Captures.Add(captureSquare);
            return action;
        }

        private void GenerateCastles(PlayerColor side, int from, int fx, int fy, List<TurnAction> result)
        {
            int homeY = side == PlayerColor.White ? 0 : 11;
            // Рокировка, как в шахматах, запрещена из-под шаха и через битое поле
            // (конечная клетка дополнительно проверяется LeavesKingSafe).
            if (fx != 4 || fy != homeY || _kingMoved[(int)side])
            {
                return;
            }
            TryAddCastle(side, from, homeY, true, result);
            TryAddCastle(side, from, homeY, false, result);
        }

        private void TryAddCastle(PlayerColor side, int from, int homeY, bool kingSide, List<TurnAction> result)
        {
            int line = kingSide ? 1 : 0;
            int rookX = kingSide ? 7 : 0;
            int rookFrom = BoardGeometry.Index(rookX, homeY);
            if (_rookMoved[(int)side, line])
            {
                return;
            }
            Piece? rook = _cells[rookFrom];
            if (!rook.HasValue || rook.Value.Owner != side || rook.Value.Type != PieceType.Rook)
            {
                return;
            }

            int minX = kingSide ? 5 : 1;
            int maxX = kingSide ? 6 : 3;
            for (int x = minX; x <= maxX; x++)
            {
                if (_cells[BoardGeometry.Index(x, homeY)].HasValue)
                {
                    return;
                }
            }

            int destX = kingSide ? 6 : 2;
            PlayerColor enemy = Opponent(side);
            if (IsSquareAttacked(_cells, from, enemy)) return;
            int transit = BoardGeometry.Index(kingSide ? 5 : 3, homeY);
            if (IsSquareAttacked(_cells, transit, enemy)) return;

            TurnAction castle = NewChessAction(side, from, PieceType.King, BoardGeometry.Index(destX, homeY), -1);
            castle.IsCastle = true;
            castle.IsKingSideCastle = kingSide;
            result.Add(castle);
        }

        // ───────────────────────── Генерация ходов шашек ─────────────────────────

        private List<TurnAction> GenerateCheckerQuiet(PlayerColor side)
        {
            var result = new List<TurnAction>();
            for (int from = 0; from < BoardGeometry.Size; from++)
            {
                Piece? maybe = _cells[from];
                if (!maybe.HasValue || maybe.Value.Owner != side || !maybe.Value.IsChecker)
                {
                    continue;
                }
                Piece p = maybe.Value;
                int fx = BoardGeometry.X(from);
                int fy = BoardGeometry.Y(from);

                if (p.Type == PieceType.Checker)
                {
                    int dir = side == PlayerColor.White ? 1 : -1;
                    for (int dx = -1; dx <= 1; dx += 2)
                    {
                        int x = fx + dx;
                        int y = fy + dir;
                        if (!BoardGeometry.InBounds(x, y))
                        {
                            continue;
                        }
                        int to = BoardGeometry.Index(x, y);
                        if (!_cells[to].HasValue)
                        {
                            result.Add(NewCheckerQuietAction(side, from, p.Type, to));
                        }
                    }
                }
                else
                {
                    foreach (int[] d in AllDirs)
                    {
                        int x = fx + d[0];
                        int y = fy + d[1];
                        while (BoardGeometry.InBounds(x, y))
                        {
                            int to = BoardGeometry.Index(x, y);
                            if (_cells[to].HasValue)
                            {
                                break;
                            }
                            result.Add(NewCheckerQuietAction(side, from, p.Type, to));
                            x += d[0];
                            y += d[1];
                        }
                    }
                }
            }
            return result;
        }

        private TurnAction NewCheckerQuietAction(PlayerColor side, int from, PieceType type, int to)
        {
            var action = new TurnAction
            {
                From = from,
                Owner = side,
                PieceTypeAtStart = type,
                IsChecker = true,
                IsCapture = false
            };
            action.Landings.Add(to);
            action.Captures.Add(-1);
            return action;
        }

        private List<TurnAction> GenerateCheckerCaptures(PlayerColor side)
        {
            var results = new List<TurnAction>();
            for (int from = 0; from < BoardGeometry.Size; from++)
            {
                Piece? maybe = _cells[from];
                if (!maybe.HasValue || maybe.Value.Owner != side || !maybe.Value.IsChecker)
                {
                    continue;
                }
                var captured = new HashSet<int>();
                var landings = new List<int>();
                var captures = new List<int>();
                SearchCheckerCaptures(from, from, maybe.Value.Type, side, captured, landings, captures, results);
            }
            return results;
        }

        /// <summary>
        /// DFS по серии взятий. Снятые шашки до конца серии считаются занятыми клетками,
        /// а повторно бить одну и ту же шашку нельзя (правило «турецкого удара»).
        /// </summary>
        private void SearchCheckerCaptures(int current, int origin, PieceType currentType, PlayerColor side,
            HashSet<int> captured, List<int> landings, List<int> captures, List<TurnAction> results)
        {
            int cx = BoardGeometry.X(current);
            int cy = BoardGeometry.Y(current);
            bool hasContinuation = false;

            if (currentType == PieceType.Checker)
            {
                foreach (int[] d in AllDirs)
                {
                    int mx = cx + d[0];
                    int my = cy + d[1];
                    int lx = cx + 2 * d[0];
                    int ly = cy + 2 * d[1];
                    if (!BoardGeometry.InBounds(lx, ly))
                    {
                        continue;
                    }
                    int over = BoardGeometry.Index(mx, my);
                    int landing = BoardGeometry.Index(lx, ly);
                    if (!IsCapturableByChecker(over, side, captured, false))
                    {
                        continue;
                    }
                    if (!IsEmptyLanding(landing, origin))
                    {
                        continue;
                    }

                    hasContinuation = true;
                    captured.Add(over);
                    landings.Add(landing);
                    captures.Add(over);
                    PieceType nextType = IsPromotionRow(side, landing) ? PieceType.Damka : currentType;
                    SearchCheckerCaptures(landing, origin, nextType, side, captured, landings, captures, results);
                    captures.RemoveAt(captures.Count - 1);
                    landings.RemoveAt(landings.Count - 1);
                    captured.Remove(over);
                }
            }
            else
            {
                // Летучая дамка: ищет первую фигуру на диагонали, бьёт ЛЮБУЮ фигуру
                // противника (шашку или шахматную), приземляется на любую свободную клетку за ней.
                foreach (int[] d in AllDirs)
                {
                    int x = cx + d[0];
                    int y = cy + d[1];
                    int over = -1;
                    while (BoardGeometry.InBounds(x, y))
                    {
                        int idx = BoardGeometry.Index(x, y);
                        if (idx != origin && _cells[idx].HasValue)
                        {
                            over = idx;
                            break;
                        }
                        x += d[0];
                        y += d[1];
                    }
                    if (over < 0 || !IsCapturableByChecker(over, side, captured, true))
                    {
                        continue;
                    }

                    int lx = x + d[0];
                    int ly = y + d[1];
                    while (BoardGeometry.InBounds(lx, ly))
                    {
                        int landing = BoardGeometry.Index(lx, ly);
                        if (!IsEmptyLanding(landing, origin))
                        {
                            break;
                        }

                        hasContinuation = true;
                        captured.Add(over);
                        landings.Add(landing);
                        captures.Add(over);
                        SearchCheckerCaptures(landing, origin, PieceType.Damka, side, captured, landings, captures, results);
                        captures.RemoveAt(captures.Count - 1);
                        landings.RemoveAt(landings.Count - 1);
                        captured.Remove(over);

                        lx += d[0];
                        ly += d[1];
                    }
                }
            }

            if (!hasContinuation && landings.Count > 0)
            {
                PieceType startType = _cells[origin].Value.Type;
                var action = new TurnAction
                {
                    From = origin,
                    Owner = side,
                    PieceTypeAtStart = startType,
                    IsChecker = true,
                    IsCapture = true,
                    Landings = new List<int>(landings),
                    Captures = new List<int>(captures)
                };
                results.Add(action);
            }
        }

        private bool IsCapturableByChecker(int index, PlayerColor side, HashSet<int> captured, bool isDamka)
        {
            if (captured.Contains(index))
            {
                return false;
            }
            Piece? p = _cells[index];
            // Обычная шашка бьёт только шашки; дамка — и шашки, и шахматные фигуры.
            return p.HasValue && p.Value.Owner != side && (isDamka || p.Value.IsChecker);
        }

        /// <summary>Клетка пуста для приземления; покинутая исходная клетка тоже считается пустой.</summary>
        private bool IsEmptyLanding(int index, int origin)
        {
            return index == origin || !_cells[index].HasValue;
        }

        private static bool IsPromotionRow(PlayerColor side, int index)
        {
            int y = BoardGeometry.Y(index);
            return side == PlayerColor.White ? y == 11 : y == 0;
        }

        // ───────────────────────── Применение хода и шах ─────────────────────────

        private void ApplyActionToBoard(Piece?[] cells, TurnAction action, bool forSimulation)
        {
            if (action.IsChecker)
            {
                Piece current = cells[action.From].Value;
                cells[action.From] = null;
                for (int i = 0; i < action.Landings.Count; i++)
                {
                    if (i < action.Captures.Count && action.Captures[i] >= 0)
                    {
                        cells[action.Captures[i]] = null;
                    }
                    if (current.Type == PieceType.Checker && IsPromotionRow(current.Owner, action.Landings[i]))
                    {
                        current = current.WithType(PieceType.Damka);
                    }
                    cells[action.Landings[i]] = current;
                }
                return;
            }

            Piece moving = cells[action.From].Value;
            cells[action.From] = null;
            if (action.Captures.Count > 0 && action.Captures[0] >= 0)
            {
                cells[action.Captures[0]] = null;
            }
            if (action.IsCastle)
            {
                int homeY = moving.Owner == PlayerColor.White ? 0 : 11;
                int rookFromX = action.IsKingSideCastle ? 7 : 0;
                int rookToX = action.IsKingSideCastle ? 5 : 3;
                int rookFrom = BoardGeometry.Index(rookFromX, homeY);
                int rookTo = BoardGeometry.Index(rookToX, homeY);
                cells[rookTo] = cells[rookFrom];
                cells[rookFrom] = null;
            }
            if (action.PromotesPawn && forSimulation)
            {
                moving = moving.WithType(PieceType.Queen);
            }
            cells[action.Landings[0]] = moving;
        }

        private static int FindKing(Piece?[] board, PlayerColor side)
        {
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                Piece? p = board[i];
                if (p.HasValue && p.Value.Owner == side && p.Value.Type == PieceType.King)
                {
                    return i;
                }
            }
            return -1;
        }

        private static bool IsKingInCheck(Piece?[] board, PlayerColor side)
        {
            int king = FindKing(board, side);
            return king >= 0 && IsSquareAttacked(board, king, Opponent(side));
        }

        /// <summary>
        /// Атакована ли клетка шахматными фигурами стороны bySide или её дамкой.
        /// Обычные шашки короля не атакуют (их можно только физически перекрыть).
        /// </summary>
        private static bool IsSquareAttacked(Piece?[] board, int target, PlayerColor bySide)
        {
            int tx = BoardGeometry.X(target);
            int ty = BoardGeometry.Y(target);

            // Пешки: белые идут вверх, тёмные вниз; атакуют по диагонали вперёд.
            int pawnDir = bySide == PlayerColor.White ? 1 : -1;
            for (int dx = -1; dx <= 1; dx += 2)
            {
                int px = tx + dx;
                int py = ty - pawnDir;
                if (BoardGeometry.InBounds(px, py))
                {
                    Piece? p = board[BoardGeometry.Index(px, py)];
                    if (p.HasValue && p.Value.Owner == bySide && p.Value.Type == PieceType.Pawn)
                    {
                        return true;
                    }
                }
            }

            foreach (int[] off in KnightOffsets)
            {
                int x = tx + off[0];
                int y = ty + off[1];
                if (!BoardGeometry.InBounds(x, y))
                {
                    continue;
                }
                Piece? p = board[BoardGeometry.Index(x, y)];
                if (p.HasValue && p.Value.Owner == bySide && p.Value.Type == PieceType.Knight)
                {
                    return true;
                }
            }

            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }
                    int x = tx + dx;
                    int y = ty + dy;
                    if (!BoardGeometry.InBounds(x, y))
                    {
                        continue;
                    }
                    Piece? p = board[BoardGeometry.Index(x, y)];
                    if (p.HasValue && p.Value.Owner == bySide && p.Value.Type == PieceType.King)
                    {
                        return true;
                    }
                }
            }

            foreach (int[] d in Rooks)
            {
                if (RayAttacked(board, tx, ty, d[0], d[1], bySide, true))
                {
                    return true;
                }
            }
        foreach (int[] d in Bishops)
        {
            if (RayAttacked(board, tx, ty, d[0], d[1], bySide, false))
            {
                return true;
            }
            if (DamkaAttacks(board, tx, ty, d[0], d[1], bySide))
            {
                return true;
            }
        }
        return false;
    }

        /// <summary>
        /// Дамка бьёт короля, как любую шахматную фигуру: по диагонали первым
        /// противником на пути и с хотя бы одной свободной клеткой для приземления
        /// сразу за ним (взятие дамкой обязательно требует клетку приземления).
        /// Обычные шашки короля не атакуют — они его перекрывают, но не берут.
        /// </summary>
        private static bool DamkaAttacks(Piece?[] board, int tx, int ty, int dx, int dy, PlayerColor bySide)
        {
            int x = tx + dx;
            int y = ty + dy;
            while (BoardGeometry.InBounds(x, y))
            {
                Piece? p = board[BoardGeometry.Index(x, y)];
                if (p.HasValue)
                {
                    if (p.Value.Owner != bySide || p.Value.Type != PieceType.Damka) return false;
                    // Клетка приземления находится ЗА королём по направлению
                    // дамка → король, то есть с противоположной от дамки стороны.
                    int lx = tx - dx;
                    int ly = ty - dy;
                    return BoardGeometry.InBounds(lx, ly) && !board[BoardGeometry.Index(lx, ly)].HasValue;
                }
                x += dx;
                y += dy;
            }
            return false;
        }

        private static bool RayAttacked(Piece?[] board, int tx, int ty, int dx, int dy,
            PlayerColor bySide, bool orthogonal)
        {
            int x = tx + dx;
            int y = ty + dy;
            while (BoardGeometry.InBounds(x, y))
            {
                Piece? p = board[BoardGeometry.Index(x, y)];
                if (p.HasValue)
                {
                    if (p.Value.Owner != bySide || !p.Value.IsChess)
                    {
                        return false;
                    }
                    if (orthogonal)
                    {
                        return p.Value.Type == PieceType.Rook || p.Value.Type == PieceType.Queen;
                    }
                    return p.Value.Type == PieceType.Bishop || p.Value.Type == PieceType.Queen;
                }
                x += dx;
                y += dy;
            }
            return false;
        }

        private void UpdateCastlingRightsAfterMove(TurnAction action, Piece moving, Piece? capturedPiece, int capturedSquare)
        {
            int owner = (int)moving.Owner;
            if (moving.Type == PieceType.King)
            {
                _kingMoved[owner] = true;
            }
            if (moving.Type == PieceType.Rook)
            {
                MarkRookHomeMoved(moving.Owner, action.From);
            }
            if (capturedPiece.HasValue && capturedPiece.Value.Type == PieceType.Rook)
            {
                MarkRookHomeMoved(capturedPiece.Value.Owner, capturedSquare);
            }
            if (action.IsCastle)
            {
                _kingMoved[owner] = true;
                _rookMoved[owner, action.IsKingSideCastle ? 1 : 0] = true;
            }
        }

        private void MarkRookHomeMoved(PlayerColor owner, int square)
        {
            int homeY = owner == PlayerColor.White ? 0 : 11;
            if (BoardGeometry.Y(square) != homeY)
            {
                return;
            }
            int x = BoardGeometry.X(square);
            if (x == 0)
            {
                _rookMoved[(int)owner, 0] = true;
            }
            else if (x == 7)
            {
                _rookMoved[(int)owner, 1] = true;
            }
        }

        // ───────────────────────── Запись хода ─────────────────────────

        private static string PieceName(PieceType type)
        {
            switch (type)
            {
                case PieceType.Pawn: return "Пешка";
                case PieceType.Knight: return "Конь";
                case PieceType.Bishop: return "Слон";
                case PieceType.Rook: return "Ладья";
                case PieceType.Queen: return "Ферзь";
                case PieceType.King: return "Король";
                case PieceType.Checker: return "Шашка";
                case PieceType.Damka: return "Дамка";
                default: return "Фигура";
            }
        }

        private static string FormatNotation(TurnAction action, PieceType finalPieceType, PieceType? promotionChoice)
        {
            string from = BoardGeometry.SquareName(action.From);
            if (action.IsChecker)
            {
                string sep = action.IsCapture ? "×" : "–";
                var parts = new List<string>();
                foreach (int cell in action.Landings)
                {
                    parts.Add(BoardGeometry.SquareName(cell));
                }
                string title = action.PieceTypeAtStart == PieceType.Damka ? "Дамка" : "Шашка";
                string promoted = finalPieceType == PieceType.Damka && action.PieceTypeAtStart != PieceType.Damka
                    ? " (дамка)" : string.Empty;
                return title + " " + from + sep + string.Join(sep, parts) + promoted;
            }

            if (action.IsCastle)
            {
                return "Король " + (action.IsKingSideCastle ? "0–0" : "0–0–0");
            }

            string sepChess = action.IsCapture ? "×" : "–";
            string text = PieceName(action.PieceTypeAtStart) + " " + from + sepChess
                          + BoardGeometry.SquareName(action.Landings[0]);
            if (promotionChoice.HasValue)
            {
                text += " → " + PieceName(promotionChoice.Value);
            }
            return text;
        }
    }
}
