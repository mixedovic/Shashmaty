using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Shashmaty.Core;

namespace Shashmaty.Desktop
{
    /// <summary>
    /// Перспективная отрисовка поля 8×12 и объёмных фигур средствами WPF.
    /// Клиент автономный: вся логика и сеть — из общего ядра шашмат.
    /// </summary>
    public sealed class BoardElement : FrameworkElement
    {
        private double _defaultFovDeg = 45.0;
        private double _fovDeg = 45.0;
        private sealed class PiecePalette
        {
            public LinearGradientBrush Body;
            public SolidColorBrush Accent;
            public SolidColorBrush Side;
            public SolidColorBrush Highlight;
            public SolidColorBrush Shadow;
            public SolidColorBrush OutlineBrush;
        }

        private static readonly PiecePalette WhiteChess = MakePalette("#FFF6E4", "#B6A181", "#E3D2B5", "#E0AB54", "#3B2D1E");
        private static readonly PiecePalette BlackChess = MakePalette("#7388AC", "#0E1525", "#263755", "#70D1DE", "#5F879A");
        private static readonly PiecePalette WhiteChecker = MakePalette("#FFA590", "#812622", "#C54F43", "#FFE3A9", "#3F1416");
        private static readonly PiecePalette BlackChecker = MakePalette("#8CB2FF", "#1F387F", "#3F62C8", "#D3E2FF", "#07122C");
        private static readonly SolidColorBrush ShadowBrush = Ui.Solid("#000000", 0.36);
        private static readonly SolidColorBrush BoardShadow = Ui.Solid("#000000", 0.32);
        private static readonly LinearGradientBrush BgGradient = Ui.Linear(Ui.Hex("#0D1B31"), Ui.Hex("#050913"), 90);
        private static readonly SolidColorBrush TileLight = Ui.Solid("#E7D5B2");
        private static readonly SolidColorBrush TileLightEdge = Ui.Solid("#B8A17C");
        private static readonly SolidColorBrush TileDark = Ui.Solid("#1E6269");
        private static readonly SolidColorBrush TileDarkEdge = Ui.Solid("#0E3A40");
        private static readonly SolidColorBrush FrameTop = Ui.Solid("#1B2A43");
        private static readonly SolidColorBrush FrameSide = Ui.Solid("#0B1423");
        private static readonly SolidColorBrush TrimGold = Ui.Solid("#D2A559");
        private static readonly SolidColorBrush BedTop = Ui.Solid("#0E192B");
        private static readonly SolidColorBrush PlinthTop = Ui.Solid("#142139");
        private static readonly SolidColorBrush PlinthSide = Ui.Solid("#08111F");
        private static readonly Pen TilePen = MakePen("#08101C", 0.55, 1.0);
        private static readonly Pen FramePen = MakePen("#050A13", 0.8, 1.0);
        public GameSnapshot Snapshot { get; private set; }
        public bool Flipped { get; private set; }
        public int LocalSide { get; private set; }
        public bool LocalMode { get; private set; }
        public bool CanAct { get; private set; }
        public bool Decorative { get; set; }
        public bool IsShotAnimating { get { return _shotAnimation; } }
        public int InvalidCell { get; private set; } = -1;
        private DateTime _invalidStart;

        private readonly Dictionary<int, Point> _remoteOverrides = new Dictionary<int, Point>();
        private bool _hasDrag;
        private int _dragId;
        private Point _dragWorld;
        private int _catapultAimCell = -1;
        private int _catapultAimLanding = -1;
        private bool _shotAnimation;
        private DateTime _shotStart;
        private int _shotCode;
        private int _shotId;
        private int _shotLanding = -1;
        private PlayerColor _shotShooter = PlayerColor.White;
        private bool _shotDestroyed;
        private DispatcherTimer _shotTimer;

        public event Action<int> CellClicked;

        public BoardElement()
        {
            ClipToBounds = true;
            Focusable = true;
            SnapsToDevicePixels = true;
        }

        // ── Состояние ──

        public void SetState(GameSnapshot snapshot, bool flipped, int localSide, bool localMode, bool canAct)
        {
            Snapshot = snapshot;
            Flipped = flipped;
            LocalSide = localSide;
            LocalMode = localMode;
            CanAct = canAct;
            Decorative = false;
            InvalidateVisual();
        }

        public void SetPreview(GameSnapshot snapshot)
        {
            Snapshot = snapshot;
            Flipped = false;
            Decorative = true;
            LocalMode = true;
            CanAct = false;
            _hasDrag = false;
            _remoteOverrides.Clear();
            _catapultAimCell = -1;
            _catapultAimLanding = -1;
            _shotAnimation = false;
            if (_shotTimer != null) _shotTimer.Stop();
            InvalidateVisual();
        }

        public void SetDrag(int pieceId, double x, double z)
        {
            _hasDrag = true;
            _dragId = pieceId;
            _dragWorld = new Point(x, z);
            InvalidateVisual();
        }

        public void ClearDrag()
        {
            if (_hasDrag)
            {
                _hasDrag = false;
                InvalidateVisual();
            }
        }

        public void SetRemoteOverride(int pieceId, double x, double z)
        {
            _remoteOverrides[pieceId] = new Point(x, z);
            InvalidateVisual();
        }

        public void ClearRemoteOverrides()
        {
            if (_remoteOverrides.Count > 0)
            {
                _remoteOverrides.Clear();
                InvalidateVisual();
            }
        }

        public void FlashInvalid(int cell)
        {
            InvalidCell = cell;
            _invalidStart = DateTime.UtcNow;
            InvalidateVisual();
        }

        public void ClearTransient()
        {
            InvalidCell = -1;
            _hasDrag = false;
            _remoteOverrides.Clear();
            _catapultAimCell = -1;
            _catapultAimLanding = -1;
            _shotAnimation = false;
            if (_shotTimer != null) _shotTimer.Stop();
        }

        /// <summary>Прицел катапульты: aimedCell — под мышью, landingCell — куда упадёт шашка.</summary>
        public void SetCatapultAim(int aimedCell, int landingCell = -1)
        {
            if (_catapultAimCell == aimedCell && _catapultAimLanding == landingCell) return;
            _catapultAimCell = aimedCell;
            _catapultAimLanding = landingCell;
            InvalidateVisual();
        }

        // Анимация выстрела является только визуальной: правила уже применены в снимке.
        // Во время полёта фиксированная шашка на клетке приземления скрывается, вместо неё
        // рисуется вращающаяся по дуге; при попадании в фигуру — взрыв, иначе — отскок.
        public void PlayCatapultShot(int projectileCode, int projectileId, int landingCell,
            bool destroyedTarget, PlayerColor shooter)
        {
            _shotCode = projectileCode;
            _shotId = projectileId;
            _shotLanding = landingCell;
            _shotDestroyed = destroyedTarget;
            _shotShooter = shooter;
            _shotStart = DateTime.UtcNow;
            _shotAnimation = true;
            _catapultAimCell = -1;
            _catapultAimLanding = -1;
            if (_shotTimer == null)
            {
                _shotTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
                _shotTimer.Tick += (s, e) =>
                {
                    if (!_shotAnimation)
                    {
                        _shotTimer.Stop();
                        return;
                    }
                    InvalidateVisual();
                    if ((DateTime.UtcNow - _shotStart).TotalSeconds > 0.95)
                    {
                        _shotAnimation = false;
                        _shotTimer.Stop();
                        InvalidateVisual();
                    }
                };
            }
            _shotTimer.Start();
            InvalidateVisual();
        }

