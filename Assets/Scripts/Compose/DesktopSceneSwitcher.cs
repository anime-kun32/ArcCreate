using ArcCreate.SceneTransition;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcCreate.Compose
{
    // Desktop only button to hop between the song menu and the chart editor.
    // Built in code so no scene or prefab has to change.
    public class DesktopSceneSwitcher : MonoBehaviour
    {
        private bool confirmDiscard;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (!Application.isMobilePlatform)
            {
                DontDestroyOnLoad(new GameObject(nameof(DesktopSceneSwitcher), typeof(DesktopSceneSwitcher)));
            }
        }

        private void OnGUI()
        {
            var manager = SceneTransitionManager.Instance;
            if (manager == null || manager.IsTransitioning)
            {
                return;
            }

            bool inMenu = SceneManager.GetSceneByName(SceneNames.SelectScene).isLoaded;
            bool inEditor = SceneManager.GetSceneByName(SceneNames.ComposeScene).isLoaded;
            if (!inMenu && !inEditor)
            {
                return;
            }

            float scale = Mathf.Max(1, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var rect = new Rect((Screen.width / scale) - 170, (Screen.height / scale) - 40, 160, 30);

            string label = inMenu ? "Chart editor" : confirmDiscard ? "Discard unsaved?" : "Song menu";
            if (!GUI.Button(rect, label))
            {
                return;
            }

            if (inEditor && Values.ProjectModified && !confirmDiscard)
            {
                confirmDiscard = true;
                return;
            }

            if (inEditor)
            {
                Values.ProjectModified = false;
            }

            confirmDiscard = false;
            manager.SetTransition(null);
            manager.SwitchScene(inMenu ? SceneNames.ComposeScene : SceneNames.SelectScene).Forget();
        }
    }
}
