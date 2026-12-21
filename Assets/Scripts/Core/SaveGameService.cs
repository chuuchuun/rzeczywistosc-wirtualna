#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Glinianka.Shared;
using Newtonsoft.Json;

namespace Glinianka.Core
{
    /// <summary>Flagi gracza zapisywane miedzy sesjami (Etap III: TutorialFlags).</summary>
    public sealed class TutorialFlags
    {
        public bool TutorialCompleted { get; set; }
    }

    /// <summary>Wynik zapisany w galerii (P19/P21: zapis wyniku i miniatury wazonu).</summary>
    public sealed class SavedResult
    {
        public ScoreResult Score { get; set; } = new ScoreResult();
        public byte[]? Thumbnail { get; set; }
        public DateTime SavedAtUtc { get; set; }
        public int TaskIndex { get; set; } = 1;
        public StateId StateId { get; set; } = StateId.S12;
    }

    /// <summary>
    /// Modul Core: SaveGameService (Etap III, rysunek 2).
    /// - path: string - plik zapisu (savegame.json; galeria wynikow w gallery.json obok),
    /// - flags: TutorialFlags,
    /// + SaveCheckpoint(stateId), + LoadCheckpoint(): bool, + SaveResult(score), + SavePreferences().
    /// Checkpoint zapisywany automatycznie przy wejsciu do kazdego stanu rozgrywki S6-S11.
    /// </summary>
    public sealed class SaveGameService
    {
        private readonly string _path;          // - path: string
        private readonly string _galleryPath;
        private readonly List<SavedResult> _results = new List<SavedResult>();
        private TutorialFlags _flags = new TutorialFlags();

        private CheckpointRecord? _checkpoint;
        private StateId? _previousCheckpoint;
        private ToolConfig? _lastConfig;
        private readonly Dictionary<string, string> _preferences = new Dictionary<string, string>();

        public string Path => _path;            // - path: string (publiczny odczyt)
        public string GalleryPath => _galleryPath;
        public TutorialFlags Flags => _flags;   // - flags: TutorialFlags

        public bool HasCheckpoint => _checkpoint != null;
        public StateId? CheckpointState => _checkpoint?.StateId;
        public StateId? PreviousCheckpointState => _previousCheckpoint;
        public float CheckpointElapsed => _checkpoint?.Elapsed ?? 0f;
        public int CheckpointTaskIndex => _checkpoint?.TaskIndex ?? 1;
        public ToolConfig? CheckpointConfig => _checkpoint?.Config;
        public bool TutorialCompleted => _flags.TutorialCompleted;
        public ToolConfig? LastConfig => _lastConfig;
        public IReadOnlyList<SavedResult> Results => _results;

        public SaveGameService(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Save path is required", nameof(path));
            _path = path;
            string? dir = System.IO.Path.GetDirectoryName(path);
            _galleryPath = System.IO.Path.Combine(string.IsNullOrEmpty(dir) ? "." : dir, "gallery.json");
            Load();
        }

        /// <summary>Wczytuje zapis z dysku; zwraca true, jesli istnieje checkpoint do kontynuacji (P07).</summary>
        public bool LoadCheckpoint()
        {
            Load();
            return HasCheckpoint;
        }

        /// <summary>
        /// Zapis checkpointu przy wejsciu do stanu rozgrywki (S6-S11).
        /// Poprzedni checkpoint jest pamietany dla P14 (powrot B w S7/S8).
        /// </summary>
        public void SaveCheckpoint(StateId stateId, SessionData? session = null)
        {
            if (stateId < StateId.S6 || stateId > StateId.S11)
                throw new ArgumentOutOfRangeException(nameof(stateId), "Checkpoint is saved only for gameplay states S6-S11");
            if (_checkpoint == null || _checkpoint.StateId != stateId)
                _previousCheckpoint = _checkpoint?.StateId;

            _checkpoint = new CheckpointRecord
            {
                StateId = stateId,
                Elapsed = session?.Elapsed ?? 0f,
                TaskIndex = session?.TaskIndex ?? 1,
                Config = (session?.Config ?? ToolConfig.Default).Clone(),
                ClaySnapshot = session?.ClaySnapshot,
                PaintSnapshot = session?.PaintSnapshot,
                SavedAtUtc = DateTime.UtcNow
            };
            if (session != null) session.StateId = stateId;
            Persist();
        }