        // ── Камера ──

        private void CameraBasis(out Vector3 c, out Vector3 fwd, out Vector3 right, out Vector3 up)
        {
            c = Flipped ? new Vector3(0, 16.8, 12.4) : new Vector3(0, 16.8, -12.4);
            Vector3 target = Flipped ? new Vector3(0, 0, 0.75) : new Vector3(0, 0, -0.75);
            fwd = Vector3.Normalize(target - c);
            right = Vector3.Normalize(new Vector3(fwd.Z, 0, -fwd.X));
            up = Vector3.Normalize(new Vector3(
                fwd.Y * right.Z - fwd.Z * right.Y,
                fwd.Z * right.X - fwd.X * right.Z,
                fwd.X * right.Y - fwd.Y * right.X));
        }

        private double TanHalfFov { get { return Math.Tan(_fovDeg * Math.PI / 360.0); } }

        /// <summary>Зум колесом мыши: меньше FOV — ближе к доске; центр поля остаётся в кадре.</summary>
        public void ZoomBy(double factor)
        {
            if (double.IsNaN(factor) || factor <= 0) return;
            double next = Math.Clamp(_fovDeg / factor, 30.0, 64.0);
            if (Math.Abs(next - _fovDeg) < 1e-6) return;
            _fovDeg = next;
            InvalidateVisual();
        }

        public void ResetZoom()
        {
            if (Math.Abs(_fovDeg - _defaultFovDeg) < 1e-6) return;
            _fovDeg = _defaultFovDeg;
            InvalidateVisual();
        }

        /// <summary>Базовый масштаб поля из настроек: 100% — FOV 45°, диапазон 80–130%.</summary>
        public void SetDefaultZoomPercent(int percent)
        {
            percent = Math.Clamp(percent, 80, 130);
            _defaultFovDeg = Math.Clamp(45.0 / (percent / 100.0), 30.0, 64.0);
            _fovDeg = _defaultFovDeg;
            InvalidateVisual();
        }

        private Point Project(Vector3 p, out double depth)
        {
            Vector3 c, f, r, u;
            CameraBasis(out c, out f, out r, out u);
            Vector3 rel = p - c;
            depth = Vector3.Dot(rel, f);
            double w = Math.Max(0.5, ActualWidth);
            double h = Math.Max(0.5, ActualHeight);
            double aspect = w / h;
            double xn = Vector3.Dot(rel, r) / (depth * TanHalfFov * aspect);
            double yn = Vector3.Dot(rel, u) / (depth * TanHalfFov);
            return new Point((xn + 1.0) * 0.5 * w, (1.0 - yn) * 0.5 * h);
        }

        private Point Project(Vector3 p)
        {
            double depth;
            return Project(p, out depth);
        }

        private Point WorldXZ(double x, double z)
        {
            return new Point(x - 3.5, z - 5.5);
        }

        private Vector3 CellWorld(int cell, double y = 0)
        {
            return new Vector3(BoardGeometry.X(cell) - 3.5, y, BoardGeometry.Y(cell) - 5.5);
        }

        private int ScreenToCell(Point p)
        {
            Vector3 c, f, r, u;
            CameraBasis(out c, out f, out r, out u);
            double w = Math.Max(0.5, ActualWidth);
            double h = Math.Max(0.5, ActualHeight);
            double aspect = w / h;
            double xn = (p.X / w * 2.0 - 1.0) * TanHalfFov * aspect;
            double yn = (1.0 - p.Y / h * 2.0) * TanHalfFov;
            Vector3 dir = f + r * xn + u * yn;
            if (Math.Abs(dir.Y) < 1e-7) return -1;
            double t = (0.02 - c.Y) / dir.Y;
            if (t <= 0) return -1;
            Vector3 world = c + dir * t;
            int x = (int)Math.Round(world.X + 3.5);
            int y = (int)Math.Round(world.Z + 5.5);
            return BoardGeometry.InBounds(x, y) ? BoardGeometry.Index(x, y) : -1;
        }

        // ── Ввод ──

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            if (Decorative || CellClicked == null) return;
            Point p = e.GetPosition(this);
            int cell = ScreenToCell(p);
            if (cell >= 0)
            {
                CellClicked(cell);
                e.Handled = true;
            }
        }

        /// <summary>Клетка под точкой экрана: выбор идёт по клеткам, а не по силуэтам фигур.</summary>
        public int GetCellAtScreen(Point point)
        {
            return ScreenToCell(point);
        }

        /// <summary>Экранная точка центра клетки на плоскости выбора (нужна автотесту).</summary>
        public Point GetCellClickPoint(int cell)
        {
            return Project(CellWorld(cell, 0.02));
        }

        /// <summary>Имитирует клик мышью по точке экрана тем же путём, что и обычный ввод.</summary>
        public void SimulateClickAtScreen(Point point)
        {
            if (Decorative) return;
            int cell = ScreenToCell(point);
            if (cell >= 0)
            {
                CellClicked?.Invoke(cell);
            }
        }

        // ── Отрисовка ──

        protected override void OnRender(DrawingContext dc)
        {
            double w = Math.Max(1, ActualWidth);
            double h = Math.Max(1, ActualHeight);
            dc.DrawRectangle(BgGradient, null, new Rect(0, 0, w, h));
            DrawAtmosphere(dc, w, h);
            if (Snapshot == null) return;

            DrawBoardBase(dc);
            DrawTiles(dc);
            DrawRails(dc);
            DrawHighlights(dc);
            DrawCatapults(dc);
            DrawPieces(dc);
            DrawCaptured(dc);
            DrawCatapultAim(dc);
            DrawShotAnimation(dc);
            if (Decorative) DrawCornerLabels(dc, w, h);
        }

        private void DrawAtmosphere(DrawingContext dc, double w, double h)
        {
            var teal = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
                Center = new Point(0.5, 0.55),
                GradientOrigin = new Point(0.5, 0.55),
                RadiusX = 0.62,
                RadiusY = 0.62
            };
            teal.GradientStops.Add(new GradientStop(Ui.Hex("#1C8A93"), 0.0));
            teal.GradientStops.Add(new GradientStop(Ui.Hex("#1C8A93"), 0.26));
            teal.GradientStops.Add(new GradientStop(Color.FromArgb(0, 5, 12, 24), 1.0));
            teal.Freeze();
            dc.DrawEllipse(teal, null, new Point(w * 0.5, h * 0.54), w * 0.52, h * 0.56);

