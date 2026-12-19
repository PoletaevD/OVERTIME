"""Original MERIDIAN deployment stamp. Python standard library, no samples.
Pass a destination WAV to audition/regenerate without changing project imports.
"""
from math import sin, exp, tau
from pathlib import Path
import random
import struct
import sys
import wave


def render(destination):
    rng = random.Random(31022026)
    rate = 48000
    count = round(rate * .492)
    data = []
    brown = band = prev = 0.0
    for i in range(count):
        t = i / rate
        noise = rng.uniform(-1, 1)
        brown += .07 * (noise - brown)
        band += .36 * (noise - band)
        # High steel staple, pneumatic shutter travel and the second registration strike.
        x = .53 * (band - brown) * exp(-t * 48)
        x += .19 * sin(tau * (1360 * t + 2820 * t * t)) * exp(-t * 31) + .088 * sin(tau * 2230 * t) * exp(-t * 33)
        x += .32 * sin(tau * (113 * t + 8.8 * (1 - exp(-t * 69)))) * exp(-t * 40)
        x += .55 * (band - brown) * exp(-((t - .054) / .032) ** 2)
        for off, level in ((.079, 1.0), (.103, .45), (.129, .182)):
            a = t - off
            if a <= 0:
                continue
            attack = min(1., a * 550)
            drive = .49 * sin(tau * (69 * a + 2.42 * (1 - exp(-a * 76)))) * exp(-a * 16)
            drive += (1.1 * (band - brown) + .22 * (noise - prev)) * exp(-a * 70)
            drive += .23 * sin(tau * 316 * a) * exp(-a * 24) + .165 * sin(tau * 546 * a) * exp(-a * 21)
            drive += .07 * sin(tau * 1116 * a) * exp(-a * 15) + .061 * sin(tau * 1912 * a) * exp(-a * 18)
            x += attack * drive * level
        prev = noise
        x += .05 * brown * exp(-10 * t)
        for delay, amp in ((.027, .142), (.067, .10), (.111, .045)):
            if i > round(rate * delay):
                x += data[i - round(rate * delay)] * amp
        x *= min(1, t / .005, (.492 - t) / .018)
        data.append(x)

    gain = .83 / max(abs(v) for v in data)
    with wave.open(str(destination), "wb") as wav:
        wav.setparams((1, 2, rate, count, "NONE", "not compressed"))
        wav.writeframes(b"".join(struct.pack("<h", round(32767 * gain * v)) for v in data))


if __name__ == "__main__":
    if len(sys.argv) != 2 or Path(sys.argv[1]).suffix.lower() != ".wav":
        sys.exit("Usage: python Dispatch.py output.wav")
    render(Path(sys.argv[1]))
