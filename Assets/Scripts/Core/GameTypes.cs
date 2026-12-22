using System;

namespace Shashmaty.Core
{
    /// <summary>Сторона партии. 0 — светлые (игрок 1), 1 — тёмные (игрок 2).</summary>
    public enum PlayerColor
    {
        White = 0,
        Black = 1
    }

    /// <summary>Тип фигуры на клетке. Шашки и шахматные фигуры — разные миры.</summary>
    public enum PieceType
    {
        None = 0,
        Pawn = 1,
        Knight = 2,
        Bishop = 3,
        Rook = 4,
        Queen = 5,
        King = 6,
        Checker = 7,
        Damka = 8
    }

    public enum GamePhase
    {
        Playing = 0,
        /// <summary>Устаревшая фаза прямого результата мата; текущий движок завершает партию по очкам.</summary>
        Checkmate = 1,
        Stalemate = 2,
        /// <summary>Устаревшая фаза: потеря короля теперь приносит сопернику очко за короля.</summary>
        NoChessPieces = 3,
        /// <summary>У одного из игроков закончился запас времени (модификатор «Таймер»).</summary>
        Timeout = 4,
        /// <summary>Игрок набрал 2 очка (за шашки и/или за короля).</summary>
        PointsWin = 5,
        /// <summary>У обоих по 1 очку: одно за шашки, другое за короля.</summary>
        PointsDraw = 6
    }

    public enum StepResult
    {
        Invalid = 0,
        TurnContinues = 1,
        TurnEnded = 2,
        AwaitingPromotion = 3,
        GameOver = 4
    }

    /// <summary>Размеры и нумерация поля. Индекс = y * 8 + x; y = 0 — ряд 1.</summary>
    public static class BoardGeometry
    {
        public const int Width = 8;
        public const int Height = 12;
        public const int Size = Width * Height;

        public static int Index(int x, int y)
        {
            return y * Width + x;
        }

        public static int X(int index)
        {
            return index % Width;
        }

        public static int Y(int index)
        {
            return index / Width;
        }

        public static bool InBounds(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height;
        }

        public static bool InBounds(int index)
        {
            return index >= 0 && index < Size;
        }

        /// <summary>Тёмная клетка. На тёмных клетках стоят шашки, и только по ним они ходят.</summary>
        public static bool IsDark(int x, int y)
        {
            return ((x + y) & 1) == 0;
        }

        public static string SquareName(int index)
        {
            if (!InBounds(index))
            {
                return "—";
            }
            string[] files = { "a", "b", "c", "d", "e", "f", "g", "h" };
            return files[X(index)] + (Y(index) + 1).ToString();
        }
    }

    /// <summary>Фигура с постоянным идентификатором (нужен для плавной синхронизации вида).</summary>
    public readonly struct Piece : IEquatable<Piece>
    {
        public readonly PieceType Type;
        public readonly PlayerColor Owner;
        public readonly int Id;

        public Piece(PieceType type, PlayerColor owner, int id)
        {
            Type = type;
            Owner = owner;
            Id = id;
        }

        public bool IsChecker
        {
            get { return Type == PieceType.Checker || Type == PieceType.Damka; }
        }

        public bool IsChess
        {
            get { return Type >= PieceType.Pawn && Type <= PieceType.King; }
        }

        public Piece WithType(PieceType type)
        {
            return new Piece(type, Owner, Id);
        }

        public bool Equals(Piece other)
        {
            return Type == other.Type && Owner == other.Owner && Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return obj is Piece && Equals((Piece)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((int)Type * 397) ^ ((int)Owner * 31) ^ Id;
            }
        }
    }

    /// <summary>Описание фигуры для создания стартовой или тестовой позиции.</summary>
    public readonly struct PiecePlacement
    {
        public readonly int X;
        public readonly int Y;
        public readonly PieceType Type;
        public readonly PlayerColor Owner;

        public PiecePlacement(int x, int y, PieceType type, PlayerColor owner)
        {
            X = x;
            Y = y;
            Type = type;
            Owner = owner;
        }
    }

    /// <summary>Абстрактный ход/серия взятий, найденная генератором правил.</summary>
    internal sealed class TurnAction
    {
        public int From;
        public bool IsChecker;
        public bool IsCapture;
        public bool IsCastle;
        public bool IsKingSideCastle;
        public bool IsEnPassant;
        public bool IsDoublePawnPush;
        public bool PromotesPawn;
        public PlayerColor Owner;
        public PieceType PieceTypeAtStart;

        /// <summary>Клетки приземления по порядку. Для шахматного хода — одна клетка.</summary>
        public System.Collections.Generic.List<int> Landings = new System.Collections.Generic.List<int>();

        /// <summary>Клетки, откуда снимаются фигуры, параллельно Landings.</summary>
        public System.Collections.Generic.List<int> Captures = new System.Collections.Generic.List<int>();
    }
}
