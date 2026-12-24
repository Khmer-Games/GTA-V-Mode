"""Makes phone-line copies of the call clips, for KhmerVoice's phone calls.

For the lines heard through the phone (the emergency operators and the people you call), it writes
KhmerVoice/voices/<voice>/phone/<category>_<n>.wav: the mp3 squeezed into the 300-3400 Hz phone band with a
little compression, so it sounds like a phone line. The mod plays these WAV files during calls.

Run after tools/generate_voices.py, with the Python that has miniaudio and numpy (the live-translate venv):
    .venv-live\\Scripts\\python.exe tools\\make_phone_clips.py
Only missing or outdated WAVs are made. Personal voice clones are skipped (they are never shared).
"""
import sys
import wave
from pathlib import Path

import miniaudio
import numpy as np

ROOT = Path(__file__).resolve().parent.parent
VOICES = ROOT / "KhmerVoice" / "voices"
RATE = 22050
PHONE_CATEGORIES = ("operator_police", "operator_ambulance", "operator_fire", "phone_answer", "phone_chat", "phone_bye", "boss")


def phone_band(x):
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1.0 / RATE)
    gain = np.clip((freqs - 250.0) / 100.0, 0.0, 1.0) * np.clip((3600.0 - freqs) / 300.0, 0.0, 1.0)
    y = np.fft.irfft(spec * gain, n=len(x))
    y = np.tanh(y * 2.2) / np.tanh(2.2)
    peak = float(np.max(np.abs(y))) or 1.0
    return y / peak * 0.8


def convert(src: Path, dst: Path):
    dec = miniaudio.decode_file(str(src), output_format=miniaudio.SampleFormat.SIGNED16, nchannels=1, sample_rate=RATE)
    x = np.frombuffer(dec.samples.tobytes(), dtype="<i2").astype(np.float32) / 32768.0
    if len(x) == 0:
        return False
    y = phone_band(x)
    dst.parent.mkdir(parents=True, exist_ok=True)
    tmp = dst.with_suffix(".part")
    with wave.open(str(tmp), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes((y * 32767).astype("<i2").tobytes())
    tmp.replace(dst)
    return True


def main():
    made = skipped = failed = 0
    for voice in sorted(p for p in VOICES.iterdir() if p.is_dir()):
        if "somleng" in voice.name.lower():
            continue   # personal voice clones: never processed for sharing
        for mp3 in sorted(voice.glob("*.mp3")):
            cat = mp3.stem.rsplit("_", 1)[0]
            if cat not in PHONE_CATEGORIES:
                continue
            dst = voice / "phone" / (mp3.stem + ".wav")
            if dst.exists() and dst.stat().st_mtime >= mp3.stat().st_mtime:
                skipped += 1
                continue
            try:
                if convert(mp3, dst):
                    made += 1
            except Exception as e:
                failed += 1
                print(f"  FAILED {voice.name}/{mp3.name}: {type(e).__name__}")
    print(f"Done: {made} new, {skipped} up to date, {failed} failed -> {VOICES}")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
