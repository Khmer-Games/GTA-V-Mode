"""Generate Khmer voice lines for the KhmerVoice GTA V mod.

Reads KhmerVoice/phrases.tsv and writes one MP3 per phrase per voice to
KhmerVoice/voices/<voice>/<category>_<n>.mp3 using Microsoft's Khmer neural
voices (km-KH-PisethNeural = male, km-KH-SreymomNeural = female) via edge-tts.

    pip install edge-tts
    python tools/generate_voices.py            # only missing files
    python tools/generate_voices.py --force    # regenerate everything

You can also drop your own recorded MP3s into the voice folders using the same
file names; the mod plays whatever is there.
"""
import argparse
import asyncio
import sys
from pathlib import Path

import edge_tts

ROOT = Path(__file__).resolve().parent.parent
MOD_DIR = ROOT / "KhmerVoice"
PHRASES = MOD_DIR / "phrases.tsv"
VOICES_DIR = MOD_DIR / "voices"

MALE = "km-KH-PisethNeural"
FEMALE = "km-KH-SreymomNeural"

# Several variants per gender so a crowd does not all sound like one person.
# name: (voice, rate, pitch)
VOICES = {
    "male_a": (MALE, "+0%", "+0Hz"),
    "male_b": (MALE, "+8%", "-14Hz"),
    "male_c": (MALE, "-6%", "+10Hz"),
    "female_a": (FEMALE, "+0%", "+0Hz"),
    "female_b": (FEMALE, "+6%", "+12Hz"),
    "female_c": (FEMALE, "-5%", "-10Hz"),
}


def load_phrases():
    counts = {}
    phrases = []
    for line in PHRASES.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        parts = line.split("\t")
        if len(parts) < 2:
            continue
        cat = parts[0].strip().lower()
        counts[cat] = counts.get(cat, 0) + 1
        phrases.append((cat, counts[cat], parts[1].strip()))
    return phrases


async def make(text, voice, rate, pitch, out: Path):
    tmp = out.with_suffix(".part")
    await edge_tts.Communicate(text, voice, rate=rate, pitch=pitch).save(str(tmp))
    tmp.replace(out)


async def main(force: bool, only: set, jobs: int = 4):
    phrases = load_phrases()
    if not phrases:
        sys.exit(f"No phrases found in {PHRASES}")
    sem = asyncio.Semaphore(max(1, jobs))
    done = skipped = failed = 0

    async def job(name, cat, idx, text):
        nonlocal done, skipped, failed
        voice, rate, pitch = VOICES[name]
        out = VOICES_DIR / name / f"{cat}_{idx}.mp3"
        if out.exists() and not force:
            skipped += 1
            return
        out.parent.mkdir(parents=True, exist_ok=True)
        async with sem:
            for attempt in range(3):
                try:
                    await make(text, voice, rate, pitch, out)
                    done += 1
                    print(f"  {name}/{out.name}  {text}")
                    return
                except Exception as e:  # network hiccups
                    if attempt == 2:
                        failed += 1
                        print(f"  FAILED {name}/{out.name}: {e}")
                    await asyncio.sleep(1.5)

    names = [n for n in VOICES if not only or n in only]
    await asyncio.gather(*(job(n, c, i, t) for n in names for (c, i, t) in phrases))
    print(f"\nDone: {done} new, {skipped} already there, {failed} failed -> {VOICES_DIR}")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--force", action="store_true", help="regenerate existing files")
    ap.add_argument("--voice", action="append", default=[], help="only this voice (repeatable)")
    ap.add_argument("--jobs", type=int, default=4, help="parallel requests (lower it if many fail)")
    args = ap.parse_args()
    asyncio.run(main(args.force, set(args.voice), args.jobs))
