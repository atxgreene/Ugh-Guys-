using UnityEngine;
using Watchers.Core;

namespace Watchers.Unity
{
    public sealed partial class NativeGame
    {
        bool StoryVisible => !menu && intro <= 0 && !paused && !settings && !help && !journal && !Game.Over;

        Rect ObjectiveRect => new Rect(18, 88, Mathf.Min(620, Screen.width - 36), 58);

        Rect DialogueRect => new Rect(204, Screen.height - 328, Mathf.Min(780, Screen.width - 220), 116);

        void DrawStory()
        {
            if (!StoryVisible)
                return;
            Rect r = ObjectiveRect;
            if (placing == null && !attackMove)
            {
                Box(r, new Color(.025f, .032f, .045f, .88f));
                GUI.Label(new Rect(r.x + 12, r.y + 8, r.width - 100, 46), RiverStory.Objective(Game), small);
                if (Button(new Rect(r.xMax - 82, r.y + 12, 70, 32), "J · Story"))
                    journal = true;
            }

            var beat = RiverStory.Find(Game.State.chronicle.current);
            if (beat == null)
                return;
            r = DialogueRect;
            Box(r, new Color(.025f, .03f, .04f, .94f));
            Box(new Rect(r.x, r.y, 3, r.height), new Color(.85f, .64f, .3f));
            GUI.Label(new Rect(r.x + 16, r.y + 9, r.width - 32, 22), beat.speaker, small);
            GUI.Label(new Rect(r.x + 16, r.y + 35, r.width - 32, 72), beat.text, label);
        }

        void JournalPanel()
        {
            float width = Mathf.Min(740, Screen.width - 48);
            Rect r = new Rect((Screen.width - width) * .5f, 110, width, Screen.height - 230);
            Box(r, new Color(.025f, .03f, .045f, .99f));
            GUI.Label(new Rect(r.x + 24, r.y + 18, r.width - 48, 45), "THE RIVER CHRONICLE", title);
            var state = Game.State.chronicle;
            int shown = 0;
            foreach (string id in state.seen)
                if (!state.pending.Contains(id))
                    shown++;
            journalScroll = GUI.BeginScrollView(new Rect(r.x + 24, r.y + 75, r.width - 48, r.height - 145), journalScroll, new Rect(0, 0, r.width - 75, Mathf.Max(100, shown * 112)));
            int row = 0;
            foreach (string id in state.seen)
            {
                if (state.pending.Contains(id))
                    continue;
                var beat = RiverStory.Find(id);
                if (beat == null)
                    continue;
                GUI.Label(new Rect(0, row * 112, r.width - 90, 24), beat.speaker, small);
                GUI.Label(new Rect(0, row * 112 + 27, r.width - 90, 78), beat.text, label);
                row++;
            }

            if (row == 0)
                GUI.Label(new Rect(0, 0, r.width - 90, 50), "The river keeps its silence. Begin the battle to record your story.", label);
            GUI.EndScrollView();
            if (Button(new Rect(r.x + 24, r.yMax - 54, r.width - 48, 34), "Return to battle · J / Escape"))
                journal = false;
        }
    }
}
