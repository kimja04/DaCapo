#!/usr/bin/env python3
"""악기 층 모드 곡의 스템에서 음이 나는 시각을 뽑아 화면 효과용 JSON 을 만든다 (ffmpeg 필요, 파이썬 기본 모듈만 씀).

    python3 Tools/make_instrument_notes.py <곡 에셋 이름> Bass=<wav> Piano=<wav> Brass=<wav>

결과: Assets/_Project/Resources/InstrumentFx/<곡 에셋 이름>.json
이 파일이 있는 스테이지에서만 악기별 화면 효과(InstrumentFx)가 켜진다. 드럼은 박에 맞추므로 넣지 않는다.
시각은 음원 파일 처음부터의 초. Brass 는 누르는 동안 빛이 남도록 0.02초마다의 소리 크기(0~9)도 넣는다.
"""
import array
import cmath
import json
import math
import os
import subprocess
import sys

SAMPLE_RATE, HOP = 11025, 128
# 이름: (창 길이, 음 사이 최소 간격(초), 보는 최고 주파수, 문턱 배수)
SETTINGS = {"Bass": (1024, 0.14, 600, 1.5), "Piano": (512, 0.11, 5000, 1.5), "Brass": (512, 0.12, 5000, 1.5)}
WITH_LOUDNESS = {"Brass"}


def fft(a):
    n = len(a)
    j = 0
    for i in range(1, n):
        bit = n >> 1
        while j & bit:
            j ^= bit
            bit >>= 1
        j |= bit
        if i < j:
            a[i], a[j] = a[j], a[i]
    size = 2
    while size <= n:
        w = cmath.exp(-2j * math.pi / size)
        half = size >> 1
        twiddle = [w ** k for k in range(half)]
        for s in range(0, n, size):
            for k in range(half):
                u = a[s + k]
                v = a[s + k + half] * twiddle[k]
                a[s + k] = u + v
                a[s + k + half] = u - v
        size <<= 1
    return a


def analyse(name, path):
    window, gap, top_hz, factor = SETTINGS[name]
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SAMPLE_RATE), "-f", "s16le", "-"],
                         capture_output=True, check=True).stdout
    x = array.array("h", raw)
    hann = [0.5 - 0.5 * math.cos(2 * math.pi * i / window) for i in range(window)]
    bins = min(window // 2, int(top_hz * window / SAMPLE_RATE))
    pad = [0] * (window // 2) + list(x) + [0] * window  # 프레임 i 의 가운데 = i * HOP
    previous, flux, rms = [0.0] * bins, [], []
    for s in range(0, len(x), HOP):
        segment = pad[s:s + window]
        spectrum = fft([complex(segment[i] / 32768 * hann[i]) for i in range(window)])
        magnitude = [math.log1p(50 * abs(spectrum[b])) for b in range(1, bins + 1)]
        flux.append(sum(max(0, m - p) for m, p in zip(magnitude, previous)))
        previous = magnitude
        mid = x[s:s + HOP]
        rms.append(math.sqrt(sum(v * v for v in mid) / max(1, len(mid))) / 32768)

    loud_top = sorted(rms)[int(len(rms) * 0.95)] or 1
    frame = HOP / SAMPLE_RATE
    around = int(0.25 / frame)
    flux_top = sorted(flux)[int(len(flux) * 0.98)]
    times, strengths, last = [], [], -9.0
    for i in range(1, len(flux) - 1):
        local = sorted(flux[max(0, i - around):i + around])
        if flux[i] < local[len(local) // 2] * factor + flux_top * 0.12 or flux[i] != max(flux[max(0, i - 6):i + 7]):
            continue
        t = i * frame
        loud = max(rms[i:i + int(0.1 / frame)] or [0]) / loud_top
        if t - last < gap or loud < 0.12:
            continue
        times.append(round(t, 3))
        strengths.append(round(min(1, 0.35 + 0.65 * loud), 2))
        last = t

    stem = {"name": name, "times": times, "strengths": strengths, "loudness": ""}
    if name in WITH_LOUDNESS:
        step = 0.02
        digits = []
        for n in range(int(len(x) / SAMPLE_RATE / step)):
            a, b = int(n * step / frame), int((n + 1) * step / frame) + 1
            digits.append(str(int(round(min(1, max(rms[a:b] or [0]) / loud_top) * 9))))
        stem["loudness"] = "".join(digits)
    print(name, len(times), "notes", flush=True)
    return stem


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    song = sys.argv[1]
    stems = [analyse(*argument.split("=", 1)) for argument in sys.argv[2:]]
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out = os.path.join(root, "Assets", "_Project", "Resources", "InstrumentFx", song + ".json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8") as f:
        json.dump({"loudnessStep": 0.02, "stems": stems}, f, separators=(",", ":"))
    print("wrote", out, os.path.getsize(out), "bytes")


if __name__ == "__main__":
    main()
