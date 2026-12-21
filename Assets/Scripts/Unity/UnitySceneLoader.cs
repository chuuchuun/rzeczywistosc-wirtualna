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
        public string? LastRequestedScene { get; private set; }
        public bool LastLoadFailed { get; private set; }
        public int LoadCount { get; private set; }

        public void LoadScene(string sceneName)
        {
            LastRequestedScene = sceneName;
            LastLoadFailed = false;
            // Scena juz otwarta (np. Play w Pracownia.unity albo pierwsza scena w Build Settings):
            // nie przeladowujemy jej - LocationStage zbuduje srodowisko w aktywnej scenie.
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.name == sceneName) return;
            try
            {
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                LoadCount++;
            }
            catch (Exception ex)
            {
                // Scena spoza Build Settings (np. przed uruchomieniem Glinianka/Setup Project):
                // srodowisko lokacji i tak zostanie zbudowane w aktywnej scenie (LocationStage).
                LastLoadFailed = true;
                Debug.LogWarning("[Glinianka] Nie udalo sie zaladowac sceny '" + sceneName + "': " + ex.Message);
            }
        }
    }
}
