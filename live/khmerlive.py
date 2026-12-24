"""KhmerLive - companion for KhmerVoice's live subtitles.

Receives the English subtitle lines the mod reads from the game (UDP on 127.0.0.1),
translates them to Khmer on this PC and speaks them.

  translation : MiLMMT-46-1B (llama-server, local)  ->  fallback NLLB-200 600M (CTranslate2, local)
  speech      : Meta MMS-TTS Khmer (local)  or  Microsoft edge-tts Khmer (online, --voice edge)

PRIVACY: subtitle text and translations live only in memory. Nothing is written to disk;
the log records only sequence numbers, timings and error types - never any words.
Personal use only (MMS and NLLB are CC-BY-NC, MiLMMT is under Gemma terms).

Started hidden by the mod:  .venv-live\\Scripts\\pythonw.exe live\\khmerlive.py [--voice mms|edge]
"""
import argparse
import asyncio
import collections
import json
import os
import queue
import re
import socket
import subprocess
import sys
import threading
import time
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MODELS = ROOT / "models" / "live"
LLAMA_DIR = MODELS / "llama-b13368"
GGUF = MODELS / "milmmt-1b" / "MiLMMT-46-1B-v1.0.Q4_K_M.gguf"
NLLB = MODELS / "nllb600m-ct2"
MMS = MODELS / "mms-tts-khm"
LOG = ROOT / "live" / "khmerlive.log"

OUT_RATE = 24000
LLAMA_PORT = 8089
CREATE_NO_WINDOW = 0x08000000

_log_lock = threading.Lock()


def log(msg):
    """Timings and status only. Never pass subtitle or translated text here."""
    with _log_lock:
        try:
            with open(LOG, "a", encoding="utf-8") as f:
                f.write(time.strftime("%H:%M:%S ") + msg + "\n")
        except OSError:
            pass


# --------------------------------------------------------------------------- translation

KHMER_RE = re.compile(r"[\u1780-\u17FF]")
LETTER_RE = re.compile(r"[^\W\d_]", re.UNICODE)


def mostly_khmer(s):
    letters = LETTER_RE.findall(s)
    if not letters:
        return False
    return sum(1 for c in letters if KHMER_RE.match(c)) / len(letters) >= 0.6


class Translator:
    def __init__(self, use_llama=True, threads=4):
        self.cache = collections.OrderedDict()   # RAM only
        self.llama = None
        self.llama_ok = False
        self.nllb = None
        self.nllb_tok = None
        self.threads = threads
        if use_llama:
            self._start_llama()

    def _start_llama(self):
        exe = LLAMA_DIR / "llama-server.exe"
        if not exe.exists() or not GGUF.exists():
            log("llama-server or model missing; using NLLB only")
            return
        try:
            self.llama = subprocess.Popen(
                [str(exe), "-m", str(GGUF), "--host", "127.0.0.1", "--port", str(LLAMA_PORT),
                 "-c", "1024", "-np", "1", "-t", str(self.threads), "-ngl", "0", "--log-disable"],
                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, stdin=subprocess.DEVNULL,
                creationflags=CREATE_NO_WINDOW, cwd=str(LLAMA_DIR))
        except OSError as e:
            log(f"llama-server start failed: {type(e).__name__}")
            return
        deadline = time.time() + 90
        while time.time() < deadline:
            if self.llama.poll() is not None:
                log(f"llama-server exited with code {self.llama.returncode}")
                return
            try:
                with urllib.request.urlopen(f"http://127.0.0.1:{LLAMA_PORT}/health", timeout=1) as r:
                    if r.status == 200:
                        self.llama_ok = True
                        log("llama-server ready")
                        return
            except Exception:
                pass
            time.sleep(0.5)
        log("llama-server not ready after 90 s; using NLLB only")

    def _llama(self, text):
        body = json.dumps({
            "prompt": f"Translate this from English to Khmer:\nEnglish: {text}\nKhmer:",
            "temperature": 0, "top_k": 1, "n_predict": 160, "stop": ["\n"], "cache_prompt": True,
        }).encode("utf-8")
        req = urllib.request.Request(f"http://127.0.0.1:{LLAMA_PORT}/completion", data=body,
                                     headers={"Content-Type": "application/json"})
        with urllib.request.urlopen(req, timeout=2.5) as r:
            return json.loads(r.read().decode("utf-8")).get("content", "").strip()

    def _load_nllb(self):
        if self.nllb is not None:
            return
        import ctranslate2
        from transformers import AutoTokenizer
        self.nllb = ctranslate2.Translator(str(NLLB), device="cpu", compute_type="int8",
                                          inter_threads=1, intra_threads=2)
        self.nllb_tok = AutoTokenizer.from_pretrained(str(NLLB), src_lang="eng_Latn")

    def _nllb(self, text):
        self._load_nllb()
        tok = self.nllb_tok
        src = tok.convert_ids_to_tokens(tok.encode(text))
        res = self.nllb.translate_batch([src], target_prefix=[["khm_Khmr"]], beam_size=2, max_decoding_length=128)
        out = res[0].hypotheses[0][1:]
        return tok.decode(tok.convert_tokens_to_ids(out), skip_special_tokens=True).strip()

    def translate(self, text):
        if text in self.cache:
            self.cache.move_to_end(text)
            return self.cache[text], "cache"
        km, how = "", ""
        if self.llama_ok:
            try:
                km, how = self._llama(text), "milmmt"
            except Exception as e:
                log(f"milmmt error {type(e).__name__}")
                km = ""
        if not mostly_khmer(km):
            try:
                km, how = self._nllb(text), "nllb"
            except Exception as e:
                log(f"nllb error {type(e).__name__}")
                km = ""
        if mostly_khmer(km):
            self.cache[text] = km
            if len(self.cache) > 500:
                self.cache.popitem(last=False)
        return km, how

    def close(self):
        if self.llama and self.llama.poll() is None:
            self.llama.kill()


