using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Watchers.Core;

namespace Watchers.Unity
{
    public sealed partial class NativeGame
    {
        const int CaptureFrameRate = 15;
        const int CaptureFrames = 51 * CaptureFrameRate;
        bool captureActive;
        string captureDirectory, captureCaption;
        readonly List<string> captureErrors = new List<string>();
        readonly List<int> demoArmy = new List<int>();
        int demoBarracks, demoHero, initialSpearmen;
        bool demoTrainingQueued;
        readonly CaptureReport captureReport = new CaptureReport();
        void ConfigureCapture(string[] args)
        {
            int index = Array.IndexOf(args, "-watchersCapture");
            if (index < 0 || index + 1 >= args.Length)
                return;
            captureDirectory = Path.GetFullPath(args[index + 1]);
            Directory.CreateDirectory(Path.Combine(captureDirectory, "frames"));
            captureActive = true;
            captureCaption = "The River Foothold · gathering and construction";
            menu = false;
            intro = 0;
            Application.runInBackground = true;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            Application.logMessageReceived += CaptureLog;
            captureReport.unityVersion = Application.unityVersion;
            captureReport.platform = Application.platform.ToString();
            captureReport.gpu = SystemInfo.graphicsDeviceName;
            captureReport.graphicsApi = SystemInfo.graphicsDeviceType.ToString();
            captureReport.fps = CaptureFrameRate;
            captureReport.quality = RiverAtmosphere.Presets[visualQuality];
            captureReport.shadows = shadows;
            captureReport.scenario = "Scripted demonstration: standard economy and construction, then staged armies using normal combat rules. Fixed simulation steps for video export; not a performance benchmark.";
            StartCoroutine(CaptureGameplay());
        }

        void CaptureLog(string message, string stack, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && captureErrors.Count < 30)
                captureErrors.Add(message);
        }

        IEnumerator CaptureGameplay()
        {
            // This runs only in a real, rendered standalone player. It captures
            // the actual framebuffer, including the HUD, after each rendered frame.
            for (int frame = 0; frame < CaptureFrames; frame++)
            {
                yield return new WaitForEndOfFrame();
                bool failed = false;
                try
                {
                    if (frame == 0)
                        ArrangeEconomy();
                    if (frame < 24 * CaptureFrameRate && !demoTrainingQueued && Game.Get(demoBarracks)?.complete == true)
                    {
                        captureReport.constructionCompleted = true;
                        demoTrainingQueued = Game.Train(0, demoBarracks, "spearman");
                        if (!demoTrainingQueued)
                            throw new InvalidOperationException("Demo training failed: " + Game.LastError);
                    }

                    if (frame == 24 * CaptureFrameRate)
                        ArrangeCombat();
                    if (frame == 32 * CaptureFrameRate && Game.Get(demoHero) != null)
                        Game.Cast(0, demoHero);
                    if (frame == 44 * CaptureFrameRate)
                        VerifyDemoSave();
                    if (frame == 2 * CaptureFrameRate)
                        VerifyMaterials();
                    if (frame < 24 * CaptureFrameRate)
                        yaw = 35 + frame * .008f;
                    var texture = ScreenCapture.CaptureScreenshotAsTexture();
                    if (texture == null)
                        throw new InvalidOperationException("The player returned no screenshot.");
                    byte[] png;
                    try
                    {
                        captureReport.width = texture.width;
                        captureReport.height = texture.height;
                        png = texture.EncodeToPNG();
                    }
                    finally
                    {
                        Destroy(texture);
                    }

                    File.WriteAllBytes(Path.Combine(captureDirectory, "frames", frame.ToString("D5") + ".png"), png);
                    if (frame == 5 * CaptureFrameRate)
                        File.WriteAllBytes(Path.Combine(captureDirectory, "01-river-foothold.png"), png);
                    if (frame == 29 * CaptureFrameRate)
                        File.WriteAllBytes(Path.Combine(captureDirectory, "02-covenant-battle.png"), png);
                    if (frame == 47 * CaptureFrameRate)
                        File.WriteAllBytes(Path.Combine(captureDirectory, "03-restored-battle.png"), png);
                    captureReport.frames++;
                }
                catch (Exception e)
                {
                    captureErrors.Add(e.Message);
                    failed = true;
                }

                if (failed)
                    break;
            }

            Application.logMessageReceived -= CaptureLog;
            captureReport.errors = captureErrors.ToArray();
            // Hosted Windows desktops can clamp a window to 1024 pixels wide.
            // This affects the CI demo only; normal player windows are resizable.
            captureReport.passed = captureReport.frames == CaptureFrames && captureReport.width >= 1024 && captureReport.height >= 720 && captureReport.constructionCompleted && captureReport.trainingCompleted && captureReport.combatObserved && captureReport.saveRoundTrip && captureErrors.Count == 0;
            File.WriteAllText(Path.Combine(captureDirectory, "capture-report.json"), JsonUtility.ToJson(captureReport, true));
            Application.Quit(captureReport.passed ? 0 : 1);
        }

