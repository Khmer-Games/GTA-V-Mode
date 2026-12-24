"""Self-test for khmerlive: translate and speak a few test sentences written for this test
(not game dialogue), report timings, and save the audio to voice_work/live_selftest/."""
import sys
import time
import wave
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import khmerlive as kl  # noqa: E402

SENTENCES = [
    "Hello, how are you today?",
    "Get in the car, we have to go now.",
    "I told you there were 25 guards at the gate.",
    "Don't worry, everything is going to be fine.",
]


def main():
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    out = kl.ROOT / "voice_work" / "live_selftest"
    out.mkdir(parents=True, exist_ok=True)

    t = time.time()
    tr = kl.Translator(use_llama=True)
    print(f"translator ready in {time.time() - t:.1f}s (MiLMMT via llama-server: {tr.llama_ok})")
    t = time.time()
    voice = kl.Voice("mms")
    print(f"MMS voice ready in {time.time() - t:.1f}s")

    try:
        for i, s in enumerate(SENTENCES):
            t = time.time()
            km, how = tr.translate(s)
            t_tr = time.time() - t
            # also time the NLLB fallback on the same sentence
            t = time.time()
            try:
                nl = tr._nllb(s)
            except Exception as e:
                nl = f"<nllb error {type(e).__name__}>"
            t_nl = time.time() - t
            clauses = kl.speakable(km)
            t = time.time()
            parts, t_first = [], None
            for c in clauses:
                parts.append(voice.say(c, 1.2))
                if t_first is None:
                    t_first = time.time() - t
            pcm = b"".join(parts)
            t_tts = time.time() - t
            print(f"  first chunk ready after {t_first:.2f}s")
            secs = len(pcm) / 2 / kl.OUT_RATE
            with wave.open(str(out / f"line{i + 1}.wav"), "wb") as w:
                w.setnchannels(1)
                w.setsampwidth(2)
                w.setframerate(kl.OUT_RATE)
                w.writeframes(pcm)
            print(f"\n[{i + 1}] {s}\n  {how}: {km}   ({t_tr:.2f}s)\n  nllb  : {nl}   ({t_nl:.2f}s)"
                  f"\n  speech: {len(clauses)} clause(s), {secs:.1f}s of audio made in {t_tts:.2f}s")
    finally:
        tr.close()


if __name__ == "__main__":
    main()