# --------------------------------------------------------------------------- Khmer text for speech

ONES = ["សូន្យ", "មួយ", "ពីរ", "បី", "បួន", "ប្រាំ", "ប្រាំមួយ", "ប្រាំពីរ", "ប្រាំបី", "ប្រាំបួន"]
TENS = {1: "ដប់", 2: "ម្ភៃ", 3: "សាមសិប", 4: "សែសិប", 5: "ហាសិប", 6: "ហុកសិប", 7: "ចិតសិប", 8: "ប៉ែតសិប", 9: "កៅសិប"}
KH_DIGITS = str.maketrans("០១២៣៤៥៦៧៨៩", "0123456789")


def num_to_khmer(n):
    if n < 10:
        return ONES[n]
    if n < 100:
        t, o = divmod(n, 10)
        return TENS[t] + (ONES[o] if o else "")
    for size, word in ((1_000_000, "លាន"), (100_000, "សែន"), (10_000, "ម៉ឺន"), (1000, "ពាន់"), (100, "រយ")):
        if n >= size:
            q, r = divmod(n, size)
            return num_to_khmer(q) + word + (num_to_khmer(r) if r else "")
    return ONES[0]


def speakable(km):
    """MMS only knows Khmer letters: turn numbers into words, drop what it can't read, split into clauses."""
    km = km.translate(KH_DIGITS)
    km = re.sub(r"\d{1,9}", lambda m: num_to_khmer(int(m.group())), km)
    km = km.replace("ៗ", "")            # repetition mark: dropped rather than mis-read
    km = re.sub(r"[A-Za-z]+", " ", km)   # Latin names the voice can't say
    parts = [p.strip() for p in re.split(r"[។?!,៖;:]+", km) if KHMER_RE.search(p)]
    # Split further at spaces (Khmer puts spaces between phrases) into chunks of ~10-24 letters,
    # so the first chunk can play while the next one is being synthesised.
    chunks = []
    for part in parts:
        cur = ""
        for word in part.split():
            if cur and len(cur) + len(word) > 24 and len(cur) >= 10:
                chunks.append(cur)
                cur = word
            else:
                cur = (cur + " " + word).strip() if cur else word
        if cur:
            if chunks and len(cur) < 6:
                chunks[-1] += " " + cur
            else:
                chunks.append(cur)
    return chunks


# --------------------------------------------------------------------------- speech

