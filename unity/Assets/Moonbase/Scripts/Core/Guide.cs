namespace Moonbase
{
    /// <summary>The cuff's label tape: the one line the astronaut could be told now (client/shared/guide.js).</summary>
    public sealed class Guide
    {
        const float Low = 0.3f, Idle = 45;
        public int Missions; float quietSince; int lastEv; string lastPhase = "";
        public string Id { get; private set; } public string Text { get; private set; } = ""; public int Tier { get; private set; }

        /// <summary>Pick the line. True when it has just changed to a danger (tier 1) or a fault (tier 2): time for a tick and a buzz.</summary>
        public bool Step(GameState s, bool outside, double now)
        {
            if (s == null) return false;
            if (lastPhase == "run" && s.Phase == "results") Missions++;
            if (s.Phase != lastPhase || s.EvN != lastEv) quietSince = (float)now;
            lastPhase = s.Phase; lastEv = s.EvN;
            string id = null, text = ""; int tier = 9;
            void Add(string i, int t, string x) { if (t < tier) { id = i; tier = t; text = x; } }
            if (s.Running)
            {
                var w = s.World;
                if (s.Suit) { if (s.Hands[0] == "patch" || s.Hands[1] == "patch") Add("patch", 1, "TOUCH KIT TO LEAK"); else Add("suit", 1, "SUIT LEAK: PATCH KIT"); }
                if (outside && w?.Meteor != null) Add("meteor", 1, "METEORS: TAKE COVER");
                if (!s.Powered) Add("dark", 1, "BASE DARK: NO REFILL");
                if (outside && s.O2Max > 0 && s.Oxygen / s.O2Max < Low) Add("o2", 1, "O2 LOW: GO INSIDE");
                bool wheel = false; if (w != null) foreach (var v in w.Wheels.Values) wheel |= v != 0;
                if (w != null && (w.Dust != null || w.Hull != null || wheel)) Add("alarm", 2, "ALARM: ASK OPS");
                if (Cfg.Round - s.TimeLeft < 30 && !outside && Missions == 0) Add("go", 5, "ASK OPS WHERE TO GO");
                if (id == null && now - quietSince >= Idle) Add("idle", 6, "ASK OPS: WHAT NEXT");
            }
            bool changed = id != null && id != Id;
            if (changed && tier < 6) quietSince = (float)now;
            Id = id; Text = text; Tier = id == null ? 0 : tier;
            return changed && tier <= 2;
        }
    }
}
