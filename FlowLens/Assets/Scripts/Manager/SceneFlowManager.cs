using FlowLens.Framework;
using UnityEngine.SceneManagement;

namespace FlowLens.Manager
{
    /// <summary>
    /// 场景切换统一入口。场景名需在 Build Settings 中登记：
    /// WelcomeScene / MapScene / TelescopeScene / JournalScene。
    /// </summary>
    public class SceneFlowManager : MonoSingleton<SceneFlowManager>
    {
        public const string WelcomeScene = "WelcomeScene";
        public const string MapScene = "MapScene";
        public const string TelescopeScene = "TelescopeScene";
        public const string JournalScene = "JournalScene";

        public void LoadWelcomeScene() => SceneManager.LoadScene(WelcomeScene);
        public void LoadMapScene() => SceneManager.LoadScene(MapScene);
        public void LoadTelescopeScene() => SceneManager.LoadScene(TelescopeScene);
        public void LoadJournalScene() => SceneManager.LoadScene(JournalScene);
    }
}
