using UnityEngine;

namespace Shashmaty.View
{
    /// <summary>Точка входа: игра собирает себя сама в пустой сцене, без ручных ссылок в инспекторе.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindFirstObjectByType<GameApp>() != null)
            {
                return;
            }
            var go = new GameObject("Shashmaty");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<GameApp>();
        }
    }
}