class Voice:
    def __init__(self, kind):
        self.kind = kind
        if kind == "mms":
            import torch
            from transformers import AutoTokenizer, VitsModel
            torch.set_num_threads(3)
            self.torch = torch
            self.tok = AutoTokenizer.from_pretrained(str(MMS))
            self.model = VitsModel.from_pretrained(str(MMS)).eval()
            self.rate = self.model.config.sampling_rate
            self.say("សួស្តី")   # warm-up

    def say(self, clause, speed=1.0, male=True):
        """Returns int16 PCM bytes at OUT_RATE, mono."""
        import numpy as np
        if self.kind == "edge":
            return self._edge(clause, male)
        inputs = self.tok(clause, return_tensors="pt")
        if inputs["input_ids"].shape[-1] == 0:
            return b""
        with self.torch.inference_mode():
            self.torch.manual_seed(7)
            try:
                wav = self.model(**inputs, speaking_rate=speed).waveform[0].numpy()
            except TypeError:
                self.model.speaking_rate = speed
                wav = self.model(**inputs).waveform[0].numpy()
        return to_pcm(wav, self.rate)

    def _edge(self, clause, male):
        import edge_tts
        import miniaudio

        async def run():
            data = bytearray()
            voice = "km-KH-PisethNeural" if male else "km-KH-SreymomNeural"
            async for chunk in edge_tts.Communicate(clause, voice).stream():
                if chunk["type"] == "audio":
                    data += chunk["data"]
            return bytes(data)

        mp3 = asyncio.run(run())
        if not mp3:
            return b""
        dec = miniaudio.decode(mp3, output_format=miniaudio.SampleFormat.SIGNED16, nchannels=1, sample_rate=OUT_RATE)
        return dec.samples.tobytes()


def to_pcm(wav, rate):
    import numpy as np
    wav = np.asarray(wav, dtype=np.float32)
    if rate != OUT_RATE and len(wav):
        x = np.linspace(0, len(wav) - 1, int(len(wav) * OUT_RATE / rate))
        wav = np.interp(x, np.arange(len(wav)), wav).astype(np.float32)
    peak = float(np.max(np.abs(wav))) if len(wav) else 0.0
    if peak > 0:
        wav = wav / peak * 0.9
    return (wav * 32767).astype("<i2").tobytes()


def phone_filter(pcm):
    """Makes a line sound like it comes through a phone: 300-3400 Hz band, a little compression."""
    import numpy as np
    x = np.frombuffer(pcm, dtype="<i2").astype(np.float32) / 32768.0
    if len(x) == 0:
        return pcm
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1.0 / OUT_RATE)
    gain = np.clip((freqs - 250.0) / 100.0, 0.0, 1.0) * np.clip((3600.0 - freqs) / 300.0, 0.0, 1.0)
    y = np.fft.irfft(spec * gain, n=len(x))
    y = np.tanh(y * 2.2) / np.tanh(2.2)          # soft compression, like a phone line
    peak = float(np.max(np.abs(y))) or 1.0
    y = y / peak * 0.8
    return (y * 32767).astype("<i2").tobytes()


class Player:
    """Plays int16 mono PCM from memory through the default audio device."""

    def __init__(self):
        import miniaudio
        self.buf = bytearray()
        self.lock = threading.Lock()
        self.dev = miniaudio.PlaybackDevice(output_format=miniaudio.SampleFormat.SIGNED16, nchannels=1,
                                            sample_rate=OUT_RATE, buffersize_msec=80)
        gen = self._stream()
        next(gen)
        self.dev.start(gen)

    def _stream(self):
        frames = yield b""
        while True:
            need = frames * 2
            with self.lock:
                out = bytes(self.buf[:need])
                del self.buf[:need]
            if len(out) < need:
                out += b"\x00" * (need - len(out))
            frames = yield out

    def add(self, pcm):
        with self.lock:
            self.buf += pcm

    def seconds_left(self):
        with self.lock:
            return len(self.buf) / 2 / OUT_RATE

    def clear(self):
        with self.lock:
            self.buf.clear()

    def close(self):
        self.dev.close()


# --------------------------------------------------------------------------- main loop

