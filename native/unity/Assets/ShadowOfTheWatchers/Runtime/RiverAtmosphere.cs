using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Watchers.Unity
{
    // Owns transient rendering state. Releasing a battlefield must not modify
    // the shared project pipeline or leave the Editor with a destroyed skybox.
    public sealed class RiverAtmosphere : IDisposable
    {
        public static readonly string[] Presets =
        {
            "Performance",
            "Balanced",
            "Cinematic"
        };
        readonly RenderPipelineAsset previousPipeline;
        readonly UniversalRenderPipelineAsset pipeline;
        readonly Camera camera;
        readonly Light sun;
        readonly Volume volume;
        readonly Material sky, previousSky;
        readonly AmbientMode previousAmbient;
        readonly Color previousSkyColor, previousEquatorColor, previousGroundColor, previousFogColor;
        readonly bool previousFog;
        readonly FogMode previousFogMode;
        readonly float previousFogDensity;
        readonly Light previousSun;
        public int Quality { get; private set; }
        public bool Shadows { get; private set; }

        public RiverAtmosphere(Transform root, Camera camera, Light sun)
        {
            this.camera = camera;
            this.sun = sun;
            previousPipeline = QualitySettings.renderPipeline;
            var source = (previousPipeline != null ? previousPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (source == null)
                throw new InvalidOperationException("URP pipeline missing. Run Watchers > Prepare Project.");
            pipeline = Object.Instantiate(source);
            pipeline.name = "River runtime quality";
            QualitySettings.renderPipeline = pipeline;
            previousSky = RenderSettings.skybox;
            previousSun = RenderSettings.sun;
            previousAmbient = RenderSettings.ambientMode;
            previousSkyColor = RenderSettings.ambientSkyColor;
            previousEquatorColor = RenderSettings.ambientEquatorColor;
            previousGroundColor = RenderSettings.ambientGroundColor;
            previousFog = RenderSettings.fog;
            previousFogMode = RenderSettings.fogMode;
            previousFogColor = RenderSettings.fogColor;
            previousFogDensity = RenderSettings.fogDensity;
            var skyAsset = Resources.Load<Material>("Materials/RiverSky");
            if (skyAsset != null)
            {
                sky = new Material(skyAsset);
                RenderSettings.skybox = sky;
                camera.clearFlags = CameraClearFlags.Skybox;
            }

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.33f, .42f, .55f);
            RenderSettings.ambientEquatorColor = new Color(.28f, .29f, .31f);
            RenderSettings.ambientGroundColor = new Color(.12f, .10f, .08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.29f, .33f, .38f);
            RenderSettings.fogDensity = .0048f;
            sun.color = new Color(1, .83f, .64f);
            sun.transform.rotation = Quaternion.Euler(33, -38, 0);
            sun.shadowBias = .035f;
            sun.shadowNormalBias = .28f;
            sun.shadowStrength = .88f;
            camera.allowHDR = true;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.volumeLayerMask = 1; // only the battlefield's default layer
            cameraData.antialiasing = AntialiasingMode.None; // MSAA avoids ghosting tiny units
            var volumeObject = new GameObject("River color grade");
            volumeObject.transform.SetParent(root, false);
            volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = Resources.Load<VolumeProfile>("RiverLook");
            if (volume.sharedProfile == null)
                Debug.LogError("RiverLook is missing. Run Watchers > Prepare Project.");
            SetQuality(1, true);
        }

        public void SetQuality(int quality, bool shadows)
        {
            Quality = Mathf.Clamp(quality, 0, 2);
            Shadows = shadows;
            pipeline.renderScale = Quality == 0 ? .8f : 1;
            pipeline.msaaSampleCount = Quality == 0 ? 1 : Quality == 1 ? 2 : 4;
            pipeline.shadowDistance = shadows ? (Quality == 0 ? 48 : Quality == 1 ? 90 : 120) : 0;
            pipeline.mainLightShadowmapResolution = Quality == 0 ? 1024 : Quality == 1 ? 2048 : 4096;
            pipeline.shadowCascadeCount = Quality == 0 ? 1 : Quality == 1 ? 2 : 4;
            pipeline.cascade2Split = .35f;
            pipeline.cascade4Split = new Vector3(.12f, .30f, .60f);
            pipeline.cascadeBorder = .15f;
            sun.shadows = !shadows ? LightShadows.None : Quality == 0 ? LightShadows.Hard : LightShadows.Soft;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = Quality > 0;
        }

        public void Dispose()
        {
            if (QualitySettings.renderPipeline == pipeline)
                QualitySettings.renderPipeline = previousPipeline;
            RenderSettings.skybox = previousSky;
            RenderSettings.sun = previousSun;
            RenderSettings.ambientMode = previousAmbient;
            RenderSettings.ambientSkyColor = previousSkyColor;
            RenderSettings.ambientEquatorColor = previousEquatorColor;
            RenderSettings.ambientGroundColor = previousGroundColor;
            RenderSettings.fog = previousFog;
            RenderSettings.fogMode = previousFogMode;
            RenderSettings.fogColor = previousFogColor;
            RenderSettings.fogDensity = previousFogDensity;
            Object.Destroy(sky);
            Object.Destroy(pipeline);
        }
    }
}
