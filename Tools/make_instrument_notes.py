#!/usr/bin/env python3
"""악기 층 모드 곡의 스템에서 음이 나는 시각을 뽑아 화면 효과용 JSON 을 만든다 (ffmpeg 필요, 파이썬 기본 모듈만 씀).

    python3 Tools/make_instrument_notes.py <곡 에셋 이름> Bass=<wav> Piano=<wav> [Brass=<wav>]
        [Drums=<wav> --bpm=120 --downbeat=68.46 --drum-offset=0]

Drums= 는 박 정보가 없는 곡(Free Tempo)에만 준다: 드럼(+베이스)에서 박 위치를 뽑아 넣는다. --bpm 은 곡 에셋의 값,
--downbeat 는 마디 첫 박인 자리(곡 에셋의 Loop Start Seconds), --drum-offset 은 드럼 스템의 Start Offset Seconds.
박이 일정한 곡은 곡 에셋의 BPM 으로 맞추므로 넣지 않는다.

결과: Assets/_Project/Resources/InstrumentFx/<곡 에셋 이름>.json
이 파일이 있는 스테이지에서만 악기별 화면 효과(InstrumentFx)가 켜진다.
시각은 음원 파일 처음부터의 초. Brass 는 누르는 동안 빛이 남도록 0.02초마다의 소리 크기(0~9)도 넣는다.
"""
import array
import cmath
import json
import math
import os
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor

SAMPLE_RATE, HOP = 11025, 128
# 이름: (창 길이, 음 사이 최소 간격(초), 보는 최고 주파수, 문턱 배수)
SETTINGS = {"Bass": (1024, 0.14, 600, 1.5), "Piano": (512, 0.11, 5000, 1.5), "Brass": (512, 0.12, 5000, 1.5)}
WITH_LOUDNESS = {"Brass"}
FAST_BPM = 160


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


def spectral(path, window, top_hz):
    """HOP 마다의 (소리가 새로 시작하는 정도, 소리 크기). 그리고 전체 샘플 수"""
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
    return flux, rms, len(x)


def analyse(name, path):
    window, gap, top_hz, factor = SETTINGS[name]
    flux, rms, samples = spectral(path, window, top_hz)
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
        for n in range(int(samples / SAMPLE_RATE / step)):
            a, b = int(n * step / frame), int((n + 1) * step / frame) + 1
            digits.append(str(int(round(min(1, max(rms[a:b] or [0]) / loud_top) * 9))))
        stem["loudness"] = "".join(digits)
    print(name, len(times), "notes", flush=True)
    return stem


def envelope(flux):
    """주변 평균보다 튀는 부분만 남기고 크기를 맞춘다"""
    around = int(0.2 * SAMPLE_RATE / HOP)
    total = [0.0]
    for v in flux:
        total.append(total[-1] + v)
    out = []
    for i, v in enumerate(flux):
        a, b = max(0, i - around), min(len(flux), i + around)
        out.append(max(0.0, v - (total[b] - total[a]) / (b - a)))
    mean = sum(out) / len(out)
    spread = math.sqrt(sum((v - mean) ** 2 for v in out) / len(out)) or 1
    return [v / spread for v in out]


