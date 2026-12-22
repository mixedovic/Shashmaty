#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Shashmaty.EditorTools
{
    /// <summary>При первом открытии проекта включает оба варианта ввода, чтобы Editor Play работал без ручных настроек.</summary>
    [InitializeOnLoad]
    public static class ShashmatyEditorBootstrap
    {
        static ShashmatyEditorBootstrap()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return;
                }
                try
                {
                    ShashmatyBuild.EnableBothInputBackends();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("Не удалось применить настройки ввода автоматически: " + ex.Message);
                }
            };
        }
    }

    /// <summary>
    /// Автоматическая сборка Windows-версии. Сцена пустая: игра собирает себя сама
    /// через RuntimeInitializeOnLoadMethod, поэтому в билд попадает только точка входа.
    /// </summary>
    public static class ShashmatyBuild
    {
        private const string AndroidIconPath = "Assets/Branding/ShashmatyIcon.png";
        private const string AndroidIconBackgroundPath = "Assets/Branding/ShashmatyIconBackground.png";
        private const string AndroidIconForegroundPath = "Assets/Branding/ShashmatyIconForeground.png";
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string BuildDirectory = "Build/Shashmaty";
        private const string ExecutablePath = BuildDirectory + "/Shashmaty.exe";
        private const string StatusPath = "Build/build-status.txt";
        private const string AndroidDirectory = "Build/Android";
        private const string AndroidApkPath = AndroidDirectory + "/Shashmaty.apk";
        private const string AndroidStatusPath = "Build/android-build-status.txt";

        [MenuItem("Шашматы/Собрать Windows-версию")]
        public static void BuildWindows()
        {
            try
            {
                BuildInternal();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                try
                {
                    Directory.CreateDirectory("Build");
                    File.WriteAllText(StatusPath, "FAILED\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" + ex);
                }
                catch
                {
                    // Не заслоняем исходную ошибку сборки.
                }
                throw;
            }
        }

        /// <summary>Сборка Android APK (IL2CPP, armv7+arm64, landscape, INTERNET + Wi-Fi multicast).</summary>
        [MenuItem("Шашматы/Собрать Android APK")]
        public static void BuildAndroid()
        {
            try
            {
                BuildAndroidInternal();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                try
                {
                    Directory.CreateDirectory("Build");
                    File.WriteAllText(AndroidStatusPath, "FAILED\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n" + ex);
                }
                catch
                {
                    // Не заслоняем исходную ошибку сборки.
                }
                throw;
            }
        }

        private static void BuildAndroidInternal()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Directory.SetCurrentDirectory(root);
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory(AndroidDirectory);
            ConfigureAndroidPlayer();
            EnsureScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = AndroidApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception("Android-сборка Unity не удалась: " + summary.result
                                    + ", ошибок: " + summary.totalErrors);
            }
            File.WriteAllText(AndroidStatusPath,
                "SUCCESS\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n"
                + "Unity " + Application.unityVersion + "\n"
                + "APK: " + Path.GetFullPath(AndroidApkPath) + "\n"
                + "SizeBytes: " + summary.totalSize + "\n"
                + "Errors: " + summary.totalErrors + "\n"
                + "Warnings: " + summary.totalWarnings + "\n");
            Debug.Log("ШАШМАТЫ: Android APK собран → " + Path.GetFullPath(AndroidApkPath));
        }

        private static void ConfigureAndroidPlayer()
        {
            ConfigurePlayer();
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.shashmaty.game");
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            // Классическая Activity: наш AndroidManifest.xml объявляет UnityPlayerActivity.
            // В Unity 6000.7 по умолчанию включён GameActivity (UnityPlayerGameActivity) —
            // без этой строки UnityPlayerActivity остаётся enabled=false и APK не запускается.
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            ApplyAndroidIcon();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        }

        private static void ApplyAndroidIcon()
        {
            AssetDatabase.ImportAsset(AndroidIconPath, ImportAssetOptions.ForceUpdate);
            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AndroidIconPath);
            if (icon == null)
            {
                throw new Exception("Не найдена иконка Android: " + AndroidIconPath);
            }
            PlayerSettings.SetIcons(NamedBuildTarget.Android, new[] { icon }, IconKind.Application);

            AssetDatabase.ImportAsset(AndroidIconBackgroundPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(AndroidIconForegroundPath, ImportAssetOptions.ForceUpdate);
            Texture2D background = AssetDatabase.LoadAssetAtPath<Texture2D>(AndroidIconBackgroundPath);
            Texture2D foreground = AssetDatabase.LoadAssetAtPath<Texture2D>(AndroidIconForegroundPath);
            if (background == null || foreground == null)
            {
                throw new Exception("Не найдены слои адаптивной иконки Android.");
            }
            PlatformIconKind adaptiveKind = GetAndroidAdaptiveIconKind();
            PlatformIcon[] adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, adaptiveKind);
            if (adaptive == null || adaptive.Length == 0)
            {
                throw new Exception("В Player Settings нет слотов адаптивной иконки Android.");
            }
            for (int i = 0; i < adaptive.Length; i++)
            {
                if (adaptive[i].maxLayerCount >= 3)
                {
                    adaptive[i].SetTextures(new[] { background, foreground, foreground });
                }
                else
                {
                    adaptive[i].SetTextures(new[] { background, foreground });
                }
            }
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, adaptiveKind, adaptive);
            Debug.Log("ШАШМАТЫ: Android adaptive icon slots: " + adaptive.Length
                      + ", layers: " + adaptive[0].layerCount + "/" + adaptive[0].maxLayerCount);
        }

        /// <summary>
        /// AndroidPlatformIconKind находится в UnityEditor.Android.Extensions — отдельной
        /// сборке Android-модуля, поэтому получаем его через reflection (compile-check
        /// использует только базовые сборки Unity Editor).
        /// </summary>
        private static PlatformIconKind GetAndroidAdaptiveIconKind()
        {
            Type kindType = Type.GetType("UnityEditor.Android.AndroidPlatformIconKind, UnityEditor.Android.Extensions");
            if (kindType == null)
            {
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    kindType = assembly.GetType("UnityEditor.Android.AndroidPlatformIconKind", false);
                    if (kindType != null) break;
                }
            }
            if (kindType == null)
            {
                throw new Exception("Не найден AndroidPlatformIconKind (нужен Android Build Support).");
            }
            FieldInfo field = kindType.GetField("Adaptive", BindingFlags.Public | BindingFlags.Static);
            if (field != null)
            {
                return (PlatformIconKind)field.GetValue(null);
            }
            PropertyInfo property = kindType.GetProperty("Adaptive", BindingFlags.Public | BindingFlags.Static);
            if (property != null)
            {
                return (PlatformIconKind)property.GetValue(null, null);
            }
            throw new Exception("Не найден AndroidPlatformIconKind.Adaptive.");
        }

        private static void BuildInternal()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Directory.SetCurrentDirectory(root);
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Build");

            ConfigurePlayer();
            EnsureScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ExecutablePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception("Сборка Unity не удалась: " + summary.result + ", ошибок: " + summary.totalErrors);
            }

            File.WriteAllText(StatusPath,
                "SUCCESS\n" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n"
                + "Unity " + Application.unityVersion + "\n"
                + "Executable: " + Path.GetFullPath(ExecutablePath) + "\n"
                + "SizeBytes: " + summary.totalSize + "\n"
                + "Errors: " + summary.totalErrors + "\n"
                + "Warnings: " + summary.totalWarnings + "\n");
            Debug.Log("ШАШМАТЫ: сборка успешна → " + Path.GetFullPath(ExecutablePath));
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Шашматы";
            PlayerSettings.companyName = "Shashmaty";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.ExclusiveFullScreen;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.usePlayerLog = true;

            // Игра использует классический Input Manager (WASD + uGUI StandaloneInputModule).
            // В Unity 6 у нового пустого проекта может стоять «только новая система ввода» —
            // включаем Both, чтобы старый ввод гарантированно работал.
            EnableBothInputBackends();
        }

        /// <summary>Включает Active Input Handling = Both (старый Input Manager + новая система).</summary>
        public static void EnableBothInputBackends()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets != null && assets.Length > 0)
            {
                var serialized = new SerializedObject(assets[0]);
                SerializedProperty handler = serialized.FindProperty("activeInputHandler");
                if (handler != null && handler.intValue != 2)
                {
                    handler.intValue = 2;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                }
            }
        }

        private static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
#endif
