using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MirrorOfLife
{
    /// <summary>Session-wide display language. IDs, puzzle state and visibility are never translated.</summary>
    [DefaultExecutionOrder(30000)]
    [DisallowMultipleComponent]
    public sealed class GameLanguage : MonoBehaviour
    {
        private static GameLanguage instance;
        public static bool IsEnglish { get; private set; }
        public static int Version { get; private set; }
        public static event Action Changed;
        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private readonly List<int> removed = new List<int>();
        private float discoverAt;

        private sealed class Entry
        {
            public Text ui;
            public TextMesh world;
            public TMP_Text tmp;
            public string source, displayed;
            public bool Exists { get { return ui != null || world != null || tmp != null; } }
            public string Value { get { return ui != null ? ui.text : world != null ? world.text : tmp != null ? tmp.text : null; } }
            public void Set(string value)
            { if (ui != null) ui.text = value; else if (world != null) world.text = value; else if (tmp != null) tmp.text = value; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        { instance = null; IsEnglish = false; Version = 0; Changed = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var root = new GameObject("GameLanguage_F10");
            instance = root.AddComponent<GameLanguage>();
            DontDestroyOnLoad(root);
        }

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            SceneManager.sceneLoaded += SceneLoaded;
        }
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (instance == this) instance = null;
        }
        private void SceneLoaded(Scene scene, LoadSceneMode mode) { discoverAt = 0; }
        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame) Toggle();
        }
        private void LateUpdate()
        {
            // The existing scoped Chinese presenters and all HUD writers finish first.
            // Discovery is throttled; the usual frame only compares cached string references.
            if (Time.unscaledTime >= discoverAt) Discover();
            Refresh();
        }

        public static void Toggle() { SetEnglish(!IsEnglish); }
        public static void SetEnglish(bool value)
        {
            if (IsEnglish == value) return;
            IsEnglish = value; Version++;
            if (Application.isPlaying && instance == null) Bootstrap();
            if (instance != null) { instance.Discover(); instance.Refresh(); }
            if (Changed != null) Changed();
        }
        public static string Text(string source) { return IsEnglish ? EnglishTextCatalog.Translate(source) : source; }
        public static string ToEnglish(string source) { return EnglishTextCatalog.Translate(source); }

        private void Discover()
        {
            discoverAt = Time.unscaledTime + .35f;
            foreach (var text in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!entries.ContainsKey(text.GetInstanceID())) entries.Add(text.GetInstanceID(), new Entry { ui = text });
            foreach (var text in FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!entries.ContainsKey(text.GetInstanceID())) entries.Add(text.GetInstanceID(), new Entry { world = text });
            foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!entries.ContainsKey(text.GetInstanceID())) entries.Add(text.GetInstanceID(), new Entry { tmp = text });
            removed.Clear();
            foreach (var pair in entries) if (!pair.Value.Exists) removed.Add(pair.Key);
            foreach (var id in removed) entries.Remove(id);
        }
        private void Refresh()
        {
            foreach (var entry in entries.Values)
            {
                if (!entry.Exists) continue;
                string current = entry.Value;
                if (entry.source == null || current != entry.displayed) entry.source = current;
                string target = Text(entry.source);
                if (target != current) entry.Set(target);
                entry.displayed = target;
            }
        }
    }
}
