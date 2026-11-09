// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.Utilities;
using Meta.XR.Samples;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.SceneManagement;

namespace NorthStar
{
    /// <summary>
    /// Records the shader variants and pipeline states (PSOs) used on device into a GraphicsStateCollection, for PrewarmGame
    /// to warm up during the loading screen. Development builds only (Unity records nothing in Release builds).
    ///
    /// Start the app with the record_graphics_states intent extra, play, then pull the file:
    ///   adb shell am start -n com.meta.northstar/com.meta.northstar.NorthStarActivity --es record_graphics_states quest3_story
    ///   adb pull /sdcard/Android/data/com.meta.northstar/files/quest3_story.graphicsstate
    /// The file is saved at every scene change and when the app is paused or closed.
    /// </summary>
    [MetaCodeSample("NorthStar")]
    public class GraphicsStateRecorder : MonoBehaviour
    {
        private const string INTENT_EXTRA = "record_graphics_states";

        private GraphicsStateCollection m_collection;
        private string m_path;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (!Debug.isDebugBuild) return;
            var name = AndroidHelpers.GetStringIntentExtra(INTENT_EXTRA);
            if (string.IsNullOrEmpty(name)) return;

            var go = new GameObject(nameof(GraphicsStateRecorder));
            DontDestroyOnLoad(go);
            var recorder = go.AddComponent<GraphicsStateRecorder>();
            recorder.m_path = System.IO.Path.Combine(Application.persistentDataPath, name + ".graphicsstate");
        }

        private void Start()
        {
            m_collection = new GraphicsStateCollection();
            var started = m_collection.BeginTrace();
            Debug.Log($"GraphicsStateRecorder: recording to {m_path} (started: {started})");
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        private void OnDestroy()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            Save();
        }

        private void OnActiveSceneChanged(Scene previous, Scene next) => Save();

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        private void OnApplicationQuit() => Save();

        private void Save()
        {
            if (m_collection == null) return;
            var saved = m_collection.SaveToFile(m_path);
            Debug.Log($"GraphicsStateRecorder: saved {m_collection.variantCount} variants, {m_collection.totalGraphicsStateCount} graphics states to {m_path} (ok: {saved})");
        }
    }
}
