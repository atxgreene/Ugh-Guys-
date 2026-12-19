using System;
using System.Linq;
using Watchers.Core;

namespace Watchers.Tests
{
    // The same scenarios run in .NET and Unity. The caller supplies its JSON adapter.
    public static class Scenarios
    {
        public static readonly string[] Names =
        {
            "harvesting",
            "construction",
            "navigation",
            "production",
            "supply",
            "ownership",
            "hero",
            "abilities",
            "save",
            "fog",
            "ai",
            "victory",
            "research",
            "invalid-save",
            "story-progression",
            "story-save",
            "story-visibility",
            "story-priority",
            "story-once",
            "story-endings",
            "story-legacy"
        };
        static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
        }

        static void Near(float actual, float expected, string message)
        {
            Check(Math.Abs(actual - expected) < .01f, message + " (" + actual + " vs " + expected + ")");
        }

        static void Advance(Battle b, float seconds)
        {
            for (int i = 0; i < (int)(seconds / Battle.Tick); i++)
            {
                b.Step();
                b.Events.Clear();
            }
        }

        static Actor Worker(Battle b)
        {
            return b.State.actors.First(a => a.owner == 0 && b.Def(a).worker);
        }

        static Point Site(Battle b, string key)
        {
            for (int z = 6; z < 45; z += 2)
                for (int x = 6; x < 45; x += 2)
                {
                    Point p;
                    if (b.CanPlace(0, key, new Point(x, z), out p))
                        return p;
                }

            throw new Exception("No construction site");
        }

