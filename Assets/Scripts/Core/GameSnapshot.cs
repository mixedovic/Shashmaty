using System;
using System.Collections.Generic;

namespace Shashmaty.Core
{
    /// <summary>
    /// Полный снимок партии для отрисовки и передачи по сети. Гость не считает правила
    /// самостоятельно: он показывает то, что подтвердил хост.
    /// </summary>
    public sealed class GameSnapshot
    {
        public int Revision;
        public PlayerColor SideToMove;
        public int SelectedIndex = -1;
        public int[] Allowed = new int[0];
        public int[] CaptureAllowed = new int[0];
        public GamePhase Phase;
        public int Winner = -1;
        public bool InCheck;
        public int PromotionSquare = -1;
        public int LastFrom = -1;
        public int LastTo = -1;
        /// <summary>Общий запас времени каждого игрока в мс; 0 — модификатор «Таймер» выключен.</summary>
        public int TimerTotalMs;
        public long WhiteTimeMs;
        public long BlackTimeMs;
        /// <summary>Очки игроков (каждый до 2): за шашки (у соперника их не осталось) и за короля (король соперника пал или получил мат).</summary>
        public int PointsWhite;
        public int PointsBlack;
        public int Round = 1;
        /// <summary>Последнее начисление очков (для HUD/результата), пусто — очков ещё не было.</summary>
        public string LastScoreEvent = string.Empty;
        public bool CatapultEnabled;
        public int CatapultLoadedWhiteCode;
        public int CatapultLoadedWhiteId;
        public int CatapultLoadedBlackCode;
        public int CatapultLoadedBlackId;
        public int[] CatapultUsedIds = new int[0];
        public int[] CapturedByWhite = new int[0];
        public int[] CapturedByBlack = new int[0];
        public int[] PieceCodes = new int[BoardGeometry.Size];
        public int[] PieceIds = new int[BoardGeometry.Size];
        public string[] Log = new string[0];

        public static int EncodePiece(Piece p)
        {
            return (int)p.Owner * 8 + (int)p.Type;
        }

        public static Piece DecodePiece(int code, int id)
        {
            int owner = (code - 1) / 8;
            int type = (code - 1) % 8 + 1;
            return new Piece((PieceType)type, (PlayerColor)owner, id);
        }

        public static GameSnapshot FromEngine(GameEngine engine)
        {
            var snapshot = new GameSnapshot
            {
                Revision = engine.Revision,
                SideToMove = engine.SideToMove,
                SelectedIndex = engine.SelectedIndex,
                Allowed = engine.GetAllowedDestinations().ToArray(),
                CaptureAllowed = engine.GetCaptureDestinations().ToArray(),
                Phase = engine.Phase,
                Winner = engine.Winner.HasValue ? (int)engine.Winner.Value : -1,
                InCheck = engine.IsInCheck,
                PromotionSquare = engine.PromotionSquare,
                LastFrom = engine.LastMoveFrom,
                LastTo = engine.LastMoveTo,
                PointsWhite = engine.PointsWhite,
                PointsBlack = engine.PointsBlack,
                Round = engine.Round,
                LastScoreEvent = engine.LastScoreEvent,
                CatapultEnabled = engine.CatapultEnabled,
                CapturedByWhite = new List<int>(engine.CapturedCodes(PlayerColor.White)).ToArray(),
                CapturedByBlack = new List<int>(engine.CapturedCodes(PlayerColor.Black)).ToArray(),
                PieceCodes = new int[BoardGeometry.Size],
                PieceIds = new int[BoardGeometry.Size],
                Log = new List<string>(engine.MoveLog).ToArray()
            };
            var usedIds = new List<int>(engine.CatapultUsedIds);
            usedIds.Sort();
            snapshot.CatapultUsedIds = usedIds.ToArray();
            Piece? loadedWhite = engine.GetCatapultLoaded(PlayerColor.White);
            if (loadedWhite.HasValue)
            {
                snapshot.CatapultLoadedWhiteCode = EncodePiece(loadedWhite.Value);
                snapshot.CatapultLoadedWhiteId = loadedWhite.Value.Id;
            }
            Piece? loadedBlack = engine.GetCatapultLoaded(PlayerColor.Black);
            if (loadedBlack.HasValue)
            {
                snapshot.CatapultLoadedBlackCode = EncodePiece(loadedBlack.Value);
                snapshot.CatapultLoadedBlackId = loadedBlack.Value.Id;
            }
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                Piece? p = engine.GetPiece(i);
                if (p.HasValue)
                {
                    snapshot.PieceCodes[i] = EncodePiece(p.Value);
                    snapshot.PieceIds[i] = p.Value.Id;
                }
            }
            return snapshot;
        }
    }
}
