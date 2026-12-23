#!/usr/bin/env python3
"""여름 주파수 1장. Python 표준 라이브러리로 네 WAV를 다시 만든다."""

import random
import sys
import wave
from array import array
from math import exp, sin, tau
from pathlib import Path

RATE = 44100
OUT = Path(__file__).resolve().parents[1] / "assets" / "audio"


def write(name, samples, peak_db):
    gain = 32767 * 10 ** (peak_db / 20) / max(map(abs, samples))
    frames = array("h", (round(value * gain) for value in samples))
    if sys.byteorder != "little":
        frames.byteswap()
    with wave.open(str(OUT / name), "wb") as wav:
        wav.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
        wav.writeframes(frames.tobytes())


def band(rng, length, low, high):
    """두 저역 통과 필터의 차. 직전 주기의 꼬리를 먼저 통과시켜 경계를 잇는다."""
    noise = [rng.random() * 2 - 1 for _ in range(length)]
    slow = 1 - exp(-tau * low / RATE)
    fast = 1 - exp(-tau * high / RATE)
    a = b = c = 0.0
    for i in range(-min(length, RATE // 5), length):
        a += slow * (noise[i] - a)
        b += fast * (noise[i] - b)
        c += fast * (b - a - c)
        if i >= 0:
            yield c


def key(track, time, midi, volume):
    """펠트로 누른 피아노. 두 현의 떨림과 해머의 짧은 울림을 섞는다."""
    start = round(time * RATE)
    frequency = 440 * 2 ** ((midi - 69) / 12)
    for i in range(6 * RATE):
        t = i / RATE
        phase = tau * frequency * t
        body = 0.55 * sin(phase) + 0.45 * sin(phase * 1.00145)
        attack = 0.33 * sin(phase * 2.0005) + 0.13 * sin(phase * 3.002)
        sample = body * exp(-1.04 * t) + attack * exp(-2.4 * t)
        sample += 0.09 * sin(phase * 4.005) * exp(-10 * t)
        envelope = (1 - exp(-100 * t)) * min(1, (6 - t) * 2)
        track[(start + i) % len(track)] += volume * sample * envelope


def shore():
    rng = random.Random(1079)
    n = 24 * RATE
    piano = [0.0] * n
    # Dmaj9, A/C#, Bm7, Gmaj9. 다음 소절로 넘어가는 여운도 첫머리로 돌아온다.
    for note in [
        (0.71, 50, 0.44), (0.81, 57, 0.26), (1.49, 64, 0.45),
        (2.30, 66, 0.39), (3.01, 73, 0.32), (4.56, 69, 0.26),
        (6.72, 49, 0.36), (6.85, 57, 0.24), (7.52, 64, 0.33),
        (9.04, 71, 0.26), (9.80, 69, 0.21),
        (12.73, 47, 0.43), (12.82, 54, 0.27), (13.48, 62, 0.38),
        (14.22, 66, 0.32), (15.06, 69, 0.30), (16.51, 66, 0.25),
        (18.73, 43, 0.37), (18.86, 50, 0.25), (19.49, 59, 0.29),
        (20.31, 66, 0.29), (21.00, 69, 0.27), (22.48, 64, 0.22),
    ]:
        key(piano, *note)

    track = piano.copy()
    for delay, strength in [(0.051, 0.14), (0.137, 0.1), (0.294, 0.07), (0.457, 0.05)]:
        offset = round(delay * RATE)
        for i in range(n):
            track[i] += piano[i - offset] * strength

    # 먼 파도, 물이 부서지는 소리, 뒤늦게 밀려오는 포말을 독립적으로 합성한다.
    for low, high, lag, gain in [(48, 290, 0, 0.86), (235, 1250, 0.54, 0.32), (900, 4300, 1, 0.09)]:
        for i, noise in enumerate(band(rng, n, low, high)):
            phase = tau * (i / RATE - lag) / 24
            swell = 0.5 + 0.5 * sin(3 * phase + 0.55 * sin(2 * phase))
            ripple = 1 + 0.12 * sin(13 * phase) + 0.05 * sin(37 * phase)
            track[i] += noise * gain * (0.31 + swell ** 2) * ripple
    return track


def reply():
    """답장이 왔어요. 세 박자의 전자 피아노와 높은 글로켄슈필을 포갠 감상용 소품."""
    beat = 2 / 3
    size = round(24 * beat * RATE)
    track = [0.0] * size
    # 한 마디마다 낮은 현, 왼손, 오른손 순으로 들어온다. 마지막 마디의 꼬리를 첫 마디에 잇는다.
    chords = [
        (43, 62, 66), (45, 61, 64), (42, 57, 64), (47, 62, 66),
        (40, 59, 62), (45, 62, 64), (38, 57, 61), (38, 57, 64),
    ]
    for i, (low, mid, high) in enumerate(chords):
        key(track, beat * i * 3, low, 0.4)
        key(track, beat * (i * 3 + 1.01), mid, 0.21)
        key(track, beat * (i * 3 + 2.03), high, 0.19)

    for when, midi, velocity in [
        (0.02, 71, 0.23), (1.5, 74, 0.26), (2, 76, 0.2),
        (3.04, 73, 0.29), (5.5, 69, 0.17), (6.03, 71, 0.21),
        (7.49, 69, 0.19), (8.02, 66, 0.2), (9.03, 62, 0.28),
        (11.5, 66, 0.14), (12, 67, 0.28), (13.47, 71, 0.24),
        (14, 74, 0.21), (15, 76, 0.27), (16.46, 73, 0.24),
        (17, 69, 0.2), (18.04, 74, 0.32), (21.52, 69, 0.14),
        (22.04, 66, 0.18), (23, 69, 0.17),
    ]:
        start = round(when * beat * RATE)
        freq = 440 * 2 ** ((midi - 69) / 12)
        for i in range(RATE * 3):
            t = i / RATE
            phase = t * tau * freq
            body = (sin(phase) + 0.35 * sin(phase * 0.998)) * exp(-1.75 * t)
            ring = (sin(phase * 3.98) + 0.25 * sin(phase * 6.03)) * exp(-7 * t)
            env = (1 - exp(-225 * t)) * min(1, (3 - t) * 6)
            track[(start + i) % size] += (body + 0.19 * ring) * velocity * env
    dry = track.copy()
    for delay, strength in [(0.08, 0.16), (0.15, 0.1), (beat / 2, 0.12), (beat, 0.06)]:
        offset = round(delay * RATE)
        for i in range(size):
            track[i] += dry[i - offset] * strength
    return track


def tune():
    """다이얼이 두 반송파를 지나가고, 잡음이 잦아든다."""
    n = round(1.06 * RATE)
    result = []
    phase = 0.0
    for i, noise in enumerate(band(random.Random(87), n, 410, 3960)):
        t = i / RATE
        detuning = min(abs(t - 0.28), abs(t - 0.78))
        phase += tau * (205 + 5400 * detuning) / RATE
        tone = sin(phase) * 0.18 * exp(-85 * detuning ** 2)
        static = noise * (1 - 0.90 * exp(-175 * detuning ** 2))
        result.append((static + tone) * min(1, 41 * t, 12 * (n - 1 - i) / RATE))
    return result


def mic():
    """토글의 스프링, 두 접점, 케이스의 짧은 잔향."""
    n = round(0.19 * RATE)
    result = [0.0] * n
    rng = random.Random(22)
    for delay, pitch, gain in [(0.006, 960, 0.46), (0.041, 525, 1), (0.046, 731, 0.36)]:
        offset = round(delay * RATE)
        for i, noise in enumerate(band(rng, n - offset, 910, 7500)):
            t = i / RATE
            snap = (noise * 2 + sin(tau * pitch * t)) * exp(-375 * t)
            body = sin(tau * 212 * t) * 0.3 * exp(-69 * t)
            result[i + offset] += gain * (snap + body) * min(1, t * 4000)
    return result


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    write("shore.wav", shore(), -10)
    write("tune.wav", tune(), -9)
    write("mic.wav", mic(), -5)
    write("reply.wav", reply(), -11)
