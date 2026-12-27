namespace ArcCreate.SceneTransition
{
    public static class SceneNames
    {
        public const string BootScene = "Boot";
        public const string GreetingScene = "Greeting";
        public const string ComposeScene = "Compose";
        public const string GameplayScene = "Gameplay";
        public const string RemoteScene = "Remote";
        public const string SelectScene = "Select";
        public const string ResultScene = "Result";
        public const string StorageScene = "Storage";

// Every platform boots into the song menu. Desktop still opens the editor
        // directly when launched with a project file.
        public static string DefaultScene
        {
            get
            {
#if UNITY_STANDALONE && !UNITY_EDITOR
                foreach (string arg in System.Environment.GetCommandLineArgs())
                {
                    if (arg.EndsWith(".arcproj"))
                    {
                        return ComposeScene;
                    }
                }
#endif
                return GreetingScene;
            }
        }

        public static readonly string[] RequiredScenes = new string[] { StorageScene };
    }
}