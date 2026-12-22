using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Moonbase
{
    /// <summary>
    /// The one WebSocket to the Moonbase server (client/net.js). It reconnects by itself. Everything it hears is
    /// queued and handed over by Pump(), on the caller's thread.
    /// </summary>
    public sealed class Link : IDisposable
    {
        public enum Status { Connecting, Open, Waiting }   // Waiting: the server said why we cannot sit down yet
        public event Action<GameState> OnState;
        public event Action<J> OnMessage;
        public event Action<byte[]> OnVoice;
        public Status State { get; private set; } = Status.Connecting;
        /// <summary>Why we are waiting: "taken", "nomode", "wrongseat", "kicked", "home", "denied" or null.</summary>
        public string Why { get; private set; }

        readonly Uri uri; readonly string hello;
        readonly ConcurrentQueue<object> heard = new ConcurrentQueue<object>();
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        sealed class Out { public byte[] Data; public WebSocketMessageType Kind; }
        ConcurrentQueue<Out> toSend = new ConcurrentQueue<Out>();
        SemaphoreSlim ready = new SemaphoreSlim(0);
        volatile bool open; int lastN;

        /// <param name="server">https://host or http://host:port. The socket is /ws on it.</param>
        public Link(string server, string role = "astronaut")
        {
            var b = new UriBuilder(server.Trim()); b.Scheme = b.Scheme == "http" || b.Scheme == "ws" ? "ws" : "wss"; b.Path = "/ws";
            uri = b.Uri; hello = Msg.Of("t", "hello", "role", role);
            Task.Run(Run);
        }

        public void Send(string json) { if (open) Queue(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text); }
        public void SendVoice(byte[] pcm) { if (open) Queue(pcm, WebSocketMessageType.Binary); }
        void Queue(byte[] d, WebSocketMessageType k) { toSend.Enqueue(new Out { Data = d, Kind = k }); ready.Release(); }

        /// <summary>Hand over what has arrived. Call once a frame.</summary>
        public void Pump()
        {
            while (heard.TryDequeue(out var o))
            {
                if (o is byte[] voice) { OnVoice?.Invoke(voice); continue; }
                if (o is Status s) { State = s; if (s == Status.Open) { lastN = 0; Why = null; } continue; }
                var m = (J)o; string t = m["t"].Str;
                if (t == "state")
                {
                    int n = m["n"].Int; if (n < lastN) continue; // a delayed copy, older than what we have
                    lastN = n; Why = null; OnState?.Invoke(new GameState(m));
                }
                else if (t == "refused") Why = m["why"].Str ?? "nomode";
                else if (t == "taken" || t == "kicked" || t == "home" || t == "denied") Why = t;
                else OnMessage?.Invoke(m);
            }
        }

        async Task Run()
        {
            var ct = stop.Token;
            while (!ct.IsCancellationRequested)
            {
                bool refused = false;
                using (var ws = new ClientWebSocket())
                using (var gone = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    try
                    {
                        heard.Enqueue(Status.Connecting);
                        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                        using (var slow = CancellationTokenSource.CreateLinkedTokenSource(ct)) { slow.CancelAfter(10000); await ws.ConnectAsync(uri, slow.Token).ConfigureAwait(false); }
                        toSend = new ConcurrentQueue<Out>(); ready = new SemaphoreSlim(0);
                        open = true; heard.Enqueue(Status.Open);
                        Send(hello);
                        var sender = SendAll(ws, toSend, ready, gone.Token);
                        refused = await Listen(ws, ct).ConfigureAwait(false);
                        open = false; gone.Cancel();
                        try { await sender.ConfigureAwait(false); } catch { /* the socket is closing */ }
                        if (refused) { heard.Enqueue(Status.Waiting); try { await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", ct).ConfigureAwait(false); } catch { } }
                    }
                    catch (Exception) when (!ct.IsCancellationRequested) { /* no network, or it dropped: try again */ }
                    catch (Exception) { return; }
                    finally { open = false; gone.Cancel(); }
                }
                heard.Enqueue(refused ? Status.Waiting : Status.Connecting);
                try { await Task.Delay(refused ? 3000 : 1000, ct).ConfigureAwait(false); } catch { return; }
            }
        }

        static async Task SendAll(ClientWebSocket ws, ConcurrentQueue<Out> queue, SemaphoreSlim ready, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await ready.WaitAsync(ct).ConfigureAwait(false);
                if (queue.TryDequeue(out var o)) await ws.SendAsync(new ArraySegment<byte>(o.Data), o.Kind, true, ct).ConfigureAwait(false);
            }
        }

        // Read until the socket closes. True if the server told us to go away for now.
        async Task<bool> Listen(ClientWebSocket ws, CancellationToken ct)
        {
            var buf = new byte[16384];
            using (var all = new MemoryStream())
                while (ws.State == WebSocketState.Open)
                {
                    all.SetLength(0); WebSocketReceiveResult r;
                    do
                    {
                        r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct).ConfigureAwait(false);
                        if (r.MessageType == WebSocketMessageType.Close) return false;
                        all.Write(buf, 0, r.Count);
                    } while (!r.EndOfMessage);
                    if (r.MessageType == WebSocketMessageType.Binary) { heard.Enqueue(all.ToArray()); continue; }
                    J m; try { m = J.Parse(Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length)); } catch (Exception) { continue; }
                    heard.Enqueue(m);
                    string t = m["t"].Str;
                    if (t == "taken" || t == "refused" || t == "home" || t == "kicked" || t == "denied") return true;
                }
            return false;
        }

        public void Dispose() { open = false; stop.Cancel(); }
    }
}
