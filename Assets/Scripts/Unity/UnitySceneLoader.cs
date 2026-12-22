#nullable enable
using System;
using Glinianka.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glinianka.Unity
{
    /// <summary>Implementacja ISceneLoader dla SceneFlow: laduje sceny Pracownia, Piecownia, StanowiskoMalarskie.</summary>
    public sealed class UnitySceneLoader : ISceneLoader
    {
        /// <summary>Prefiks sceny, w ktorej Unity Test Framework trzyma kontroler testow PlayMode.</summary>
        public const string TestRunnerScenePrefix = "InitTestScene";

        public string? LastRequestedScene { get; private set; }
        public bool LastLoadFailed { get; private set; }
        public int LoadCount { get; private set; }

        /// <summary>Ostatnio zaladowana addytywnie scena lokacji (tylko pod test runnerem).</summary>
        private string? _additiveScene;

        public void LoadScene(string sceneName)
        {
            LastRequestedScene = sceneName;
            LastLoadFailed = false;
            // Scena juz otwarta (np. Play w Pracownia.unity albo pierwsza scena w Build Settings):
            // nie przeladowujemy jej - LocationStage zbuduje srodowisko w aktywnej scenie.
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == sceneName) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                // SceneManager.LoadScene nie rzuca wyjatku dla sceny spoza Build Settings (tylko loguje blad),
                // wiec sprawdzamy wczesniej (np. przed uruchomieniem Glinianka/Setup Project):
                // srodowisko lokacji i tak zostanie zbudowane w aktywnej scenie (LocationStage).
                LastLoadFailed = true;
                Debug.LogWarning("[Glinianka] Nie udalo sie zaladowac sceny '" + sceneName + "': brak w Build Settings");
                return;
            }
            try
            {
                if (IsTestRunnerLoaded())
                {
                    // Testy PlayMode: LoadSceneMode.Single usunelby scene InitTestScene razem z kontrolerem
                    // testow (test zawisa na zawsze). Ladujemy lokacje addytywnie, a poprzednia sami zwalniamy;
                    // OnSceneLoaded w GameBootstrap ustawia nowa scene jako aktywna.
                    if (_additiveScene != null && _additiveScene != sceneName)
                    {
                        Scene previous = SceneManager.GetSceneByName(_additiveScene);
                        if (previous.IsValid() && previous.isLoaded) SceneManager.UnloadSceneAsync(previous);
                    }
                    SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
                    _additiveScene = sceneName;
                }
                else
                {
                    SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                }
                LoadCount++;
            }
            catch (Exception ex)
            {
                LastLoadFailed = true;
                Debug.LogWarning("[Glinianka] Nie udalo sie zaladowac sceny '" + sceneName + "': " + ex.Message);
            }
        }

        /// <summary>Czy dziala Unity Test Framework (otwarta scena InitTestScene...).</summary>
        public static bool IsTestRunnerLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (IsTestRunnerScene(SceneManager.GetSceneAt(i).name)) return true;
            }
            return false;
        }

        public static bool IsTestRunnerScene(string? sceneName) =>
            sceneName != null && sceneName.StartsWith(TestRunnerScenePrefix, StringComparison.Ordinal);
    }
}
