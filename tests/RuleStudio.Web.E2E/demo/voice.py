"""Speaks demo/narration.json with Kokoro, on this computer: one WAV file per step, and their lengths.

Run it with the Python of a separate environment that has `kokoro` and `soundfile` (docs/demo/README.md).
Nothing here is a dependency of the project.

    python voice.py <narration.json> <output folder>
    python voice.py <narration.json> --sample <file.wav>
"""
import json
import os
import pathlib
import sys
import warnings

warnings.filterwarnings("ignore")
os.environ.setdefault("HF_HUB_DISABLE_TELEMETRY", "1")

import numpy as np
import soundfile
from kokoro import KPipeline

RATE = 24000
VOICE = os.environ.get("DEMO_VOICE", "af_heart")

pipeline = KPipeline(lang_code="a", repo_id="hexgrad/Kokoro-82M")


def speak(text):
    parts = [np.asarray(result.audio) for result in pipeline(text, voice=VOICE, speed=1.0)]
    return np.concatenate(parts)


steps = json.loads(pathlib.Path(sys.argv[1]).read_text(encoding="utf-8"))
if sys.argv[2] == "--sample":
    first = steps[1]["speech"].split(". ")[0]
    audio = speak(f"{steps[0]['speech']} {first}.")
    soundfile.write(sys.argv[3], audio, RATE)
    print(f"sample: {len(audio) / RATE:.1f} s")
else:
    folder = pathlib.Path(sys.argv[2])
    folder.mkdir(parents=True, exist_ok=True)
    seconds = {}
    for step in steps:
        audio = speak(step["speech"])
        soundfile.write(folder / f"{step['id']}.wav", audio, RATE)
        seconds[step["id"]] = round(len(audio) / RATE, 3)
    (folder / "durations.json").write_text(json.dumps(seconds, indent=2), encoding="utf-8")
    print(f"{len(seconds)} segments, {sum(seconds.values()):.0f} s of speech")
