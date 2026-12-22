using System.Collections;
using System.Collections.Generic;
using Shashmaty.Core;
using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>
    /// Визуальное представление одной фигуры. Корень объекта — позиция на поле;
    /// дочерний Visual отвечает за подъём при выборе, пружинку и исчезновение при взятии.
    /// Коллайдеров у фигур нет: выбор идёт только по хитбоксам клеток (CellMarker + BoxCollider).
    /// </summary>
    public sealed class PieceView : MonoBehaviour
    {
        public int PieceId;
        public PieceType Type;
        public PlayerColor Owner;

        private Transform _visual;
        private Vector3 _visualBasePos;
        private Vector3 _targetVisualScale = Vector3.one;
        private float _lift;
        private float _liftTarget;
        private float _landTime = -10f;
        private Vector3 _landBase;
        private bool _removing;
        private float _spawnTime = -10f;
        private bool _dusted;

        public Transform Visual { get { return _visual; } }

        public void Initialize(Piece piece)
        {
            PieceId = piece.Id;
            Type = piece.Type;
            Owner = piece.Owner;
            gameObject.name = "Piece_" + piece.Id + "_" + piece.Type;
            BuildModel();
        }

        /// <summary>Меняет тип фигуры (превращение пешки или шашки), перестраивая модель.</summary>
        public void SetPieceType(PieceType type)
        {
            if (Type == type && _visual != null)
            {
                return;
            }
            Type = type;
            BuildModel();
        }

        public void SetSelected(bool selected)
        {
            _targetVisualScale = selected ? Vector3.one * 1.055f : Vector3.one;
            _liftTarget = selected ? 0.16f : 0f;
            if (!selected)
            {
                _landTime = -10f;
            }
        }

        /// <summary>Включает/снимает заметную пыльную текстуру использованной в катапульте шашки.</summary>
        public void SetDusted(bool dusted)
        {
            if (_dusted == dusted) return;
            _dusted = dusted;
            ApplyDustAppearance();
        }

        private void ApplyDustAppearance()
        {
            if (_visual == null) return;
            if (Type != PieceType.Checker && Type != PieceType.Damka) return;
            bool white = Owner == PlayerColor.White;
            Material body = white ? Theme.CheckerWhite : Theme.CheckerBlack;
            Material accent = white ? Theme.CheckerWhiteAccent : Theme.CheckerBlackAccent;
            Material dustBody = white ? Theme.CheckerWhiteDusted : Theme.CheckerBlackDusted;
            Material dustAccent = white ? Theme.CheckerWhiteAccentDusted : Theme.CheckerBlackAccentDusted;
            foreach (Renderer renderer in _visual.GetComponentsInChildren<Renderer>(true))
            {
                Material current = renderer.sharedMaterial;
                if (current == body || current == dustBody)
                    renderer.sharedMaterial = _dusted ? dustBody : body;
                else if (current == accent || current == dustAccent)
                    renderer.sharedMaterial = _dusted ? dustAccent : accent;
            }
        }

        /// <summary>Мягкий «отскок» после приземления в центр клетки.</summary>
        public void PlayLandBounce()
        {
            _landTime = Time.time;
            _landBase = Vector3.one;
        }

        public void PlaySpawn()
        {
            _spawnTime = Time.time;
        }

        public void PlayRemoval()
        {
            if (_removing)
            {
                return;
            }
            _removing = true;
            StartCoroutine(RemovalRoutine());
        }

        private IEnumerator RemovalRoutine()
        {
            float start = Time.time;
            float duration = 0.28f;
            Vector3 baseScale = _visual != null ? _visual.localScale : Vector3.one;
            while (Time.time - start < duration)
            {
                float t = Mathf.Clamp01((Time.time - start) / duration);
                if (_visual != null)
                {
                    _visual.localScale = baseScale * (1f - t * t);
                    _visual.Rotate(Vector3.up, 520f * Time.deltaTime, Space.World);
                }
                yield return null;
            }
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            if (_visual == null)
            {
                return;
            }
            _lift = Mathf.Lerp(_lift, _liftTarget, 1f - Mathf.Exp(-16f * Time.deltaTime));
            Vector3 scale = Vector3.Lerp(_visual.localScale, _targetVisualScale, 1f - Mathf.Exp(-16f * Time.deltaTime));
            float landAge = Time.time - _landTime;
            if (landAge >= 0f && landAge < 0.32f)
            {
                float t = landAge / 0.32f;
                // Сжатие → лёгкий подскок → покой.
                float squash = Mathf.Sin(t * Mathf.PI) * 0.085f;
                scale = new Vector3(scale.x * (1f + squash * 0.42f), scale.y * (1f - squash * 0.55f), scale.z * (1f + squash * 0.42f));
            }
            float spawnAge = Time.time - _spawnTime;
            if (spawnAge >= 0f && spawnAge < 0.36f)
            {
                float t = Mathf.Clamp01(spawnAge / 0.36f);
                float s = Mathf.SmoothStep(0.25f, 1f, t);
                scale *= s;
            }
            _visual.localScale = scale;
            _visual.localPosition = _visualBasePos + Vector3.up * _lift;
        }

        private void BuildModel()
        {
            if (_visual != null)
            {
                _visual.gameObject.SetActive(false);
                Destroy(_visual.gameObject);
            }
            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            _visual = visual.transform;
            _visualBasePos = Vector3.zero;
            _lift = 0f;
            _liftTarget = 0f;
            _targetVisualScale = Vector3.one;
            _removing = false;

            PieceModelBuilder.Build(this, _visual);
            ApplyDustAppearance();
        }
    }

    /// <summary>Собирает объёмные фигуры из тел вращения, сфер и деталей-акцентов.</summary>
    public static class PieceModelBuilder
    {
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        public static float Height(PieceType type, PlayerColor owner)
        {
            switch (type)
            {
                case PieceType.Checker: return 0.22f;
                case PieceType.Damka: return 0.40f;
                case PieceType.Pawn: return 0.85f;
                case PieceType.Rook: return 0.90f;
                case PieceType.Knight: return 1.18f;
                case PieceType.Bishop: return 1.16f;
                case PieceType.Queen: return 1.30f;
                case PieceType.King: return 1.36f;
                default: return 0.30f;
            }
        }

        public static float Radius(PieceType type)
        {
            return type == PieceType.Checker || type == PieceType.Damka ? 0.31f : 0.295f;
        }

        private static Vector2[] Profile(params float[] flat)
        {
            var result = new Vector2[flat.Length / 2];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = new Vector2(flat[i * 2], flat[i * 2 + 1]);
            }
            return result;
        }

        private static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayer(child.gameObject, layer);
            }
        }

        public static void Build(PieceView view, Transform root)
        {
            PieceType type = view.Type;
            PlayerColor owner = view.Owner;
            int layer = view.gameObject.layer;

            if (type == PieceType.Checker || type == PieceType.Damka)
            {
                BuildChecker(root, type, owner);
            }
            else
            {
                BuildChess(root, type, owner);
            }
            SetLayer(root.gameObject, layer);
        }

        private static void BuildChecker(Transform root, PieceType type, PlayerColor owner)
        {
            Material body = owner == PlayerColor.White ? Theme.CheckerWhite : Theme.CheckerBlack;
            Material accent = owner == PlayerColor.White ? Theme.CheckerWhiteAccent : Theme.CheckerBlackAccent;

            if (type == PieceType.Checker)
            {
                Vector2[] profile = Profile(
                    0f, 0f, 0.31f, 0f, 0.33f, 0.025f, 0.335f, 0.07f, 0.32f, 0.12f, 0.285f, 0.155f,
                    0.25f, 0.17f, 0.232f, 0.165f, 0.22f, 0.185f, 0.17f, 0.19f, 0.15f, 0.172f, 0.055f, 0.172f, 0f, 0.172f);
                AddLathe(root, "checker_body", profile, body, 36);
                AddBand(root, "checker_ring", 0.245f, 0.266f, 0.137f, 0.153f, accent, 36);
                AddBand(root, "checker_top_ring", 0.185f, 0.192f, 0.177f, 0.19f, accent, 36);
            }
            else
            {
                Vector2[] profile = Profile(
                    0f, 0f, 0.31f, 0f, 0.335f, 0.028f, 0.34f, 0.075f, 0.325f, 0.125f, 0.29f, 0.17f,
                    0.255f, 0.205f, 0.225f, 0.235f, 0.20f, 0.25f, 0.235f, 0.27f, 0.225f, 0.31f,
                    0.18f, 0.335f, 0.17f, 0.35f, 0.105f, 0.355f, 0f, 0.345f);
                AddLathe(root, "damka_body", profile, body, 36);
                AddBand(root, "damka_ring_low", 0.248f, 0.278f, 0.185f, 0.204f, accent, 36);
                AddBand(root, "damka_ring_high", 0.175f, 0.19f, 0.33f, 0.348f, accent, 36);
                // Корона дамки: пять золотых зубцов-бусин.
                for (int i = 0; i < 5; i++)
                {
                    float angle = (i / 5f) * Mathf.PI * 2f + Mathf.PI * 0.1f;
                    float r = 0.155f;
                    AddSphere(root, "damka_crown_" + i, new Vector3(Mathf.Cos(angle) * r, 0.372f, Mathf.Sin(angle) * r),
                        new Vector3(0.065f, 0.09f, 0.065f), accent, 16);
                }
                AddSphere(root, "damka_top_orb", new Vector3(0f, 0.385f, 0f), Vector3.one * 0.085f, accent, 18);
            }
        }

        private static void BuildChess(Transform root, PieceType type, PlayerColor owner)
        {
            Material body = owner == PlayerColor.White ? Theme.ChessWhite : Theme.ChessBlack;
            Material accent = owner == PlayerColor.White ? Theme.ChessWhiteAccent : Theme.ChessBlackAccent;
            float baseRadius = 0.32f;

            switch (type)
            {
                case PieceType.Pawn:
                    AddLathe(root, "pawn_body", Profile(
                        0f, 0f, 0.30f, 0f, 0.315f, 0.035f, 0.31f, 0.08f, 0.26f, 0.115f, 0.19f, 0.155f,
                        0.15f, 0.225f, 0.12f, 0.33f, 0.118f, 0.395f, 0.185f, 0.425f, 0.20f, 0.455f,
                        0.15f, 0.48f, 0.135f, 0.505f, 0.175f, 0.54f, 0.20f, 0.58f, 0.205f, 0.635f,
                        0.175f, 0.70f, 0.135f, 0.765f, 0.075f, 0.82f, 0f, 0.845f), body, 32);
                    AddBaseBand(root, baseRadius, accent);
                    AddBand(root, "pawn_collar_accent", 0.145f, 0.205f, 0.438f, 0.466f, accent, 32);
                    break;

                case PieceType.Rook:
                    AddLathe(root, "rook_body", Profile(
                        0f, 0f, 0.305f, 0f, 0.32f, 0.04f, 0.315f, 0.09f, 0.265f, 0.125f, 0.20f, 0.16f,
                        0.185f, 0.24f, 0.175f, 0.42f, 0.20f, 0.465f, 0.24f, 0.50f, 0.25f, 0.54f,
                        0.248f, 0.69f, 0.215f, 0.70f, 0.16f, 0.70f, 0f, 0.70f), body, 32);
                    AddBaseBand(root, baseRadius, accent);
                    AddBand(root, "rook_belt", 0.185f, 0.257f, 0.545f, 0.585f, accent, 32);
                    // Зубцы башни.
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = i / 7f * Mathf.PI * 2f;
                        var crenel = AddBox(root, "rook_crenel_" + i, new Vector3(0.135f, 0.13f, 0.105f),
                            new Vector3(Mathf.Cos(angle) * 0.183f, 0.745f, Mathf.Sin(angle) * 0.183f), body);
                        crenel.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                    }
                    break;

                case PieceType.Knight:
                    AddLathe(root, "knight_base", Profile(
                        0f, 0f, 0.305f, 0f, 0.32f, 0.04f, 0.315f, 0.09f, 0.27f, 0.125f, 0.215f, 0.16f,
                        0.20f, 0.23f, 0.215f, 0.305f, 0.18f, 0.33f, 0f, 0.33f), body, 32);
                    AddBaseBand(root, baseRadius, accent);
                    Vector2[] silhouette = Profile(
                        -0.12f, 0.23f, -0.25f, 0.39f, -0.36f, 0.48f, -0.43f, 0.60f,
                        -0.475f, 0.715f, -0.465f, 0.79f, -0.39f, 0.835f, -0.315f, 0.89f,
                        -0.30f, 1.03f, -0.265f, 1.205f, -0.16f, 1.075f, -0.085f, 1.115f,
                        0.035f, 1.01f, 0.17f, 0.86f, 0.245f, 0.69f, 0.26f, 0.47f, 0.24f, 0.23f);
                    AddMesh(root, "knight_head", GetExtruded("knight_head", silhouette, 0.255f), body);
                    // Глаз с двух сторон.
                    AddSphere(root, "knight_eye_l", new Vector3(-0.305f, 0.885f, -0.132f), new Vector3(0.036f, 0.036f, 0.03f), accent, 12);
                    AddSphere(root, "knight_eye_r", new Vector3(-0.305f, 0.885f, 0.132f), new Vector3(0.036f, 0.036f, 0.03f), accent, 12);
                    break;

                case PieceType.Bishop:
                    AddLathe(root, "bishop_body", Profile(
                        0f, 0f, 0.30f, 0f, 0.32f, 0.04f, 0.315f, 0.09f, 0.265f, 0.125f, 0.19f, 0.165f,
                        0.145f, 0.24f, 0.12f, 0.36f, 0.113f, 0.46f, 0.15f, 0.515f, 0.195f, 0.545f,
                        0.20f, 0.575f, 0.15f, 0.60f, 0.135f, 0.63f, 0.175f, 0.665f, 0.22f, 0.72f,
                        0.235f, 0.79f, 0.22f, 0.865f, 0.18f, 0.93f, 0.125f, 0.995f, 0.075f, 1.045f,
                        0.05f, 1.08f, 0.07f, 1.105f, 0.045f, 1.135f, 0f, 1.15f), body, 32);
                    AddBaseBand(root, baseRadius, accent);
                    AddBand(root, "bishop_collar", 0.145f, 0.208f, 0.532f, 0.57f, accent, 32);
                    AddSphere(root, "bishop_top", new Vector3(0f, 1.15f, 0f), Vector3.one * 0.066f, accent, 16);
                    break;

                case PieceType.Queen:
                    AddLathe(root, "queen_body", Profile(
                        0f, 0f, 0.305f, 0f, 0.325f, 0.045f, 0.32f, 0.10f, 0.27f, 0.135f, 0.20f, 0.175f,
                        0.155f, 0.25f, 0.13f, 0.38f, 0.12f, 0.52f, 0.155f, 0.58f, 0.205f, 0.62f,
                        0.21f, 0.655f, 0.155f, 0.685f, 0.155f, 0.725f, 0.22f, 0.775f, 0.265f, 0.845f,
                        0.285f, 0.905f, 0.27f, 0.95f, 0.225f, 0.935f, 0.20f, 0.965f, 0.245f, 1.005f,
                        0.23f, 1.045f, 0.19f, 1.075f, 0.16f, 1.10f, 0.10f, 1.11f, 0f, 1.11f), body, 36);
                    AddBaseBand(root, baseRadius, accent);
                    AddBand(root, "queen_collar", 0.155f, 0.218f, 0.61f, 0.66f, accent, 36);
                    AddBand(root, "queen_crown_band", 0.158f, 0.295f, 0.925f, 0.962f, accent, 36);
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = i / 6f * Mathf.PI * 2f;
                        float r = 0.175f;
                        AddSphere(root, "queen_point_" + i, new Vector3(Mathf.Cos(angle) * r, 1.125f, Mathf.Sin(angle) * r),
                            new Vector3(0.075f, 0.10f, 0.075f), accent, 16);
                    }
                    AddSphere(root, "queen_orb", new Vector3(0f, 1.18f, 0f), Vector3.one * 0.085f, accent, 18);
                    break;

                case PieceType.King:
                    AddLathe(root, "king_body", Profile(
                        0f, 0f, 0.305f, 0f, 0.325f, 0.045f, 0.32f, 0.10f, 0.27f, 0.135f, 0.20f, 0.175f,
                        0.16f, 0.25f, 0.135f, 0.40f, 0.125f, 0.54f, 0.16f, 0.595f, 0.21f, 0.635f,
                        0.215f, 0.67f, 0.16f, 0.70f, 0.155f, 0.745f, 0.215f, 0.80f, 0.25f, 0.87f,
                        0.255f, 0.93f, 0.22f, 0.97f, 0.18f, 0.995f, 0.11f, 1.01f, 0f, 1.01f), body, 36);
                    AddBaseBand(root, baseRadius, accent);
                    AddBand(root, "king_collar", 0.16f, 0.222f, 0.625f, 0.68f, accent, 36);
                    AddBand(root, "king_crown_band", 0.17f, 0.264f, 0.925f, 0.975f, accent, 36);
                    // Королевский крест.
                    AddBox(root, "king_cross_vertical", new Vector3(0.072f, 0.275f, 0.072f), new Vector3(0f, 1.135f, 0f), accent);
                    AddBox(root, "king_cross_horizontal", new Vector3(0.21f, 0.07f, 0.07f), new Vector3(0f, 1.145f, 0f), accent);
                    break;
            }
        }

        private static void AddBaseBand(Transform root, float baseRadius, Material accent)
        {
            AddBand(root, "base_band", baseRadius - 0.002f, baseRadius + 0.012f, 0.03f, 0.08f, accent, 36);
        }

        private static void AddBand(Transform root, string name, float innerRadius, float outerRadius,
            float yBottom, float yTop, Material material, int segments)
        {
            Vector2[] profile = Profile(
                innerRadius, yBottom, outerRadius, yBottom + 0.008f, outerRadius, yTop - 0.006f, innerRadius, yTop);
            AddLathe(root, name, profile, material, segments, false);
        }

        private static Mesh GetLathe(string key, Vector2[] profile, int segments)
        {
            string cacheKey = key + "_" + segments + "_" + profile.Length;
            Mesh mesh;
            if (MeshCache.TryGetValue(cacheKey, out mesh) && mesh != null)
            {
                return mesh;
            }
            mesh = MeshFactory.CreateLathe(profile, segments);
            mesh.name = key;
            MeshCache[cacheKey] = mesh;
            return mesh;
        }

        private static Mesh GetExtruded(string key, Vector2[] polygon, float thickness)
        {
            string cacheKey = key + "_" + thickness.ToString("F3");
            Mesh mesh;
            if (MeshCache.TryGetValue(cacheKey, out mesh) && mesh != null) return mesh;
            mesh = MeshFactory.CreateExtrudedPolygon(polygon, thickness);
            mesh.name = key;
            MeshCache[cacheKey] = mesh;
            return mesh;
        }

        public static Transform AddLathe(Transform parent, string key, Vector2[] profile, Material material,
            int segments, bool shadows = true)
        {
            return AddMesh(parent, key, GetLathe(key, profile, segments), material, shadows);
        }

        public static Transform AddMesh(Transform parent, string name, Mesh mesh, Material material, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = shadows;
            return go.transform;
        }

        public static Transform AddBox(Transform parent, string name, Vector3 size, Vector3 position, Material material)
        {
            string key = "box_" + size.x.ToString("F3") + "_" + size.y.ToString("F3") + "_" + size.z.ToString("F3");
            Mesh mesh;
            if (!MeshCache.TryGetValue(key, out mesh) || mesh == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Object.Destroy(go);
                MeshCache[key] = mesh;
            }
            Transform part = AddMesh(parent, name, mesh, material);
            part.localPosition = position;
            part.localScale = size;
            return part;
        }

        public static Transform AddSphere(Transform parent, string name, Vector3 position, Vector3 size, Material material, int segments)
        {
            string key = "sphere_" + segments;
            Mesh mesh;
            if (!MeshCache.TryGetValue(key, out mesh) || mesh == null)
            {
                int rings = Mathf.Max(6, segments / 2);
                var profile = new Vector2[rings + 1];
                for (int i = 0; i <= rings; i++)
                {
                    float t = Mathf.PI * i / rings;
                    profile[i] = new Vector2(Mathf.Sin(t), -Mathf.Cos(t));
                }
                mesh = MeshFactory.CreateLathe(profile, segments);
                MeshCache[key] = mesh;
            }
            Transform part = AddMesh(parent, name, mesh, material);
            part.localPosition = position;
            part.localScale = size;
            return part;
        }
    }
}
