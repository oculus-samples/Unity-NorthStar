// Copyright (c) Meta Platforms, Inc. and affiliates.

using System.Collections;
using System.Collections.Generic;
using Meta.Utilities;
using Meta.XR.Samples;
using UnityEngine;

namespace NorthStar
{
    /// <summary>
    /// Prewarms the game during the loading screen: creates every pipeline state (PSO) recorded on device in the current
    /// quality preset's GraphicsStateCollections, so shaders and pipelines aren't compiled during gameplay (hitches)
    /// </summary>
    [MetaCodeSample("NorthStar")]
    public class PrewarmGame : MonoBehaviour
    {
        // Pipeline states created per warm-up step; small enough for a smooth loading bar, large enough to use the worker threads
        private const int GRAPHICS_STATES_PER_STEP = 64;

        [SerializeField] private QualityData m_qualityData;

        [SerializeField, AutoSet(typeof(GameFlowController))] private GameFlowController m_gameFlow;

        [SerializeField] private UnityEngine.UI.Image m_loadingBarFill;

        private float LoadingProgress
        {
            set => m_loadingBarFill.fillAmount = value;
        }

        private void Start()
        {
            _ = StartCoroutine(PrewarmEverything());
        }

        private IEnumerator<float> Loader_Everything()
        {
            // 95% on creating the recorded pipeline states
            for (var it = WarmUpGraphicsStates(); it.MoveNext();)
            {
                yield return Mathf.Lerp(0f, 0.95f, it.Current);
            }

            _ = CollisionMaterialPairs.Instance;

            yield return 1f;
        }

        private IEnumerator<float> WarmUpGraphicsStates()
        {
            var collections = m_qualityData.CurrentPreset?.GraphicsStates;
            if (collections == null || collections.Length == 0)
            {
                Debug.LogWarning("PrewarmGame: no graphics state collection for this headset, shaders will compile during gameplay");
                yield break;
            }

            // Recordings only apply to the graphics API and platform they were made on (e.g. not in the Editor)
            bool Usable(UnityEngine.Experimental.Rendering.GraphicsStateCollection states) =>
                states != null && states.graphicsDeviceType == SystemInfo.graphicsDeviceType && states.runtimePlatform == Application.platform;

            var total = 0;
            foreach (var states in collections)
            {
                if (Usable(states)) total += states.totalGraphicsStateCount;
            }

            var start = Time.realtimeSinceStartup;
            var done = 0;
            foreach (var states in collections)
            {
                if (!Usable(states)) continue;
                while (!states.isWarmedUp)
                {
                    var completedBefore = states.completedWarmupCount;
                    var job = states.WarmUpProgressively(GRAPHICS_STATES_PER_STEP, default);
                    while (!job.IsCompleted)
                    {
                        yield return Progress(done + states.completedWarmupCount, total);
                    }
                    job.Complete();
                    yield return Progress(done + states.completedWarmupCount, total);

                    // Entries the device can't create don't count as completed, stop instead of waiting forever
                    if (states.completedWarmupCount == completedBefore) break;
                }
                done += states.totalGraphicsStateCount;
                Debug.Log($"PrewarmGame: warmed up {states.name}: {states.completedWarmupCount}/{states.totalGraphicsStateCount} graphics states ({states.variantCount} variants)");
            }
            Debug.Log($"PrewarmGame: warmed up {total} graphics states from {collections.Length} collections in {(Time.realtimeSinceStartup - start) * 1000f:F0} ms");
        }

        private static float Progress(int completed, int total)
        {
            return total > 0 ? (float)completed / total : 1f;
        }

        private IEnumerator PrewarmEverything()
        {
            for (var it = Loader_Everything(); it.MoveNext();)
            {
                LoadingProgress = it.Current;
                yield return null;
            }
            m_gameFlow.enabled = true;
        }
    }
}
