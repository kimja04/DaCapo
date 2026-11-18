#!/usr/bin/env python3
"""마지막 합주(StageFinale)용 음원 생성기 — 순수 파이썬(외부 라이브러리 없음).
조건: 96 BPM, 정확히 47박(= 29.375초, 48kHz에서 1,410,000 샘플), 맨 끝이 맨 앞으로 이어지는 루프.
모든 박의 시작마다 소리가 새로 울리는 뮤직박스 느낌이라 '박 단위로 멈춰도' 자연스럽다.
사용: python3 Tools/MusicGen/compose.py  → Assets/_Project/Audio/Finale_Dream_96bpm.wav
"""
import math, wave, struct, os, sys
SR=48000; BPM=96; BEATS=47
BEAT=60.0/BPM; N=int(round(BEATS*BEAT*SR)); assert N==1410000
buf=[0.0]*N
def hz(m): return 440.0*2**((m-69)/12.0)
def note(t0, midi, vel, tau, partials, length=None):
    """t0초에 시작, 순환 버퍼에 더한다(끝을 넘는 울림은 처음으로 이어 붙음)."""
    f=hz(midi); L=int((length or tau*5.0)*SR); s0=int(round(t0*SR))
    att=int(0.004*SR); r=math.exp(-1.0/(tau*SR)); env=1.0
    w=[2*math.pi*f*k/SR for k,_ in partials]; a=[v for _,v in partials]
    for i in range(L):
        e=env*(i/att if i<att else 1.0)
        v=0.0
        for j in range(len(w)): v+=a[j]*math.sin(w[j]*i)
        buf[(s0+i)%N]+=v*e*vel
        env*=r
BELL=[(1,1.0),(2,0.38),(3,0.10),(4.01,0.16),(5.98,0.05)]   # 맑은 종/뮤직박스
SOFT=[(1,1.0),(2,0.22),(3,0.05)]
BASS=[(1,1.0),(2,0.30)]
T={'C':(36,[60,64,67]),'G':(43,[59,62,67]),'Am':(45,[57,60,64]),'F':(41,[60,65,69])}
bars=['C','G','Am','F','C','G','Am','F','F','G','C']
mel=[[76,79,81,79],[83,81,79,74],[76,81,84,83],[81,79,77,76],[76,79,84,81],[83,86,83,79],
     [84,83,81,76],[77,81,79,72],[81,84,81,77],[79,83,86,83],[84,79,76,79]]
for b,ch in enumerate(bars):
    base=b*4*BEAT; bass,tri=T[ch]
    note(base,bass,0.34,1.5,BASS); note(base+2*BEAT,bass+12 if ch!='C' else bass+12,0.20,1.1,BASS)
    pat=[(0,1),(2,1),(0,1),(2,1)]
    for k,(x,y) in enumerate(pat):
        note(base+k*BEAT,tri[x]-12+12,0.17,0.55,SOFT)            # 박 머리
        note(base+k*BEAT+BEAT/2,tri[y],0.11,0.45,SOFT)           # 뒷박
    for k,m in enumerate(mel[b]): note(base+k*BEAT,m,0.30,1.0,BELL)
# 마지막 3박: 으뜸화음으로 풀리고, 울림이 맨 처음으로 이어진다.
base=11*4*BEAT
note(base,36,0.34,1.8,BASS)
for k,m in enumerate([72,76,79]): note(base+k*BEAT,m,0.26,1.2,BELL)
for k,m in enumerate([60,64,67]): note(base+k*BEAT+BEAT/2,m,0.12,0.6,SOFT)
# 가벼운 잔향(순환 comb 4개)
def comb(delay,g):
    d=int(delay*SR); out=buf[:]
    for rep in range(2):                 # 두 바퀴 돌려서 이음매가 매끄럽게
        for i in range(N):
            out[i]+=g*out[(i-d)%N]
    return out
wet=[0.0]*N
for dl,g in [(0.0297,0.30),(0.0371,0.27),(0.0411,0.25),(0.0437,0.23)]:
    c=comb(dl,g)
    for i in range(N): wet[i]+=c[i]*0.25
mix=[buf[i]*0.8+wet[i]*0.35 for i in range(N)]
peak=max(abs(x) for x in mix); gain=0.85/peak
out=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Assets','_Project','Audio','Finale_Dream_96bpm.wav')
os.makedirs(os.path.dirname(out),exist_ok=True)
with wave.open(out,'wb') as wv:
    wv.setnchannels(1); wv.setsampwidth(2); wv.setframerate(SR)
    wv.writeframes(b''.join(struct.pack('<h',int(max(-1,min(1,x*gain))*32767)) for x in mix))
print('wrote',out,N/SR,'sec')