def game_running():
    try:
        out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq GTA5_Enhanced.exe", "/NH"], capture_output=True,
                             text=True, creationflags=CREATE_NO_WINDOW, timeout=5).stdout
        if "GTA5_Enhanced.exe" in out:
            return True
        out = subprocess.run(["tasklist", "/FI", "IMAGENAME eq GTA5.exe", "/NH"], capture_output=True,
                             text=True, creationflags=CREATE_NO_WINDOW, timeout=5).stdout
        return "GTA5.exe" in out
    except Exception:
        return True


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--port", type=int, default=47811)
    ap.add_argument("--voice", choices=["mms", "edge"], default="mms")
    ap.add_argument("--no-llama", action="store_true", help="NLLB only (lighter on the CPU)")
    ap.add_argument("--threads", type=int, default=4)
    args = ap.parse_args()

    # one instance only: whoever holds the port is the companion
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        sock.bind(("127.0.0.1", args.port))
    except OSError:
        return
    sock.settimeout(1.0)

    try:
        import ctypes
        ctypes.windll.kernel32.SetPriorityClass(ctypes.windll.kernel32.GetCurrentProcess(), 0x4000)  # BELOW_NORMAL
    except Exception:
        pass

    log(f"start voice={args.voice}")
    lines = queue.Queue(maxsize=8)
    stop = threading.Event()

    def receiver():
        while not stop.is_set():
            try:
                data, addr = sock.recvfrom(8192)
            except socket.timeout:
                continue
            except OSError:
                continue
            if addr[0] != "127.0.0.1":
                continue
            try:
                msg = json.loads(data.decode("utf-8"))
            except Exception:
                continue
            msg["t"] = time.time()
            try:
                lines.put_nowait(msg)
            except queue.Full:
                try:
                    lines.get_nowait()
                    lines.put_nowait(msg)
                except queue.Empty:
                    pass

    threading.Thread(target=receiver, daemon=True).start()

    translator = Translator(use_llama=not args.no_llama, threads=args.threads)
    voice = Voice(args.voice)
    player = Player()
    log("ready")

    last_game_check, game_seen_missing = time.time(), 0
    try:
        while True:
            now = time.time()
            if now - last_game_check > 10:
                last_game_check = now
                game_seen_missing = 0 if game_running() else game_seen_missing + 1
                if game_seen_missing >= 2:
                    log("game closed; exiting")
                    break
            try:
                msg = lines.get(timeout=0.5)
            except queue.Empty:
                continue
            # keep only the newest line if several are waiting
            while not lines.empty():
                try:
                    msg = lines.get_nowait()
                except queue.Empty:
                    break
            seq = msg.get("seq", -1)
            text = str(msg.get("text", ""))[:400]
            if time.time() - msg["t"] > 6:
                log(f"#{seq} dropped (stale)")
                continue

            t0 = time.time()
            km, how = translator.translate(text)
            t1 = time.time()
            if not km:
                log(f"#{seq} no translation ({how}) in {t1 - t0:.2f}s")
                continue
            clauses = speakable(km)
            if not clauses:
                continue
            # English time budget ~65 ms per character (at least 1.5 s); speed up a little if Khmer is longer
            budget = max(1.5, 0.065 * len(text))
            speed = min(1.35, max(1.0, (0.075 * len(km)) / budget))
            if player.seconds_left() > 2.5:
                player.clear()   # we're behind: drop the rest of the previous line
            male = msg.get("player", "") in ("michael", "franklin", "trevor", "")
            phone = bool(msg.get("phone", False))
            first = True
            for clause in clauses:
                pcm = voice.say(clause, speed, male)
                if not pcm:
                    continue
                if phone:
                    pcm = phone_filter(pcm)
                if not first:
                    player.add(b"\x00" * int(OUT_RATE * 0.15) * 2)
                player.add(pcm)
                if first:
                    log(f"#{seq} {how} {t1 - t0:.2f}s, first audio {time.time() - msg['t']:.2f}s after capture")
                    first = False
    except Exception as e:
        log(f"fatal {type(e).__name__}")
    finally:
        stop.set()
        translator.close()
        try:
            player.close()
        except Exception:
            pass
        log("stop")


if __name__ == "__main__":
    main()
