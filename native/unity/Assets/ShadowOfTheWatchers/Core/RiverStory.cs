using System;
using System.Collections.Generic;
using System.Linq;

namespace Watchers.Core
{
    [Serializable]
    public sealed class ChronicleState
    {
        public List<string> seen = new List<string>();
        public List<string> pending = new List<string>();
        public string current = "";
        public float remaining;
    }

    public sealed class StoryBeat
    {
        public readonly string id, speaker, text;
        public StoryBeat(string id, string speaker, string text)
        {
            this.id = id;
            this.speaker = speaker;
            this.text = text;
        }
    }

    // Narrative advances on simulation time, so pause, saves and fixed-step
    // capture all preserve the same dialogue order. It never issues commands.
    public static class RiverStory
    {
        public static readonly StoryBeat[] Beats =
        {
            new StoryBeat("arrival", "PARKER · RIVER KEEPER", "The river brought back our dead before it brought the warning. There are families behind these walls. Give them until morning."),
            new StoryBeat("barracks", "COVENANT CAPTAIN", "The barracks stands. These people came to plant fields, not carry spears. We will teach them both."),
            new StoryBeat("host", "PARKER", "Four shields. A beginning. Keep the grain moving; courage will not feed the watch."),
            new StoryBeat("raid", "COVENANT SCOUT", "Clansmen at the river road! They carry our boundary stones as trophies. Keep them from the city."),
            new StoryBeat("temple", "KEEPER OF THE TABLETS", "The old prayer asks heaven to watch over us. Someone has scraped away the word 'over'."),
            new StoryBeat("nimrod", "NIMROD", "I have heard what waits beyond the cedars. It knows our names. Let it learn what we choose to defend."),
            new StoryBeat("danger", "PARKER", "The city is breaking. Pull the host back! There are children in the lower court."),
            new StoryBeat("hearth", "COVENANT SCOUT", "Their Hearth is in sight. Beneath the smoke: a stone that casts its shadow toward the sun."),
            new StoryBeat("victory", "PARKER", "The Hearth is ash. On its stones, a warning in our own hand: WE WERE SEEN. Tonight we live. Tomorrow we follow the river."),
            new StoryBeat("defeat", "KEEPER OF THE TABLETS", "I have written every name I could remember. If anyone finds this, the river road was not empty. We were here.")
        };
        public static StoryBeat Find(string id)
        {
            return Array.Find(Beats, b => b.id == id);
        }

        public static void Normalize(Snapshot snapshot)
        {
            if (snapshot.chronicle == null)
                snapshot.chronicle = new ChronicleState();
            var s = snapshot.chronicle;
            s.seen = (s.seen ?? new List<string>()).Where(id => Find(id) != null).Distinct().ToList();
            s.pending = (s.pending ?? new List<string>()).Where(id => Find(id) != null && id != s.current).Distinct().ToList();
            if (Find(s.current) == null)
                s.current = "";
            foreach (string id in s.pending)
                if (!s.seen.Contains(id))
                    s.seen.Add(id);
            if (s.current != "" && !s.seen.Contains(s.current))
                s.seen.Add(s.current);
            if (float.IsNaN(s.remaining) || float.IsInfinity(s.remaining))
                s.remaining = 0;
            s.remaining = Math.Max(0, Math.Min(12, s.remaining));
        }

        static void Enqueue(ChronicleState s, string id, bool urgent = false)
        {
            if (s.seen.Contains(id))
                return;
            s.seen.Add(id);
            if (urgent && s.current != "danger")
            {
                if (s.current != "")
                    s.pending.Insert(0, s.current);
                s.current = id;
                s.remaining = 12;
            }
            else if (urgent)
                s.pending.Insert(0, id);
            else
                s.pending.Add(id);
        }

        public static void Step(Battle game, float dt)
        {
            var s = game.State.chronicle;
            string ending = game.State.winner == 0 ? "victory" : "defeat";
            if (game.Over)
            {
                // Endings supersede obsolete construction or raid messages.
                if (!s.seen.Contains(ending))
                {
                    s.pending.Clear();
                    s.current = ending;
                    s.remaining = 12;
                    s.seen.Add(ending);
                }

                return;
            }

            Enqueue(s, "arrival");
            var home = game.Home(0);
            foreach (var a in game.State.actors)
            {
                if (!a.Alive || !a.complete)
                    continue;
                if (a.owner == 0)
                {
                    if (a.key == "barracks")
                        Enqueue(s, "barracks");
                    if (a.key == "temple")
                        Enqueue(s, "temple");
                    if (a.key == "hero_nimrod")
                        Enqueue(s, "nimrod");
                }
                else if (game.VisibleAt(a.pos))
                {
                    if (game.Def(a).main)
                        Enqueue(s, "hearth");
                    if (home != null && !game.Def(a).building && !game.Def(a).worker && Point.Distance(home.pos, a.pos) < 32)
                        Enqueue(s, "raid", true);
                }
            }

            if (Army(game) >= 4)
                Enqueue(s, "host");
            if (home != null && home.hp < game.MaxHp(home) * .4f)
                Enqueue(s, "danger", true);
            s.remaining = Math.Max(0, s.remaining - dt);
            if (s.remaining > 0)
                return;
            s.current = "";
            if (s.pending.Count == 0)
                return;
            s.current = s.pending[0];
            s.pending.RemoveAt(0);
            s.remaining = 12;
        }

        public static int Army(Battle game)
        {
            return game.State.actors.Count(a => a.Alive && a.complete && a.owner == 0 && !game.Def(a).building && !game.Def(a).worker);
        }

        public static string Objective(Battle game)
        {
            if (game.Over)
                return game.State.winner == 0 ? "The river road is yours. The Watchers remain." : "The city has fallen. Restart to defend the river.";
            if (!game.State.actors.Any(a => a.Alive && a.complete && a.owner == 0 && a.key == "barracks"))
                return "01 / SHELTER THE LIVING · Select a laborer and complete a Barracks.";
            if (Army(game) < 4)
                return "02 / RAISE THE WATCH · Field four soldiers (" + Army(game) + "/4). Gather grain and bronze to train.";
            return "03 / BREAK THE SIEGE · Defend your City Center. Find and destroy the Clan Hearth to the northeast.";
        }
    }
}
