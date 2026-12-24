// KhmerVoice - audio playback on its own thread (Windows MCI, no extra DLLs needed).
using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace KhmerVoice
{
    /// <summary>
    /// Plays MP3/WAV files through winmm MCI on a background STA thread so the
    /// game frame never blocks on file I/O. The game thread owns channel
    /// assignment; the worker only reports when a channel has finished.
    /// </summary>
    internal sealed class AudioEngine : IDisposable
    {
        public const int ChannelCount = 6;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciSendStringW")]
        private static extern int mciSendString(string command, StringBuilder returnValue, int returnLength, IntPtr hwndCallback);

        private readonly BlockingCollection<Action> _queue = new BlockingCollection<Action>();
        private readonly Thread _thread;

        // Written by the worker, read by the game thread.
        private readonly int[] _finished = new int[ChannelCount];
        private readonly int[] _lengthMs = new int[ChannelCount];

        // Worker-thread only.
        private readonly bool[] _active = new bool[ChannelCount];

        public AudioEngine()
        {
            for (int i = 0; i < ChannelCount; i++) _finished[i] = 1;
            _thread = new Thread(Run) { IsBackground = true, Name = "KhmerVoiceAudio" };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
        }

        private static string Alias(int ch) { return "khv" + ch; }

        private static int Send(string cmd) { return mciSendString(cmd, null, 0, IntPtr.Zero); }

        private static string Query(string cmd)
        {
            var sb = new StringBuilder(128);
            return mciSendString(cmd, sb, sb.Capacity, IntPtr.Zero) == 0 ? sb.ToString() : string.Empty;
        }

        public bool IsFinished(int ch) { return Volatile.Read(ref _finished[ch]) == 1; }

        /// <summary>Length of the clip on a channel in ms (0 until it has opened).</summary>
        public int LengthMs(int ch) { return Volatile.Read(ref _lengthMs[ch]); }

        /// <summary>Call from the game thread on a channel where IsFinished is true.</summary>
        public void Play(int ch, string file, int volume)
        {
            Volatile.Write(ref _finished[ch], 0);
            Volatile.Write(ref _lengthMs[ch], 0);
            Post(() =>
            {
                string a = Alias(ch);
                Send("close " + a);
                if (Send("open \"" + file + "\" type mpegvideo alias " + a) != 0)
                {
                    _active[ch] = false;
                    Volatile.Write(ref _finished[ch], 1);
                    return;
                }
                Send("set " + a + " time format milliseconds");
                Send("setaudio " + a + " volume to " + Clamp(volume));
                int len;
                int.TryParse(Query("status " + a + " length"), out len);
                Volatile.Write(ref _lengthMs[ch], len);
                Send("play " + a);
                _active[ch] = true;
            });
        }

        public void SetVolume(int ch, int volume)
        {
            Post(() => { if (_active[ch]) Send("setaudio " + Alias(ch) + " volume to " + Clamp(volume)); });
        }

        public void PauseAll() { Post(() => ForActive(a => Send("pause " + a))); }

        public void ResumeAll() { Post(() => ForActive(a => Send("resume " + a))); }

        public void StopAll() { Post(CloseAll); }

        /// <summary>Stops one channel now (e.g. a phone call that was hung up).</summary>
        public void Stop(int ch)
        {
            Post(() => { Send("close " + Alias(ch)); _active[ch] = false; Volatile.Write(ref _finished[ch], 1); });
        }

        private void ForActive(Action<string> act)
        {
            for (int i = 0; i < ChannelCount; i++) if (_active[i]) act(Alias(i));
        }

        private static int Clamp(int v) { return v < 0 ? 0 : (v > 1000 ? 1000 : v); }

        private void Post(Action a)
        {
            if (!_queue.IsAddingCompleted)
            {
                try { _queue.Add(a); } catch (InvalidOperationException) { }
            }
        }

        private void Run()
        {
            while (!_queue.IsCompleted)
            {
                Action a;
                if (_queue.TryTake(out a, 50))
                {
                    try { a(); } catch { /* never let audio kill the game */ }
                }
                Poll();
            }
            CloseAll();
        }

        private void Poll()
        {
            for (int i = 0; i < ChannelCount; i++)
            {
                if (!_active[i]) continue;
                string mode = Query("status " + Alias(i) + " mode");
                if (mode == "playing" || mode == "paused" || mode == "seeking" || mode == "open") continue;
                Send("close " + Alias(i));
                _active[i] = false;
                Volatile.Write(ref _finished[i], 1);
            }
        }

        private void CloseAll()
        {
            for (int i = 0; i < ChannelCount; i++)
            {
                Send("close " + Alias(i));
                _active[i] = false;
                Volatile.Write(ref _finished[i], 1);
            }
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _thread.Join(1000);
        }
    }
}
