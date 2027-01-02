using SFB;
using UnityEngine;
using UnityEngine.Networking;

namespace ArcCreate.Utility
{
    public class Shell
    {
        public static string OpenFileDialog(string filterName, string[] extension, string title = "", string initPath = "")
        {
            ExtensionFilter filter = new ExtensionFilter()
            {
                Name = filterName,
                Extensions = extension,
            };

            return OpenFileDialog(filter, title, initPath);
        }

        public static string SaveFileDialog(string filterName, string[] extension, string title = "", string initPath = "", string defaultName = "")
        {
            ExtensionFilter filter = new ExtensionFilter()
            {
                Name = filterName,
                Extensions = extension,
            };

            return SaveFileDialog(filter, title, initPath, defaultName);
        }

#if UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
        // False when neither zenity nor kdialog is installed. A cancelled dialog gives a null path.
        private static bool TryOpenSystemDialog(ExtensionFilter filter, string title, out string path)
        {
            path = null;
            string patterns = "*." + string.Join(" *.", filter.Extensions);
            title = string.IsNullOrEmpty(title) ? "Open file" : title.Replace("\"", "");
            string[][] commands =
            {
                new[] { "zenity", $"--file-selection --title=\"{title}\" --file-filter=\"{filter.Name} | {patterns}\"" },
                new[] { "kdialog", $"--title \"{title}\" --getopenfilename . \"{filter.Name} ({patterns})\"" },
            };

            foreach (string[] command in commands)
            {
                try
                {
                    var info = new System.Diagnostics.ProcessStartInfo(command[0], command[1])
                    {
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                    };

                    using (var process = System.Diagnostics.Process.Start(info))
                    {
                        string output = process.StandardOutput.ReadToEnd().Trim();
                        process.WaitForExit();
                        path = process.ExitCode == 0 && output != "" ? output : null;
                        return true;
                    }
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // Not installed, try the next one
                }
            }

            return false;
        }
#endif

        public static string OpenFileDialog(ExtensionFilter filter, string title = "", string initPath = "")
        {
#if UNITY_STANDALONE_LINUX || UNITY_EDITOR_LINUX
            // The bundled Linux dialog can fail to load without any error, so try the system's first
            if (TryOpenSystemDialog(filter, title, out string picked))
            {
                return picked;
            }
#endif

            ExtensionFilter[] filters = new ExtensionFilter[] { filter };
            try
            {
                string[] strs = StandaloneFileBrowser.OpenFilePanel(title, initPath, filters, false);
                if (strs.Length > 0 && strs[0] != "")
                {
                    string str = strs[0];
                    if (str.StartsWith("file://"))
                    {
                        str = UnityWebRequest.UnEscapeURL(str.Replace("file://", ""));
                    }

                    return str;
                }
                else
                {
                    return null;
                }
            }
            catch
            {
                return null;
            }
        }

        public static void OpenExplorer(string selectPath)
        {
            if (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer)
            {
                System.Diagnostics.Process.Start(selectPath?.Replace("/", "\\"));
            }
            else
            {
                var p = new System.Diagnostics.Process();
                p.StartInfo.FileName = (Application.platform == RuntimePlatform.LinuxEditor || Application.platform == RuntimePlatform.LinuxPlayer) ? "xdg-open" : "open";
                p.StartInfo.Arguments = "\"" + selectPath + "\"";
                p.StartInfo.UseShellExecute = false;
                p.Start();
                p.WaitForExit();
                p.Close();
            }
        }

        public static string SaveFileDialog(ExtensionFilter filter, string title = "", string initPath = "", string defaultName = "")
        {
            ExtensionFilter[] filters = new ExtensionFilter[] { filter };
            try
            {
                string str = StandaloneFileBrowser.SaveFilePanel(title, initPath, defaultName, filters);
                if (str != "")
                {
                    if (str.StartsWith("file://"))
                    {
                        str = UnityWebRequest.UnEscapeURL(str.Replace("file://", ""));
                    }

                    return str;
                }
                else
                {
                    return null;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
