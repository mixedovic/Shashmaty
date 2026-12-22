using System;

namespace Shashmaty.Core
{
    /// <summary>
    /// Геометрия и правила катапульты (модификатор LAN-комнаты).
    ///
    /// Катапульта стоит ЗА пределами поля по центру: у светлых — снизу под нижней стороной
    /// (x = 0, z &lt; 0), у тёмных — зеркально сверху над верхней стороной (x = 0, z &gt; 0).
    /// Координаты совпадают с мировыми координатами клеток: x = col − 3.5, z = row − 5.5.
    ///
    /// Дальность: расстояние от катапульты до центра клетки-цели не больше 8 клеток
    /// (геометрическое расстояние в клеточных единицах). Мышь задаёт точку прицеливания;
    /// чем дальше точка от катапульты, тем сильнее натяжение. Выстрел — клик мышью.
    ///
    /// Катапульты находятся вне поля и не являются целями выстрела: попадание в катапульту
    /// противника невозможно. При попадании в свою фигуру шашка приземляется на ближайшую
    /// свободную клетку ПЕРЕД этой фигурой (ближе к катапульте); если такой клетки нет,
    /// выстрел не выполняется.
    /// </summary>
    public static class CatapultRules
    {
        public const float LaunchX = 0f;
        public const float LaunchZ = 7.25f;
        public const float MaxRangeCells = 8f;

        public static void LaunchPoint(PlayerColor side, out float x, out float z)
        {
            x = LaunchX;
            z = side == PlayerColor.White ? -LaunchZ : LaunchZ;
        }

        public static double DistanceSquared(float ax, float az, float bx, float bz)
        {
            double dx = ax - bx;
            double dz = az - bz;
            return dx * dx + dz * dz;
        }

        public static bool InRange(PlayerColor side, int cell)
        {
            if (!BoardGeometry.InBounds(cell)) return false;
            float lx, lz;
            LaunchPoint(side, out lx, out lz);
            float cx = BoardGeometry.X(cell) - 3.5f;
            float cz = BoardGeometry.Y(cell) - 5.5f;
            return DistanceSquared(lx, lz, cx, cz) <= MaxRangeCells * MaxRangeCells + 1e-6;
        }

        public static PlayerColor OwnerOfCode(int code)
        {
            return (PlayerColor)((code - 1) / 8);
        }

        public static int LoadedCode(GameSnapshot snapshot, PlayerColor side)
        {
            if (snapshot == null) return 0;
            return side == PlayerColor.White ? snapshot.CatapultLoadedWhiteCode : snapshot.CatapultLoadedBlackCode;
        }

        public static int LoadedId(GameSnapshot snapshot, PlayerColor side)
        {
            if (snapshot == null) return 0;
            return side == PlayerColor.White ? snapshot.CatapultLoadedWhiteId : snapshot.CatapultLoadedBlackId;
        }

        public static bool IsUsed(GameSnapshot snapshot, int pieceId)
        {
            return snapshot != null && snapshot.CatapultUsedIds != null
                && Array.IndexOf(snapshot.CatapultUsedIds, pieceId) >= 0;
        }

        /// <summary>Может ли сторона зарядить выбранную сейчас шашку (проверка по снимку для UI/гостя).</summary>
        public static bool CanLoadFromSnapshot(GameSnapshot snapshot, PlayerColor side)
        {
            if (snapshot == null || !snapshot.CatapultEnabled || snapshot.Phase != GamePhase.Playing) return false;
            if (snapshot.SideToMove != side || snapshot.PromotionSquare != -1) return false;
            if (snapshot.SelectedIndex < 0 || snapshot.SelectedIndex >= BoardGeometry.Size) return false;
            if (LoadedCode(snapshot, side) != 0) return false;
            int cell = snapshot.SelectedIndex;
            int code = snapshot.PieceCodes[cell];
            if (code == 0 || OwnerOfCode(code) != side) return false;
            PieceType type = (PieceType)((code - 1) % 8 + 1);
            if (type != PieceType.Checker && type != PieceType.Damka) return false;
            if (snapshot.CaptureAllowed != null && snapshot.CaptureAllowed.Length > 0) return false;
            // Запылённая шашка повторно не заряжается; дамка — исключение (может снова).
            if (type == PieceType.Damka) return true;
            return !IsUsed(snapshot, snapshot.PieceIds[cell]);
        }

        /// <summary>
        /// Определяет фактическую клетку приземления для прицела aimedCell.
        /// Пустая клетка или фигура противника — приземление туда же; своя фигура —
        /// ближайшая свободная клетка перед ней (ближе к катапульте), иначе выстрел невозможен.
        /// </summary>
        public static bool TryResolveLanding(int[] pieceCodes, PlayerColor shooter, int aimedCell, out int landingCell)
        {
            landingCell = -1;
            if (pieceCodes == null || pieceCodes.Length < BoardGeometry.Size) return false;
            if (!BoardGeometry.InBounds(aimedCell) || !InRange(shooter, aimedCell)) return false;

            int code = pieceCodes[aimedCell];
            if (code == 0 || OwnerOfCode(code) != shooter)
            {
                landingCell = aimedCell;
                return true;
            }

            float lx, lz;
            LaunchPoint(shooter, out lx, out lz);
            float tx = BoardGeometry.X(aimedCell) - 3.5f;
            float tz = BoardGeometry.Y(aimedCell) - 5.5f;
            double targetDist = DistanceSquared(lx, lz, tx, tz);
            int best = -1;
            double bestToTarget = double.MaxValue;
            for (int cell = 0; cell < BoardGeometry.Size; cell++)
            {
                if (pieceCodes[cell] != 0) continue;
                if (!InRange(shooter, cell)) continue;
                float cx = BoardGeometry.X(cell) - 3.5f;
                float cz = BoardGeometry.Y(cell) - 5.5f;
                double distFromLaunch = DistanceSquared(lx, lz, cx, cz);
                if (distFromLaunch >= targetDist - 1e-9) continue;
                double toTarget = DistanceSquared(tx, tz, cx, cz);
                if (toTarget < bestToTarget - 1e-9)
                {
                    bestToTarget = toTarget;
                    best = cell;
                }
            }
            if (best < 0) return false;
            landingCell = best;
            return true;
        }
    }
}
