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

            if (!AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsPath + "/CovenantPipeline.asset") || !Resources.Load<VolumeProfile>("RiverLook"))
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
            pipeline.supportsHDR = true;
            // URP 17.3 exposes this setting as a getter only at runtime.
            var pipelineSettings = new SerializedObject(pipeline);
            var softShadows = pipelineSettings.FindProperty("m_SoftShadowsSupported");
            if (softShadows == null)
                throw new BuildFailedException("URP soft-shadow setting was not found.");
            softShadows.boolValue = true;
            pipelineSettings.ApplyModifiedPropertiesWithoutUndo();
            pipeline.mainLightShadowmapResolution = 2048;
            pipeline.shadowCascadeCount = 2;
            EditorUtility.SetDirty(pipeline);
            var globals = GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>();
            if (globals == null)
                globals = AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(SettingsPath + "/CovenantGlobalSettings.asset");
            if (globals == null)
            {
                // URP 17.3 keeps its concrete settings type internal. The public
                // Type-based factory populates and initializes its graphics settings.
                var globalSettingsType = typeof(UniversalRenderPipeline).Assembly.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings", true);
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
            EnsureMaterial("Ember", "Universal Render Pipeline/Lit");
            EnsureTerrain();
            EnsureLook();
            PlayerSettings.companyName = "Atxgreene";
            PlayerSettings.productName = "Shadow of the Watchers";
            PlayerSettings.bundleVersion = "0.2.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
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

            if (name == "Ember")
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(2.2f, .8f, .12f));
            }

            AssetDatabase.CreateAsset(material, path);
        }

        static void EnsureTerrain()
        {
            const string art = "Assets/ShadowOfTheWatchers/Art/Terrain/rocky_trail_02_";
            string[] paths =
            {
                art + "diff_2k.jpg",
                art + "nor_gl_1k.png",
                art + "ao_2k.jpg"
            };
            for (int i = 0; i < paths.Length; i++)
            {
                var importer = AssetImporter.GetAtPath(paths[i]) as TextureImporter;
                if (importer == null)
                    throw new BuildFailedException("Terrain texture missing: " + paths[i]);
                importer.textureType = i == 1 ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = i == 0;
                importer.maxTextureSize = i == 1 ? 1024 : 2048;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }

            EnsureMaterial("RiverGround", "Universal Render Pipeline/Lit");
            var ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/ShadowOfTheWatchers/Resources/Materials/RiverGround.mat");
            ground.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(paths[0]));
            ground.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(paths[1]));
            ground.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(paths[2]));
            ground.SetTextureScale("_BaseMap", new Vector2(64, 64)); // scanned 2 m surface over 128 m
            ground.SetFloat("_BumpScale", .7f);
            ground.SetFloat("_OcclusionStrength", .65f);
            ground.SetFloat("_Smoothness", .1f);
            ground.EnableKeyword("_NORMALMAP");
            ground.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(ground);
        }

        static void EnsureLook()
        {
            const string profilePath = "Assets/ShadowOfTheWatchers/Resources/RiverLook.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
                var tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);
                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.2f);
                bloom.intensity.Override(.22f);
                bloom.scatter.Override(.55f);
                var color = profile.Add<ColorAdjustments>(true);
                color.contrast.Override(10);
                color.saturation.Override(-8);
                var vignette = profile.Add<Vignette>(true);
                vignette.intensity.Override(.16f);
                vignette.smoothness.Override(.55f);
                foreach (var component in profile.components)
                    AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(profile);
            }

            // Referenced Resources assets preserve post-process and sky shaders
            // in standalone players; do not rely on Editor-only Shader.Find.
            EnsureMaterial("RiverSky", "Skybox/Procedural");
            var sky = Resources.Load<Material>("Materials/RiverSky");
            if (sky != null)
            {
                sky.SetColor("_SkyTint", new Color(.38f, .46f, .58f));
                sky.SetColor("_GroundColor", new Color(.18f, .16f, .13f));
                sky.SetFloat("_AtmosphereThickness", 1.15f);
                sky.SetFloat("_SunSize", .025f);
                sky.SetFloat("_Exposure", 1.1f);
                EditorUtility.SetDirty(sky);
            }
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
            File.Copy(Path.GetFullPath(Path.Combine(Application.dataPath, "../../THIRD-PARTY-NOTICES.md")), Path.Combine(Path.GetDirectoryName(output), "THIRD-PARTY-NOTICES.md"), true);
            Debug.Log("Built " + Path.GetFullPath(output) + " (" + report.summary.totalSize + " bytes).");
        }
    }
}
