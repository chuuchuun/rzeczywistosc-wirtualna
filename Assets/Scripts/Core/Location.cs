#nullable enable
using System;
using System.Collections.Generic;

namespace Glinianka.Core
{
    /// <summary>Trzy lokacje aplikacji (Etap II/III): pracownia, piecownia, stanowisko malarskie.</summary>
    public enum Location
    {
        Pracownia = 0,
        Piecownia = 1,
        StanowiskoMalarskie = 2
    }

    /// <summary>Ladowanie sceny Unity (implementacja w warstwie Unity; w testach fake).</summary>
    public interface ISceneLoader
    {
        void LoadScene(string sceneName);
    }

    /// <summary>
    /// Modul Core: SceneFlow (Etap III, rysunek 2).
    /// - scenes: Dictionary&lt;Location, Scene&gt; - w warstwie Unity nazwy scen (Pracownia, Piecownia, StanowiskoMalarskie),
    /// + Go(location) - ladowanie lokacji, + PlayTransition(anim) - animacja przejscia (drzwi, przeniesienie, tablica wynikow).
    /// </summary>
    public sealed class SceneFlow
    {
        public const string AnimDoors = "drzwi";
        public const string AnimTransfer = "przeniesienie";
        public const string AnimResultsBoard = "tablica wynikow";

        private readonly Dictionary<Location, string> _scenes;
        private readonly ISceneLoader _loader;

        public Location Current { get; private set; } = (Location)(-1);
        public string? LastAnimation { get; private set; }
        public int GoCount { get; private set; }

        /// <summary>Zdarzenie po zmianie lokacji (location, nazwa sceny).</summary>
        public event Action<Location, string>? LocationChanged;

        /// <summary>Zadanie animacji przejscia (nazwa klipu, np. "przeniesienie").</summary>
        public event Action<string>? TransitionRequested;

        public SceneFlow(ISceneLoader loader, Dictionary<Location, string>? scenes = null)
        {
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _scenes = scenes ?? new Dictionary<Location, string>
            {
                { Location.Pracownia, "Pracownia" },
                { Location.Piecownia, "Piecownia" },
                { Location.StanowiskoMalarskie, "StanowiskoMalarskie" }
            };
        }

        public IReadOnlyDictionary<Location, string> Scenes => _scenes;

        public string SceneName(Location location) => _scenes[location];

        /// <summary>Przejscie do lokacji; ponowne wejscie do biezacej lokacji nie laduje sceny.</summary>
        public void Go(Location location)
        {
            if (!_scenes.ContainsKey(location)) throw new ArgumentOutOfRangeException(nameof(location));
            if (Current == location) return;
            Current = location;
            GoCount++;
            _loader.LoadScene(_scenes[location]);
            LocationChanged?.Invoke(location, _scenes[location]);
        }

        /// <summary>Odtworzenie animacji przejscia (klip Animatora: drzwi / przeniesienie / tablica wynikow).</summary>
        public void PlayTransition(string anim)
        {
            if (string.IsNullOrWhiteSpace(anim)) throw new ArgumentException("Animation name is required", nameof(anim));
            LastAnimation = anim;
            TransitionRequested?.Invoke(anim);
        }
    }
}
