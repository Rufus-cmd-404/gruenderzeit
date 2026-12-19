"""Erzeugt Schleifen-Sounds: Umgebung (selbst berechnet) und Motor-Leerlauf (aus dem Paket TransportSounds).
Aufruf im Projektordner: python Tools/make_sounds.py"""
import wave
import numpy as np


def save(path, x, rate):
    x = np.clip(x, -1, 1)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes((x * 32000).astype("<i2").tobytes())


def loop(x, fade):
    """Überblendet das Ende in den Anfang, damit die Schleife nicht knackt."""
    t = np.linspace(0, np.pi / 2, fade)
    body = x[:-fade].copy()
    body[:fade] = body[:fade] * np.sin(t) + x[-fade:] * np.cos(t)
    return body


def noise(rng, n, rate, lo, hi):
    spec = np.fft.rfft(rng.standard_normal(n))
    f = np.fft.rfftfreq(n, 1 / rate)
    spec *= np.exp(-((np.log(np.maximum(f, 1)) - np.log((lo * hi) ** .5)) / (np.log(hi / lo) / 2)) ** 2)
    x = np.fft.irfft(spec, n)
    return x / np.abs(x).max()


def ambience():
    rate, sec, fade = 32000, 26, 2
    rng = np.random.default_rng(7)
    n = rate * sec
    t = np.arange(n) / rate
    x = .10 * noise(rng, n, rate, 60, 250) + .035 * noise(rng, n, rate, 400, 2500) * (1 + .6 * np.sin(2 * np.pi * t / 8.7))
    for bird in range(4):
        base, vol, at = rng.uniform(2600, 4600), rng.uniform(.04, .10), rng.uniform(0, 3)
        while at < sec - 2:
            for _ in range(rng.integers(2, 7)):
                d = rng.uniform(.05, .13); m = int(d * rate); s = int(at * rate)
                u = np.linspace(0, 1, m)
                freq = base * (1 + rng.uniform(-.22, .22) * u + .05 * np.sin(2 * np.pi * rng.uniform(1, 3) * u))
                if s + m < n: x[s:s + m] += vol * np.sin(2 * np.pi * np.cumsum(freq) / rate) * np.sin(np.pi * u) ** 2
                at += d + rng.uniform(.03, .10)
            at += rng.uniform(1.5, 5)
    save("Assets/Audio/ambience_town.wav", loop(x, fade * rate), rate)


def engine():
    src = "Assets/ThirdParty/TransportSounds/2CV6EngineWarming.wav"
    with wave.open(src) as w:
        rate = w.getframerate(); x = np.frombuffer(w.readframes(w.getnframes()), "<i2") / 32768
    win = int(3.0 * rate)
    best = min(range(0, len(x) - win, rate // 10),
               key=lambda i: (lambda r: r.std() / max(r.mean(), .02))(np.array([np.sqrt((p ** 2).mean()) for p in np.array_split(x[i:i + win], 24)])))
    y = loop(x[best:best + win], int(.4 * rate))
    y = y / np.abs(y).max() * .8
    save("Assets/ThirdParty/TransportSounds/EngineLoop.wav", y, rate)
    print("Motor-Schleife ab %.1f s von %.1f s" % (best / rate, len(x) / rate))


ambience()
engine()
