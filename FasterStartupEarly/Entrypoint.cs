using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using UnityEngine.SceneManagement;

namespace Doorstop
{
    /// <summary>
    /// UnityDoorstop calls Start before Unity is there, so nothing of Unity or the game may be touched yet. Once their
    /// libraries are loaded we subscribe to the first scene; from that event on everything can be used, and it comes
    /// seconds before the game looks at the mods.
    /// </summary>
    internal static class Entrypoint
    {
        private static readonly Assembly s_Self = typeof(Entrypoint).Assembly;
        private static Assembly s_Harmony;

        public static void Start()
        {
            try
            {
                AppDomain.CurrentDomain.AssemblyResolve += ResolveHarmony;
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            }
            catch (Exception exception)
            {
                Report(exception);
            }
        }

        // A copy of our own under a name of its own (see .lib/rename.ps1): one called 0Harmony would be given to all mods
        // instead of the one the game picks for them. Without a location, the way the game loads libraries.
        private static Assembly ResolveHarmony(object sender, ResolveEventArgs args)
        {
            if (new AssemblyName(args.Name).Name != "FasterStartup.Harmony")
            {
                return null;
            }
            if (s_Harmony == null)
            {
                using (Stream stream = s_Self.GetManifestResourceStream("Harmony"))
                using (var bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    s_Harmony = Assembly.Load(bytes.ToArray());
                }
            }
            return s_Harmony;
        }

        private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            try
            {
                string name = args.LoadedAssembly.GetName().Name;
                if (name != "Game" && name != "UnityEngine.CoreModule")
                {
                    return;
                }
                string[] loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToArray();
                if (loaded.Contains("Game") && loaded.Contains("UnityEngine.CoreModule"))
                {
                    AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
                    WaitForScene();
                }
            }
            catch (Exception exception)
            {
                AppDomain.CurrentDomain.AssemblyLoad -= OnAssemblyLoad;
                Report(exception);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void WaitForScene()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            try
            {
                FasterStartup.Early.Apply();
            }
            catch (Exception exception)
            {
                Report(exception);
            }
        }

        // Whatever goes wrong, the game starts as usual.
        private static void Report(Exception exception)
        {
            try
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "FasterStartup.Early.error.txt"), $"{DateTime.Now:s} {exception}");
            }
            catch
            {
            }
        }
    }
}