        void ArrangeEconomy()
        {
            initialSpearmen = Game.State.actors.Count(a => a.owner == 0 && a.key == "spearman");
            var workers = Game.State.actors.Where(a => a.owner == 0 && Game.Def(a).worker).ToArray();
            var barracks = Game.Build(0, workers[0].id, "barracks", new Point(35, 22));
            if (barracks == null)
                throw new InvalidOperationException("Demo construction failed: " + Game.LastError);
            demoBarracks = barracks.id;
            for (int i = 1; i < 3; i++)
                Game.Issue(0, workers[i].id, Order.Build, barracks.pos, barracks.id);
            for (int i = 3; i < workers.Length; i++)
            {
                var node = Game.State.nodes.Where(n => n.type == i - 3).OrderBy(n => Point.Distance(workers[i].pos, n.pos)).First();
                Game.Issue(0, workers[i].id, Order.Gather, node.pos, node.id);
            }

            selection.Clear();
            selection.Add(barracks.id);
            focus = new Vector3(27, 0, 28);
            distance = 48;
        }

        void ArrangeCombat()
        {
            captureReport.trainingCompleted = Game.State.actors.Count(a => a.owner == 0 && a.key == "spearman") > initialSpearmen;
            captureCaption = "Staged Covenant and Nephilim clash · live simulation";
            selection.Clear();
            for (int i = 0; i < 8; i++)
            {
                var ally = Game.Spawn(0, i < 5 ? "spearman" : "archer", new Point(48 + i % 4 * 2, 53 - i / 4 * 3));
                var enemy = Game.Spawn(1, i < 6 ? "raider" : "champion", new Point(61 + i % 4 * 2, 65 + i / 4 * 3));
                demoArmy.Add(ally.id);
                demoArmy.Add(enemy.id);
                selection.Add(ally.id);
                Game.Issue(0, ally.id, Order.AttackMove, new Point(59, 60));
                Game.Issue(1, enemy.id, Order.AttackMove, new Point(53, 56));
            }

            var hero = Game.Spawn(0, "hero_nimrod", new Point(53, 52));
            demoHero = hero.id;
            demoArmy.Add(hero.id);
            selection.Add(hero.id);
            Game.Issue(0, hero.id, Order.AttackMove, new Point(59, 60));
            Game.UpdateFog();
            focus = new Vector3(57, 0, 60);
            distance = 48;
            yaw = 28;
        }

        void VerifyDemoSave()
        {
            captureReport.combatObserved = demoArmy.Any(id => Game.Get(id) == null || Game.Get(id).hp < Game.MaxHp(Game.Get(id)));
            string json = JsonUtility.ToJson(Game.State, true);
            string path = Path.Combine(captureDirectory, "demo-save.json");
            File.WriteAllText(path, json);
            var restored = new Battle(data, JsonUtility.FromJson<Snapshot>(File.ReadAllText(path)));
            if (restored.State.actors.Count != Game.State.actors.Count || Math.Abs(restored.State.time - Game.State.time) > .01f)
                throw new InvalidOperationException("Demo save round trip lost state.");
            Begin(restored, false);
            focus = new Vector3(57, 0, 60);
            distance = 48;
            yaw = 28;
            foreach (int id in demoArmy)
                if (Game.Get(id)?.owner == 0)
                    selection.Add(id);
            captureReport.saveRoundTrip = true;
            captureCaption = "Battle restored from disk · simulation continues";
        }

        void VerifyMaterials()
        {
            foreach (var renderer in view.Root.GetComponentsInChildren<Renderer>())
                foreach (var material in renderer.sharedMaterials)
                    if (material == null || material.shader == null || !material.shader.isSupported || material.shader.name == "Hidden/InternalErrorShader")
                        throw new InvalidOperationException("Missing or unsupported shader in the rendered player.");
        }

        [Serializable]
        sealed class CaptureReport
        {
            public bool passed, constructionCompleted, trainingCompleted, combatObserved, saveRoundTrip;
            public int frames, fps, width, height;
            public string unityVersion, platform, gpu, graphicsApi, scenario, quality;
            public bool shadows;
            public string[] errors;
        }
    }
}