def local_periods(env, around):
    """2초마다 앞뒤 8초의 자기상관으로 그 자리의 박 간격(프레임)을 잰다. 템포가 흔들려도 따라간다"""
    frame = HOP / SAMPLE_RATE
    step, half = int(2 / frame), int(4 / frame)
    lags = range(int(around * 0.88), int(around * 1.12) + 2)
    found = []
    for center in range(0, len(env), step):
        part = env[max(0, center - half):center + half]

        def score(lag):
            return sum(x * y for x, y in zip(part, part[lag:])) * (1 - 0.6 * abs(lag / around - 1))

        found.append(max(lags, key=score))
    smooth = [sorted(found[max(0, i - 3):i + 4])[len(found[max(0, i - 3):i + 4]) // 2] for i in range(len(found))]
    return [smooth[min(len(smooth) - 1, int(i / step + 0.5))] for i in range(len(env))]


def track(env, periods, tightness=100.0):
    """박 간격을 지키면서 소리가 시작하는 자리를 잇는 가장 좋은 박 열 (동적 계획법)"""
    total, back = [0.0] * len(env), [-1] * len(env)
    for i, value in enumerate(env):
        period = periods[i]
        best, best_from = None, -1
        for j in range(max(0, i - int(period * 2)), i - int(period * 0.5)):
            score = total[j] - tightness * math.log((i - j) / period) ** 2
            if best is None or score > best:
                best, best_from = score, j
        total[i] = value + (best if best is not None else 0.0)
        back[i] = best_from
    tail = max(0, len(env) - int(periods[-1] * 2))
    i = max(range(tail, len(env)), key=total.__getitem__)
    beats = []
    while i >= 0:
        beats.append(i)
        i = back[i]
    return beats[::-1]


def beat_stem(drum_path, bass_path, bpm, downbeat, offset):
    drum_flux, drum_rms, _ = spectral(drum_path, 512, 5000)
    bass_flux = spectral(bass_path, 1024, 600)[0] if bass_path else None
    return beats_from(drum_flux, drum_rms, bass_flux, bpm, downbeat, offset)


def beats_from(drum_flux, drum_rms, bass_flux, bpm, downbeat, offset, tightness=400.0):
    frame = HOP / SAMPLE_RATE
    shift = int(round(offset / frame))
    env = envelope(drum_flux)
    if bass_flux:  # 재즈의 워킹 베이스는 박마다 한 음이라 박을 잡는 데 도움이 된다
        bass = envelope(bass_flux)
        env = [v + (bass[i - shift] if 0 <= i - shift < len(bass) else 0.0) for i, v in enumerate(env)]
    env = [0.25 * env[max(0, i - 1)] + 0.5 * v + 0.25 * env[min(len(env) - 1, i + 1)] for i, v in enumerate(env)]
    beats = track(env, local_periods(env, 60.0 / bpm / frame), tightness)
    times = [b * frame for b in beats]
    first = min(range(len(times)), key=lambda n: abs(times[n] - offset - downbeat))
    loud_top = sorted(drum_rms)[int(len(drum_rms) * 0.95)] or 1
    reach = int(0.15 / frame)
    kept, strengths = [], []
    for n, b in enumerate(beats):
        if max(drum_rms[max(0, b - reach):b + reach] or [0]) / loud_top < 0.08:
            continue  # 드럼이 쉬는 자리
        if bpm > FAST_BPM and (n - first) % 2:
            continue  # 빠른 곡은 두 박에 한 번만 (링이 겹쳐 어지럽지 않게)
        kept.append(round(times[n], 3))
        strengths.append(1.0 if (n - first) % 4 == 0 else 0.5)
    gaps = sorted(b - a for a, b in zip(times, times[1:]))
    print("Drums", len(kept), "beats, 간격 중앙값 %.3f초 (BPM %.1f), 5~95%% %.3f~%.3f초" %
          (gaps[len(gaps) // 2], 60 / gaps[len(gaps) // 2], gaps[len(gaps) // 20], gaps[len(gaps) * 19 // 20]), flush=True)
    return {"name": "Drums", "times": kept, "strengths": strengths, "loudness": ""}


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    song = sys.argv[1]
    options = dict(a[2:].split("=", 1) for a in sys.argv[2:] if a.startswith("--"))
    paths = dict(a.split("=", 1) for a in sys.argv[2:] if not a.startswith("--"))
    drums = paths.pop("Drums", None)
    with ProcessPoolExecutor() as pool:
        jobs = [pool.submit(analyse, name, path) for name, path in paths.items()]
        if drums:
            jobs.append(pool.submit(beat_stem, drums, paths.get("Bass"), float(options["bpm"]),
                                    float(options.get("downbeat", 0)), float(options.get("drum-offset", 0))))
        stems = [job.result() for job in jobs]
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out = os.path.join(root, "Assets", "_Project", "Resources", "InstrumentFx", song + ".json")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, "w", encoding="utf-8") as f:
        json.dump({"loudnessStep": 0.02, "stems": stems}, f, separators=(",", ":"))
    print("wrote", out, os.path.getsize(out), "bytes")


if __name__ == "__main__":
    main()
