// Achievements: the trophy case (TrophyPanel.All) watched for new entries.
//
// Once a second the record is read again. A trophy that is done and was not
// done before is announced: a toast and the achievement sting. Several at
// once make one toast and one sting. The names already announced are kept
// in the save (PlayerState.trophiesSeen); a save from before achievements
// existed records what it has already done without announcing any of it.
using System;

namespace Farrowgate
{
    public sealed class Achievements
    {
        readonly Game g;
        float t;
        public int Announced;            // achievements announced this session (tests read it)
        public string Last = "";

        public Achievements(Game g) { this.g = g; }

        public void Step(float dt)
        {
            if (!g.Started || g.P == null || g.Busy) return;
            t -= dt;
            if (t > 0f) return;
            t = 1f;
            Check();
        }

        public void Check()
        {
            var P = g.P;
            int fresh = 0;
            string name = "";
            foreach (var tr in TrophyPanel.All(g))
                if (tr.done && P.trophiesSeen.Add(tr.name))
                {
                    fresh++;
                    name = tr.name;
                }
            if (P.trophiesLegacy)
            {
                // an older save: what it had already done is simply recorded
                P.trophiesLegacy = false;
                if (fresh > 0) g.RequestSave();
                return;
            }
            if (fresh == 0) return;
            Announced += fresh;
            Last = name;
            g.Toast(fresh == 1 ? "Achievement: " + name + "!" : fresh + " achievements, " + name + " among them!");
            g.Music.Sting("achievement");
            g.RequestSave();
        }
    }
}
