using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Watchers.Tests
{
    public class RenderingAssetTests
    {
        [Test]
        public void PreparedLookRetainsItsSerializedEffects()
        {
            var profile = Resources.Load<VolumeProfile>("RiverLook");
            Assert.That(profile, Is.Not.Null, "Run Watchers > Prepare Project before tests.");
            Assert.That(profile.TryGet<Tonemapping>(out var tone), Is.True);
            Assert.That(tone.mode.value, Is.EqualTo(TonemappingMode.ACES));
            Assert.That(profile.TryGet<Bloom>(out var bloom), Is.True);
            Assert.That(bloom.intensity.value, Is.GreaterThan(0));
            Assert.That(profile.TryGet<ColorAdjustments>(out _), Is.True);
            Assert.That(profile.TryGet<Vignette>(out _), Is.True);
            var sky = Resources.Load<Material>("Materials/RiverSky");
            Assert.That(sky, Is.Not.Null);
            Assert.That(sky.shader.name, Is.EqualTo("Skybox/Procedural"));
            var ground = Resources.Load<Material>("Materials/RiverGround");
            Assert.That(ground, Is.Not.Null);
            Assert.That(ground.GetTexture("_BaseMap"), Is.Not.Null);
            Assert.That(ground.GetTexture("_BumpMap"), Is.Not.Null);
            Assert.That(ground.GetTexture("_OcclusionMap"), Is.Not.Null);
            Assert.That(ground.IsKeywordEnabled("_NORMALMAP"), Is.True);
        }

        [Test]
        public void PreparedPipelineSupportsTheRuntimeQualityPresets()
        {
            var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.supportsHDR, Is.True);
            Assert.That(asset.supportsMainLightShadows, Is.True);
            Assert.That(asset.supportsSoftShadows, Is.True);
            Assert.That(QualitySettings.activeColorSpace, Is.EqualTo(ColorSpace.Linear));
        }
    }
}
