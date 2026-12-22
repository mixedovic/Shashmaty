using UnityEngine;
using UnityEngine.Rendering;

namespace Shashmaty.View
{
    /// <summary>Камера, свет, атмосфера и плавные переходы между меню и партией.</summary>
    public sealed class StageView : MonoBehaviour
    {
        public Camera Cam { get; private set; }

        private bool _gameMode;
        private bool _flipped;
        private Vector3 _smoothedPosition;
        private Quaternion _smoothedRotation;
        private bool _snapNext = true;
        // На телефоне нужен заметно больший диапазон: от общего вида поля до
        // подробного приближения отдельных фигур. Центр кадра остаётся на поле.
        private const float MinZoom = 0.55f;
        private const float MaxZoom = 3.2f;
        private float _zoomTarget = 1f;
        private const float MaxYaw = 70f;
        private float _yawTarget;

        /// <summary>Текущий масштаб камеры: 1 — базовый, больше — ближе к полю.</summary>
        public float Zoom { get { return _zoomTarget; } }
        public float MinZoomValue { get { return MinZoom; } }
        public float MaxZoomValue { get { return MaxZoom; } }
        public float Yaw { get { return _yawTarget; } }

        private static float DefaultZoom
        {
            get
            {
                // На телефоне поле и фигуры крупнее базового кадра (≈+12%), но верхняя
                // катапульта и HUD ещё помещаются без обрезки. На ПК оставляем 1.0.
                float baseZoom = (Application.isMobilePlatform || Application.platform == RuntimePlatform.Android) ? 1.12f : 1f;
                return Mathf.Clamp(baseZoom * GameSettings.ScalePercent / 100f, MinZoom, MaxZoom);
            }
        }

        /// <summary>Плавно меняет масштаб в пределах 0.55…3.2.</summary>
        public void ZoomBy(float factor)
        {
            if (float.IsNaN(factor) || factor <= 0f) return;
            _zoomTarget = Mathf.Clamp(_zoomTarget * factor, MinZoom, MaxZoom);
        }

        public void ResetZoom()
        {
            _zoomTarget = DefaultZoom;
        }

        /// <summary>Поворот вида двумя пальцами вокруг центра поля (в пределах ±70°).</summary>
        public void RotateBy(float degrees)
        {
            if (float.IsNaN(degrees)) return;
            _yawTarget = Mathf.Clamp(_yawTarget + degrees, -MaxYaw, MaxYaw);
        }

        public void ResetView()
        {
            _zoomTarget = DefaultZoom;
            _yawTarget = 0f;
        }

        public void Build()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = 70f;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Theme.Hex("#27364F");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 34f;
            RenderSettings.fogEndDistance = 78f;
            RenderSettings.fogColor = Theme.Hex("#060C17");

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetParent(transform, false);
            Cam = cameraGo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Theme.Hex("#050913");
            Cam.fieldOfView = 45f;
            Cam.nearClipPlane = 0.2f;
            Cam.farClipPlane = 120f;
            Cam.allowHDR = true;
            Cam.allowMSAA = true;
            cameraGo.AddComponent<AudioListener>();

            BuildLights();
            BuildGroundGlow();
            BuildMotes();
        }

        private void BuildLights()
        {
            Light key = NewDirectional("Key Light", Quaternion.Euler(48f, -34f, 0f), Theme.Hex("#FFF0D8"), 1.22f, true);
            key.shadowStrength = 0.78f;
            key.shadowBias = 0.035f;
            key.shadowNormalBias = 0.35f;
            NewDirectional("Cool Fill", Quaternion.Euler(32f, 132f, 0f), Theme.Hex("#78B8FF"), 0.34f, false);
            NewDirectional("Teal Rim", Quaternion.Euler(22f, -148f, 0f), Theme.Hex("#3ED5D0"), 0.30f, false);

            var warmGo = new GameObject("Warm Table Light");
            warmGo.transform.SetParent(transform, false);
            warmGo.transform.position = new Vector3(-5.5f, 6.5f, -5.5f);
            var warm = warmGo.AddComponent<Light>();
            warm.type = LightType.Point;
            warm.color = Theme.Hex("#FFB866");
            warm.intensity = 11f;
            warm.range = 18f;
            warm.shadows = LightShadows.None;
        }

