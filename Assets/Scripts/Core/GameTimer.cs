using System;

namespace Shashmaty.Core
{
    /// <summary>
    /// Шахматные часы комнаты с модификатором «Таймер». У каждого игрока свой запас времени;
    /// в каждый момент идут только часы стороны, которая должна ходить.
    ///
    /// Истечение времени означает НИЧЬЮ (не поражение): GameEngine.FinishByTimeout
    /// выставляет фазу Timeout и Winner = null. Tick лишь сообщает, у какой стороны
    /// часы дошли до нуля (или у ходящей стороны, если оба значения уже нулевые).
    /// </summary>
    public sealed class GameTimer
    {
        public int TotalMs { get; private set; }
        public double WhiteMs { get; private set; }
        public double BlackMs { get; private set; }
        public bool Enabled { get { return TotalMs > 0; } }

        public void Configure(int totalMs)
        {
            TotalMs = Math.Max(0, totalMs);
            WhiteMs = TotalMs;
            BlackMs = TotalMs;
        }

        public void Reset()
        {
            WhiteMs = TotalMs;
            BlackMs = TotalMs;
        }

        /// <summary>Синхронизация показаний с хоста (для гостя).</summary>
        public void SetRemaining(double whiteMs, double blackMs)
        {
            WhiteMs = Math.Max(0, whiteMs);
            BlackMs = Math.Max(0, blackMs);
        }

        public double RemainingMs(PlayerColor side)
        {
            return side == PlayerColor.White ? WhiteMs : BlackMs;
        }

        /// <summary>
        /// Списывает deltaMs с часов ходящей стороны. Возвращает сторону, у которой
        /// истекло время (основание для ничьей), или null, если время ещё есть / таймер выключен.
        /// </summary>
        public PlayerColor? Tick(PlayerColor sideToMove, double deltaMs)
        {
            if (!Enabled || deltaMs <= 0)
            {
                return null;
            }
            if (sideToMove == PlayerColor.White)
            {
                WhiteMs = Math.Max(0, WhiteMs - deltaMs);
            }
            else
            {
                BlackMs = Math.Max(0, BlackMs - deltaMs);
            }

            if (WhiteMs <= 0 && BlackMs <= 0)
            {
                // Оба на нуле: возвращаем ходящую сторону; исход всё равно ничья (Phase.Timeout).
                return sideToMove;
            }
            if (WhiteMs <= 0) return PlayerColor.White;
            if (BlackMs <= 0) return PlayerColor.Black;
            return null;
        }
    }
}
