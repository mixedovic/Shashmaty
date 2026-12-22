using System;
using System.Collections.Generic;

namespace Shashmaty.Core
{
    /// <summary>
    /// Простой, но полезный компьютерный соперник. Использует только публичные
    /// действия движка; по правилам сам находит безопасные ходы, серии взятий,
    /// превращения и (если обычных ходов нет) безопасный выстрел катапульты.
    /// </summary>
    public static class BotPlayer
    {
        public const string Nickname = "Бот";

        /// <summary>Выполняет один ход стороны, которая сейчас должна ходить. false — ходов нет.</summary>
        public static bool TryPlayTurn(GameEngine engine)
        {
            if (engine == null || engine.IsGameOver) return false;
            if (engine.PromotionSquare >= 0)
            {
                return engine.Promote(PieceType.Queen);
            }

            List<TurnAction> actions = engine.GetLegalActionsForBot(engine.SideToMove);
            if (actions != null && actions.Count > 0)
            {
                TurnAction best = Choose(actions, engine);
                if (best == null) return false;
                return Execute(engine, best);
            }

            // Катапульта — только запасной вариант, когда обычных легальных ходов нет.
            // CanLoadCatapult гарантирует хотя бы один безопасный выстрел.
            if (engine.CatapultEnabled)
            {
                for (int cell = 0; cell < BoardGeometry.Size; cell++)
                {
                    if (!engine.Select(cell)) continue;
                    if (!engine.LoadCatapult(cell)) continue;
                    for (int aimed = 0; aimed < BoardGeometry.Size; aimed++)
                    {
                        if (engine.FireCatapult(aimed) != StepResult.Invalid) return true;
                    }
                    return false;
                }
            }
            return false;
        }

        private static TurnAction Choose(List<TurnAction> actions, GameEngine engine)
        {
            TurnAction best = null;
            double bestScore = double.NegativeInfinity;
            // Небольшой детерминированный разброс, чтобы одинаковые позиции не играли
            // абсолютно одинаково, но выбор оставался воспроизводимым.
            uint seed = (uint)(engine.Revision * 1103515245u) ^ (uint)(engine.MoveLog.Count * 2654435761u);
            var rng = new Random(unchecked((int)(seed & 0x7fffffff)));
            for (int i = 0; i < actions.Count; i++)
            {
                TurnAction action = actions[i];
                double score = 0.0;
                if (action.IsCapture) score += 40.0;
                for (int c = 0; c < action.Captures.Count; c++)
                {
                    int square = action.Captures[c];
                    if (square < 0) continue;
                    Piece? captured = engine.GetPiece(square);
                    if (captured.HasValue) score += PieceValue(captured.Value.Type);
                }
                if (action.PromotesPawn) score += 700.0;
                if (action.IsCastle) score += 55.0;
                // Немного предпочитаем движение к центру и превращение шашек.
                if (action.Landings.Count > 0)
                {
                    int to = action.Landings[action.Landings.Count - 1];
                    int x = BoardGeometry.X(to);
                    int y = BoardGeometry.Y(to);
                    score -= (Math.Abs(x - 3.5) + Math.Abs(y - 5.5)) * 3.0;
                    if (action.IsChecker && action.PieceTypeAtStart == PieceType.Checker)
                    {
                        PlayerColor owner = action.Owner;
                        if (owner == PlayerColor.White) score += y * 5.0;
                        else score += (11 - y) * 5.0;
                    }
                }
                score += rng.NextDouble() * 8.0;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = action;
                }
            }
            return best;
        }

        private static bool Execute(GameEngine engine, TurnAction action)
        {
            if (!engine.Select(action.From)) return false;
            int from = action.From;
            StepResult result = StepResult.Invalid;
            for (int i = 0; i < action.Landings.Count; i++)
            {
                int to = action.Landings[i];
                result = engine.TryStep(from, to);
                if (result == StepResult.Invalid) return false;
                from = to;
                if (result == StepResult.AwaitingPromotion)
                {
                    return engine.Promote(PieceType.Queen);
                }
            }
            return result != StepResult.Invalid;
        }

        private static double PieceValue(PieceType type)
        {
            switch (type)
            {
                case PieceType.Pawn: return 100.0;
                case PieceType.Knight: return 320.0;
                case PieceType.Bishop: return 330.0;
                case PieceType.Rook: return 500.0;
                case PieceType.Queen: return 900.0;
                case PieceType.Checker: return 160.0;
                case PieceType.Damka: return 340.0;
                default: return 0.0;
            }
        }
    }
}
