using System.Collections.Generic;
using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>Единая палитра, материалы и процедурные текстуры интерфейса и сцены.</summary>
    public static class Theme
    {
        public static Color Hex(string hex)
        {
            Color color;
            ColorUtility.TryParseHtmlString(hex, out color);
            return color;
        }

        public static Color Alpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        // ── Палитра интерфейса ──
        public static readonly Color Ink = Hex("#050812");
        public static readonly Color Night = Hex("#0A1222");
        public static readonly Color Panel = Hex("#101B30");
        public static readonly Color PanelRaised = Hex("#17263F");
        public static readonly Color PanelSoft = Hex("#1D2E4B");
        public static readonly Color Border = Hex("#2B3E5E");
        public static readonly Color Gold = Hex("#E4B96B");
        public static readonly Color GoldBright = Hex("#FFDA95");
        public static readonly Color GoldDeep = Hex("#9E7434");
        public static readonly Color Text = Hex("#F5EFE2");
        public static readonly Color TextSoft = Hex("#CBD3E2");
        public static readonly Color Muted = Hex("#8EA0BB");
        public static readonly Color Mint = Hex("#5CE3BB");
        public static readonly Color MintDeep = Hex("#1E9D85");
        public static readonly Color Rose = Hex("#FF7585");
        public static readonly Color Sky = Hex("#6FA8FF");
        public static readonly Color Violet = Hex("#A99BFF");
        public static readonly Color Danger = Hex("#FF5C6C");
        public static readonly Color Success = Hex("#69E39A");

        // ── Материалы сцены ──
        private static Shader _litShader;
        private static Shader _glowShader;
        private static Shader _unlitShader;
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static bool _initialized;
        private static Texture2D _ringTexture;
        private static Texture2D _discTexture;
        private static Texture2D _dustTexture;
        private static Texture2D _squareTexture;
        private static Texture2D _bgGradient;

        private static void EnsureInit()
        {
            if (_initialized) return;
            _initialized = true;
            _litShader = Resources.Load<Shader>("Shaders/ShashmatyLit");
            _glowShader = Resources.Load<Shader>("Shaders/ShashmatyGlow");
            _unlitShader = Resources.Load<Shader>("Shaders/ShashmatyUnlit");
            // Запасные пути: шейдер должен найтись и на Android-сборке, и при переименовании
            // файла. Material(null) Unity рисует ярко-розовым — это и был «розовый экран».
            if (_litShader == null) _litShader = Shader.Find("Shashmaty/Lit");
            if (_glowShader == null) _glowShader = Resources.Load<Shader>("Shaders/ShashmatyTransparent");
            if (_glowShader == null) _glowShader = Shader.Find("Shashmaty/Glow");
            if (_unlitShader == null) _unlitShader = Shader.Find("Shashmaty/UnlitTextured");
            if (_litShader == null) _litShader = Shader.Find("Standard");
            if (_glowShader == null) _glowShader = Shader.Find("Sprites/Default");
            if (_unlitShader == null) _unlitShader = Shader.Find("Sprites/Default");
            if (_litShader == null) Debug.LogError("Не найден шейдер Shashmaty/Lit");
            if (_glowShader == null) Debug.LogError("Не найден шейдер Shashmaty/Glow");
            if (_unlitShader == null) Debug.LogError("Не найден шейдер Shashmaty/UnlitTextured");
        }

        public static Shader LitShader
        {
            get { EnsureInit(); return _litShader; }
        }

        public static Shader GlowShader
        {
            get { EnsureInit(); return _glowShader; }
        }

        public static Shader UnlitShader
        {
            get { EnsureInit(); return _unlitShader; }
        }

        public static Material Lit(string key, Color color, float metallic, float smoothness,
            Color? emission = null, float emissionStrength = 0f, Color? rim = null, float rimStrength = 0f)
        {
            Material material;
            if (Cache.TryGetValue(key, out material) && material != null)
            {
                return material;
            }
            EnsureInit();
            material = new Material(_litShader) { name = key };
            material.SetColor("_Color", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue)
            {
                material.SetColor("_EmissionColor", new Color(emission.Value.r, emission.Value.g, emission.Value.b, 1f) * emissionStrength);
                material.EnableKeyword("_EMISSION");
            }
            if (rim.HasValue)
            {
                material.SetColor("_RimColor", new Color(rim.Value.r, rim.Value.g, rim.Value.b, 1f) * rimStrength);
            }
            Cache[key] = material;
            return material;
        }

        public static Material Glow(Texture texture, Color color, float intensity = 1f)
        {
            EnsureInit();
            var material = new Material(_glowShader);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_Color", color);
            material.SetFloat("_Intensity", intensity);
            return material;
        }

        public static Material Unlit(Texture texture, Color tint)
        {
            EnsureInit();
            var material = new Material(_unlitShader);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_Color", tint);
            return material;
        }

        // ── Игровые материалы ──
        public static Material ChessWhite
        {
            get
            {
                return Lit("chess_white", Hex("#F0E6D2"), 0.06f, 0.64f,
                    rim: Hex("#FFE4B0"), rimStrength: 0.16f);
            }
        }

        public static Material ChessWhiteAccent
        {
            get { return Lit("chess_white_accent", Hex("#E0AB54"), 0.82f, 0.78f, Hex("#6B4A1F"), 0.35f, Hex("#FFE2A8"), 0.2f); }
        }

        public static Material ChessBlack
        {
            get { return Lit("chess_black", Hex("#222A3E"), 0.28f, 0.68f, rim: Hex("#6AD8E8"), rimStrength: 0.22f); }
        }

        public static Material ChessBlackAccent
        {
            get { return Lit("chess_black_accent", Hex("#70D1DE"), 0.8f, 0.78f, Hex("#1B7180"), 0.45f, Hex("#A8F2FF"), 0.22f); }
        }

        public static Material CheckerWhite
        {
            get { return Lit("checker_white", Hex("#C84B3D"), 0.18f, 0.56f, rim: Hex("#FFB37A"), rimStrength: 0.18f); }
        }

        public static Material CheckerWhiteAccent
        {
            get { return Lit("checker_white_accent", Hex("#F6DCA5"), 0.6f, 0.72f, Hex("#75551F"), 0.22f); }
        }

        public static Material CheckerBlack
        {
            get { return Lit("checker_black", Hex("#3F62C8"), 0.22f, 0.6f, rim: Hex("#8FBCFF"), rimStrength: 0.22f); }
        }

        public static Material CheckerBlackAccent
        {
            get { return Lit("checker_black_accent", Hex("#CADCFF"), 0.62f, 0.74f, Hex("#2C4A86"), 0.25f); }
        }

        /// <summary>Материал шашки, уже использовавшей катапульту: заметная пыльная текстура.</summary>
        public static Material CheckerWhiteDusted
        {
            get
            {
                Material m = Lit("checker_white_dusted", Hex("#9F7755"), 0.04f, 0.24f,
                    rim: Hex("#FFE2BA"), rimStrength: 0.16f);
                m.SetTexture("_MainTex", DustTexture);
                return m;
            }
        }

        public static Material CheckerWhiteAccentDusted
        {
            get { return Lit("checker_white_accent_dusted", Hex("#D1B58B"), 0.18f, 0.32f, Hex("#4A3A28"), 0.22f); }
        }

        public static Material CheckerBlackDusted
        {
            get
            {
                Material m = Lit("checker_black_dusted", Hex("#596078"), 0.04f, 0.24f,
                    rim: Hex("#D9D0BD"), rimStrength: 0.16f);
                m.SetTexture("_MainTex", DustTexture);
                return m;
            }
        }

        public static Material CheckerBlackAccentDusted
        {
            get { return Lit("checker_black_accent_dusted", Hex("#BBB1A1"), 0.18f, 0.32f, Hex("#3C3B3D"), 0.22f); }
        }

        public static Material BoardLight
        {
            get { return Lit("board_light", Hex("#E6D4B0"), 0.03f, 0.4f); }
        }

        public static Material BoardDark
        {
            get { return Lit("board_dark", Hex("#1E6168"), 0.08f, 0.48f); }
        }

        public static Material BoardEdge
        {
            get { return Lit("board_edge", Hex("#0F182A"), 0.4f, 0.46f, rim: Hex("#3D6F8A"), rimStrength: 0.15f); }
        }

        public static Material Frame
        {
            get { return Lit("frame", Hex("#121B2C"), 0.3f, 0.52f, rim: Hex("#4B6F91"), rimStrength: 0.14f); }
        }

        public static Material FrameTrim
        {
            get { return Lit("frame_trim", Hex("#C99D54"), 0.86f, 0.76f, Hex("#5C401C"), 0.28f, Hex("#FFE1A5"), 0.2f); }
        }

        public static Material Ground
        {
            get { return Lit("ground", Hex("#080F1C"), 0.1f, 0.35f, rim: Hex("#173651"), rimStrength: 0.08f); }
        }

        public static Texture2D RingTexture
        {
            get
            {
                if (_ringTexture == null) _ringTexture = BuildRingTexture(128);
                return _ringTexture;
            }
        }

        public static Texture2D DiscTexture
        {
            get
            {
                if (_discTexture == null) _discTexture = BuildDiscTexture(128);
                return _discTexture;
            }
        }

        public static Texture2D DustTexture
        {
            get
            {
                if (_dustTexture == null) _dustTexture = BuildDustTexture(128);
                return _dustTexture;
            }
        }

        public static Texture2D SquareTexture
        {
            get
            {
                if (_squareTexture == null) _squareTexture = BuildSquareTexture(128);
                return _squareTexture;
            }
        }

        public static Texture2D BackgroundGradient
        {
            get
            {
                if (_bgGradient == null) _bgGradient = BuildBackgroundGradient(16, 256);
                return _bgGradient;
            }
        }

        // ── Процедурные текстуры ──

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D BuildRingTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ring = Smooth(0.66f, 0.76f, r) * (1f - Smooth(0.80f, 0.90f, r));
                    float halo = Mathf.Exp(-Mathf.Pow((r - 0.78f) / 0.10f, 2f)) * 0.55f;
                    float fill = (1f - Smooth(0.35f, 0.78f, r)) * 0.20f;
                    float alpha = Mathf.Clamp01(ring + halo + fill);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Пыльная крапчатая текстура для использованной в катапульте шашки. Рисуется
        /// процедурно, поэтому одинаково доступна и в Windows-, и в Android-сборке.
        /// </summary>
        private static Texture2D BuildDustTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    float cloud = Mathf.PerlinNoise(u * 5.3f + 1.7f, v * 5.3f + 9.2f);
                    float grain = Mathf.PerlinNoise(u * 23f + 4.1f, v * 23f + 2.6f);
                    float speck = Mathf.PerlinNoise(u * 41f + 17.3f, v * 41f + 31.7f);
                    float shade = 0.68f + 0.26f * cloud + 0.10f * grain;
                    if (speck > 0.68f) shade *= 0.55f;
                    else if (speck < 0.22f) shade = Mathf.Min(1.08f, shade * 1.25f);
                    shade = Mathf.Clamp01(shade);
                    pixels[y * size + x] = new Color(shade, shade * 0.95f, shade * 0.84f, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildDiscTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float core = 1f - Smooth(0.45f, 0.72f, r);
                    float halo = Mathf.Exp(-Mathf.Pow(r / 0.46f, 2f)) * 0.7f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static float RoundedBoxSdf(float x, float y, float halfSize, float radius)
        {
            float qx = Mathf.Abs(x) - halfSize + radius;
            float qy = Mathf.Abs(y) - halfSize + radius;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }

        private static Texture2D BuildSquareTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float sd = RoundedBoxSdf(u, v, 0.86f, 0.18f);
                    float inside = 1f - Smooth(-0.015f, 0.02f, sd);
                    float border = (1f - Smooth(0.0f, 0.055f, Mathf.Abs(sd + 0.055f))) * inside;
                    float fill = inside * 0.20f;
                    float alpha = Mathf.Clamp01(fill + border);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildBackgroundGradient(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color bottom = Hex("#050913");
            Color top = Hex("#0D1A31");
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / (height - 1);
                Color c = Color.Lerp(bottom, top, t);
                for (int x = 0; x < width; x++)
                {
                    float u = Mathf.Abs((x + 0.5f) / width - 0.5f) * 2f;
                    float vignette = 1f - 0.18f * u * u;
                    c.r *= vignette;
                    c.g *= vignette;
                    c.b *= vignette;
                    c.a = 1f;
                    pixels[y * width + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>Тёплый/холодный блик на заднем плане меню (спрайт для UI).</summary>
        public static Texture2D BuildRadialGlow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