        private Light NewDirectional(string name, Quaternion rotation, Color color, float intensity, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = rotation;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowCustomResolution = 2048;
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        private void BuildGroundGlow()
        {
            Mesh quad = MeshFactory.CreateGroundQuad(1f);
            AddGroundGlow("Teal Halo", quad, new Vector3(0f, -0.405f, 0f), new Vector3(36f, 1f, 42f),
                Theme.Alpha(Theme.Hex("#1E8E98"), 0.46f), 0.85f, -20);
            AddGroundGlow("Gold Halo", quad, new Vector3(-10f, -0.40f, 4f), new Vector3(13f, 1f, 16f),
                Theme.Alpha(Theme.Hex("#D59B4C"), 0.18f), 0.85f, -19);
            AddGroundGlow("Violet Halo", quad, new Vector3(10f, -0.40f, -5f), new Vector3(12f, 1f, 17f),
                Theme.Alpha(Theme.Hex("#6259D8"), 0.16f), 0.85f, -19);
        }

        private void AddGroundGlow(string name, Mesh quad, Vector3 position, Vector3 scale, Color color, float intensity, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = quad;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Theme.Glow(Theme.DiscTexture, color, intensity);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
        }

        private void BuildMotes()
        {
            var root = new GameObject("Ambient Motes").transform;
            root.SetParent(transform, false);
            Material warm = Theme.Lit("mote_warm", Theme.Hex("#FFD68A"), 0.1f, 0.5f,
                Theme.Hex("#FFC66D"), 2.0f, Theme.Hex("#FFE4AE"), 0.5f);
            Material teal = Theme.Lit("mote_teal", Theme.Hex("#62E5DC"), 0.1f, 0.5f,
                Theme.Hex("#42D5D1"), 1.8f, Theme.Hex("#C6FFFC"), 0.5f);
            var random = new System.Random(417);
            for (int i = 0; i < 30; i++)
            {
                float angle = (float)(random.NextDouble() * Mathf.PI * 2f);
                float radius = 8.5f + (float)random.NextDouble() * 8f;
                float y = 1.2f + (float)random.NextDouble() * 7f;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                float size = 0.045f + (float)random.NextDouble() * 0.075f;
                Transform mote = PieceModelBuilder.AddSphere(root, "Mote_" + i, pos,
                    new Vector3(size, size, size), (i % 3 == 0) ? teal : warm, 10);
                MoteMotion motion = mote.gameObject.AddComponent<MoteMotion>();
                motion.BasePosition = pos;
                motion.Phase = (float)(random.NextDouble() * Mathf.PI * 2f);
                motion.Speed = 0.25f + (float)random.NextDouble() * 0.45f;
                motion.Amplitude = 0.25f + (float)random.NextDouble() * 0.55f;
            }
        }

        // ───────────────────────── Режимы камеры ─────────────────────────

        public void ShowMenu()
        {
            _gameMode = false;
            _snapNext = true;
        }

        public void ShowGame(bool flipped)
        {
            _gameMode = true;
            _flipped = flipped;
            _zoomTarget = DefaultZoom;
            _yawTarget = 0f;
            _snapNext = true;
        }

        private Vector3 DesiredPosition
        {
            get
            {
                if (!_gameMode)
                {
                    return new Vector3(-2.55f, 15.8f, -12.2f);
                }
                return _flipped ? new Vector3(0f, 16.8f, 12.4f) : new Vector3(0f, 16.8f, -12.4f);
            }
        }

        private Vector3 DesiredTarget
        {
            get
            {
                if (!_gameMode)
                {
                    return new Vector3(-2.35f, 0.0f, -0.55f);
                }
                return _flipped ? new Vector3(0f, 0f, 0.75f) : new Vector3(0f, 0f, -0.75f);
            }
        }

        public void SnapCamera()
        {
            ApplyCamera(1f, true);
        }

        private void LateUpdate()
        {
            ApplyCamera(1f - Mathf.Exp(-5.5f * Time.unscaledDeltaTime), _snapNext);
            _snapNext = false;
        }

        private void ApplyCamera(float blend, bool immediate)
        {
            if (Cam == null) return;
            Vector3 target = DesiredTarget;
            // Pinch/колесо приближают камеру к ЦЕНТРУ поля (DesiredTarget): он остаётся
            // в центре кадра, поэтому поле не «уезжает» за экран при зуме.
            float zoom = _gameMode ? Mathf.Clamp(_zoomTarget, MinZoom, MaxZoom) : 1f;
            Vector3 offset = (DesiredPosition - target) / zoom;
            // Поворот вокруг вертикали через центр поля: масштаб и центр кадра не меняются.
            if (_gameMode && Mathf.Abs(_yawTarget) > 0.001f)
            {
                offset = Quaternion.Euler(0f, _yawTarget, 0f) * offset;
            }
            Vector3 pos = target + offset;
            Quaternion rot = Quaternion.LookRotation(target - pos, Vector3.up);
            if (immediate || _smoothedPosition == Vector3.zero)
            {
                _smoothedPosition = pos;
                _smoothedRotation = rot;
            }
            else
            {
                _smoothedPosition = Vector3.Lerp(_smoothedPosition, pos, blend);
                _smoothedRotation = Quaternion.Slerp(_smoothedRotation, rot, blend);
            }
            Cam.transform.position = _smoothedPosition;
            Cam.transform.rotation = _smoothedRotation;
            // Игровое поле занимает левые 75% экрана, правая колонка — HUD.
            Cam.rect = _gameMode ? new Rect(0f, 0f, 0.75f, 1f) : new Rect(0f, 0f, 1f, 1f);
        }
    }

    /// <summary>Медленное парение светящихся пылинок вокруг стола.</summary>
    public sealed class MoteMotion : MonoBehaviour
    {
        public Vector3 BasePosition;
        public float Phase;
        public float Speed;
        public float Amplitude;

        private void Update()
        {
            float t = Time.unscaledTime * Speed + Phase;
            transform.localPosition = BasePosition + new Vector3(
                Mathf.Sin(t * 0.7f) * Amplitude * 0.6f,
                Mathf.Sin(t) * Amplitude,
                Mathf.Cos(t * 0.6f) * Amplitude * 0.6f);
        }
    }
}