            var warm = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
                Center = new Point(0.15, 0.14),
                GradientOrigin = new Point(0.15, 0.14),
                RadiusX = 0.35,
                RadiusY = 0.35
            };
            warm.GradientStops.Add(new GradientStop(Color.FromArgb(75, 228, 185, 107), 0.0));
            warm.GradientStops.Add(new GradientStop(Color.FromArgb(0, 228, 185, 107), 1.0));
            warm.Freeze();
            dc.DrawEllipse(warm, null, new Point(w * 0.15, h * 0.14), w * 0.5, h * 0.5);
        }

        private void DrawBoardBase(DrawingContext dc)
        {
            // Постамент и ложе доски.
            DrawCuboid(dc, -4.70, 4.70, -6.70, 6.70, -0.14, -0.42, PlinthTop, PlinthSide, true);
            DrawCuboid(dc, -4.22, 4.22, -6.22, 6.22, -0.015, -0.14, BedTop, FrameSide, true);
        }

        private void DrawTiles(DrawingContext dc)
        {
            bool farFirst = !Flipped;
            // Камера в обычном режиме смотрит со стороны -Z: дальние ряды — с большим Y.
            for (int k = 0; k < BoardGeometry.Height; k++)
            {
                int y = farFirst ? BoardGeometry.Height - 1 - k : k;
                for (int x = 0; x < BoardGeometry.Width; x++)
                {
                    double cx = x - 3.5;
                    double cz = y - 5.5;
                    const double half = 0.487;
                    bool dark = BoardGeometry.IsDark(x, y);
                    SolidColorBrush fill = dark ? TileDark : TileLight;
                    var points = new[]
                    {
                        Project(new Vector3(cx - half, 0, cz - half)),
                        Project(new Vector3(cx + half, 0, cz - half)),
                        Project(new Vector3(cx + half, 0, cz + half)),
                        Project(new Vector3(cx - half, 0, cz + half))
                    };
                    FillPoly(dc, fill, TilePen, points);
                    // Тонкий световой кант по дальнему краю клетки.
                    dc.DrawLine(new Pen(dark ? TileDarkEdge : TileLightEdge, 1.0), points[2], points[3]);
                }
            }
        }

        private void DrawRails(DrawingContext dc)
        {
            // Боковые рейки.
            DrawCuboid(dc, -4.43, -4.02, -6.42, 6.42, 0.13, -0.15, FrameTop, FrameSide, true);
            DrawCuboid(dc, 4.02, 4.43, -6.42, 6.42, 0.13, -0.15, FrameTop, FrameSide, true);
            // Дальняя и ближняя рейки в правильном порядке перекрытия.
            double farZ = Flipped ? -6.21 : 6.21;
            double nearZ = -farZ;
            DrawCuboid(dc, -4.43, 4.43, farZ - 0.21, farZ + 0.21, 0.13, -0.15, FrameTop, FrameSide, true);
            DrawCuboid(dc, -4.43, 4.43, nearZ - 0.21, nearZ + 0.21, 0.13, -0.15, FrameTop, FrameSide, true);

            // Золотые вставки на рамке (верхние грани).
            DrawTopStrip(dc, -4.095, -4.055, -6.02, 6.02, 0.146, TrimGold);
            DrawTopStrip(dc, 4.055, 4.095, -6.02, 6.02, 0.146, TrimGold);
            DrawTopStrip(dc, -8.11 / 2, 8.11 / 2, -6.095, -6.055, 0.146, TrimGold);
            DrawTopStrip(dc, -8.11 / 2, 8.11 / 2, 6.055, 6.095, 0.146, TrimGold);
            DrawTopStrip(dc, -4.418, -4.39, -6.42, 6.42, 0.148, TrimGold);
            DrawTopStrip(dc, 4.39, 4.418, -6.42, 6.42, 0.148, TrimGold);
        }

        private void DrawTopStrip(DrawingContext dc, double x0, double x1, double z0, double z1, double y, Brush brush)
        {
            var pts = new[]
            {
                Project(new Vector3(x0, y, z0)), Project(new Vector3(x1, y, z0)),
                Project(new Vector3(x1, y, z1)), Project(new Vector3(x0, y, z1))
            };
            FillPoly(dc, brush, null, pts);
        }

        private void DrawHighlights(DrawingContext dc)
        {
            if (Decorative || Snapshot == null) return;
            double t = Environment.TickCount64 / 1000.0;
            double pulse = 0.5 + 0.5 * Math.Sin(t * 3.4);

            if (Snapshot.LastFrom >= 0 && Snapshot.LastTo >= 0)
            {
                DrawCellTint(dc, Snapshot.LastFrom, Ui.Solid("#6FA8FF", 0.14), null);
                DrawCellTint(dc, Snapshot.LastTo, Ui.Solid("#6FA8FF", 0.19), new Pen(Ui.Solid("#7AB2FF", 0.35), 1.4));
            }

            var captures = new HashSet<int>(Snapshot.CaptureAllowed ?? new int[0]);
            if (Snapshot.Allowed != null)
            {
                foreach (int cell in Snapshot.Allowed)
                {
                    bool capture = captures.Contains(cell);
                    Color c = capture ? Ui.Hex("#FF2F55") : Ui.Hex("#35F4FF");
                    Color shade = capture ? Ui.Hex("#5A0014") : Ui.Hex("#003B5C");
                    double fillA = 0.52 + 0.10 * pulse;
                    DrawCellTint(dc, cell, Ui.Solid(shade, fillA),
                        new Pen(Ui.Solid(c, 1.0), capture ? 3.8 : 3.5));
                    if (capture)
                    {
                        // Крупное светлое кольцо-цель: взятие трудно спутать с тихим ходом.
                        Point center = Project(CellWorld(cell, 0.02));
                        double depth;
                        Project(CellWorld(cell), out depth);
                        double u = PixelsPerUnitForDepth(depth, ActualHeight);
                        dc.DrawEllipse(Ui.Solid(c, 0.25), new Pen(Ui.Solid("#FFF2E9", 1.0), 3.0),
                            center, 0.31 * u, 0.13 * u);
                    }
                    else
                    {
                        // Яркая точка в центре клетки — тихий ход читается мгновенно.
                        Point center = Project(CellWorld(cell, 0.02));
                        double depth;
                        Project(CellWorld(cell), out depth);
                        double u = PixelsPerUnitForDepth(depth, ActualHeight);
                        dc.DrawEllipse(Ui.Solid("#F2FFFF", 0.95), null, center, 0.085 * u, 0.048 * u);
                    }
                }
            }
            if (Snapshot.SelectedIndex >= 0)
            {
                double p2 = 0.5 + 0.5 * Math.Sin(t * 4.3 + 0.8);
                DrawCellTint(dc, Snapshot.SelectedIndex, Ui.Solid("#FFD37A", 0.20 + 0.05 * p2),
                    new Pen(Ui.Solid("#FFDA95", 0.94), 3.2));
            }
            if (InvalidCell >= 0)
            {
                double age = (DateTime.UtcNow - _invalidStart).TotalSeconds;
                if (age > 0.48)
                {
                    InvalidCell = -1;
                }
                else
                {
                    double a = 1.0 - age / 0.48;
                    DrawCellTint(dc, InvalidCell, Ui.Solid(Ui.CDanger, 0.30 * a + 0.08),
                        new Pen(Ui.Solid(Ui.CDanger, a), 3.2));
                }
            }
        }

        private void DrawCellTint(DrawingContext dc, int cell, Brush fill, Pen pen)
        {
            if (cell < 0 || cell >= BoardGeometry.Size) return;
            double cx = BoardGeometry.X(cell) - 3.5;
            double cz = BoardGeometry.Y(cell) - 5.5;
            const double s = 0.44;
            double y = 0.018;
            var pts = new[]
            {
                Project(new Vector3(cx - s, y, cz - s)), Project(new Vector3(cx + s, y, cz - s)),
                Project(new Vector3(cx + s, y, cz + s)), Project(new Vector3(cx - s, y, cz + s))
            };
            FillPoly(dc, fill, pen, pts);
        }

        private double PixelsPerUnitForDepth(double depth, double h)
        {
            return (h * 0.5) / (TanHalfFov * depth);
        }

        private void DrawPieces(DrawingContext dc)
        {
            if (Snapshot == null) return;
            var list = new List<(int cell, Piece piece, double x, double z, double depth)>();
            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                if (Snapshot.PieceCodes[i] == 0 || Snapshot.PieceIds[i] == 0) continue;
                Piece piece = GameSnapshot.DecodePiece(Snapshot.PieceCodes[i], Snapshot.PieceIds[i]);
                double x = BoardGeometry.X(i) - 3.5;
                double z = BoardGeometry.Y(i) - 5.5;
                if (_remoteOverrides.TryGetValue(piece.Id, out Point remote))
                {
                    x = remote.X; z = remote.Y;
                }
                if (_hasDrag && piece.Id == _dragId)
                {
                    x = _dragWorld.X; z = _dragWorld.Y;
                }
                double depth;
                Project(new Vector3(x, 0, z), out depth);
                list.Add((i, piece, x, z, depth));
            }
            // Дальние фигуры рисуются первыми, ближние перекрывают их.
            list.Sort((a, b) => b.depth.CompareTo(a.depth));
            foreach (var item in list)
            {
                if (_shotAnimation && item.piece.Id == _shotId) continue;
                Point basePoint = Project(new Vector3(item.x, 0, item.z));
                Vector3 c, f, r, u;
                CameraBasis(out c, out f, out r, out u);
                double unit = PixelsPerUnitForDepth(item.depth, ActualHeight) * 1.12;
                bool selected = !Decorative && Snapshot.SelectedIndex >= 0 && Snapshot.PieceIds[Snapshot.SelectedIndex] == item.piece.Id;
                DrawPiece(dc, item.piece, basePoint, unit, selected);
                if (CatapultRules.IsUsed(Snapshot, item.piece.Id))
                {
                    // «Запылённая» текстура: визуальный маркер того, что шашка уже использовала катапульту.
                    dc.DrawEllipse(Ui.Solid("#C8AE83", 0.22), new Pen(Ui.Solid("#E7CFA2", 0.45), 1.1),
                        new Point(basePoint.X, basePoint.Y - unit * 0.42), unit * 0.34, unit * 0.46);
                    for (int k = 0; k < 5; k++)
                    {
                        double a = k * 1.31 + item.piece.Id;
                        dc.DrawEllipse(Ui.Solid("#E2CCA6", 0.55), null,
                            new Point(basePoint.X + Math.Cos(a) * unit * 0.26, basePoint.Y - unit * (0.28 + 0.13 * (k % 3))),
                            Math.Max(1.0, unit * 0.035), Math.Max(1.0, unit * 0.035));
                    }
                }
            }
        }

        // ── Катапульта, трофеи, прицел и анимация выстрела ──

        private void DrawCatapults(DrawingContext dc)
        {
            if (Snapshot == null || !Snapshot.CatapultEnabled) return;
            for (int s = 0; s < 2; s++)
            {
                PlayerColor side = (PlayerColor)s;
                float lx, lz;
                CatapultRules.LaunchPoint(side, out lx, out lz);
                bool white = side == PlayerColor.White;
                Brush baseTop = Ui.Solid(white ? "#3A3024" : "#253A4C");
                Brush baseSide = Ui.Solid(white ? "#18130E" : "#101B27");
                Brush metal = Ui.Solid(white ? "#D2A559" : "#69BCCB");
                Brush dark = Ui.Solid(white ? "#5A4325" : "#1D4250");

                // Основание/платформа катапульты находится ЗА пределами поля (x > 4.7).
                DrawCuboid(dc, lx - 0.5, lx + 0.5, lz - 0.5, lz + 0.5, 0.03, -0.26, baseTop, baseSide, true);
                DrawCuboid(dc, lx - 0.4, lx + 0.4, lz - 0.4, lz + 0.4, 0.065, 0.03, dark, baseSide, true);
                // Две стойки рогатки и перекладина-ложе.
                DrawCuboid(dc, lx - 0.09, lx + 0.09, lz - 0.42, lz - 0.25, 0.52, 0.05, metal, dark, true);
                DrawCuboid(dc, lx - 0.09, lx + 0.09, lz + 0.25, lz + 0.42, 0.52, 0.05, metal, dark, true);
                DrawCuboid(dc, lx - 0.26, lx + 0.26, lz - 0.21, lz + 0.21, 0.31, 0.17, metal, dark, true);
                Point cup = Project(new Vector3(lx, 0.34, lz));

                int loadedCode = CatapultRules.LoadedCode(Snapshot, side);
                int loadedId = CatapultRules.LoadedId(Snapshot, side);
                double depth;
                Project(new Vector3(lx, 0, lz), out depth);
                double unit = PixelsPerUnitForDepth(depth, ActualHeight);
                if (loadedCode != 0 && loadedId != 0)
                {
                    Piece loaded = GameSnapshot.DecodePiece(loadedCode, loadedId);
                    dc.DrawEllipse(Ui.Solid("#0A1320", 0.55), new Pen(metal, 1.4), cup, unit * 0.29, unit * 0.12);
                    Point loadGround = Project(new Vector3(lx, 0.22, lz));
                    DrawPiece(dc, loaded, loadGround, unit * 0.72, false);
                }
                else
                {
                    dc.DrawEllipse(Ui.Solid("#0A1320", 0.45), new Pen(Ui.Solid(white ? Ui.CGold : Ui.CMint, 0.5), 1.0),
                        cup, unit * 0.23, unit * 0.10);
                }

                Point labelPoint = Project(new Vector3(lx, 1.05, lz));
                string title = white ? "КАТАПУЛЬТА · СВЕТЛЫЕ" : "КАТАПУЛЬТА · ТЁМНЫЕ";
                DrawText(dc, title, new Point(labelPoint.X - 67, labelPoint.Y - 10), 10.2,
                    white ? Ui.CGold : Ui.CMint, FontWeights.Bold);
                if (loadedCode != 0)
                {
                    DrawText(dc, "ЗАРЯЖЕНА", new Point(labelPoint.X - 32, labelPoint.Y + 3), 10.2,
                        Ui.CGoldBright, FontWeights.Bold);
                }
            }
        }

        /// <summary>
        /// Захваченные фигуры (в книгу трофеев попадают и уничтоженные катапультой) рисуются
        /// прямо в мировых координатах справа от поля: у светлых — в нижней половине, у тёмных — в верхней.
        /// Это не HUD-панель, а часть сцены доски.
        /// </summary>
        private void DrawCaptured(DrawingContext dc)
        {
            if (Snapshot == null) return;
            DrawCapturedSide(dc, PlayerColor.White, Snapshot.CapturedByWhite);
            DrawCapturedSide(dc, PlayerColor.Black, Snapshot.CapturedByBlack);
        }

        private void DrawCapturedSide(DrawingContext dc, PlayerColor side, int[] codes)
        {
            int count = codes != null ? codes.Length : 0;
            bool white = side == PlayerColor.White;
            const int columns = 6;
            const int maxSlots = 30;
            float startX = 4.95f;
            float stepX = 0.39f;
            float startZ = white ? -5.95f : 5.95f;
            float stepZ = white ? 0.43f : -0.43f;
            // У верхней (тёмной) стороны подпись трофеев выносится ниже катапульты,
            // чтобы не пересекаться с её подписью в перспективе.
            float titleZ = white ? -3.72f : 2.05f;
            Point titlePoint = Project(new Vector3(5.9f, 0.05f, titleZ));
            DrawText(dc, (white ? "СВЕТЛЫЕ" : "ТЁМНЫЕ") + " · ЗАХВАЧЕНО: " + count,
                new Point(titlePoint.X - 62, titlePoint.Y - 8), 10.2,
                white ? Ui.CGold : Ui.CMint, FontWeights.Bold);
            if (count == 0)
            {
                DrawText(dc, "пока пусто", new Point(titlePoint.X - 30, titlePoint.Y + 6), 10,
                    Ui.CMuted, FontWeights.Normal);
                return;
            }
            int shown = Math.Min(count, maxSlots);
            var items = new List<(Point p, Piece piece, int depth, double unit)>();
            for (int i = 0; i < shown; i++)
            {
                int col = i % columns;
                int row = i / columns;
                float x = startX + col * stepX;
                float z = startZ + row * stepZ;
                double depth;
                Project(new Vector3(x, 0, z), out depth);
                double unit = PixelsPerUnitForDepth(depth, ActualHeight);
                Point p = Project(new Vector3(x, 0.03, z));
                Piece piece = GameSnapshot.DecodePiece(codes[i], 0);
                items.Add((p, piece, (int)(depth * 100), unit));
            }
            items.Sort((a, b) => b.depth.CompareTo(a.depth));
            foreach (var item in items)
            {
                dc.DrawEllipse(Ui.Solid("#0B1524", 0.72), new Pen(Ui.Solid(white ? Ui.CGold : Ui.CMint, 0.32), 1.0),
                    item.p, item.unit * 0.18, item.unit * 0.18);
                DrawPiece(dc, item.piece, item.p, item.unit * 0.27, false);
            }
            if (count > maxSlots)
            {
                Point more = Project(new Vector3(startX + 5.6f * stepX, 0.05f, startZ + 4 * stepZ));
                DrawText(dc, "+" + (count - maxSlots), new Point(more.X - 14, more.Y - 8), 11,
                    Ui.CGoldBright, FontWeights.Bold);
            }
        }

        private void DrawCatapultAim(DrawingContext dc)
        {
            if (Snapshot == null || !Snapshot.CatapultEnabled || _catapultAimCell < 0 || _catapultAimLanding < 0)
                return;
            PlayerColor side = Snapshot.SideToMove;
            if (CatapultRules.LoadedCode(Snapshot, side) == 0) return;
            float lx, lz;
            CatapultRules.LaunchPoint(side, out lx, out lz);
            float tx = BoardGeometry.X(_catapultAimLanding) - 3.5f;
            float tz = BoardGeometry.Y(_catapultAimLanding) - 5.5f;
            bool hitsEnemy = Snapshot.PieceCodes[_catapultAimLanding] != 0;
            const double peak = 2.1;
            const int balls = 18;
            for (int i = 1; i <= balls; i++)
            {
                double t = i / (double)balls;
                double x = lx + (tx - lx) * t;
                double z = lz + (tz - lz) * t;
                double y = 0.42 * (1 - t) + 0.12 * t + 4 * peak * t * (1 - t);
                double depth;
                Point p = Project(new Vector3(x, y, z), out depth);
                double unit = PixelsPerUnitForDepth(depth, ActualHeight);
                double radius = unit * (i == balls ? 0.105 : 0.072);
                Color c = i == balls
                    ? (hitsEnemy ? Ui.Hex("#FF9D8D") : Ui.Hex("#80F3D0"))
                    : Ui.Hex("#FFE1A0");
                dc.DrawEllipse(Ui.Solid(c, i == balls ? 0.95 : 0.82), new Pen(Ui.Solid("#FFF3D0", 0.55), 1.0), p, radius, radius);
            }
            Point landingCenter = Project(CellWorld(_catapultAimLanding, 0.035));
            double ld;
            Project(CellWorld(_catapultAimLanding), out ld);
            double lu = PixelsPerUnitForDepth(ld, ActualHeight);
            dc.DrawEllipse(Ui.Solid(hitsEnemy ? Ui.CRose : Ui.CMint, 0.14),
                new Pen(Ui.Solid(hitsEnemy ? Ui.CRose : Ui.CMint, 0.92), 2.0), landingCenter, lu * 0.31, lu * 0.125);
        }

        private void DrawShotAnimation(DrawingContext dc)
        {
            if (!_shotAnimation || _shotId <= 0 || _shotLanding < 0) return;
            double age = (DateTime.UtcNow - _shotStart).TotalSeconds;
            const double flightEnd = 0.68;
            const double total = 0.95;
            if (age >= total) return;
            Piece projectile = GameSnapshot.DecodePiece(_shotCode, _shotId);
            float lx, lz;
            CatapultRules.LaunchPoint(_shotShooter, out lx, out lz);
            float tx = BoardGeometry.X(_shotLanding) - 3.5f;
            float tz = BoardGeometry.Y(_shotLanding) - 5.5f;
            if (age < flightEnd)
            {
                double t = age / flightEnd;
                double eased = 1 - (1 - t) * (1 - t);
                double x = lx + (tx - lx) * eased;
                double z = lz + (tz - lz) * eased;
                double y = 0.5 * (1 - t) + 0.12 * t + 4 * 2.15 * t * (1 - t);
                double depth;
                Point p = Project(new Vector3(x, y, z), out depth);
                double unit = PixelsPerUnitForDepth(depth, ActualHeight) * 1.05;
                dc.PushTransform(new RotateTransform(age * 760.0, p.X, p.Y - unit * 0.34));
                DrawPiece(dc, projectile, p, unit, false);
                dc.Pop();
                return;
            }
            double phase = (age - flightEnd) / (total - flightEnd);
            double d;
            Point center = Project(new Vector3(tx, 0.18, tz), out d);
            double u = PixelsPerUnitForDepth(d, ActualHeight);
            if (_shotDestroyed)
            {
                // Взрыв: расширяющиеся кольца и искры, затухающие к концу короткой анимации.
                double fade = 1 - phase;
                for (int k = 0; k < 4; k++)
                {
                    double rr = u * (0.16 + 0.62 * phase + k * 0.085);
                    Color c = k % 2 == 0 ? Ui.Hex("#FFB15A") : Ui.Hex("#FF6F61");
                    dc.DrawEllipse(Ui.Solid(c, (0.42 - k * 0.08) * fade), new Pen(Ui.Solid("#FFE6B0", 0.6 * fade), 1.5),
                        center, rr, rr * 0.72);
                }
                for (int k = 0; k < 10; k++)
                {
                    double a = k * 0.628 + 0.3;
                    double dist = u * (0.18 + 0.72 * phase);
                    Point sp = new Point(center.X + Math.Cos(a) * dist, center.Y - Math.Abs(Math.Sin(a)) * dist * 0.62);
                    dc.DrawEllipse(Ui.Solid("#FFE2A0", 0.9 * fade), null, sp, Math.Max(1.2, u * 0.035), Math.Max(1.2, u * 0.035));
                }
            }
            else
            {
                // Короткий отскок и «пыльный» удар в точке приземления.
                double bounce = Math.Sin(phase * Math.PI) * 0.2;
                Point p = Project(new Vector3(tx, 0.12 + bounce, tz), out d);
                double unit = PixelsPerUnitForDepth(d, ActualHeight) * 1.05;
                dc.DrawEllipse(Ui.Solid("#D6C09A", 0.22 * (1 - phase)), null,
                    new Point(center.X, center.Y + u * 0.05), u * (0.25 + 0.25 * phase), u * 0.09);
                dc.PushTransform(new RotateTransform(age * 240.0, p.X, p.Y - unit * 0.32));
                DrawPiece(dc, projectile, p, unit, false);
                dc.Pop();
            }
        }

        private void DrawCornerLabels(DrawingContext dc, double w, double h)
        {
            // Небольшие подписи текущего владения стороной в углах поля.
            string top = Flipped ? "СВЕТЛЫЕ" : "ТЁМНЫЕ";
            string bottom = Flipped ? "ТЁМНЫЕ" : "СВЕТЛЫЕ";
            DrawText(dc, bottom, new Point(w * 0.5 - 32, h - 28), 12, Ui.CGold, FontWeights.Bold);
            DrawText(dc, top, new Point(w * 0.5 - 32, 12), 12, Ui.CMint, FontWeights.Bold);
        }

        private static void DrawText(DrawingContext dc, string text, Point p, double size, Color color, FontWeight weight)
        {
            var ft = new FormattedText(text, System.Globalization.CultureInfo.GetCultureInfo("ru-RU"),
                FlowDirection.LeftToRight,
                new Typeface(Ui.AppFont, FontStyles.Normal, weight, FontStretches.Normal),
                size, new SolidColorBrush(color), 1.0);
            dc.DrawText(ft, p);
        }

        // ── Геометрия сцены ──

        private void DrawCuboid(DrawingContext dc, double x0, double x1, double z0, double z1,
            double topY, double bottomY, Brush topBrush, Brush sideBrush, bool flatShading)
        {
            // Боковая грань по Z, обращённая к камере.
            double zFront = Flipped ? z1 : z0;
            var zFace = new[]
            {
                Project(new Vector3(x0, topY, zFront)), Project(new Vector3(x1, topY, zFront)),
                Project(new Vector3(x1, bottomY, zFront)), Project(new Vector3(x0, bottomY, zFront))
            };
            FillPoly(dc, sideBrush, FramePen, zFace);
            // Боковая грань по X, обращённая к центру (камера на оси X = 0).
            double centerX = (x0 + x1) * 0.5;
            if (Math.Abs(centerX) > 0.05)
            {
                double xFace = centerX > 0 ? x0 : x1;
                var xFacePts = new[]
                {
                    Project(new Vector3(xFace, topY, z0)), Project(new Vector3(xFace, topY, z1)),
                    Project(new Vector3(xFace, bottomY, z1)), Project(new Vector3(xFace, bottomY, z0))
                };
                FillPoly(dc, Ui.Solid("#080F1B", 0.82), FramePen, xFacePts);
            }
            else if (Math.Abs(x1 - x0) > 6.0)
            {
                // Широкие передняя/задняя рейки: боковые торцы.
                double xFace = 4.43;
                var endFace = new[]
                {
                    Project(new Vector3(xFace, topY, z0)), Project(new Vector3(xFace, topY, z1)),
                    Project(new Vector3(xFace, bottomY, z1)), Project(new Vector3(xFace, bottomY, z0))
                };
                FillPoly(dc, Ui.Solid("#080F1B", 0.72), FramePen, endFace);
            }
            var topFace = new[]
            {
                Project(new Vector3(x0, topY, z0)), Project(new Vector3(x1, topY, z0)),
                Project(new Vector3(x1, topY, z1)), Project(new Vector3(x0, topY, z1))
            };
            FillPoly(dc, topBrush, FramePen, topFace);
        }

        private static void FillPoly(DrawingContext dc, Brush fill, Pen pen, IList<Point> points)
        {
            if (points == null || points.Count < 3) return;
            var geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(points[0], true, true);
                for (int i = 1; i < points.Count; i++) ctx.LineTo(points[i], pen != null, false);
            }
            geo.Freeze();
            dc.DrawGeometry(fill, pen, geo);
        }

        // ── Векторные фигуры ──

        private static PiecePalette MakePalette(string light, string dark, string mid, string accentLight, string outline)
        {
            var body = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.RelativeToBoundingBox,
                StartPoint = new Point(0.15, 0.0),
                EndPoint = new Point(0.85, 1.0)
            };
            body.GradientStops.Add(new GradientStop(Ui.Hex(light), 0.0));
            body.GradientStops.Add(new GradientStop(Ui.Hex(mid), 0.52));
            body.GradientStops.Add(new GradientStop(Ui.Hex(dark), 1.0));
            body.Freeze();
            return new PiecePalette
            {
                Body = body,
                Accent = Ui.Solid(accentLight),
                Side = Ui.Solid(dark),
                Highlight = Ui.Solid("#FFFFFF", 0.55),
                Shadow = ShadowBrush,
                OutlineBrush = Ui.Solid(outline)
            };
        }

        private static Pen MakePen(string color, double opacity, double width)
        {
            var p = new Pen(Ui.Solid(color, opacity), width);
            p.Freeze();
            return p;
        }

        private static PiecePalette PaletteFor(Piece p)
        {
            if (p.IsChecker) return p.Owner == PlayerColor.White ? WhiteChecker : BlackChecker;
            return p.Owner == PlayerColor.White ? WhiteChess : BlackChess;
        }

        private static Point At(Point b, double u, double x, double y)
        {
            return new Point(b.X + x * u, b.Y - y * u);
        }

        private static void DrawPiece(DrawingContext dc, Piece piece, Point ground, double u, bool selected)
        {
            PiecePalette pal = PaletteFor(piece);
            if (selected)
            {
                var glow = new RadialGradientBrush
                {
                    MappingMode = BrushMappingMode.RelativeToBoundingBox,
                    Center = new Point(0.5, 0.5),
                    GradientOrigin = new Point(0.5, 0.5),
                    RadiusX = 0.5, RadiusY = 0.5
                };
                glow.GradientStops.Add(new GradientStop(Ui.Hex("#FFD37A"), 0.62));
                glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 211, 122), 1.0));
                glow.Freeze();
                dc.DrawEllipse(glow, null, ground, 0.58 * u, 0.27 * u);
                dc.DrawEllipse(null, new Pen(Ui.Solid(Ui.CGoldBright, 0.85), Math.Max(1.8, 0.028 * u)), ground, 0.42 * u, 0.165 * u);
            }
            dc.DrawEllipse(pal.Shadow, null, new Point(ground.X + 0.045 * u, ground.Y + 0.025 * u), 0.40 * u, 0.125 * u);
            Point b = selected ? new Point(ground.X, ground.Y - 0.14 * u) : ground;
            double lw = Math.Max(1.0, 0.016 * u);
            var pen = new Pen(pal.OutlineBrush, lw) { LineJoin = PenLineJoin.Round };
            var accentPen = new Pen(pal.Accent, Math.Max(1.1, 0.017 * u));

            switch (piece.Type)
            {
                case PieceType.Pawn: DrawPawn(dc, b, u, pal, pen, accentPen); break;
                case PieceType.Rook: DrawRook(dc, b, u, pal, pen, accentPen); break;
                case PieceType.Knight: DrawKnight(dc, b, u, pal, pen, accentPen); break;
                case PieceType.Bishop: DrawBishop(dc, b, u, pal, pen, accentPen); break;
                case PieceType.Queen: DrawQueen(dc, b, u, pal, pen, accentPen); break;
                case PieceType.King: DrawKing(dc, b, u, pal, pen, accentPen); break;
                case PieceType.Checker: DrawChecker(dc, b, u, pal, pen, accentPen, false); break;
                case PieceType.Damka: DrawChecker(dc, b, u, pal, pen, accentPen, true); break;
            }
        }

        private static void Cylinder(DrawingContext dc, Point b, double u, double rx, double ry, double h,
            Brush side, Brush top, Pen pen, Pen accentPen, double accentRx = 0.83)
        {
            dc.DrawEllipse(side, pen, At(b, u, 0, 0), rx * u, ry * u);
            dc.DrawRectangle(side, null, new Rect(b.X - rx * u, b.Y - h * u, 2 * rx * u, h * u));
            dc.DrawEllipse(top, pen, At(b, u, 0, h), rx * u, ry * u);
            if (accentPen != null)
            {
                dc.DrawEllipse(null, accentPen, At(b, u, 0, h), rx * accentRx * u, ry * accentRx * u);
            }
        }

        private static void BaseCylinder(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            Cylinder(dc, b, u, 0.30, 0.087, 0.065, pal.Side, pal.Body, pen, accentPen, 0.86);
        }

        private static void Poly(DrawingContext dc, Brush fill, Pen pen, Point b, double u, params double[] xy)
        {
            var pts = new List<Point>(xy.Length / 2);
            for (int i = 0; i + 1 < xy.Length; i += 2) pts.Add(At(b, u, xy[i], xy[i + 1]));
            FillPoly(dc, fill, pen, pts);
        }

        private static void RoundRect(DrawingContext dc, Brush fill, Pen pen, Point b, double u,
            double x, double y, double w, double h, double radius)
        {
            var rect = new Rect(b.X + x * u, b.Y - (y + h) * u, w * u, h * u);
            dc.DrawRoundedRectangle(fill, pen, rect, Math.Min(radius * u, rect.Width * 0.5), Math.Min(radius * u, rect.Height * 0.5));
        }

        private static void Glint(DrawingContext dc, Point b, double u, double x, double y, double rx, double ry)
        {
            dc.DrawEllipse(Ui.Solid("#FFFFFF", 0.42), null, At(b, u, x, y), rx * u, ry * u);
        }

        private static void DrawPawn(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            BaseCylinder(dc, b, u, pal, pen, accentPen);
            Poly(dc, pal.Body, pen, b, u,
                -0.105, 0.06, -0.09, 0.25, -0.12, 0.29, -0.17, 0.31, -0.17, 0.355, -0.12, 0.385, -0.085, 0.40,
                0.085, 0.40, 0.12, 0.385, 0.17, 0.355, 0.17, 0.31, 0.12, 0.29, 0.09, 0.25, 0.105, 0.06);
            dc.DrawEllipse(pal.Body, pen, At(b, u, 0, 0.59), 0.165 * u, 0.17 * u);
            dc.DrawEllipse(pal.Accent, null, At(b, u, 0, 0.432), 0.143 * u, 0.032 * u);
            Glint(dc, b, u, -0.055, 0.64, 0.035, 0.05);
        }

        private static void DrawRook(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            BaseCylinder(dc, b, u, pal, pen, accentPen);
            RoundRect(dc, pal.Body, pen, b, u, -0.185, 0.06, 0.37, 0.49, 0.055);
            RoundRect(dc, pal.Accent, null, b, u, -0.20, 0.38, 0.40, 0.068, 0.03);
            RoundRect(dc, pal.Body, pen, b, u, -0.255, 0.54, 0.51, 0.12, 0.035);
            double[] xs = { -0.255, -0.095, 0.065 };
            for (int i = 0; i < 3; i++)
            {
                RoundRect(dc, pal.Body, pen, b, u, xs[i], 0.65, 0.135, 0.13, 0.022);
            }
            Glint(dc, b, u, -0.105, 0.16, 0.02, 0.13);
        }

        private static void DrawKnight(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            BaseCylinder(dc, b, u, pal, pen, accentPen);
            Poly(dc, pal.Body, pen, b, u,
                -0.06, 0.06, -0.10, 0.24, -0.22, 0.34, -0.31, 0.40, -0.345, 0.49, -0.325, 0.54, -0.25, 0.55,
                -0.19, 0.49, -0.14, 0.57, -0.14, 0.72, -0.09, 0.87, -0.06, 1.00, 0.00, 0.86, 0.08, 0.77,
                0.16, 0.62, 0.17, 0.40, 0.15, 0.06);
            // Грива-акцент.
            Poly(dc, pal.Accent, null, b, u, -0.015, 0.86, 0.06, 0.77, 0.12, 0.65, 0.135, 0.44, 0.09, 0.44,
                0.08, 0.62, 0.02, 0.74);
            dc.DrawEllipse(Ui.Solid("#0B1220", 0.92), null, At(b, u, -0.205, 0.69), 0.027 * u, 0.032 * u);
            dc.DrawEllipse(Ui.Solid("#FFFFFF", 0.6), null, At(b, u, -0.214, 0.70), 0.009 * u, 0.011 * u);
            dc.DrawEllipse(Ui.Solid("#0B1220", 0.55), null, At(b, u, -0.30, 0.50), 0.015 * u, 0.018 * u);
            Glint(dc, b, u, -0.10, 0.16, 0.02, 0.11);
        }

        private static void DrawBishop(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            BaseCylinder(dc, b, u, pal, pen, accentPen);
            Poly(dc, pal.Body, pen, b, u,
                -0.105, 0.06, -0.08, 0.34, -0.17, 0.40, -0.055, 0.45, 0.055, 0.45, 0.17, 0.40, 0.08, 0.34, 0.105, 0.06);
            dc.DrawEllipse(pal.Body, pen, At(b, u, 0, 0.665), 0.15 * u, 0.20 * u);
            Poly(dc, pal.Body, pen, b, u, -0.045, 0.83, 0.0, 0.98, 0.045, 0.83);
            dc.DrawEllipse(pal.Accent, accentPen, At(b, u, 0, 0.965), 0.043 * u, 0.05 * u);
            dc.DrawEllipse(pal.Accent, null, At(b, u, 0, 0.455), 0.125 * u, 0.03 * u);
            var slitPen = new Pen(pal.OutlineBrush, Math.Max(1.0, 0.022 * u)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(slitPen, At(b, u, -0.055, 0.63), At(b, u, 0.045, 0.74));
            Glint(dc, b, u, -0.05, 0.73, 0.025, 0.045);
        }

        private static void DrawQueen(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            BaseCylinder(dc, b, u, pal, pen, accentPen);
            Poly(dc, pal.Body, pen, b, u,
                -0.105, 0.06, -0.085, 0.40, -0.20, 0.47, -0.065, 0.52, 0.065, 0.52, 0.20, 0.47, 0.085, 0.40, 0.105, 0.06);
            RoundRect(dc, pal.Accent, null, b, u, -0.135, 0.50, 0.27, 0.042, 0.02);
            Poly(dc, pal.Body, pen, b, u,
                -0.10, 0.52, -0.135, 0.68, -0.25, 0.82, -0.16, 0.795, -0.115, 0.92, -0.055, 0.82,
                0.0, 0.975, 0.055, 0.82, 0.115, 0.92, 0.16, 0.795, 0.25, 0.82, 0.135, 0.68, 0.10, 0.52);
            double[] px = { -0.25, -0.115, 0.0, 0.115, 0.25 };
            double[] py = { 0.825, 0.925, 0.985, 0.925, 0.825 };
            for (int i = 0; i < px.Length; i++)
            {
                dc.DrawEllipse(pal.Accent, accentPen, At(b, u, px[i], py[i]), 0.040 * u, 0.044 * u);
            }
            dc.DrawEllipse(pal.Accent, accentPen, At(b, u, 0, 1.01), 0.054 * u, 0.058 * u);
            Glint(dc, b, u, -0.05, 0.32, 0.018, 0.10);
        }

        private static void DrawKing(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen)
        {
            BaseCylinder(dc, b, u, pal, pen, accentPen);
            Poly(dc, pal.Body, pen, b, u,
                -0.11, 0.06, -0.09, 0.41, -0.205, 0.48, -0.07, 0.53, 0.07, 0.53, 0.205, 0.48, 0.09, 0.41, 0.11, 0.06);
            RoundRect(dc, pal.Accent, null, b, u, -0.14, 0.505, 0.28, 0.044, 0.02);
            Poly(dc, pal.Body, pen, b, u,
                -0.10, 0.53, -0.14, 0.70, -0.225, 0.83, -0.13, 0.80, -0.075, 0.92, 0.0, 0.835,
                0.075, 0.92, 0.13, 0.80, 0.225, 0.83, 0.14, 0.70, 0.10, 0.53);
            // Крест.
            RoundRect(dc, pal.Accent, accentPen, b, u, -0.035, 0.93, 0.07, 0.225, 0.018);
            RoundRect(dc, pal.Accent, accentPen, b, u, -0.105, 1.045, 0.21, 0.062, 0.02);
            Glint(dc, b, u, -0.055, 0.32, 0.018, 0.10);
        }

        private static void DrawChecker(DrawingContext dc, Point b, double u, PiecePalette pal, Pen pen, Pen accentPen, bool damka)
        {
            double h = damka ? 0.21 : 0.14;
            Cylinder(dc, b, u, 0.325, 0.115, h, pal.Side, pal.Body, pen, accentPen, 0.81);
            if (damka)
            {
                Cylinder(dc, new Point(b.X, b.Y - h * u), u, 0.225, 0.083, 0.062, pal.Side, pal.Body, pen, accentPen, 0.80);
                double topH = h + 0.062;
                double[] xs = { -0.17, -0.085, 0.0, 0.085, 0.17 };
                foreach (double x in xs)
                {
                    double t = x / 0.225;
                    double y = topH - 0.065 * Math.Sqrt(Math.Max(0, 1 - t * t));
                    dc.DrawEllipse(pal.Accent, accentPen, At(b, u, x, y + 0.02), 0.034 * u, 0.038 * u);
                }
                dc.DrawEllipse(pal.Accent, accentPen, At(b, u, 0, topH + 0.045), 0.055 * u, 0.06 * u);
            }
            else
            {
                dc.DrawEllipse(pal.Accent, null, At(b, u, 0, h), 0.15 * u, 0.052 * u);
            }
            Glint(dc, b, u, -0.085, h + 0.045, 0.055, 0.022);
        }
    }

    internal struct Vector3
    {
        public double X, Y, Z;
        public Vector3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vector3 operator *(Vector3 a, double k) { return new Vector3(a.X * k, a.Y * k, a.Z * k); }
        public static double Dot(Vector3 a, Vector3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static Vector3 Normalize(Vector3 v)
        {
            double len = Math.Sqrt(Dot(v, v));
            return len > 1e-9 ? new Vector3(v.X / len, v.Y / len, v.Z / len) : v;
        }
    }
}
