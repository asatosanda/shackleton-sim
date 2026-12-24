using System.IO;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Shackleton.View
{
    public static class SavedFile
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void ShackletonDownload(string name, string text);
#endif

        /// <summary>Downloads the text in a browser, or writes it to the app's data folder.</summary>
        public static string Write(string name, string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ShackletonDownload(name, text);
            return $"your downloads as {name}";
#else
            string path = Path.Combine(Application.persistentDataPath, name);
            File.WriteAllText(path, text);
            return path;
#endif
        }
    }
}
