using System.Collections;
using System.Collections.Generic;
using Shashmaty.Core;
using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>
    /// Доска 8×12, фигуры, подсветки и их анимации. Не знает о сети и правилах:
    /// получает готовый снимок партии и рисует его.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        public const float CellSize = 1f;
        public static readonly Vector3 BoardCenter = new Vector3(0f, 0f, 0f);

        private Transform _piecesRoot;
        private Transform _highlightRoot;
        private Transform _catapultRoot;
        private Transform _trophyRoot;
        private readonly PieceView[] _catapultLoadedViews = new PieceView[2];
        private readonly int[] _catapultLoadedIds = new int[2];
        private readonly List<PieceView> _trophyViews = new List<PieceView>();
        private LineRenderer _aimLine;
        private GameObject _aimMarker;
        private int _aimAimed = -1;
        private int _aimLanding = -1;
        private GameSnapshot _lastSnapshot;
        private readonly Dictionary<int, GameObject> _dustMarkers = new Dictionary<int, GameObject>();
        private Material _dustMaterial;
        private Mesh _quadMesh;
        private readonly Dictionary<int, PieceView> _pieces = new Dictionary<int, PieceView>();

        private sealed class GlowSlot
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public Material Material;
            public Color BaseColor;
            public float BaseIntensity;
            public float BaseScale;
            public bool FastPulse;
        }

        private GlowSlot _selectedFrame;
        private GlowSlot _selectedAura;
        private readonly List<GlowSlot> _allowedPool = new List<GlowSlot>();
        private readonly List<GlowSlot> _allowedRingPool = new List<GlowSlot>();
        private GlowSlot _invalidSlot;
        private GlowSlot _lastFromSlot;
        private GlowSlot _lastToSlot;
        private float _invalidStart = -10f;
        private float _invalidEnd = -10f;
        private int _selectedCell = -1;
        private int _remotePieceId = -1;
        private Vector3 _remoteTarget;
        private float _pulseOffset;

        public static Vector3 CellToWorld(int index)
        {
            return new Vector3(BoardGeometry.X(index) - 3.5f, 0f, BoardGeometry.Y(index) - 5.5f) * CellSize;
        }

        public static int WorldToCell(Vector3 world)
        {
            int x = Mathf.RoundToInt(world.x / CellSize + 3.5f);
            int y = Mathf.RoundToInt(world.z / CellSize + 5.5f);
            return BoardGeometry.InBounds(x, y) ? BoardGeometry.Index(x, y) : -1;
        }

        public void BuildBoard()
        {
            _quadMesh = MeshFactory.CreateGroundQuad(1f);
            BuildBoardGeometry();
            _highlightRoot = new GameObject("Highlights").transform;
            _highlightRoot.SetParent(transform, false);
            _piecesRoot = new GameObject("Pieces").transform;
            _piecesRoot.SetParent(transform, false);
            _catapultRoot = new GameObject("Catapults").transform;
            _catapultRoot.SetParent(transform, false);
            _trophyRoot = new GameObject("CapturedTrophies").transform;
            _trophyRoot.SetParent(transform, false);
            BuildCatapultGeometry();

            _selectedAura = CreateGlow("SelectedAura", 1.45f, 2, Theme.RingTexture);
            _selectedFrame = CreateGlow("SelectedFrame", 1.02f, 3, Theme.SquareTexture);
            _lastFromSlot = CreateGlow("LastFrom", 0.95f, 0, Theme.SquareTexture);
            _lastToSlot = CreateGlow("LastTo", 0.95f, 0, Theme.SquareTexture);
            _invalidSlot = CreateGlow("Invalid", 1.02f, 4, Theme.SquareTexture);
            _pulseOffset = Random.value * 10f;
        }

        // ───────────────────────── Построение доски ─────────────────────────

        private void BuildBoardGeometry()
        {
            var geometry = new GameObject("BoardGeometry").transform;
            geometry.SetParent(transform, false);

            // Основание и декоративный постамент.
            PieceModelBuilder.AddBox(geometry, "Plinth", new Vector3(9.35f, 0.28f, 13.35f), new Vector3(0f, -0.27f, 0f), Theme.BoardEdge);
            PieceModelBuilder.AddBox(geometry, "BoardBed", new Vector3(8.28f, 0.14f, 12.28f), new Vector3(0f, -0.10f, 0f), Theme.Frame);

            // 96 клеток. Верх клеток находится на y = 0.
            for (int y = 0; y < BoardGeometry.Height; y++)
            {
                for (int x = 0; x < BoardGeometry.Width; x++)
                {
                    int index = BoardGeometry.Index(x, y);
                    bool dark = BoardGeometry.IsDark(x, y);
                    Transform tile = PieceModelBuilder.AddBox(geometry, "Cell_" + x + "_" + y,
                        new Vector3(0.986f, 0.12f, 0.986f), new Vector3(x - 3.5f, -0.06f, y - 5.5f),
                        dark ? Theme.BoardDark : Theme.BoardLight);
                    tile.gameObject.AddComponent<BoxCollider>();
                    CellMarker marker = tile.gameObject.AddComponent<CellMarker>();
                    marker.Index = index;
                }
            }

            // Массивная тёмная рама с золотыми вставками.
            PieceModelBuilder.AddBox(geometry, "FrameLeft", new Vector3(0.42f, 0.27f, 12.86f), new Vector3(-4.21f, 0.005f, 0f), Theme.Frame);
            PieceModelBuilder.AddBox(geometry, "FrameRight", new Vector3(0.42f, 0.27f, 12.86f), new Vector3(4.21f, 0.005f, 0f), Theme.Frame);
            PieceModelBuilder.AddBox(geometry, "FrameTop", new Vector3(8.84f, 0.27f, 0.42f), new Vector3(0f, 0.005f, 6.21f), Theme.Frame);
            PieceModelBuilder.AddBox(geometry, "FrameBottom", new Vector3(8.84f, 0.27f, 0.42f), new Vector3(0f, 0.005f, -6.21f), Theme.Frame);

            PieceModelBuilder.AddBox(geometry, "TrimLeft", new Vector3(0.04f, 0.03f, 12.02f), new Vector3(-4.075f, 0.135f, 0f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "TrimRight", new Vector3(0.04f, 0.03f, 12.02f), new Vector3(4.075f, 0.135f, 0f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "TrimTop", new Vector3(8.11f, 0.03f, 0.04f), new Vector3(0f, 0.135f, 6.075f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "TrimBottom", new Vector3(8.11f, 0.03f, 0.04f), new Vector3(0f, 0.135f, -6.075f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "OuterTrimLeft", new Vector3(0.035f, 0.03f, 12.9f), new Vector3(-4.40f, 0.142f, 0f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "OuterTrimRight", new Vector3(0.035f, 0.03f, 12.9f), new Vector3(4.40f, 0.142f, 0f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "OuterTrimTop", new Vector3(8.86f, 0.03f, 0.035f), new Vector3(0f, 0.142f, 6.40f), Theme.FrameTrim);
            PieceModelBuilder.AddBox(geometry, "OuterTrimBottom", new Vector3(8.86f, 0.03f, 0.035f), new Vector3(0f, 0.142f, -6.40f), Theme.FrameTrim);

            // Тёмный пол вокруг стола.
            var ground = new GameObject("Ground");
            ground.transform.SetParent(transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.42f, 0f);
            var filter = ground.AddComponent<MeshFilter>();
            filter.sharedMesh = MeshFactory.CreateGroundQuad(180f);
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Theme.Ground;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        private GlowSlot CreateGlow(string name, float size, int order, Texture texture)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_highlightRoot, false);
            go.transform.localScale = new Vector3(size, 1f, size);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = _quadMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
            Material material = Theme.Glow(texture, Color.white, 1f);
            renderer.sharedMaterial = material;
            go.SetActive(false);
            return new GlowSlot { Go = go, Renderer = renderer, Material = material, BaseScale = size };
        }

        private GlowSlot EnsureAllowedSlot(int index)
        {
            while (_allowedPool.Count <= index)
            {
                _allowedPool.Add(CreateGlow("Allowed_" + _allowedPool.Count, 0.96f, 2, Theme.SquareTexture));
            }
            return _allowedPool[index];
        }

        private GlowSlot EnsureAllowedRingSlot(int index)
        {
            while (_allowedRingPool.Count <= index)
            {
                _allowedRingPool.Add(CreateGlow("AllowedRing_" + _allowedRingPool.Count, 1f, 4, Theme.RingTexture));
            }
            return _allowedRingPool[index];
        }

        private static void SetSlot(GlowSlot slot, int cell, Texture texture, Color color, float intensity, float scale, bool fastPulse = false)
        {
            slot.Go.SetActive(true);
            slot.Go.transform.position = CellToWorld(cell) + Vector3.up * 0.022f;
            slot.Go.transform.localScale = new Vector3(scale, 1f, scale);
            slot.Renderer.sharedMaterial.SetTexture("_MainTex", texture);
            slot.BaseColor = color;
            slot.BaseIntensity = intensity;
            slot.BaseScale = scale;
            slot.FastPulse = fastPulse;
            slot.Renderer.sharedMaterial.SetFloat("_Intensity", intensity);
            slot.Renderer.sharedMaterial.SetColor("_Color", color);
        }

        private static void SetSlotColor(GlowSlot slot, float alphaMultiplier, float intensityMultiplier)
        {
            Color c = slot.BaseColor;
            c.a *= alphaMultiplier;
            slot.Renderer.sharedMaterial.SetColor("_Color", c);
            slot.Renderer.sharedMaterial.SetFloat("_Intensity", slot.BaseIntensity * intensityMultiplier);
        }

        // ───────────────────────── Синхронизация снимка ─────────────────────────

        /// <summary>Приводит фигуры и подсветки к снимку. preserveId не перемещается (им управляет игрок).</summary>
        public void ApplySnapshot(GameSnapshot snapshot, bool animateSpawn = false, int preserveId = -1)
        {
            if (snapshot == null)
            {
                return;
            }
            _remotePieceId = -1;
            var present = new HashSet<int>();
            int selectedId = snapshot.SelectedIndex >= 0 && snapshot.SelectedIndex < BoardGeometry.Size
                ? snapshot.PieceIds[snapshot.SelectedIndex] : 0;

            for (int i = 0; i < BoardGeometry.Size; i++)
            {
                int code = snapshot.PieceCodes[i];
                int id = snapshot.PieceIds[i];
                if (code == 0 || id == 0)
                {
                    continue;
                }
                present.Add(id);
                Piece decoded = GameSnapshot.DecodePiece(code, id);
                PieceView view;
                if (!_pieces.TryGetValue(id, out view) || view == null)
                {
                    var go = new GameObject("Piece_" + id);
                    go.transform.SetParent(_piecesRoot, false);
                    view = go.AddComponent<PieceView>();
                    view.Initialize(decoded);
                    view.transform.position = CellToWorld(i);
                    _pieces[id] = view;
                    view.SetSelected(id == selectedId);
                    if (animateSpawn)
                    {
                        view.PlaySpawn();
                    }
                }
                else
                {
                    if (view.Type != decoded.Type || view.Owner != decoded.Owner)
                    {
                        view.Owner = decoded.Owner;
                        view.SetPieceType(decoded.Type);
                    }
                    view.SetSelected(id == selectedId);
                    if (id != preserveId)
                    {
                        view.transform.position = CellToWorld(i);
                    }
                }
            }

            List<int> removed = null;
            foreach (var pair in _pieces)
            {
                if (!present.Contains(pair.Key))
                {
                    if (removed == null) removed = new List<int>();
                    removed.Add(pair.Key);
                    if (pair.Value != null)
                    {
                        pair.Value.SetSelected(false);
                        pair.Value.PlayRemoval();
                    }
                }
            }
            if (removed != null)
            {
                foreach (int id in removed) _pieces.Remove(id);
            }

            SetSelectionVisual(snapshot.SelectedIndex, snapshot.Allowed, snapshot.CaptureAllowed, selectedId);
            SetLastMove(snapshot.LastFrom, snapshot.LastTo);
            _lastSnapshot = snapshot;
            UpdateCatapultVisuals(snapshot);
            UpdateTrophyVisuals(snapshot);
            UpdateDustMarkers(snapshot);
            SetCatapultAim(-1, -1);
        }

        private void SetSelectionVisual(int selected, int[] allowed, int[] captureAllowed, int selectedId)
        {
            _selectedCell = selected;
            if (selected >= 0)
            {
                Vector3 center = CellToWorld(selected);
                _selectedFrame.Go.SetActive(true);
                _selectedFrame.Go.transform.position = center + Vector3.up * 0.034f;
                _selectedFrame.Renderer.sharedMaterial.SetTexture("_MainTex", Theme.SquareTexture);
                _selectedFrame.BaseColor = Theme.Alpha(Theme.GoldBright, 0.92f);
                _selectedFrame.BaseIntensity = 1.55f;
                _selectedFrame.BaseScale = 1.02f;
                _selectedFrame.Go.transform.localScale = Vector3.one * 1.02f;

                _selectedAura.Go.SetActive(true);
                _selectedAura.Go.transform.position = center + Vector3.up * 0.028f;
                _selectedAura.Renderer.sharedMaterial.SetTexture("_MainTex", Theme.RingTexture);
                _selectedAura.BaseColor = Theme.Alpha(Theme.Gold, 0.55f);
                _selectedAura.BaseIntensity = 1.25f;
                _selectedAura.BaseScale = 1.42f;
                _selectedAura.Go.transform.localScale = Vector3.one * 1.42f;
            }
            else
            {
                _selectedFrame.Go.SetActive(false);
                _selectedAura.Go.SetActive(false);
            }

            var captureSet = new HashSet<int>();
            if (captureAllowed != null)
            {
                foreach (int c in captureAllowed) captureSet.Add(c);
            }
            int count = allowed != null ? allowed.Length : 0;
            for (int i = 0; i < _allowedPool.Count; i++)
            {
                if (i >= count) _allowedPool[i].Go.SetActive(false);
            }
            for (int i = 0; i < _allowedRingPool.Count; i++)
            {
                if (i >= count) _allowedRingPool[i].Go.SetActive(false);
            }
            for (int i = 0; i < count; i++)
            {
                int cell = allowed[i];
                bool capture = captureSet.Contains(cell);
                GlowSlot slot = EnsureAllowedSlot(i);
                GlowSlot ring = EnsureAllowedRingSlot(i);
                if (capture)
                {
                    // Взятие: тёмно-красная подложка + крупное алое кольцо-цель.
                    SetSlot(slot, cell, Theme.SquareTexture, Theme.Alpha(Theme.Hex("#5A0014"), 0.74f), 1.8f, 0.98f, true);
                    slot.Renderer.sortingOrder = 2;
                    SetSlot(ring, cell, Theme.RingTexture, Theme.Alpha(Theme.Hex("#FF2F55"), 1f), 3.6f, 1.24f, true);
                    ring.Renderer.sortingOrder = 4;
                }
                else
                {
                    // Тихий ход: тёмно-синяя подложка + яркое бирюзовое кольцо. Тёмная
                    // заливка и яркий контур одинаково контрастны на светлых и зелёных клетках.
                    SetSlot(slot, cell, Theme.SquareTexture, Theme.Alpha(Theme.Hex("#003B5C"), 0.72f), 1.8f, 0.98f, false);
                    slot.Renderer.sortingOrder = 2;
                    SetSlot(ring, cell, Theme.RingTexture, Theme.Alpha(Theme.Hex("#35F4FF"), 1f), 3.6f, 1.12f, false);
                    ring.Renderer.sortingOrder = 4;
                }
            }
        }

        private void SetLastMove(int from, int to)
        {
            if (from < 0 || to < 0)
            {
                _lastFromSlot.Go.SetActive(false);
                _lastToSlot.Go.SetActive(false);
                return;
            }
            SetSlot(_lastFromSlot, from, Theme.SquareTexture, Theme.Alpha(Theme.Sky, 0.32f), 0.9f, 0.94f);
            SetSlot(_lastToSlot, to, Theme.SquareTexture, Theme.Alpha(Theme.Sky, 0.40f), 0.95f, 0.94f);
        }

        public void ShowInvalid(int cell)
        {
            if (cell < 0) return;
            SetSlot(_invalidSlot, cell, Theme.SquareTexture, Theme.Alpha(Theme.Danger, 0.96f), 1.8f, 1.02f);
            _invalidStart = Time.unscaledTime;
            _invalidEnd = _invalidStart + 0.46f;
        }

        /// <summary>Плавное «перетаскивание» фигуры соперника по сети.</summary>
        public void SetRemoteDragPosition(int pieceId, Vector3 world)
        {
            if (_pieces.ContainsKey(pieceId))
            {
                _remotePieceId = pieceId;
                _remoteTarget = new Vector3(world.x, 0f, world.z);
            }
        }

        public PieceView GetPieceView(int id)
        {
            PieceView view;
            return _pieces.TryGetValue(id, out view) ? view : null;
        }

        // ───────────────────────── Катапульта и трофеи (модификатор LAN-комнаты) ─────────────────────────

        private void BuildCatapultGeometry()
        {
            Material baseMat = Theme.Lit("CatapultBase", Theme.Hex("#263347"), 0.15f, 0.25f);
            Material darkMat = Theme.Lit("CatapultDark", Theme.Hex("#0D1828"), 0.1f, 0.2f);
            Material goldMat = Theme.Lit("CatapultGold", Theme.Gold, 0.55f, 0.45f);
            Material mintMat = Theme.Lit("CatapultMint", Theme.Mint, 0.55f, 0.45f);
            for (int s = 0; s < 2; s++)
            {
                PlayerColor side = (PlayerColor)s;
                float lx, lz;
                CatapultRules.LaunchPoint(side, out lx, out lz);
                Transform root = new GameObject("Catapult_" + s).transform;
                root.SetParent(_catapultRoot, false);
                PieceModelBuilder.AddBox(root, "Base", new Vector3(1.0f, 0.26f, 1.0f),
                    new Vector3(lx, -0.11f, lz), baseMat);
                PieceModelBuilder.AddBox(root, "BaseTop", new Vector3(0.8f, 0.06f, 0.8f),
                    new Vector3(lx, 0.055f, lz), darkMat);
                Material metal = s == 0 ? goldMat : mintMat;
                PieceModelBuilder.AddBox(root, "PostA", new Vector3(0.18f, 0.5f, 0.17f),
                    new Vector3(lx, 0.33f, lz - 0.33f), metal);
                PieceModelBuilder.AddBox(root, "PostB", new Vector3(0.18f, 0.5f, 0.17f),
                    new Vector3(lx, 0.33f, lz + 0.33f), metal);
                PieceModelBuilder.AddBox(root, "Cup", new Vector3(0.5f, 0.14f, 0.5f),
                    new Vector3(lx, 0.23f, lz), metal);
            }
        }

        private void UpdateCatapultVisuals(GameSnapshot snapshot)
        {
            if (_catapultRoot == null) return;
            _catapultRoot.gameObject.SetActive(snapshot.CatapultEnabled);
            if (!snapshot.CatapultEnabled) return;
            for (int s = 0; s < 2; s++)
            {
                PlayerColor side = (PlayerColor)s;
                int code = CatapultRules.LoadedCode(snapshot, side);
                int id = CatapultRules.LoadedId(snapshot, side);
                PieceView view = _catapultLoadedViews[s];
                if (code == 0 || id == 0)
                {
                    if (view != null) view.gameObject.SetActive(false);
                    _catapultLoadedIds[s] = 0;
                    continue;
                }
                Piece decoded = GameSnapshot.DecodePiece(code, id);
                if (view == null)
                {
                    var go = new GameObject("CatapultLoaded_" + s);
                    go.transform.SetParent(_catapultRoot, false);
                    view = go.AddComponent<PieceView>();
                    view.Initialize(decoded);
                    _catapultLoadedViews[s] = view;
                }
                else if (view.Type != decoded.Type || view.Owner != decoded.Owner)
                {
                    view.Owner = decoded.Owner;
                    view.SetPieceType(decoded.Type);
                }
                float lx, lz;
                CatapultRules.LaunchPoint(side, out lx, out lz);
                view.transform.position = new Vector3(lx, 0.34f, lz);
                view.transform.localScale = Vector3.one * 0.58f;
                view.gameObject.SetActive(true);
                _catapultLoadedIds[s] = id;
            }
        }

        /// <summary>
        /// Книга трофеев: миниатюры всех захваченных фигур (в том числе уничтоженных катапультой)
        /// справа от поля — у светлых в нижней половине, у тёмных в верхней.
        /// </summary>
        private void UpdateTrophyVisuals(GameSnapshot snapshot)
        {
            if (_trophyRoot == null) return;
            int index = 0;
            for (int s = 0; s < 2; s++)
            {
                bool white = s == 0;
                int[] codes = white ? snapshot.CapturedByWhite : snapshot.CapturedByBlack;
                int count = codes != null ? Mathf.Min(codes.Length, 30) : 0;
                for (int i = 0; i < count; i++)
                {
                    Piece decoded = GameSnapshot.DecodePiece(codes[i], 0);
                    PieceView view;
                    if (index < _trophyViews.Count)
                    {
                        view = _trophyViews[index];
                    }
                    else
                    {
                        var go = new GameObject("Trophy_" + index);
                        go.transform.SetParent(_trophyRoot, false);
                        view = go.AddComponent<PieceView>();
                        view.Initialize(decoded);
                        _trophyViews.Add(view);
                    }
                    if (view.Type != decoded.Type || view.Owner != decoded.Owner)
                    {
                        view.Owner = decoded.Owner;
                        view.SetPieceType(decoded.Type);
                    }
                    int col = i % 6;
                    int row = i / 6;
                    float x = 4.95f + col * 0.39f;
                    float z = (white ? -5.95f : 5.95f) + row * (white ? 0.43f : -0.43f);
                    view.transform.position = new Vector3(x, 0.04f, z);
                    view.transform.localScale = Vector3.one * 0.27f;
                    view.gameObject.SetActive(true);
                    index++;
                }
            }
            for (int i = index; i < _trophyViews.Count; i++)
            {
                if (_trophyViews[i] != null) _trophyViews[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Прицел катапульты: линия-трейсер по дуге от катапульты к клетке приземления.
        /// aimedCell/landingCell = -1 скрывает прицел (вне дальности/чужой ход).
        /// </summary>
        public void SetCatapultAim(int aimedCell, int landingCell)
        {
            if (_aimAimed == aimedCell && _aimLanding == landingCell) return;
            _aimAimed = aimedCell;
            _aimLanding = landingCell;
            if (_aimLine == null)
            {
                var go = new GameObject("CatapultAimLine");
                go.transform.SetParent(transform, false);
                _aimLine = go.AddComponent<LineRenderer>();
                _aimLine.useWorldSpace = true;
                _aimLine.startWidth = 0.11f;
                _aimLine.endWidth = 0.06f;
                _aimLine.numCapVertices = 4;
                _aimLine.material = Theme.Lit("CatapultTracerMat", Theme.GoldBright, 0f, 0.1f,
                    Theme.GoldBright, 1.4f);
                _aimLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _aimLine.receiveShadows = false;
                _aimMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _aimMarker.name = "CatapultLandingMarker";
                _aimMarker.transform.SetParent(transform, false);
                Collider markerCollider = _aimMarker.GetComponent<Collider>();
                if (markerCollider != null) Destroy(markerCollider);
                _aimMarker.GetComponent<Renderer>().material = Theme.Lit("CatapultTargetMat",
                    Theme.Mint, 0.1f, 0.25f, Theme.Mint, 1.2f);
            }
            bool show = aimedCell >= 0 && landingCell >= 0 && _lastSnapshot != null
                        && _lastSnapshot.CatapultEnabled && _lastSnapshot.Phase == GamePhase.Playing;
            _aimLine.gameObject.SetActive(show);
            _aimMarker.SetActive(show);
            if (!show) return;
            PlayerColor side = _lastSnapshot.SideToMove;
            float lx, lz;
            CatapultRules.LaunchPoint(side, out lx, out lz);
            Vector3 end = CellToWorld(landingCell);
            const int steps = 22;
            _aimLine.positionCount = steps + 1;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = Mathf.Lerp(lx, end.x, t);
                float z = Mathf.Lerp(lz, end.z, t);
                float y = Mathf.Lerp(0.42f, 0.15f, t) + 4f * 2.1f * t * (1f - t);
                _aimLine.SetPosition(i, new Vector3(x, y, z));
            }
            _aimMarker.transform.position = end + Vector3.up * 0.045f;
            _aimMarker.transform.localScale = new Vector3(0.62f, 0.055f, 0.62f);
        }

        /// <summary>«Запылённая» шашка: коричневый маркер у основания после использования катапульты.</summary>
        private void UpdateDustMarkers(GameSnapshot snapshot)
        {
            if (_dustMaterial == null)
            {
                _dustMaterial = Theme.Lit("CatapultDust", Theme.Hex("#B8A17A"), 0f, 0.12f,
                    Theme.Hex("#D6BF97"), 0.18f);
            }
            foreach (var pair in _pieces)
            {
                PieceView view = pair.Value;
                if (view == null) continue;
                bool dusted = snapshot.CatapultEnabled
                    && (view.Type == PieceType.Checker || view.Type == PieceType.Damka)
                    && System.Array.IndexOf(snapshot.CatapultUsedIds, pair.Key) >= 0;
                view.SetDusted(dusted);
                GameObject marker;
                if (!_dustMarkers.TryGetValue(pair.Key, out marker) || marker == null)
                {
                    if (!dusted) continue;
                    marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    marker.name = "CatapultDust_" + pair.Key;
                    marker.transform.SetParent(_trophyRoot, false);
                    Collider col = marker.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    marker.GetComponent<Renderer>().material = _dustMaterial;
                    _dustMarkers[pair.Key] = marker;
                }
                marker.SetActive(dusted);
                if (dusted)
                {
                    marker.transform.position = view.transform.position + Vector3.up * 0.055f;
                    marker.transform.localScale = new Vector3(0.5f, 0.055f, 0.5f);
                }
            }
        }

        /// <summary>
        /// Визуальная анимация выстрела: шашка летит по параболе и вращается, при попадании
        /// в фигуру — расширяющийся взрыв; состояние правил/снимка при этом уже итоговое.
        /// </summary>
        public void PlayCatapultShot(int code, int id, int landingCell, bool destroyedTarget,
            PlayerColor shooter)
        {
            StartCoroutine(CatapultShotRoutine(code, id, landingCell, destroyedTarget, shooter));
        }

        private IEnumerator CatapultShotRoutine(int code, int id, int landingCell, bool destroyedTarget,
            PlayerColor shooter)
        {
            var go = new GameObject("CatapultShotFx");
            go.transform.SetParent(transform, false);
            PieceView projectile = go.AddComponent<PieceView>();
            projectile.Initialize(GameSnapshot.DecodePiece(code, id));
            go.transform.localScale = Vector3.one * 0.78f;
            float lx, lz;
            CatapultRules.LaunchPoint(shooter, out lx, out lz);
            Vector3 start = new Vector3(lx, 0.5f, lz);
            Vector3 end = CellToWorld(landingCell) + Vector3.up * 0.12f;
            float elapsed = 0f;
            const float flight = 0.68f;
            while (elapsed < flight)
            {
                float t = Mathf.Clamp01(elapsed / flight);
                Vector3 p = Vector3.Lerp(start, end, t);
                p.y = Mathf.Lerp(0.5f, 0.12f, t) + 4f * 2.15f * t * (1f - t);
                go.transform.position = p;
                go.transform.Rotate(Vector3.up, 760f * Time.deltaTime, Space.World);
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (destroyedTarget)
            {
                GameObject burst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                burst.name = "CatapultExplosion";
                burst.transform.SetParent(transform, false);
                Collider col = burst.GetComponent<Collider>();
                if (col != null) Destroy(col);
                burst.GetComponent<Renderer>().material = Theme.Lit("CatapultExplosionMat",
                    Theme.Hex("#FF9A5C"), 0f, 0.1f, Theme.Hex("#FF9A5C"), 2.2f);
                burst.transform.position = end;
                float ex = 0f;
                while (ex < 0.3f)
                {
                    float e = Mathf.Clamp01(ex / 0.3f);
                    burst.transform.localScale = Vector3.one * (0.25f + 1.15f * e);
                    ex += Time.deltaTime;
                    yield return null;
                }
                Destroy(burst);
                Destroy(go);
            }
            else
            {
                go.transform.position = CellToWorld(landingCell);
                go.transform.localScale = Vector3.one * 0.8f;
                projectile.PlayLandBounce();
                Destroy(go, 0.32f);
            }
        }

        public void ClearBoard()
        {
            foreach (var pair in _pieces)
            {
                if (pair.Value != null)
                {
                    Destroy(pair.Value.gameObject);
                }
            }
            _pieces.Clear();
            _remotePieceId = -1;
            _selectedCell = -1;
            _selectedFrame.Go.SetActive(false);
            _selectedAura.Go.SetActive(false);
            _invalidSlot.Go.SetActive(false);
            _lastFromSlot.Go.SetActive(false);
            _lastToSlot.Go.SetActive(false);
            foreach (GlowSlot slot in _allowedPool)
            {
                slot.Go.SetActive(false);
            }
            foreach (GlowSlot slot in _allowedRingPool)
            {
                slot.Go.SetActive(false);
            }
            foreach (var marker in _dustMarkers.Values)
            {
                if (marker != null) marker.SetActive(false);
            }
        }

        private void Update()
        {
            float time = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin((time + _pulseOffset) * 3.4f);
            float fastPulse = 0.5f + 0.5f * Mathf.Sin((time + _pulseOffset) * 5.2f);

            if (_selectedCell >= 0)
            {
                if (_selectedFrame.Go.activeSelf)
                {
                    SetSlotColor(_selectedFrame, 0.82f + 0.18f * pulse, 1.05f + 0.15f * pulse);
                    _selectedFrame.Go.transform.localScale = Vector3.one * (1.02f + 0.018f * pulse);
                }
                if (_selectedAura.Go.activeSelf)
                {
                    SetSlotColor(_selectedAura, 0.72f + 0.28f * pulse, 1.0f + 0.28f * pulse);
                    _selectedAura.Go.transform.localScale = Vector3.one * (1.38f + 0.08f * pulse);
                }
            }

            for (int i = 0; i < _allowedPool.Count; i++) PulseAllowedSlot(_allowedPool[i], pulse, fastPulse);
            for (int i = 0; i < _allowedRingPool.Count; i++) PulseAllowedSlot(_allowedRingPool[i], pulse, fastPulse);

            if (_lastToSlot.Go.activeSelf)
            {
                SetSlotColor(_lastToSlot, 0.9f, 1f);
            }

            if (_invalidSlot.Go.activeSelf)
            {
                if (time >= _invalidEnd)
                {
                    _invalidSlot.Go.SetActive(false);
                }
                else
                {
                    float t = Mathf.InverseLerp(_invalidStart, _invalidEnd, time);
                    SetSlotColor(_invalidSlot, 1f - t * 0.8f, 1.5f + 0.5f * (1f - t));
                    float s = 1.02f + 0.10f * t;
                    _invalidSlot.Go.transform.localScale = new Vector3(s, 1f, s);
                }
            }

            if (_remotePieceId >= 0)
            {
                PieceView view;
                if (_pieces.TryGetValue(_remotePieceId, out view) && view != null)
                {
                    float k = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
                    view.transform.position = Vector3.Lerp(view.transform.position, _remoteTarget, k);
                }
            }
        }

        private static void PulseAllowedSlot(GlowSlot slot, float pulse, float fastPulse)
        {
            if (!slot.Go.activeSelf) return;
            // Красные взятия пульсируют чуть быстрее.
            float p = slot.FastPulse ? fastPulse : pulse;
            SetSlotColor(slot, 0.78f + 0.22f * p, 1.05f + 0.30f * p);
            float s = slot.BaseScale + 0.026f * p;
            slot.Go.transform.localScale = new Vector3(s, 1f, s);
        }
    }
}
