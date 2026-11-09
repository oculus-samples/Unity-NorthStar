// Copyright (c) Meta Platforms, Inc. and affiliates.
using System;
using System.Collections.Generic;
using System.Linq;
using Meta.Utilities.Environment;
using Meta.XR.Samples;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NorthStar
{
    /// <summary>
    /// Puts a beat scene in the state its baked lighting was generated with, and restores it afterwards.
    /// Some scenes are baked with objects, lights or an environment profile that differ from the saved scene.
    /// See Documentation/LightBaking.md.
    /// </summary>
    [MetaCodeSample("NorthStar")]
    [InitializeOnLoad]
    public static class LightBakeSetup
    {
        private const string MENU_ROOT = "Tools/NorthStar/Lighting/";
        private const string STATE_KEY = "NorthStar.LightBakeSetup.State";
        private const int MAX_WAIT_FRAMES = 300;

        private class SceneBakeSetup
        {
            public string Name;
            public string ScenePath;
            // Environment profile applied while baking (null keeps the scene's profile)
            public string ProfilePath;
            // Hierarchy paths (from a root object) of objects to enable or disable while baking
            public string[] Enable = Array.Empty<string>();
            public string[] Disable = Array.Empty<string>();

            public string SetupMenu => $"{MENU_ROOT}Set Up {Name} for Baking";
            public string RevertMenu => $"{MENU_ROOT}Revert {Name} Baking Setup";
        }

        private static readonly SceneBakeSetup s_beat3And4 = new()
        {
            Name = "Beat 3 and 4",
            ScenePath = "Assets/NorthStar/Scenes/#GameplayBeats/Beat3and4.unity",
            // The storm cabin is enabled at runtime; it must be active for its lightmaps, light probes and reflection probe to be baked
            Enable = new[] { "Boat/Art_Cabin Beat4 Variant" },
        };

        private static readonly SceneBakeSetup s_beat7 = new()
        {
            Name = "Beat 7",
            ScenePath = "Assets/NorthStar/Scenes/#GameplayBeats/Beat7.unity",
            // The seabed shaders are Unlit Shader Graphs marked Baked Emissive: their output, which uses the
            // underwater fog and tint of the current profile, is baked as emission
            ProfilePath = "Assets/NorthStar/Data/Environment/Beat 7 Day 002 Below Water.asset",
            Disable = new[]
            {
                "Beat_7_Environment_Remaster/Beat_7_Environment_Lighting/Lighting/Directional Light",
                // Blends between two cubemaps at runtime (BlendedReflectionProbe); it has no baked texture
                "Environment/Global Default Reflection Probe",
            },
        };

        private static readonly SceneBakeSetup[] s_setups = { s_beat3And4, s_beat7 };

        [Serializable]
        private class ObjectState
        {
            public string Path;
            public bool WasActive;
        }

        [Serializable]
        private class AppliedState
        {
            public string ScenePath;
            public string OriginalProfilePath;
            public List<ObjectState> Objects = new();
        }

        static LightBakeSetup()
        {
            EditorSceneManager.sceneSaving += OnSceneSaving;
            Lightmapping.bakeCompleted += OnBakeCompleted;
        }

        [MenuItem(MENU_ROOT + "Set Up Beat 3 and 4 for Baking")]
        private static void SetUpBeat3And4() => SetUpScene(s_beat3And4);

        [MenuItem(MENU_ROOT + "Set Up Beat 3 and 4 for Baking", true)]
        private static bool ValidateSetUpBeat3And4() => CanSetUp(s_beat3And4);

        [MenuItem(MENU_ROOT + "Revert Beat 3 and 4 Baking Setup")]
        private static void RevertBeat3And4() => RevertScene(s_beat3And4);

        [MenuItem(MENU_ROOT + "Revert Beat 3 and 4 Baking Setup", true)]
        private static bool ValidateRevertBeat3And4() => CanRevert(s_beat3And4);

        [MenuItem(MENU_ROOT + "Set Up Beat 7 for Baking")]
        private static void SetUpBeat7() => SetUpScene(s_beat7);

        [MenuItem(MENU_ROOT + "Set Up Beat 7 for Baking", true)]
        private static bool ValidateSetUpBeat7() => CanSetUp(s_beat7);

        [MenuItem(MENU_ROOT + "Revert Beat 7 Baking Setup")]
        private static void RevertBeat7() => RevertScene(s_beat7);

        [MenuItem(MENU_ROOT + "Revert Beat 7 Baking Setup", true)]
        private static bool ValidateRevertBeat7() => CanRevert(s_beat7);

        private static bool CanSetUp(SceneBakeSetup setup)
        {
            var scene = SceneManager.GetActiveScene();
            return scene.path == setup.ScenePath && GetAppliedState(scene) == null;
        }

        private static bool CanRevert(SceneBakeSetup setup)
        {
            var scene = SceneManager.GetActiveScene();
            return scene.path == setup.ScenePath && GetAppliedState(scene) != null;
        }

        private static void SetUpScene(SceneBakeSetup setup)
        {
            var scene = SceneManager.GetActiveScene();
            var state = new AppliedState { ScenePath = scene.path };
            Undo.SetCurrentGroupName(setup.SetupMenu[MENU_ROOT.Length..]);

            foreach (var (path, active) in setup.Enable.Select(p => (p, true)).Concat(setup.Disable.Select(p => (p, false))))
            {
                var gameObject = FindInScene(scene, path);
                if (gameObject == null)
                {
                    Debug.LogError($"[LightBakeSetup] Object not found: {path}. The {setup.Name} baking setup was not applied.");
                    RestoreObjects(scene, state);
                    return;
                }
                state.Objects.Add(new ObjectState { Path = path, WasActive = gameObject.activeSelf });
                Undo.RecordObject(gameObject, "Set Up Scene for Baking");
                gameObject.SetActive(active);
            }

            EnvironmentProfile profile = null;
            if (setup.ProfilePath != null)
            {
                var environment = FindEnvironmentSystem(scene);
                profile = AssetDatabase.LoadAssetAtPath<EnvironmentProfile>(setup.ProfilePath);
                state.OriginalProfilePath = AssetDatabase.GetAssetPath(GetTargetProfile(environment));
                SetProfile(environment, profile);
            }

            SessionState.SetString(STATE_KEY, JsonUtility.ToJson(state));

            var readyMessage = $"{setup.Name} is ready to bake. Use {setup.RevertMenu} after baking.";
            if (profile != null)
            {
                WaitForProfileAndRender(FindEnvironmentSystem(scene), profile, readyMessage, true);
            }
            else
            {
                Debug.Log($"[LightBakeSetup] {readyMessage}");
            }
        }

        private static void RevertScene(SceneBakeSetup setup)
        {
            var scene = SceneManager.GetActiveScene();
            var state = GetAppliedState(scene);
            Undo.SetCurrentGroupName(setup.RevertMenu[MENU_ROOT.Length..]);

            RestoreObjects(scene, state);
            SessionState.EraseString(STATE_KEY);

            var restoredMessage = $"{setup.Name} restored to its saved state.";
            if (!string.IsNullOrEmpty(state.OriginalProfilePath))
            {
                var environment = FindEnvironmentSystem(scene);
                var profile = AssetDatabase.LoadAssetAtPath<EnvironmentProfile>(state.OriginalProfilePath);
                SetProfile(environment, profile);
                WaitForProfileAndRender(environment, profile, restoredMessage, false);
            }
            else
            {
                Debug.Log($"[LightBakeSetup] {restoredMessage}");
            }
        }

        private static void RestoreObjects(Scene scene, AppliedState state)
        {
            foreach (var objectState in state.Objects)
            {
                var gameObject = FindInScene(scene, objectState.Path);
                if (gameObject == null)
                {
                    Debug.LogError($"[LightBakeSetup] Object not found while restoring: {objectState.Path}");
                    continue;
                }
                Undo.RecordObject(gameObject, "Revert Baking Setup");
                gameObject.SetActive(objectState.WasActive);
            }
        }

        private static void SetProfile(EnvironmentSystem environment, EnvironmentProfile profile)
        {
            Undo.RecordObject(environment, "Set Environment Profile");
            environment.SetProfile(profile);
            // In edit mode the profile transition does not advance on its own, apply the profile immediately
            environment.SetOneOffTransitionTime(0f);
        }

        private static EnvironmentProfile GetTargetProfile(EnvironmentSystem environment)
        {
            return new SerializedObject(environment).FindProperty("m_targetProfile").objectReferenceValue as EnvironmentProfile;
        }

        // The environment system applies the profile on the next editor update, and only sets the underwater
        // shader globals (which the baked seabed emission depends on) when a camera renders
        private static void WaitForProfileAndRender(EnvironmentSystem environment, EnvironmentProfile profile, string readyMessage, bool forBaking)
        {
            var failedMessage = forBaking ? "Do not bake, revert and try again." : "Reopen the scene to reset it.";
            var frames = 0;
            void Update()
            {
                if (environment == null || ++frames > MAX_WAIT_FRAMES)
                {
                    EditorApplication.update -= Update;
                    Debug.LogError($"[LightBakeSetup] The {profile.name} environment profile was not applied. {failedMessage}");
                    return;
                }
                if (environment.CurrentProfile != profile)
                {
                    // The one-off transition time can be reset before the transition starts, set it until the profile is applied
                    environment.SetOneOffTransitionTime(0f);
                    EditorApplication.QueuePlayerLoopUpdate();
                    return;
                }

                EditorApplication.update -= Update;
                RenderOnce(environment.transform.position);
                SceneView.RepaintAll();

                var expected = (Vector4)profile.FogSettings.UnderwaterFogColor.linear;
                var actual = Shader.GetGlobalVector("_UnderwaterFogColor");
                if (Vector4.Distance(expected, actual) > 0.001f)
                {
                    Debug.LogError($"[LightBakeSetup] The underwater shader globals do not match the {profile.name} environment profile. {failedMessage}");
                    return;
                }
                Debug.Log($"[LightBakeSetup] {readyMessage} (environment profile: {profile.name})");
            }
            EditorApplication.update += Update;
            EditorApplication.QueuePlayerLoopUpdate();
        }

        private static void RenderOnce(Vector3 position)
        {
            var cameraObject = new GameObject("LightBakeSetupCamera") { hideFlags = HideFlags.HideAndDontSave };
            var renderTexture = new RenderTexture(16, 16, 16);
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = position;
                camera.targetTexture = renderTexture;
                camera.Render();
                camera.targetTexture = null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(renderTexture);
            }
        }

        private static EnvironmentSystem FindEnvironmentSystem(Scene scene)
        {
            return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EnvironmentSystem>()).First();
        }

        private static GameObject FindInScene(Scene scene, string path)
        {
            var separator = path.IndexOf('/');
            var rootName = separator < 0 ? path : path[..separator];
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName);
            if (root == null || separator < 0)
                return root;
            var child = root.transform.Find(path[(separator + 1)..]);
            return child != null ? child.gameObject : null;
        }

        private static AppliedState GetAppliedState(Scene scene)
        {
            var json = SessionState.GetString(STATE_KEY, "");
            if (string.IsNullOrEmpty(json))
                return null;
            var state = JsonUtility.FromJson<AppliedState>(json);
            return state.ScenePath == scene.path ? state : null;
        }

        private static SceneBakeSetup GetSetup(Scene scene) => s_setups.FirstOrDefault(s => s.ScenePath == scene.path);

        private static void OnSceneSaving(Scene scene, string path)
        {
            if (GetAppliedState(scene) != null)
            {
                Debug.LogWarning($"[LightBakeSetup] {scene.name} is being saved with the baking setup applied. Use {GetSetup(scene)?.RevertMenu} and save again.");
            }
        }

        private static void OnBakeCompleted()
        {
            var scene = SceneManager.GetActiveScene();
            if (GetAppliedState(scene) != null)
            {
                Debug.Log($"[LightBakeSetup] Bake completed. Use {GetSetup(scene)?.RevertMenu} to restore {scene.name}.");
            }
        }
    }
}
