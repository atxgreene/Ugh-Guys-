using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Watchers.Core;

namespace Watchers.Unity
{
    public sealed partial class NativeGame : MonoBehaviour
    {
        public Battle Game { get; private set; }

        Catalog data;
        BattleView view;
        readonly HashSet<int> selection = new HashSet<int>();
        readonly Dictionary<int, int[]> groups = new Dictionary<int, int[]>();
        Vector3 focus = new Vector3(24, 0, 26);
        float yaw = 35, distance = 42, accumulator, intro, toastTime, brightness = 1.8f;
        bool menu = true, paused, settings, help, journal, dragging, attackMove, reducedMotion;
        bool shadows = true;
        int visualQuality = 1;
        Vector2 journalScroll;
        Vector2 dragStart;
        string placing, toast = "", fatal = "";
        GameObject ghost;
        Material ghostMaterial;
        GUIStyle title, label, small, button, panel;
        Texture2D white;
        readonly System.Diagnostics.Stopwatch simWatch = new System.Diagnostics.Stopwatch();
        float benchmarkTime;
        int benchmarkCount;
        string benchmarkDirectory;
        readonly List<float> frameTimes = new List<float>(), simTimes = new List<float>();
        string SavePath
        {
            get
            {
                return Path.Combine(Application.persistentDataPath, "river-foothold-v1.json");
            }
        }

        Rect MinimapRect
        {
            get
            {
                return new Rect(16, Screen.height - 184, 168, 168);
            }
        }

