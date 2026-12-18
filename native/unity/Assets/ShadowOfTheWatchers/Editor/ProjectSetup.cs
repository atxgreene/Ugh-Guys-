using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Watchers.Editor
{
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/ShadowOfTheWatchers/Scenes/Battlefield.unity";
        const string SettingsPath = "Assets/ShadowOfTheWatchers/Settings";
        static ProjectSetup()
        {
            EditorApplication.delayCall += FirstImport;
        }

        static void FirstImport()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += FirstImport;
                return;
            }

            if (!AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsPath + "/CovenantPipeline.asset"))
                Prepare();
        }

        [MenuItem("Watchers/Prepare Project")]
        public static void Prepare()
        {
            Directory.CreateDirectory(SettingsPath);
            Directory.CreateDirectory("Assets/ShadowOfTheWatchers/Resources/Materials");
            AssetDatabase.Refresh();
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(SettingsPath + "/CovenantRenderer.asset");
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, SettingsPath + "/CovenantRenderer.asset");
            }

            ResourceReloader.ReloadAllNullIn(renderer, "Packages/com.unity.render-pipelines.universal");
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsPath + "/CovenantPipeline.asset");
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                pipeline.name = "Covenant Pipeline";
                pipeline.msaaSampleCount = 2;
                pipeline.shadowDistance = 90;
                AssetDatabase.CreateAsset(pipeline, SettingsPath + "/CovenantPipeline.asset");
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var globals = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            if (globals == null)
                globals = AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(SettingsPath + "/CovenantGlobalSettings.asset");
            if (globals == null)
            {
                // URP 17.3 keeps its concrete settings type internal. The public
                // Type-based factory populates and initializes its graphics settings.
                var globalSettingsType = typeof(UniversalRenderPipeline).Assembly.GetType(
                    "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings", true);
                globals = RenderPipelineGlobalSettingsUtils.Create(globalSettingsType, SettingsPath + "/CovenantGlobalSettings.asset");
            }
            if (globals == null)
                throw new BuildFailedException("Could not prepare URP global settings.");
            EditorGraphicsSettings.SetRenderPipelineGlobalSettingsAsset<UniversalRenderPipeline>(globals);
            EditorUtility.SetDirty(renderer);
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;
            QualitySettings.vSyncCount = 1;
            // Resource material references keep both dynamically selected shaders in players.
            EnsureMaterial("Lit", "Universal Render Pipeline/Lit");
            EnsureMaterial("Unlit", "Universal Render Pipeline/Unlit");
            EnsureMaterial("Fog", "Universal Render Pipeline/Unlit");
            PlayerSettings.companyName = "Atxgreene";
            PlayerSettings.productName = "Shadow of the Watchers";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset"));
            var input = playerSettings.FindProperty("activeInputHandler");
            if (input != null)
            {
                input.intValue = 0;
                playerSettings.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSettings.serializationMode = SerializationMode.ForceText;
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var root = new GameObject("Shadow of the Watchers");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                root.AddComponent<Watchers.Unity.NativeGame>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorSceneManager.CloseScene(scene, true);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
            Debug.Log("Shadow of the Watchers is prepared. Open Battlefield and press Play.");
        }

        static void EnsureMaterial(string name, string shaderName)
        {
            string path = "Assets/ShadowOfTheWatchers/Resources/Materials/" + name + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
                return;
            var shader = Shader.Find(shaderName);
            if (shader == null)
                throw new BuildFailedException("Shader unavailable: " + shaderName);
            var material = new Material(shader)
            {
                name = "Native " + name
            };
            if (name == "Fog")
            {
                material.SetFloat("_Surface", 1);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = 3000;
            }

            AssetDatabase.CreateAsset(material, path);
        }

        [MenuItem("Watchers/Open Battlefield")]
        public static void OpenBattlefield()
        {
            Prepare();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Watchers/Build Windows x64")]
        public static void BuildWindows()
        {
            Prepare();
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/ShadowOfTheWatchers.exe");
        }

        [MenuItem("Watchers/Build Linux x64")]
        public static void BuildLinux()
        {
            Prepare();
            Build(BuildTarget.StandaloneLinux64, "Builds/Linux/ShadowOfTheWatchers.x86_64");
        }

        static void Build(BuildTarget target, string output)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                throw new BuildFailedException("Install the " + target + " build support module through Unity Hub.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = output, target = target, options = BuildOptions.None });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Player build failed: " + report.summary.totalErrors + " errors.");
            Debug.Log("Built " + Path.GetFullPath(output) + " (" + report.summary.totalSize + " bytes).");
        }
    }
}
