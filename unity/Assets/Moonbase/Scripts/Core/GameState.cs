using System.Collections.Generic;

namespace Moonbase
{
    /// <summary>The astronaut's view of the game, as the server sends it ten times a second (server/game.js). All positions are the server's: metres, +x east, +z south.</summary>
    public sealed class GameState
    {
        public sealed class Tool { public string At; public bool Inside; public float X, Y, Z; }
        public sealed class Sample { public string Id, Look, At; public float X, Z; public int Slot; public bool Inside, Cored; }
        public sealed class Hull { public int Spot; public bool[] Welded; }
        public sealed class Rover { public float X, Z, Ry, V; }
        public sealed class Drill { public string At; public float X, Z, Ry, Left; }
        public sealed class Waypoint { public float X, Y, Z; public bool Inside; public string Tool; public int N; }
        public sealed class Scene
        {
            public bool Dark; public bool[] Dust; public Dictionary<string, int> Wheels = new Dictionary<string, int>();
            public Hull Hull; public float? Meteor; public List<Sample> Samples = new List<Sample>(); public bool[] Tray = new bool[4];
            public int PortBanked, PortWanted, AssayN; public string AssayKind; public Drill Drill;
        }

        public string Phase = "lobby"; public int Mode, Score; public bool Suited, Powered = true, Suit, Riding;
        public bool Won; public string Reason = "";
        public float TimeLeft, Oxygen, O2Max = 100; public float? Countdown;
        public HashSet<string> Ready = new HashSet<string>(), Crew = new HashSet<string>();
        public int EvN; public string EvKind; public int Banked, Wanted; public bool HasTally;
        public string[] Hands = new string[2]; public List<string> Carry = new List<string>();
        public Dictionary<string, Tool> Tools; public Scene World; public Waypoint Way;
        public Dictionary<string, Rover> Rovers = new Dictionary<string, Rover>();

        public bool Running => Phase == "run";
        public bool Dark => World != null && World.Dark;
        public bool AstronautGo => Ready.Contains("astronaut");
        /// <summary>One held seat can cover several: "all" is all of Mission Control in the 2-player game.</summary>
        public static bool Covers(HashSet<string> held, string role) => held.Contains(role) || (role != "astronaut" && held.Contains("all"));
        public Sample Find(string id) { if (World != null) foreach (var s in World.Samples) if (s.Id == id) return s; return null; }

        public GameState(J m)
        {
            Phase = m["phase"].Str ?? "lobby"; Mode = m["players"].Int; Score = m["score"].Int; Suited = m["suited"].Bool;
            Powered = m["powered"].IsNull || m["powered"].Bool; Suit = m["suit"].Bool; Riding = m["riding"].Bool;
            Won = m["result"]["won"].Bool; Reason = m["result"]["reason"].Str ?? "";
            TimeLeft = m["timeLeft"].F; Oxygen = m["oxygen"].F; O2Max = m["o2Max"].Or(100); if (!m["countdown"].IsNull) Countdown = m["countdown"].F;
            Names(m["ready"], Ready); Names(m["crew"], Crew);
            EvN = m["ev"]["n"].Int; EvKind = m["ev"]["kind"].Str;
            var tally = m["tally"]; HasTally = !tally.IsNull; Banked = tally["banked"].Int; Wanted = tally["wanted"].Int;
            Hands[0] = m["hands"][0].Str; Hands[1] = m["hands"][1].Str;
            foreach (var c in m["carry"].Items) if (c.Str != null) Carry.Add(c.Str);
            if (!m["tools"].IsNull)
            {
                Tools = new Dictionary<string, Tool>();
                foreach (var kv in m["tools"].Keys) Tools[kv.Key] = new Tool { At = kv.Value["at"].Str, Inside = kv.Value["inside"].Bool, X = kv.Value["x"].F, Y = kv.Value["y"].F, Z = kv.Value["z"].F };
            }
            foreach (var kv in m["rovers"].Keys) Rovers[kv.Key] = new Rover { X = kv.Value["x"].F, Z = kv.Value["z"].F, Ry = kv.Value["ry"].F, V = kv.Value["v"].F };
            var w = m["waypoint"];
            if (!w.IsNull) Way = new Waypoint { X = w["x"].F, Y = w["y"].F, Z = w["z"].F, Inside = w["inside"].Bool, Tool = w["tool"].Str, N = w["n"].Int };
            var s = m["scene"]; if (s.IsNull) return;
            World = new Scene { Dark = s["dark"].Bool };
            if (!s["dust"].IsNull) World.Dust = Flags(s["dust"]);
            foreach (var kv in s["wheels"].Keys) World.Wheels[kv.Key] = kv.Value.Int;
            if (!s["hull"].IsNull) World.Hull = new Hull { Spot = s["hull"]["spot"].Int, Welded = Flags(s["hull"]["welded"]) };
            if (!s["meteor"].IsNull) World.Meteor = s["meteor"].F;
            foreach (var x in s["samples"].Items)
                World.Samples.Add(new Sample { Id = x["id"].Str, Look = x["look"].Str, At = x["at"].Str, X = x["x"].F, Z = x["z"].F, Slot = x["slot"].Int, Inside = x["inside"].Bool, Cored = x["cored"].Bool });
            for (int i = 0; i < 4; i++) World.Tray[i] = s["tray"][i].Bool;
            World.PortBanked = s["port"]["banked"].Int; World.PortWanted = s["port"]["wanted"].Int;
            World.AssayN = s["port"]["assay"]["n"].Int; World.AssayKind = s["port"]["assay"]["kind"].Str;
            var d = s["drill"];
            if (!d.IsNull) World.Drill = new Drill { At = d["at"].Str, X = d["x"].F, Z = d["z"].F, Ry = d["ry"].F, Left = d["left"].F };
        }

        static bool[] Flags(J a) { var f = new bool[a.Items.Count]; for (int i = 0; i < f.Length; i++) f[i] = a[i].Bool; return f; }
        static void Names(J a, HashSet<string> into)
        {
            foreach (var x in a.Items) if (x.Str != null) into.Add(x.Str);
            foreach (var kv in a.Keys) if (kv.Value.Bool) into.Add(kv.Key);
        }
    }
}