        void Awake()
        {
            try
            {
                Application.targetFrameRate = 60;
                var asset = Resources.Load<TextAsset>("BattleData");
                if (asset == null)
                    throw new InvalidOperationException("BattleData.json is missing.");
                data = JsonUtility.FromJson<Catalog>(asset.text);
                brightness = PlayerPrefs.GetFloat("brightness", 1.8f);
                AudioListener.volume = PlayerPrefs.GetFloat("volume", .6f);
                reducedMotion = PlayerPrefs.GetInt("reducedMotion", 0) == 1;
                visualQuality = Mathf.Clamp(PlayerPrefs.GetInt("visualQuality", 1), 0, 2);
                shadows = PlayerPrefs.GetInt("shadows", 1) == 1;
                ghostMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                white = Texture2D.whiteTexture;
                Begin(new Battle(data), false);
                menu = true;
                string[] args = Environment.GetCommandLineArgs();
                int shadowsArg = Array.IndexOf(args, "-watchersShadows");
                if (shadowsArg >= 0 && shadowsArg + 1 < args.Length)
                {
                    shadows = args[shadowsArg + 1] != "0";
                    view.Atmosphere.SetQuality(visualQuality, shadows);
                }

                int qualityArg = Array.IndexOf(args, "-watchersQuality");
                if (qualityArg >= 0 && qualityArg + 1 < args.Length && int.TryParse(args[qualityArg + 1], out int requestedQuality))
                {
                    visualQuality = Mathf.Clamp(requestedQuality, 0, 2);
                    view.Atmosphere.SetQuality(visualQuality, shadows);
                }

                int outputArg = Array.IndexOf(args, "-watchersOutput");
                if (outputArg >= 0 && outputArg + 1 < args.Length)
                    benchmarkDirectory = Path.GetFullPath(args[outputArg + 1]);
                int index = Array.IndexOf(args, "-watchersBenchmark");
                if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out benchmarkCount))
                    StartBenchmark(Mathf.Clamp(benchmarkCount, 1, 500));
                else
                    ConfigureCapture(args);
            }
            catch (Exception e)
            {
                fatal = e.Message;
                Debug.LogException(e);
                enabled = true;
            }
        }

        void Begin(Battle battle, bool opening)
        {
            ClearGhost();
            if (view != null)
                view.Dispose();
            Game = battle;
            view = new BattleView(Game, transform);
            selection.Clear();
            groups.Clear();
            accumulator = 0;
            intro = opening ? 6 : 0;
            paused = false;
            menu = false;
            attackMove = false;
            settings = false;
            help = journal = dragging = false;
            focus = BattleView.Position(Game.Home(0) != null ? Game.Home(0).pos : new Point(22, 24));
            distance = 42;
            yaw = 35;
            view.SetBrightness(brightness);
            view.Atmosphere.SetQuality(visualQuality, shadows);
            CameraPose(0);
        }

        void Update()
        {
            if (fatal != "" || Game == null)
                return;
            float frameDelta = captureActive ? 1f / CaptureFrameRate : Time.unscaledDeltaTime;
            float dt = Mathf.Min(frameDelta, .1f);
            toastTime -= dt;
            if (!menu && !captureActive)
                ReadInput(dt);
            if (!menu && !paused && intro > 0)
            {
                intro = Mathf.Max(0, intro - frameDelta);
                if (Input.anyKeyDown)
                    intro = 0;
            }

            simWatch.Restart();
            if (!menu && !paused && !settings && !help && !journal && intro <= 0 && !Game.Over)
            {
                accumulator = Mathf.Min(accumulator + frameDelta, .25f);
                int steps = 0;
                while (accumulator >= Battle.Tick && steps++ < 5)
                {
                    Game.Step();
                    accumulator -= Battle.Tick;
                }
            }

            simWatch.Stop();
            selection.RemoveWhere(id => Game.Get(id) == null);
            view.Sync(dt, selection);
            CameraPose(dt);
            if (benchmarkCount > 0 && !Game.Over)
            {
                benchmarkTime += Time.unscaledDeltaTime;
                if (benchmarkTime > 5)
                {
                    frameTimes.Add(Time.unscaledDeltaTime * 1000);
                    simTimes.Add((float)simWatch.Elapsed.TotalMilliseconds);
                }

                if (benchmarkTime >= 35)
                    FinishBenchmark();
            }
        }

        void ReadInput(float dt)
        {
            if (intro > 0)
                return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (placing != null)
                    ClearGhost();
                else if (settings)
                    settings = false;
                else if (help)
                    help = false;
                else if (journal)
                    journal = false;
                else
                    paused = !paused;
            }

            if (Input.GetKeyDown(KeyCode.J) && !settings && !help && !paused)
                journal = !journal;
            if (Input.GetKeyDown(KeyCode.F5))
                Save();
            if (Input.GetKeyDown(KeyCode.F9))
                Load();
            if (paused || settings || help || journal || Game.Over)
                return;
            Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right, forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            float z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            focus += (right * x + forward * z) * dt * distance * .7f;
            focus.x = Mathf.Clamp(focus.x, 3, 125);
            focus.z = Mathf.Clamp(focus.z, 3, 125);
            if (Input.GetKey(KeyCode.Z))
                yaw -= dt * 65;
            if (Input.GetKey(KeyCode.C))
                yaw += dt * 65;
            if (!OverUi(Input.mousePosition))
                distance = Mathf.Clamp(distance - Input.mouseScrollDelta.y * 3, 18, 90);
            if (Input.GetKeyDown(KeyCode.H) && Game.Home(0) != null)
                focus = BattleView.Position(Game.Home(0).pos);
            if (Input.GetKeyDown(KeyCode.F))
                attackMove = true;
            if (Input.GetKeyDown(KeyCode.X))
                foreach (int id in selection)
                    Game.Issue(0, id, Order.Hold, Game.Get(id).pos);
            if (Input.GetKeyDown(KeyCode.Q))
                foreach (int id in selection)
                    Game.Cast(0, id);
            if (Input.GetKeyDown(KeyCode.G))
                Game.Rite(0);
            for (int k = 1; k <= 5; k++)
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + k)))
                {
                    if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                        groups[k] = selection.ToArray();
                    else if (groups.ContainsKey(k))
                    {
                        selection.Clear();
                        foreach (int id in groups[k])
                            if (Game.Get(id) != null)
                                selection.Add(id);
                    }
                }

            if (placing != null)
                UpdateGhost();
            if (Input.GetMouseButtonDown(0) && !OverUi(Input.mousePosition))
            {
                dragStart = Input.mousePosition;
                dragging = true;
            }

            if (Input.GetMouseButtonUp(0) && dragging)
            {
                dragging = false;
                if (OverUi(Input.mousePosition))
                    return;
                Point ground;
                if (!Ground(out ground))
                    return;
                if (placing != null)
                {
                    var worker = SelectedWorker();
                    if (worker == null)
                    {
                        Say("Select a laborer first.");
                        ClearGhost();
                        return;
                    }

                    var built = Game.Build(0, worker.id, placing, ground);
                    if (built != null)
                    {
                        foreach (int id in selection)
                            if (id != worker.id && Game.Def(Game.Get(id)).worker)
                                Game.Issue(0, id, Order.Build, built.pos, built.id);
                        ClearGhost();
                    }
                    else
                        Say(Game.LastError);
                    return;
                }

                if (attackMove)
                {
                    OrderMove(ground, true);
                    attackMove = false;
                    return;
                }

                bool additive = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                if (!additive)
                    selection.Clear();
                if (Vector2.Distance(dragStart, Input.mousePosition) > 8)
                {
                    Rect rect = ScreenRect(dragStart, Input.mousePosition);
                    foreach (var a in Game.State.actors)
                        if (a.Alive && a.owner == 0 && !Game.Def(a).building)
                        {
                            Vector3 screen = view.Camera.WorldToScreenPoint(BattleView.Position(a.pos));
                            if (screen.z > 0 && rect.Contains(new Vector2(screen.x, Screen.height - screen.y)))
                                selection.Add(a.id);
                        }
                }
                else
                {
                    var hit = HitMarker();
                    if (hit != null && !hit.resource)
                    {
                        var a = Game.Get(hit.id);
                        if (a != null && (a.owner == 0 || Game.VisibleAt(a.pos)))
                        {
                            if (additive && selection.Contains(a.id))
                                selection.Remove(a.id);
                            else
                                selection.Add(a.id);
                        }
                    }
                }
            }

            if (Input.GetMouseButtonDown(1) && !OverUi(Input.mousePosition))
            {
                if (placing != null)
                {
                    ClearGhost();
                    return;
                }

                attackMove = false;
                Point ground;
                if (!Ground(out ground))
                    return;
                var marker = HitMarker();
                foreach (int id in selection)
                {
                    var a = Game.Get(id);
                    if (a == null || a.owner != 0)
                        continue;
                    var target = marker != null && !marker.resource ? Game.Get(marker.id) : null;
                    if (marker != null && marker.resource && Game.Def(a).worker)
                        Game.Issue(0, id, Order.Gather, ground, marker.id);
                    else if (target != null && target.owner != 0)
                        Game.Issue(0, id, Order.Attack, target.pos, target.id);
                    else if (target != null && !target.complete && Game.Def(a).worker)
                        Game.Issue(0, id, Order.Build, target.pos, target.id);
                    else
                    {
                        OrderMove(ground, false);
                        break;
                    }
                }
            }
        }

        bool OverUi(Vector3 mouse)
        {
            var gui = new Vector2(mouse.x, Screen.height - mouse.y);
            return mouse.y < 200 || mouse.y > Screen.height - 52 || (StoryVisible && (ObjectiveRect.Contains(gui) || (RiverStory.Find(Game.State.chronicle.current) != null && DialogueRect.Contains(gui))));
        }

        bool Ground(out Point point)
        {
            Ray ray = view.Camera.ScreenPointToRay(Input.mousePosition);
            float enter;
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out enter))
            {
                Vector3 p = ray.GetPoint(enter);
                point = new Point(Mathf.Clamp(p.x, 2, 126), Mathf.Clamp(p.z, 2, 126));
                return true;
            }

            point = default(Point);
            return false;
        }

        EntityMarker HitMarker()
        {
            RaycastHit hit;
            return Physics.Raycast(view.Camera.ScreenPointToRay(Input.mousePosition), out hit, 500) ? hit.collider.GetComponentInParent<EntityMarker>() : null;
        }

        void OrderMove(Point target, bool attack)
        {
            var ids = selection.Where(id => Game.Get(id) != null && Game.Get(id).owner == 0).ToArray();
            int side = Mathf.CeilToInt(Mathf.Sqrt(ids.Length));
            for (int i = 0; i < ids.Length; i++)
            {
                Point p = target + new Point((i % side - (side - 1) * .5f) * 1.8f, (i / side - (side - 1) * .5f) * 1.8f);
                Game.Issue(0, ids[i], attack ? Order.AttackMove : Order.Move, p);
            }
        }

        Actor SelectedWorker()
        {
            return selection.Select(id => Game.Get(id)).FirstOrDefault(a => a != null && a.owner == 0 && Game.Def(a).worker);
        }

        void CameraPose(float dt)
        {
            float shotYaw = yaw, shotDistance = distance;
            if (intro > 0 && !reducedMotion)
            {
                float t = 1 - intro / 6;
                shotYaw = 15 + t * 30;
                shotDistance = 26 + t * 16;
            }

            Vector3 target = focus + Quaternion.Euler(55, shotYaw, 0) * new Vector3(0, 0, -shotDistance);
            view.Camera.transform.position = dt == 0 || intro > 0 ? target : Vector3.Lerp(view.Camera.transform.position, target, 1 - Mathf.Exp(-dt * 10));
            view.Camera.transform.LookAt(focus);
        }

        void Place(string key)
        {
            if (SelectedWorker() == null)
            {
                Say("Select a laborer to construct buildings.");
                return;
            }

            ClearGhost();
            placing = key;
            ghost = view.Models.Actor(data.Get(key), view.Root);
            foreach (var r in ghost.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = ghostMaterial;
        }

        void UpdateGhost()
        {
            Point p, snapped;
            if (ghost == null || !Ground(out p))
                return;
            bool valid = Game.CanPlace(0, placing, p, out snapped);
            ghost.transform.position = BattleView.Position(snapped);
            ghostMaterial.color = valid ? new Color(.25f, .8f, .45f) : new Color(.8f, .18f, .1f);
        }

        void ClearGhost()
        {
            if (ghost != null)
                Destroy(ghost);
            ghost = null;
            placing = null;
        }

        void Say(string message)
        {
            toast = message ?? "That order cannot be completed.";
            toastTime = 5;
        }

        void Save()
        {
            if (Game == null || intro > 0 || Game.Over)
            {
                Say("Save during an active match.");
                return;
            }

            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                string temp = SavePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(Game.State, true));
                if (File.Exists(SavePath))
                    File.Replace(temp, SavePath, SavePath + ".bak");
                else
                    File.Move(temp, SavePath);
                Say("Battle saved.");
            }
            catch (Exception e)
            {
                Say("Save failed: " + e.Message);
                Debug.LogException(e);
            }
        }

        void Load()
        {
            try
            {
                var snapshot = JsonUtility.FromJson<Snapshot>(File.ReadAllText(SavePath));
                var restored = new Battle(data, snapshot);
                Begin(restored, false);
                Say("Battle restored.");
            }
            catch (Exception e)
            {
                Say("Could not load save: " + e.Message);
                Debug.LogException(e);
            }
        }

        void Styles()
        {
            if (title != null)
                return;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            title = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 32,
                wordWrap = true
            };
            title.normal.textColor = new Color(.94f, .84f, .6f);
            label = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 15,
                wordWrap = true
            };
            label.normal.textColor = new Color(.9f, .88f, .8f);
            small = new GUIStyle(label)
            {
                fontSize = 12
            };
            button = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 13,
                wordWrap = true,
                padding = new RectOffset(7, 7, 5, 5)
            };
            panel = new GUIStyle(GUI.skin.box);
            panel.normal.background = white;
        }

        void Box(Rect r, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, white);
            GUI.color = old;
        }

        bool Button(Rect r, string text, bool enabled = true)
        {
            bool old = GUI.enabled;
            GUI.enabled = enabled;
            bool result = GUI.Button(r, text, button);
            GUI.enabled = old;
            return result;
        }

        void OnGUI()
        {
            if (white == null)
                white = Texture2D.whiteTexture;
            Styles();
            if (fatal != "")
            {
                Box(new Rect(0, 0, Screen.width, Screen.height), new Color(.04f, .04f, .05f));
                GUI.Label(new Rect(40, 40, Screen.width - 80, 180), "Could not initialize Shadow of the Watchers\n" + fatal, title);
                return;
            }

            if (Game == null)
                return;
            if (menu)
            {
                Menu();
                DrawToast();
                return;
            }

            if (intro > 0)
            {
                Box(new Rect(0, Screen.height - 190, Screen.width, 190), new Color(.02f, .025f, .035f, .92f));
                GUI.Label(new Rect(50, Screen.height - 165, 700, 50), "THE RIVER FOOTHOLD", title);
                GUI.Label(new Rect(52, Screen.height - 106, 700, 50), "The river has begun returning the dead. Parker asks the Covenant to hold the crossing until morning. Beyond the cedars, something has learned your name.", label);
                if (Button(new Rect(Screen.width - 200, 32, 170, 40), "Begin battle"))
                    intro = 0;
                return;
            }

            Topbar();
            BottomPanel();
            HealthBars();
            DrawStory();
            if (dragging && placing == null)
            {
                Rect rect = ScreenRect(dragStart, Input.mousePosition);
                Box(rect, new Color(.9f, .75f, .25f, .15f));
            }

            if (placing != null || attackMove)
                GUI.Label(new Rect(220, 60, 600, 40), placing != null ? "Place " + data.Get(placing).name + " · left-click to confirm · right-click to cancel" : "Attack-move · click destination", label);
            if (Game.Over)
                Overlay(Game.State.winner == 0 ? "THE COVENANT ENDURES" : "THE HEARTH OUTLASTS YOU", true);
            else if (settings)
                SettingsPanel();
            else if (paused)
                Overlay("BATTLE PAUSED", false);
            else if (help)
                HelpPanel();
            else if (journal)
                JournalPanel();
            DrawToast();
            if (captureActive)
                GUI.Label(new Rect(18, 56, Screen.width - 36, 24), "SCRIPTED GAMEPLAY DEMO  ·  " + captureCaption, small);
        }

        void Menu()
        {
            float x = Screen.width * .5f - 260, y = Screen.height * .5f - 200;
            Box(new Rect(x - 30, y - 24, 580, 420), new Color(.025f, .03f, .045f, .94f));
            GUI.Label(new Rect(x, y, 520, 95), "SHADOW OF\nTHE WATCHERS", title);
            GUI.Label(new Rect(x, y + 106, 520, 56), "The River Foothold\nCovenant Cities · native development build", label);
            if (Button(new Rect(x, y + 180, 250, 46), "Begin Covenant battle"))
                Begin(new Battle(data), true);
            if (Button(new Rect(x + 270, y + 180, 250, 46), "Continue saved battle", File.Exists(SavePath)))
                Load();
            if (Button(new Rect(x, y + 242, 250, 42), "Settings"))
                settings = !settings;
            if (Button(new Rect(x + 270, y + 242, 250, 42), "Quit"))
                Application.Quit();
            GUI.Label(new Rect(x, y + 310, 520, 60), "Bronze, grain, and the favor of heaven.\nOne battlefield. One enemy. A city worth defending.", small);
            if (settings)
                SettingsPanel();
        }

        void Topbar()
        {
            Box(new Rect(0, 0, Screen.width, 50), new Color(.035f, .045f, .055f, .96f));
            var p = Game.State.players[0];
            string resources = $"GRAIN  {p.resources.grain:0}    TIMBER  {p.resources.timber:0}    BRONZE  {p.resources.bronze:0}    FAVOR  {p.resources.favor:0}    SUPPLY  {Game.Supply(0)}/{Game.Capacity(0)}";
            GUI.Label(new Rect(18, 15, Mathf.Max(400, Screen.width - 390), 30), resources, small);
            GUI.Label(new Rect(Screen.width - 350, 15, 70, 24), $"{(int)Game.State.time / 60:00}:{(int)Game.State.time % 60:00}", small);
            if (Button(new Rect(Screen.width - 275, 10, 76, 30), "Help"))
                help = !help;
            if (Button(new Rect(Screen.width - 190, 10, 85, 30), "Settings"))
            {
                settings = !settings;
                paused = settings;
            }

            if (Button(new Rect(Screen.width - 96, 10, 80, 30), paused ? "Resume" : "Pause"))
                paused = !paused;
        }

        void BottomPanel()
        {
            Box(new Rect(0, Screen.height - 200, Screen.width, 200), new Color(.035f, .043f, .05f, .97f));
            GUI.DrawTexture(MinimapRect, view.Minimap);
            if (Event.current.type == EventType.MouseDown && MinimapRect.Contains(Event.current.mousePosition))
            {
                var m = Event.current.mousePosition;
                Point p = new Point((m.x - MinimapRect.x) / MinimapRect.width * 128, (1 - (m.y - MinimapRect.y) / MinimapRect.height) * 128);
                if (Event.current.button == 1)
                {
                    if (!paused && !settings && !help && !Game.Over)
                        OrderMove(p, false);
                }
                else
                    focus = BattleView.Position(p);
                Event.current.Use();
            }

            float x = 204, y = Screen.height - 184;
            Actor a = selection.Count == 1 ? Game.Get(selection.First()) : null;
            GUI.Label(new Rect(x, y, 300, 32), a != null ? Game.Def(a).name : selection.Count > 0 ? selection.Count + " selected" : "The Covenant Cities", label);
            GUI.Label(new Rect(x, y + 36, 300, 64), a != null ? $"HP {a.hp:0} / {Game.MaxHp(a):0}\n" + (a.complete ? Game.Def(a).hero ? $"Level {a.level} · XP {a.xp} · {a.pathChoice}" : a.order.ToString() : $"Constructing {a.construction / Game.Def(a).buildTime:P0}") : "Select workers to gather and build.\nDestroy the Nephilim Clan Hearth.", small);
            bool own = a == null || a.owner == 0;
            float cx = 520, cy = y;
            int col = 0, columns = Mathf.Clamp((Screen.width - 536) / 138, 1, 4);
            Action<string, Action, bool> command = (text, fn, enabled) =>
            {
                Rect r = new Rect(cx + (col % columns) * 138, cy + (col / columns) * 45, 132, 39);
                if (Button(r, text, enabled && own && !paused && !settings && !help && !Game.Over))
                    fn();
                col++;
            };
            if (SelectedWorker() != null)
                foreach (string key in new[]
                {
                    "granary",
                    "barracks",
                    "foundry",
                    "temple",
                    "watchtower"
                }

                )
                {
                    string id = key;
                    var d = data.Get(id);
                    command(d.name + "\n" + Cost(d.cost), () => Place(id), Game.Has(0, d.requires));
                }
            else if (a != null && Game.Def(a).building && a.owner == 0)
            {
                foreach (string key in Game.Def(a).trains)
                {
                    string id = key;
                    var d = data.Get(id);
                    command(d.name + "\n" + Cost(d.cost), () =>
                    {
                        if (!Game.Train(0, a.id, id))
                            Say(Game.LastError);
                    }, a.complete && Game.Has(0, d.requires));
                }

                if (a.key == "foundry")
                    command("Tempered Bronze\n80 grain · 120 bronze", () =>
                    {
                        if (!Game.ResearchWeapons(0, a.id))
                            Say(Game.LastError);
                    }, a.complete && !Game.State.players[0].weapons && Game.State.players[0].researchTimer <= 0);
                if (a.queue.Count > 0)
                {
                    GUI.Label(new Rect(x, y + 105, 300, 55), "Queue: " + string.Join(", ", a.queue.Select(k => data.Get(k).name)) + "\n" + a.production.ToString("0.0") + " seconds", small);
                    command("Cancel last queued unit", () => Game.CancelTraining(0, a.id), true);
                }
            }
            else if (selection.Count > 0)
            {
                command("Attack-move [F]", () => attackMove = true, true);
                command("Hold [X]", () =>
                {
                    foreach (int id in selection)
                        Game.Issue(0, id, Order.Hold, Game.Get(id).pos);
                }, true);
                foreach (var group in selection.Select(id => Game.Get(id)).Where(u => u != null && u.owner == 0 && Game.Def(u).abilityName != "").GroupBy(u => Game.Def(u).abilityName))
                {
                    var units = group.ToArray();
                    int ready = units.Count(u => u.abilityTimer <= 0);
                    string text = group.Key + "\n" + (ready > 0 ? ready + " ready" : units.Min(u => u.abilityTimer).ToString("0") + "s");
                    command(text, () =>
                    {
                        foreach (var u in units)
                            Game.Cast(0, u.id);
                    }, ready > 0);
                }

                if (a != null && Game.Def(a).hero && a.level >= 3 && a.pathChoice == "")
                {
                    command("Warden\n+3 armor", () => Game.ChoosePath(0, a.id, "warden"), true);
                    command("Judge\n+18% damage", () => Game.ChoosePath(0, a.id, "judge"), true);
                }

                if (a != null && Game.Def(a).hero)
                    GUI.Label(new Rect(x, y + 105, 300, 70), a.pathChoice == "warden" ? "Level 5 mastery: Judgment recharges 25% faster." : a.pathChoice == "judge" ? "Level 5 mastery: Judgment reaches 2m farther." : "Choose a permanent path at level 3.\nMastery unlocks at level 5.", small);
            }

            float rite = Game.State.players[0].riteTimer;
            if (Button(new Rect(Screen.width - 190, Screen.height - 48, 174, 33), rite > 0 ? $"Stone Oath · {rite:0}s" : "Stone Oath [G]", rite <= 0 && !paused && !Game.Over))
                Game.Rite(0);
        }

        static string Cost(Wallet c)
        {
            var parts = new List<string>();
            if (c.grain > 0)
                parts.Add(c.grain + "g");
            if (c.timber > 0)
                parts.Add(c.timber + "t");
            if (c.bronze > 0)
                parts.Add(c.bronze + "b");
            if (c.favor > 0)
                parts.Add(c.favor + "f");
            return string.Join(" · ", parts);
        }

        void HealthBars()
        {
            foreach (var a in Game.State.actors)
                if (a.Alive && (selection.Contains(a.id) || a.hp < Game.MaxHp(a)) && (a.owner == 0 || Game.VisibleAt(a.pos)))
                {
                    Vector3 p = view.Camera.WorldToScreenPoint(BattleView.Position(a.pos) + Vector3.up * (Game.Def(a).building ? 5 : 3));
                    if (p.z <= 0)
                        continue;
                    Rect r = new Rect(p.x - 23, Screen.height - p.y, 46, 5);
                    Box(r, new Color(.08f, .08f, .08f));
                    r.width *= a.hp / Game.MaxHp(a);
                    Box(r, a.owner == 0 ? new Color(.52f, .77f, .34f) : new Color(.8f, .25f, .15f));
                }
        }

        void Overlay(string heading, bool ended)
        {
            Rect r = new Rect(Screen.width / 2 - 230, Screen.height / 2 - 170, 460, 340);
            Box(r, new Color(.035f, .04f, .055f, .98f));
            GUI.Label(new Rect(r.x + 25, r.y + 24, 410, 70), heading, title);
            if (ended)
            {
                var ending = RiverStory.Find(Game.State.winner == 0 ? "victory" : "defeat");
                GUI.Label(new Rect(r.x + 25, r.y + 102, 410, 128), ending.text, label);
            }

            if (!ended && Button(new Rect(r.x + 25, r.y + 105, 195, 40), "Resume"))
                paused = false;
            if (!ended && Button(new Rect(r.x + 240, r.y + 105, 195, 40), "Save battle [F5]"))
                Save();
            if (Button(new Rect(r.x + 25, r.y + 260, 195, 40), "Restart battle"))
                Begin(new Battle(data), true);
            if (Button(new Rect(r.x + 240, r.y + 260, 195, 40), "Return to menu"))
            {
                menu = true;
                paused = false;
                settings = false;
                ClearGhost();
            }
        }

        void SettingsPanel()
        {
            Rect r = new Rect(Screen.width / 2 - 260, Screen.height / 2 - 220, 520, 440);
            Box(r, new Color(.035f, .04f, .055f, .99f));
            GUI.Label(new Rect(r.x + 25, r.y + 20, 470, 45), "SETTINGS", title);
            GUI.Label(new Rect(r.x + 25, r.y + 75, 180, 25), "Sunlight", label);
            brightness = GUI.HorizontalSlider(new Rect(r.x + 210, r.y + 82, 280, 20), brightness, .6f, 3);
            view.SetBrightness(brightness);
            GUI.Label(new Rect(r.x + 25, r.y + 115, 180, 25), "Audio", label);
            AudioListener.volume = GUI.HorizontalSlider(new Rect(r.x + 210, r.y + 122, 280, 20), AudioListener.volume, 0, 1);
            GUI.Label(new Rect(r.x + 25, r.y + 160, 470, 25), "Rendering quality", label);
            int nextQuality = GUI.SelectionGrid(new Rect(r.x + 25, r.y + 192, 470, 38), visualQuality, RiverAtmosphere.Presets, 3, button);
            bool nextShadows = GUI.Toggle(new Rect(r.x + 25, r.y + 244, 200, 28), shadows, " Cast shadows");
            if (nextQuality != visualQuality || nextShadows != shadows)
            {
                visualQuality = nextQuality;
                shadows = nextShadows;
                view.Atmosphere.SetQuality(visualQuality, shadows);
            }

            reducedMotion = GUI.Toggle(new Rect(r.x + 25, r.y + 280, 470, 28), reducedMotion, " Reduce opening camera motion");
            GUI.Label(new Rect(r.x + 25, r.y + 318, 470, 42), "Performance reduces resolution and effects. Cinematic uses four shadow cascades and 4× MSAA.", small);
            if (Button(new Rect(r.x + 25, r.y + 380, 470, 38), "Save settings"))
            {
                PlayerPrefs.SetFloat("brightness", brightness);
                PlayerPrefs.SetFloat("volume", AudioListener.volume);
                PlayerPrefs.SetInt("reducedMotion", reducedMotion ? 1 : 0);
                PlayerPrefs.SetInt("visualQuality", visualQuality);
                PlayerPrefs.SetInt("shadows", shadows ? 1 : 0);
                PlayerPrefs.Save();
                settings = false;
                paused = false;
            }
        }

        void HelpPanel()
        {
            Rect r = new Rect(Screen.width / 2 - 280, Screen.height / 2 - 160, 560, 320);
            Box(r, new Color(.035f, .04f, .055f, .99f));
            GUI.Label(new Rect(r.x + 25, r.y + 20, 510, 45), "COMMAND THE COVENANT", title);
            GUI.Label(new Rect(r.x + 25, r.y + 80, 510, 180), "WASD / arrows: pan · Wheel: zoom · Z / C: rotate\nLeft-click / drag: select · Shift: add to selection\nRight-click: move, gather, attack, build, or rally\nF: attack-move · X: hold · Q: selected abilities · G: Stone Oath\nCtrl + 1–5: assign group · 1–5: recall · H: home\nF5: save · F9: load · J: chronicle · Esc: pause or cancel placement\nMinimap: click to pan, right-click to move.\nGather grain, timber, and bronze. Temples generate favor. Build housing when supply fills.", label);
            if (Button(new Rect(r.x + 25, r.y + 265, 510, 35), "Return to battle"))
                help = false;
        }

        void DrawToast()
        {
            if (toastTime > 0)
            {
                Rect r = new Rect(Screen.width / 2 - 280, 60, 560, 45);
                Box(r, new Color(.055f, .05f, .035f, .95f));
                GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 24, r.height - 12), toast, label);
            }
        }

        static Rect ScreenRect(Vector2 a, Vector2 b)
        {
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));
        }

        void StartBenchmark(int count)
        {
            menu = false;
            intro = 0;
            Application.runInBackground = true;
            Game.State.aiEnabled = false;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            focus = new Vector3(60, 0, 64);
            distance = 75;
            for (int i = 0; i < count; i++)
            {
                int owner = i % 2;
                var a = Game.Spawn(owner, owner == 0 ? "spearman" : "raider", new Point(45 + i % 10 * 1.6f, owner == 0 ? 48 + i / 20 * 1.4f : 78 - i / 20 * 1.4f));
                a.hp = 100000;
                Game.Issue(owner, a.id, Order.AttackMove, new Point(54, 64));
            }

            Game.UpdateFog();
        }

        void FinishBenchmark()
        {
            var report = new BenchmarkReport
            {
                units = benchmarkCount,
                cpu = SystemInfo.processorType,
                gpu = SystemInfo.graphicsDeviceName,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                quality = RiverAtmosphere.Presets[visualQuality],
                unityVersion = Application.unityVersion,
                shadows = shadows,
                memoryMB = SystemInfo.systemMemorySize,
                width = Screen.width,
                height = Screen.height,
                frameMeanMs = frameTimes.Average(),
                simMeanMs = simTimes.Average(),
                frameMaxMs = frameTimes.Max(),
                simMaxMs = simTimes.Max(),
                frameP95Ms = Percentile(frameTimes),
                simP95Ms = Percentile(simTimes),
                samples = frameTimes.Count
            };
            string directory = benchmarkDirectory ?? Application.persistentDataPath;
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "benchmark-" + benchmarkCount + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            Debug.Log("Benchmark saved: " + path);
            benchmarkCount = 0;
            Application.Quit();
        }

        static float Percentile(List<float> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted[Mathf.Min(sorted.Length - 1, (int)(sorted.Length * .95f))];
        }

        [Serializable]
        sealed class BenchmarkReport
        {
            public int units, memoryMB, width, height, samples;
            public string cpu, gpu, graphicsApi, quality, unityVersion;
            public bool shadows;
            public float frameMeanMs, frameP95Ms, frameMaxMs, simMeanMs, simP95Ms, simMaxMs;
        }

        void OnDestroy()
        {
            if (view != null)
                view.Dispose();
            if (ghostMaterial != null)
                Destroy(ghostMaterial);
        }
    }
}
