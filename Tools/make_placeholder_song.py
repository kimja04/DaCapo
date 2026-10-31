#!/usr/bin/env python3
"""임시 곡(PlaceholderSong.wav)을 만드는 스크립트.

16박, 96BPM = 정확히 10초. 박마다 서로 다른 음(멜로디)이 나서 조각을 구분해서 들을 수 있다.
진짜 곡이 정해지기 전까지 소리 기능을 확인하기 위한 용도이며, 곡이 정해지면
StageData의 Song 칸에 곡 파일을 넣기만 하면 된다. (이 파일은 지워도 게임에 영향 없음)

사용법:  python3 Tools/make_placeholder_song.py
"""
import math
import os
import struct
import wave

SR = 44100
BPM = 96
BEATS = 16
BEAT = 60.0 / BPM
TOTAL = int(round(SR * BEAT * BEATS))

# 박마다 한 음 (A 마이너 펜타토닉 느낌). 16박 = 16음
MELODY = [
    440.00, 523.25, 659.25, 587.33,
    523.25, 440.00, 698.46, 659.25,
    783.99, 659.25, 523.25, 587.33,
    659.25, 587.33, 493.88, 440.00,
]
# 4박마다 바뀌는 낮은 음 (Am - F - C - G)
BASS = [110.00, 87.31, 130.81, 98.00]

buf = [0.0] * TOTAL


def add_bell(start_beat, freq, amp):
    """종소리 같은 음: 기본음 + 배음, 빠르게 올라가고 서서히 줄어듦"""
    s = int(start_beat * BEAT * SR)
    n = int(BEAT * SR)
    for i in range(n):
        if s + i >= TOTAL:
            break
        t = i / SR
        env = min(1.0, i / (0.008 * SR)) * math.exp(-t * 3.2)
        v = (
            math.sin(2 * math.pi * freq * t)
            + 0.30 * math.sin(2 * math.pi * freq * 2 * t)
            + 0.12 * math.sin(2 * math.pi * freq * 3 * t)
        )
        buf[s + i] += amp * env * v


def add_pad(start_beat, beats, freq, amp):
    """낮고 부드러운 받침음 (몇 박 동안 이어짐)"""
    s = int(start_beat * BEAT * SR)
    n = int(beats * BEAT * SR)
    for i in range(n):
        if s + i >= TOTAL:
            break
        t = i / SR
        env = min(1.0, i / (0.05 * SR)) * min(1.0, (n - i) / (0.05 * SR))
        v = math.sin(2 * math.pi * freq * t) + 0.4 * math.sin(2 * math.pi * freq * 2 * t)
        buf[s + i] += amp * env * v


for b in range(BEATS):
    add_bell(b, MELODY[b], 0.30)
for bar in range(4):
    add_pad(bar * 4, 4, BASS[bar], 0.22)

peak = max(abs(v) for v in buf) or 1.0
scale = 0.85 / peak

out_path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..",
                        "Assets", "_Project", "Resources", "PlaceholderSong.wav")
out_path = os.path.normpath(out_path)
os.makedirs(os.path.dirname(out_path), exist_ok=True)
with wave.open(out_path, "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v * scale)) * 32767)) for v in buf))

print("만들었습니다:", out_path, "(%.2f초)" % (TOTAL / SR))