        public static void Run(string name, Catalog data, Func<Snapshot, Snapshot> clone)
        {
            var b = new Battle(data);
            b.State.aiEnabled = false;
            var p = b.State.players[0];
            var w = Worker(b);
            switch (name)
            {
                case "harvesting":
                {
                    var node = b.State.nodes.First(n => n.type == 0);
                    float before = p.resources.grain, amount = node.amount;
                    Check(b.Issue(0, w.id, Order.Gather, node.pos, node.id), "Gather order rejected");
                    Advance(b, 30);
                    Check(p.resources.grain > before, "Worker never delivered grain");
                    Near(p.resources.grain - before + w.carry + node.amount, amount, "Harvest conservation failed");
                    break;
                }

                case "construction":
                {
                    float before = p.resources.timber;
                    Point site = Site(b, "barracks");
                    var hall = b.Build(0, w.id, "barracks", site);
                    Check(hall != null && !hall.complete, "Construction did not start");
                    Near(p.resources.timber, before - data.Get("barracks").cost.timber, "Construction charged wrong cost");
                    Check(!b.Nav.IsOpen(site), "Footprint was not blocked immediately");
                    Check(b.Build(0, w.id, "barracks", site) == null, "Overlapping building accepted");
                    Advance(b, 100);
                    Check(hall.complete, "Worker did not complete construction");
                    Near(hall.hp, data.Get("barracks").hp, "Construction HP incorrect");
                    break;
                }

                case "navigation":
                {
                    var start = new Point(12, 12);
                    var end = new Point(40, 36);
                    var path = b.Nav.FindPath(start, end);
                    Check(path.Count > 0, "No path around main hall");
                    foreach (var point in path)
                        Check(b.Nav.IsOpen(point), "Path crosses a structure");
                    int revision = b.Nav.Revision;
                    b.Spawn(0, "granary", new Point(36, 30));
                    Check(b.Nav.Revision > revision, "Grid not invalidated");
                    Check(b.Issue(0, w.id, Order.Move, end), "Move rejected");
                    Advance(b, 30);
                    Check(Point.Distance(w.pos, end) < 3, "Worker did not navigate around structures");
                    break;
                }

                case "production":
                {
                    float grain = p.resources.grain;
                    var home = b.Home(0);
                    Check(b.Train(0, home.id, "laborer"), "Training rejected");
                    Near(p.resources.grain, grain - 50, "Training charge");
                    Check(!b.Train(0, home.id, "raider"), "Foreign unit train accepted");
                    int workers = b.State.actors.Count(a => b.Def(a).worker && a.owner == 0);
                    Advance(b, 10);
                    Check(b.State.actors.Count(a => b.Def(a).worker && a.owner == 0) == workers + 1, "Unit did not finish training");
                    Check(home.queue.Count == 0, "Queue not consumed");
                    break;
                }

                case "supply":
                {
                    var home = b.Home(0);
                    while (b.Train(0, home.id, "laborer"))
                    {
                    }

                    Check(b.Supply(0) == b.Capacity(0), "Queued units did not reserve supply");
                    float grain = p.resources.grain;
                    Check(b.CancelTraining(0, home.id), "Cannot cancel training");
                    Near(p.resources.grain, grain + 50, "Cancellation refund");
                    Check(b.Supply(0) == b.Capacity(0) - 1, "Reservation not released");
                    break;
                }

                case "ownership":
                {
                    var enemy = b.Home(1);
                    Check(!b.Train(0, enemy.id, "thrall"), "Enemy production accepted");
                    Check(!b.Issue(0, enemy.id, Order.Move, new Point(10, 10)), "Enemy rally accepted");
                    Check(!b.Issue(0, w.id, Order.Attack, enemy.pos, enemy.id), "Hidden enemy attack accepted");
                    Check(b.Build(0, w.id, "war_lodge", new Point(12, 12)) == null, "Foreign construction accepted");
                    break;
                }

                case "hero":
                {
                    var h = b.Spawn(0, "hero_nimrod", new Point(35, 35));
                    Check(!b.ChoosePath(0, h.id, "warden"), "Path unlocked early");
                    b.AwardXp(h, 30);
                    Check(h.level == 3, "Rank 3 threshold");
                    Check(b.ChoosePath(0, h.id, "warden"), "Warden rejected");
                    Check(!b.ChoosePath(0, h.id, "judge"), "Path changed after choice");
                    Near(b.Armor(h), 7, "Warden armor");
                    b.AwardXp(h, 62);
                    Check(h.level == 5, "Mastery rank");
                    Check(b.Cast(0, h.id), "Hero cast rejected");
                    Near(h.abilityTimer, 28.5f, "Mastery cooldown");
                    b.Spawn(0, "temple", new Point(40, 20));
                    b.Spawn(0, "granary", new Point(44, 30));
                    p.resources.grain = 2000;
                    p.resources.bronze = 2000;
                    p.resources.favor = 2000;
                    Check(!b.Train(0, b.Home(0).id, "hero_nimrod"), "Second living hero permitted");
                    break;
                }

                case "abilities":
                {
                    var h = b.Spawn(0, "hero_nimrod", new Point(50, 50));
                    var enemy = b.Spawn(1, "raider", new Point(51, 50));
                    var ally = b.Spawn(0, "spearman", new Point(50, 51));
                    b.Cast(0, h.id);
                    Check(enemy.hp < data.Get("raider").hp, "Judgment did not damage enemy");
                    Near(ally.hp, data.Get("spearman").hp, "Friendly fire");
                    Check(!b.Cast(0, h.id), "Cooldown ignored");
                    b.Home(0).hp -= 100;
                    Check(b.Rite(0), "Rite rejected");
                    Near(b.Home(0).hp, data.Get("city_center").hp - 20, "Stone Oath repair");
                    Check(!b.Rite(0), "Rite cooldown ignored");
                    break;
                }

                case "save":
                {
                    var h = b.Spawn(0, "hero_nimrod", new Point(35, 35));
                    b.AwardXp(h, 56);
                    b.ChoosePath(0, h.id, "judge");
                    b.Cast(0, h.id);
                    b.Rite(0);
                    b.Spawn(0, "granary", new Point(40, 20));
                    var node = b.State.nodes[0];
                    b.Issue(0, w.id, Order.Gather, node.pos, node.id);
                    Check(b.Train(0, b.Home(0).id, "laborer"), "Save fixture could not queue worker");
                    Advance(b, 3);
                    var snapshot = clone(b.State);
                    var restored = new Battle(data, snapshot);
                    var saved = restored.Get(h.id);
                    Check(saved.level == h.level && saved.xp == h.xp && saved.pathChoice == "judge", "Hero state lost");
                    Near(saved.abilityTimer, h.abilityTimer, "Cooldown lost");
                    Near(restored.State.players[0].riteTimer, p.riteTimer, "Rite timer lost");
                    Check(restored.Get(w.id).order == Order.Gather, "Order lost");
                    Near(restored.Home(0).production, b.Home(0).production, "Production progress lost");
                    Check(restored.Home(0).queue.Count == 1, "Production queue lost");
                    float grain = restored.State.players[0].resources.grain;
                    Advance(restored, 30);
                    Check(restored.State.players[0].resources.grain > grain, "Restored economy failed");
                    break;
                }

                case "fog":
                {
                    Point far = b.Home(1).pos;
                    Check(!b.VisibleAt(far), "Enemy base starts visible");
                    var scout = b.Spawn(0, "spearman", far + new Point(8, 0));
                    b.UpdateFog();
                    Check(b.VisibleAt(far), "Scout does not reveal");
                    scout.hp = 0;
                    b.UpdateFog();
                    Check(!b.VisibleAt(far) && b.State.explored[Navigation.Index(far)], "Exploration not retained");
                    break;
                }

                case "ai":
                {
                    b.State.aiEnabled = true;
                    Advance(b, 160);
                    Check(b.State.actors.Exists(a => a.owner == 1 && a.key == "war_lodge" && a.complete), "AI failed to build production");
                    Check(b.State.actors.Count(a => a.owner == 1 && a.key == "raider") > 2, "AI failed to train army");
                    Check(b.State.actors.Exists(a => a.owner == 1 && a.order == Order.Gather), "AI failed to gather");
                    break;
                }

                case "victory":
                {
                    var h = b.Spawn(0, "hero_nimrod", new Point(95, 100));
                    b.Hit(h, b.Home(1), 100000);
                    b.Step();
                    Check(b.State.winner == 0, "Victory not reached");
                    var loss = new Battle(data);
                    loss.Home(0).hp = 0;
                    loss.Step();
                    Check(loss.State.winner == 1, "Defeat not reached");
                    break;
                }

                case "research":
                {
                    var f = b.Spawn(0, "foundry", new Point(40, 30));
                    p.resources.bronze = 120;
                    p.resources.grain = 80;
                    Check(b.ResearchWeapons(0, f.id), "Research rejected");
                    Near(p.resources.bronze, 0, "Research cost");
                    Check(!b.ResearchWeapons(0, f.id), "Duplicate research accepted");
                    Advance(b, 26);
                    Check(p.weapons, "Research did not finish");
                    break;
                }

                case "invalid-save":
                {
                    var snapshot = clone(b.State);
                    snapshot.version = 99;
                    bool failed = false;
                    try
                    {
                        new Battle(data, snapshot);
                    }
                    catch (ArgumentException)
                    {
                        failed = true;
                    }

                    Check(failed, "Unknown save schema accepted");
                    break;
                }

                case "story-progression":
                {
                    Check(RiverStory.Objective(b).StartsWith("01"), "Opening goal is missing");
                    b.Step();
                    Check(b.State.chronicle.current == "arrival", "Arrival did not lead the story");
                    var hall = b.Spawn(0, "barracks", new Point(36, 25), false);
                    b.Step();
                    Check(!b.State.chronicle.seen.Contains("barracks"), "Unfinished barracks advanced story");
                    hall.complete = true;
                    b.Step();
                    Check(b.State.chronicle.pending.Contains("barracks"), "Completed barracks did not queue dialogue");
                    Check(RiverStory.Objective(b).StartsWith("02"), "Army goal did not unlock");
                    b.Spawn(0, "spearman", new Point(28, 35));
                    b.Spawn(0, "archer", new Point(30, 35));
                    b.Step();
                    Check(RiverStory.Objective(b).StartsWith("03"), "Final objective did not unlock");
                    hall.hp = 0;
                    Check(RiverStory.Objective(b).StartsWith("01"), "Lost barracks did not restore rebuild guidance");
                    break;
                }

                case "story-save":
                {
                    b.Step();
                    b.Spawn(0, "barracks", new Point(36, 25));
                    b.Spawn(0, "temple", new Point(40, 40));
                    Advance(b, 3);
                    var restored = new Battle(data, clone(b.State));
                    Check(restored.State.chronicle.current == "arrival", "Active dialogue lost on load");
                    Near(restored.State.chronicle.remaining, b.State.chronicle.remaining, "Dialogue timer reset on load");
                    Check(restored.State.chronicle.pending.SequenceEqual(b.State.chronicle.pending), "Pending dialogue lost or reordered");
                    Advance(b, 26);
                    Advance(restored, 26);
                    Check(restored.State.chronicle.current == b.State.chronicle.current, "Dialogue diverged after load");
                    Check(restored.State.chronicle.seen.SequenceEqual(b.State.chronicle.seen), "Story history diverged after load");
                    break;
                }

                case "story-visibility":
                {
                    b.Step();
                    Check(!b.State.chronicle.seen.Contains("hearth"), "Story revealed a hidden enemy building");
                    b.Spawn(0, "spearman", new Point(104, 96));
                    b.UpdateFog();
                    b.Step();
                    Check(b.State.chronicle.seen.Contains("hearth"), "Scouting the Hearth did not reveal its story");
                    b.Spawn(1, "raider", b.Home(0).pos + new Point(8, 0));
                    b.UpdateFog();
                    b.Step();
                    Check(b.State.chronicle.seen.Contains("raid"), "Visible raid had no warning");
                    b.Home(0).hp = b.MaxHp(b.Home(0)) * .3f;
                    b.Step();
                    Check(b.State.chronicle.seen.Contains("danger"), "Damaged city had no warning");
                    break;
                }

                case "story-once":
                {
                    var hall = b.Spawn(0, "barracks", new Point(36, 25));
                    Advance(b, 40);
                    Check(b.State.chronicle.seen.Count(id => id == "barracks") == 1, "Repeated completion dialogue");
                    Check(b.State.chronicle.pending.Count == 0 && b.State.chronicle.current == "", "Story failed to drain");
                    hall.hp = 0;
                    b.Step();
                    b.Spawn(0, "barracks", new Point(40, 30));
                    b.Step();
                    Check(!b.State.chronicle.pending.Contains("barracks") && b.State.chronicle.current == "", "Rebuilding replayed old dialogue");
                    break;
                }

                case "story-priority":
                {
                    b.Step();
                    b.Spawn(0, "temple", new Point(40, 40));
                    b.Step();
                    b.Home(0).hp = b.MaxHp(b.Home(0)) * .3f;
                    b.Step();
                    Check(b.State.chronicle.current == "danger", "Urgent warning waited behind exposition");
                    Check(b.State.chronicle.pending.Contains("arrival"), "Interrupted dialogue was discarded");
                    var restored = new Battle(data, clone(b.State));
                    Advance(restored, 13);
                    Check(restored.State.chronicle.current == "arrival", "Interrupted dialogue did not resume after the warning");
                    break;
                }

                case "story-endings":
                {
                    b.Step();
                    b.Spawn(0, "temple", new Point(40, 40));
                    b.Step();
                    b.Home(1).hp = 0;
                    b.Step();
                    Check(b.State.chronicle.current == "victory" && b.State.chronicle.pending.Count == 0, "Victory buried behind old dialogue");
                    var loss = new Battle(data);
                    loss.Home(0).hp = 0;
                    loss.Step();
                    Check(loss.State.chronicle.current == "defeat", "Defeat had no ending");
                    var restored = new Battle(data, clone(b.State));
                    Check(restored.State.chronicle.current == "victory", "Ending lost on load");
                    break;
                }

                case "story-legacy":
                {
                    var old = clone(b.State);
                    old.chronicle = null;
                    var restored = new Battle(data, old);
                    restored.Step();
                    Check(restored.State.chronicle.current == "arrival", "Legacy v1 save could not start story");
                    var damaged = clone(b.State);
                    damaged.chronicle.current = "unknown";
                    damaged.chronicle.remaining = float.NaN;
                    damaged.chronicle.seen.Add("unknown");
                    damaged.chronicle.pending.Add("temple");
                    damaged.chronicle.pending.Add("temple");
                    restored = new Battle(data, damaged);
                    restored.Step();
                    Check(restored.State.chronicle.current == "temple", "Known queued dialogue was not recovered");
                    Check(!restored.State.chronicle.seen.Contains("unknown"), "Unknown dialogue was retained");
                    Check(restored.State.chronicle.seen.Count(id => id == "temple") == 1, "Malformed queue duplicated history");
                    break;
                }

                default:
                    throw new ArgumentException(name);
            }
        }
    }
}
