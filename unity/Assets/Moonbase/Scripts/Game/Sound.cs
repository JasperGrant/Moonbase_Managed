using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Moonbase
{
    /// <summary>Plays the radio's voice on Unity's audio thread.</summary>
    public sealed class Speaker : MonoBehaviour
    {
        public VoiceQueue Queue; int rate = 48000; void Awake() => rate = AudioSettings.outputSampleRate;
        void OnAudioFilterRead(float[] data, int channels) { Queue?.Take(data, channels, rate); }
    }

    /// <summary>Every sound in the game but the voices is made here from tones and noise (Core/Synth.cs): there are no audio files.</summary>
    public sealed class Sound
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); readonly AudioSource[] pool = new AudioSource[20]; int next; readonly AudioSource flat, air, suit, hull, hiss, music; readonly Task<Dictionary<string, float[]>> making; Dictionary<string, float[]> made; readonly Queue<string> left = new Queue<string>();
        float musicGain, musicWant; public bool Ducked, MusicOn = true;

        public Sound(Transform root)
        {
            var r = Look.Node("Sound", root); flat = Source(r, "Flat", false);
            for (int i = 0; i < pool.Length; i++) pool[i] = Source(r, "At_" + i, true);
            making = Task.Run(() => { var all = new Dictionary<string, float[]>(); foreach (var k in Synth.Kinds) all[k] = new Synth().Make(k); foreach (var k in new[] { "static", "air", "leak" }) all["~" + k] = new Synth().Loop(k); return all; });
            air = Source(r, "Loop_Air", false); suit = Source(r, "Loop_Suit", false); hull = Source(r, "Loop_Hull", true); hiss = Source(r, "Loop_Static", false); music = Source(r, "Music", false);
            var theme = Resources.Load<AudioClip>("Audio/theme"); if (theme != null) { music.clip = theme; music.loop = true; music.volume = 0; music.Play(); } // optional: none ships with the game (unity/README.md)
        }
        static AudioSource Source(Transform parent, string name, bool placed)
        {
            var a = Look.Node(name, parent).gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.dopplerLevel = 0; a.spatialBlend = placed ? 1 : 0; a.rolloffMode = AudioRolloffMode.Logarithmic; a.minDistance = 1; a.maxDistance = 80; return a;
        }
        AudioClip Clip(string kind)
        {
            if (clips.TryGetValue(kind, out var c)) return c; if (made == null || !made.TryGetValue(kind, out var a)) return null;
            c = AudioClip.Create(kind, a.Length, 1, Synth.Rate, false); c.SetData(a, 0); return clips[kind] = c;
        }
        public void Play(string kind, float gain = 1) { var c = Clip(kind); if (c != null) flat.PlayOneShot(c, gain); }
        /// <summary>A sound from a place in the world.</summary>
        public void At(string kind, Vector3 at, float gain) { var c = Clip(kind); if (c == null) return; var a = pool[next = (next + 1) % pool.Length]; a.Stop(); a.transform.position = at; a.clip = c; a.volume = gain; a.Play(); }

        /// <summary>room: 1 with the fans running, a faint 0.15 on battery, 0 outside. leak: where a breached hull is heard from.</summary>
        public void Update(float dt, float room, bool suitLeak, Vector3? leak, bool receiving, bool calm)
        {
            if (made == null)
            {
                if (!making.IsCompleted) return; if (making.IsFaulted) { Debug.LogException(making.Exception); made = new Dictionary<string, float[]>(); return; }
                made = making.Result; foreach (var k in made.Keys) if (k[0] != '~') left.Enqueue(k); foreach (var (a, k) in new[] { (air, "~air"), (suit, "~leak"), (hull, "~leak"), (hiss, "~static") }) { a.clip = Clip(k); a.loop = true; a.volume = 0; a.Play(); }
            }
            if (left.Count > 0) Clip(left.Dequeue()); // one a frame, so none of them stutters when first heard
            Toward(air, room * 0.5f, dt * 3); Toward(suit, suitLeak ? 0.09f : 0, dt * 10); Toward(hull, leak != null ? 0.9f : 0, dt * 10); if (leak != null) hull.transform.position = leak.Value; Toward(hiss, receiving ? 0.06f : 0, dt * 20);
            if (music.clip == null) return; musicWant = !MusicOn ? 0 : (calm ? 0.5f : 0.22f) * (Ducked ? 0.3f : 1); musicGain += (musicWant - musicGain) * (1 - Mathf.Exp(-dt * 3)); music.volume = musicGain;
        }
        static void Toward(AudioSource a, float to, float k) => a.volume += (to - a.volume) * Mathf.Min(1, k);
    }

    /// <summary>The push-to-talk radio to Mission Control: the headset's microphone out, their voices in. The server adds the Moon's delay.</summary>
    public sealed class Radio
    {
        const int Rate = 16000, Chunk = 1600; readonly App app; AudioClip mic; int read, micRate; readonly List<float> buffer = new List<float>(); double at; bool asked; float retry; readonly VoiceQueue voice = new VoiceQueue();
        public bool Talking { get; private set; } public bool Receiving { get; private set; } public bool Keyed; public bool MicOk => mic != null;
        public Radio(App app, Transform root) { this.app = app; var go = Look.Node("Radio_Voice", root).gameObject; var a = go.AddComponent<AudioSource>(); a.spatialBlend = 0; a.playOnAwake = false; go.AddComponent<Speaker>().Queue = voice; a.Play(); }
        public void Hear(byte[] pcm) => voice.Put(pcm);
        /// <summary>The other side pressed or let go of their key: a Quindar tone either way.</summary>
        public void Marker(bool on) { Receiving = on; app.Sound.Play(on ? "quindar-in" : "quindar-out"); }
        /// <summary>What the cuff's lamp shows.</summary>
        public string Lamp => Talking ? "tx" : Receiving ? "rx" : Keyed && !MicOk ? "nomic" : "";

        public void Update()
        {
            if (mic == null && Time.unscaledTime > retry) { retry = Time.unscaledTime + 2; Listen(); }
            bool want = Keyed && MicOk; if (want != Talking) { Talking = want; app.Link.Send(Msg.Of("t", "ptt", "on", want)); app.Sound.Play(want ? "keydown" : "keyup"); buffer.Clear(); if (want) read = Microphone.GetPosition(null); }
            app.Sound.Ducked = Talking || Receiving; if (!Talking) return;
            int now = Microphone.GetPosition(null), n = (now - read + mic.samples) % mic.samples; if (n == 0) return; var raw = new float[n * mic.channels]; mic.GetData(raw, read); read = now;
            float step = micRate / (float)Rate; for (at = Math.Max(0, at); at < n; at += step) buffer.Add(raw[(int)at * mic.channels]); at -= n;
            while (buffer.Count >= Chunk) { var b = new byte[Chunk * 2]; for (int i = 0; i < Chunk; i++) { short s = (short)(Mathf.Clamp(buffer[i], -1, 1) * 32767); b[i * 2] = (byte)s; b[i * 2 + 1] = (byte)(s >> 8); } buffer.RemoveRange(0, Chunk); app.Link.SendVoice(b); }
        }
        void Listen()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)) { if (!asked) { asked = true; UnityEngine.Android.Permission.RequestUserPermissions(new[] { UnityEngine.Android.Permission.Microphone, "com.picovr.permission.HAND_TRACKING" }); } return; }
#endif
            if (Microphone.devices.Length == 0) return; mic = Microphone.Start(null, true, 1, Rate); if (mic != null) micRate = mic.frequency; asked = true;
        }
        /// <summary>The headset went to sleep: Android stops the microphone, so start it again on waking.</summary>
        public void Sleep(bool on) { if (on) { Keyed = false; if (Talking) { Talking = false; app.Link.Send(Msg.Of("t", "ptt", "on", false)); } Microphone.End(null); mic = null; } }
    }
}
