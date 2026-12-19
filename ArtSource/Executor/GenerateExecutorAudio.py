"""Synthesize the original, sample-free Executor clip bank used by Unity."""

import math
from pathlib import Path
import random
import struct
import wave


DESTINATION = Path(__file__).resolve().parents[2] / "Assets" / "Art" / "Security Route" / "Executor" / "Audio"
RATE = 32000

# Duration, starting and ending frequency, filtered noise, and low oscillator gain.
VOICES = {
    "Start": (1.65, 46, 87, .09, .43),
    "Protocol": (.98, 82, 147, .14, .38),
    "Signal": (.42, 460, 320, .09, .44),
    "Charge": (.82, 78, 358, .07, .29),
    "Release": (.35, 185, 69, .31, .16),
    "Laser": (.62, 420, 119, .20, .20),
    "Volley": (.23, 496, 176, .44, .10),
    "Bomb": (.55, 108, 40, .36, .25),
    "Roll": (.85, 46, 82, .31, .27),
    "Launch": (.35, 91, 188, .42, .18),
    "Step": (.22, 95, 33, .52, .22),
    "Impact": (.73, 83, 27, .56, .45),
    "ArmorHit": (.21, 1160, 455, .33, .13),
    "ReactorHit": (.38, 510, 226, .36, .24),
    "Collapse": (2.28, 179, 35, .29, .45),
    "ReactorLoop": (1.60, 55, 55, .018, .50),
    "RollLoop": (1.30, 40, 40, .18, .52),
    "BeamLoop": (1.20, 110, 110, .06, .22),
}


def render(name, settings, seed):
    duration, start_frequency, end_frequency, noise_gain, bass_gain = settings
    sample_count = int(duration * RATE)
    randomizer = random.Random(seed)
    pcm = bytearray()
    filtered_noise = 0.0
    loop = name.endswith("Loop")
    rising = name in ("Start", "Protocol", "Charge", "Roll")

    for sample in range(sample_count):
        elapsed = sample / RATE
        progress = sample / sample_count
        phase = 2 * math.pi * (
            start_frequency * elapsed
            + (end_frequency - start_frequency) * elapsed * elapsed / (2 * duration)
        )
        bass = math.sin(phase * .5) * bass_gain + math.sin(phase * .999) * .17
        metal = (
            math.sin(phase * 2.013 + 1.4 * math.sin(phase * .19))
            + math.sin(phase * 3.761)
        ) * .075
        filtered_noise = .74 * filtered_noise + .26 * randomizer.uniform(-1, 1)
        noise = (randomizer.uniform(-1, 1) * .39 + filtered_noise * .71) * noise_gain

        if loop:
            fade = min(1, sample / 256, (sample_count - 1 - sample) / 256)
            envelope = fade * (.7 + .24 * math.sin(progress * 8 * math.pi))
        else:
            attack = min(1, progress / (.27 if rising else .033))
            envelope = attack * (1 - progress) ** (.8 if rising else 2.3)

        value = math.tanh((bass + metal + noise) * envelope * 1.35)
        pcm.extend(struct.pack("<h", int(value * 28000)))

    with wave.open(str(DESTINATION / (name + ".wav")), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(pcm)


if __name__ == "__main__":
    DESTINATION.mkdir(parents=True, exist_ok=True)
    for index, (cue, voice) in enumerate(VOICES.items()):
        render(cue, voice, 437041 + index)