        /// <summary>P19: zapis wyniku oceny i miniatury wazonu do galerii.</summary>
        public void SaveResult(ScoreResult score, byte[]? thumbnail = null)
        {
            if (score == null) throw new ArgumentNullException(nameof(score));
            _results.Add(new SavedResult
            {
                Score = ScoreResult.Create(score.Symmetry, score.Thickness, score.PatternMatch),
                Thumbnail = thumbnail,
                SavedAtUtc = DateTime.UtcNow,
                TaskIndex = _checkpoint?.TaskIndex ?? 1,
                StateId = _checkpoint?.StateId ?? StateId.S12
            });
            PersistGallery();
        }

        public void SetTutorialCompleted(bool completed) => _flags.TutorialCompleted = completed;

        public void SetLastConfig(ToolConfig? config)
        {
            _lastConfig = config?.Clamped();
        }

        public void SetPreference(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            _preferences[key] = value ?? "";
        }

        public string? GetPreference(string key)
        {
            return key != null && _preferences.TryGetValue(key, out var v) ? v : null;
        }

        /// <summary>P05/P09: zapis flag (ukonczenie samouczka) i preferencji na dysk.</summary>
        public void SavePreferences()
        {
            Persist();
        }

        public void ClearCheckpoint()
        {
            _checkpoint = null;
            _previousCheckpoint = null;
            Persist();
        }

        private void Load()
        {
            _checkpoint = null;
            _previousCheckpoint = null;
            _flags = new TutorialFlags();
            _lastConfig = null;
            _preferences.Clear();
            _results.Clear();

            if (File.Exists(_path))
            {
                try
                {
                    var model = JsonConvert.DeserializeObject<SaveFileModel>(File.ReadAllText(_path));
                    if (model != null)
                    {
                        _checkpoint = model.Checkpoint;
                        _previousCheckpoint = model.PreviousCheckpointState;
                        _flags = new TutorialFlags { TutorialCompleted = model.TutorialCompleted };
                        _lastConfig = model.LastConfig;
                        if (model.Preferences != null)
                        {
                            foreach (var kv in model.Preferences) _preferences[kv.Key] = kv.Value;
                        }
                    }
                }
                catch (Exception)
                {
                    // Uszkodzony plik zapisu nie moze blokowac startu aplikacji - startujemy z czystym stanem.
                    _checkpoint = null;
                    _previousCheckpoint = null;
                    _flags = new TutorialFlags();
                }
            }

            if (File.Exists(_galleryPath))
            {
                try
                {
                    var gallery = JsonConvert.DeserializeObject<List<SavedResult>>(File.ReadAllText(_galleryPath));
                    if (gallery != null) _results.AddRange(gallery);
                }
                catch (Exception)
                {
                    // Galeria jest opcjonalna.
                }
            }
        }

        private void Persist()
        {
            var model = new SaveFileModel
            {
                Checkpoint = _checkpoint,
                PreviousCheckpointState = _previousCheckpoint,
                TutorialCompleted = _flags.TutorialCompleted,
                LastConfig = _lastConfig,
                Preferences = new Dictionary<string, string>(_preferences)
            };
            WriteAllTextSafe(_path, JsonConvert.SerializeObject(model, Formatting.Indented));
        }

        private void PersistGallery()
        {
            WriteAllTextSafe(_galleryPath, JsonConvert.SerializeObject(_results, Formatting.Indented));
        }

        private static void WriteAllTextSafe(string path, string content)
        {
            string? dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        private sealed class CheckpointRecord
        {
            public StateId StateId { get; set; }
            public float Elapsed { get; set; }
            public int TaskIndex { get; set; }
            public ToolConfig Config { get; set; } = new ToolConfig();
            public byte[]? ClaySnapshot { get; set; }
            public byte[]? PaintSnapshot { get; set; }
            public DateTime SavedAtUtc { get; set; }
        }

        private sealed class SaveFileModel
        {
            public CheckpointRecord? Checkpoint { get; set; }
            public StateId? PreviousCheckpointState { get; set; }
            public bool TutorialCompleted { get; set; }
            public ToolConfig? LastConfig { get; set; }
            public Dictionary<string, string>? Preferences { get; set; }
        }
    }
}
