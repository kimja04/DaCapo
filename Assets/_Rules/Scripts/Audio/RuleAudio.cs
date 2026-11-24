using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;

namespace Dacapo.Rules
{
    /// <summary>
    /// 규칙 퍼즐의 소리 담당 (하이퍼팝 신스, RuleSynth).
    /// 배경음은 곡 하나(8마디 루프)이고 다섯 겹이 같은 시각에 재생됩니다. 스테이지를 클리어할 때마다 신스가 한 겹씩 영구히 쌓입니다.
    ///
    /// | 지금 하는 스테이지 | 배경에서 들리는 소리 | 클리어하면 |
    /// | 1 | 비트만 | 신스 ① 패드가 합류 |
    /// | 2 | 비트 + 패드 | 신스 ② 아르페지오 |
    /// | 3 | 비트 + 패드 + 아르페지오 | 신스 ③ 베이스 |
    /// | 4 | 비트 + 패드 + 아르페지오 + 베이스 | 신스 ④ 리드가 합류하고 곡이 처음(Da Capo)부터 완성되어 흐름 |
    ///
    /// 쌓이는 것은 "스테이지 번호"만으로 정해지므로 Z, R을 눌러도 변하지 않고, N/P로 건너뛰어도 앞 스테이지를 깬 것으로 칩니다.
    /// 그 밖의 소리: 걸을 때 그 순간 흐르는 코드의 구성음(가로 위치, 16분음표 격자), 글자 밀기 틱, 문장 완성 스탭,
    /// 문장 끊김 테이프 스톱, 변신 드롭, 침묵 글리치, 도착 때 구성음이 차례로 채워진 뒤 대형 코드.
    /// </summary>
    public sealed class RuleAudio : MonoBehaviour
    {
        const int VoiceCount = 24;
        const double Lead = 0.025;
        const double BarSeconds = RuleSynth.BarSamples / (double)RuleSynth.Rate;
        const double LoopSeconds = BarSeconds * RuleSynth.Bars;

        AudioSource[][] banks;                 // 겹마다 두 벌: 새 루프를 틈 없이 이어 붙일 때 번갈아 쓴다
        int bank;
        AudioClip[] layerClips;
        RuleSynth.LayerSet set;
        readonly float[] layerTarget = new float[RuleSynth.LayerCount];
        readonly float[] layerNow = new float[RuleSynth.LayerCount];
        readonly float[] pendV = new float[RuleSynth.LayerCount];
        readonly double[] pendT = new double[RuleSynth.LayerCount];
        AudioSource[] voices;
        int nextVoice;
        Task<RuleSynth.LayerSet> building;
        double gridOrigin;
        bool looping;
        RuleStage pendingStage;
        double duckUntil, dropAt;
        int formedCount;
        int stageIndex;
        readonly Queue<System.Action> warm = new Queue<System.Action>();

        public bool Ready { get; private set; }
        public float MasterVolume = 0.95f;
        [Tooltip("효과음이 배경음 위에서 찌그러지지 않게 줄이는 비율")]
        public float OneShotScale = 0.65f;
        public int PlayedCount { get; private set; }
        public string LastEvent { get; private set; }
        public int CurrentDegree = 1;
        /// <summary>이 스테이지에서 새로 맞물린 문장 수 (검사용)</summary>
        public int Progress { get { return formedCount; } }
        /// <summary>지금 배경에 깔려 있는 신스 수 (검사용)</summary>
        public int SynthsOn
        {
            get
            {
                int n = 0;
                for (int i = RuleSynth.LayerPad; i < RuleSynth.LayerCount; i++) if (layerTarget[i] > 0.5f) n++;
                return n;
            }
        }

        public bool Init()
        {
            voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.priority = 20;
                voices[i] = s;
            }
            building = Task.Run(() => RuleSynth.BuildLayerSet());   // 배경음 계산은 뒤에서
            for (int i = 0; i < 3; i++) { int v = i; warm.Enqueue(() => RuleSynth.Click(v)); }
            warm.Enqueue(() => { RuleSynth.Thud(); RuleSynth.TapeStop(); RuleSynth.Riser(); RuleSynth.Impact(); RuleSynth.Glitch(); });
            foreach (int deg in RuleSynth.ProgressionDegrees) EnqueueWarm(deg);
            Ready = true;
            return true;
        }

        /// <summary>그 코드의 걷는 소리와 문장 소리를 프레임마다 조금씩 미리 만들어 둔다 (한꺼번에 만들면 화면이 멈칫함)</summary>
        void EnqueueWarm(int degree)
        {
            for (int x = 0; x < RuleWorld.Width; x++)
            {
                int m = RuleSynth.MidiForColumn(x, degree);
                warm.Enqueue(() =>
                {
                    RuleSynth.Tone(Timbre.Pluck, m); RuleSynth.Tone(Timbre.Glitter, m + 12);
                    RuleSynth.Tone(Timbre.Sub, m - 12); RuleSynth.Tone(Timbre.Stab, m);
                });
            }
            var ct = RuleSynth.ChordTones(degree);
            for (int i = 0; i < ct.Length; i++) { int m = ct[i] + 12; warm.Enqueue(() => { RuleSynth.Formed(m); RuleSynth.Tone(Timbre.Glitter, m); }); }
            warm.Enqueue(() => RuleSynth.BigChord(degree));
        }

        // ---------------- 배경음 ----------------

        void Update()
        {
            if (warm.Count > 0)
            {
                var sw = Stopwatch.StartNew();
                while (warm.Count > 0 && sw.ElapsedMilliseconds < 5) warm.Dequeue()();
            }
            if (building != null && building.IsCompleted)
            {
                if (building.IsFaulted) { UnityEngine.Debug.LogError("[RuleAudio] 배경음 만들기 실패: " + building.Exception); building = null; }
                else
                {
                    set = building.Result; building = null;
                    layerClips = new AudioClip[RuleSynth.LayerCount];
                    banks = new AudioSource[2][];
                    for (int b = 0; b < 2; b++) banks[b] = new AudioSource[RuleSynth.LayerCount];
                    for (int i = 0; i < RuleSynth.LayerCount; i++)
                    {
                        var c = AudioClip.Create("layer" + i, RuleSynth.LoopSamples, 2, RuleSynth.Rate, false);
                        c.SetData(set.Data[i], 0);
                        layerClips[i] = c;
                        for (int b = 0; b < 2; b++)
                        {
                            var go = new GameObject("Layer" + i + (b == 0 ? "a" : "b"));
                            go.transform.SetParent(transform, false);
                            var s = go.AddComponent<AudioSource>();
                            s.playOnAwake = false; s.loop = true; s.spatialBlend = 0f; s.priority = 0; s.volume = 0f; s.clip = c;
                            banks[b][i] = s;
                        }
                    }
                    if (pendingStage != null) { var st = pendingStage; pendingStage = null; StartLoop(RuleSynth.BarOfDegree(st.Degree), AudioSettings.dspTime + 0.12, st); }
                }
            }
            if (!looping) return;
            double now = AudioSettings.dspTime;
            for (int i = 0; i < layerTarget.Length; i++)
                if (pendT[i] > 0 && now >= pendT[i]) { layerTarget[i] = pendV[i]; pendT[i] = 0; }
            // 한 박 끊김 효과 (변신)
            float duck = 1f;
            if (duckUntil > now) duck = 0f;
            else if (dropAt > 0 && now < dropAt + 0.06) duck = (float)((now - dropAt) / 0.06);
            for (int i = 0; i < RuleSynth.LayerCount; i++)
            {
                float speed = layerTarget[i] > layerNow[i] ? 6f : 3f;
                layerNow[i] = Mathf.MoveTowards(layerNow[i], layerTarget[i], speed * Time.unscaledDeltaTime);
                float vol = layerNow[i] * set.Gain[i] * MasterVolume * duck;
                banks[0][i].volume = vol; banks[1][i].volume = vol;
            }
        }

        /// <summary>곡의 startBar 마디에서 start 시각에 모든 겹을 함께 틀기 시작한다. 이전 루프는 그 순간 끊긴다.</summary>
        void StartLoop(int startBar, double start, RuleStage stage)
        {
            int next = 1 - bank;
            if (looping) for (int i = 0; i < RuleSynth.LayerCount; i++) banks[bank][i].SetScheduledEndTime(start + 0.005);
            for (int i = 0; i < RuleSynth.LayerCount; i++)
            {
                var s = banks[next][i];
                s.Stop();
                s.timeSamples = startBar * RuleSynth.BarSamples;
                s.volume = layerNow[i] * set.Gain[i] * MasterVolume;
                s.PlayScheduled(start);
            }
            bank = next;
            gridOrigin = start - startBar * BarSeconds;
            looping = true;
            duckUntil = 0; dropAt = 0;
        }

        /// <summary>그 시각에 흐르는 코드 도수</summary>
        int DegreeAt(double t)
        {
            if (!looping) return CurrentDegree;
            double pos = (t - gridOrigin) % LoopSeconds;
            if (pos < 0) pos += LoopSeconds;
            return RuleSynth.DegreeAtBar((int)(pos / BarSeconds));
        }

        double NextGrid(int subdivisions, double lead)
        {
            double step = RuleSynth.BeatSamples / (double)RuleSynth.Rate / subdivisions;
            double now = AudioSettings.dspTime + lead;
            if (!looping) return now;
            double k = System.Math.Ceiling((now - gridOrigin) / step - 1e-6);
            return gridOrigin + k * step;
        }

        double NextBeat() { return NextGrid(1, 0.05); }

        // 겹 켜고 끄기: 켜는 것은 지정한 시각에, 끄는 것은 바로
        void SetLayer(int i, float v, double at)
        {
            if (v <= layerTarget[i] || at <= AudioSettings.dspTime + 0.002) { layerTarget[i] = v; pendT[i] = 0; }
            else { pendT[i] = at; pendV[i] = v; }
        }

        // ---------------- 재생 도구 ----------------

        void Fire(AudioClip clip, float volume, double dspTime)
        {
            if (!Ready || clip == null) return;
            var v = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            v.Stop();
            v.clip = clip;
            v.volume = Mathf.Clamp01(volume * MasterVolume * OneShotScale);
            double now = AudioSettings.dspTime;
            if (dspTime <= now + 0.005) v.Play(); else v.PlayScheduled(dspTime);
            PlayedCount++;
        }

        // ---------------- 퍼즐 이벤트 ----------------

        public void SetDegree(int degree) { CurrentDegree = degree; }

        static int IndexOf(RuleStage stage)
        {
            for (int i = 0; i < RuleStages.All.Length; i++) if (RuleStages.All[i] == stage) return i;
            return 0;
        }

        public void StartStage(RuleStage stage, RuleWorld world)
        {
            if (!Ready) return;
            LastEvent = "stage";
            CurrentDegree = stage.Degree;
            formedCount = 0;
            stageIndex = IndexOf(stage);
            // 앞 스테이지를 깬 만큼의 신스가 처음부터 깔려 있다
            for (int i = 0; i < RuleSynth.LayerCount; i++)
            {
                pendT[i] = 0;
                layerTarget[i] = (i == RuleSynth.LayerBeat) ? 1f : 0f;
            }
            for (int j = 0; j < stageIndex; j++) layerTarget[RuleSynth.LayerOfStage(j)] = 1f;
            for (int i = 0; i < RuleSynth.LayerCount; i++) layerNow[i] = layerTarget[i];
            if (set == null) { pendingStage = stage; return; }
            double start = AudioSettings.dspTime + 0.12;
            StartLoop(RuleSynth.BarOfDegree(stage.Degree), start, stage);
            // 이 스테이지 화음의 근음 한 음으로 "이 스테이지의 코드"를 알려 준다
            var ct = RuleSynth.ChordTones(stage.Degree);
            Fire(RuleSynth.Tone(Timbre.Glitter, ct[0] + 12), 0.5f, start);
        }

        public void OnMove(RuleWorld world, MoveReport r)
        {
            if (!Ready) return;
            if (r.Outcome == MoveOutcome.Blocked) { LastEvent = "blocked"; Fire(RuleSynth.Thud(), 0.5f, 0); return; }

            // 걷는 소리: 움직인 주인공마다 가로 위치의 코드 구성음(그 순간 흐르는 코드), 종류별 음색. 16분음표 격자에 붙인다.
            double grid = NextGrid(4, Lead);
            int degNow = DegreeAt(grid);
            var notes = new List<KeyValuePair<int, AudioClip>>();
            foreach (int id in r.MovedYouIds)
            {
                foreach (var p in world.Pieces)
                {
                    if (p.Id != id) continue;
                    int m = RuleSynth.MidiForColumn(p.X, degNow);
                    AudioClip clip;
                    switch ((Obj)p.T)
                    {
                        case Obj.High: clip = RuleSynth.Tone(Timbre.Glitter, m + 12); break;
                        case Obj.Low: clip = RuleSynth.Tone(Timbre.Sub, m - 12); break;
                        case Obj.Chord: clip = RuleSynth.Tone(Timbre.Stab, m); break;
                        default: clip = RuleSynth.Tone(Timbre.Pluck, m); break;
                    }
                    notes.Add(new KeyValuePair<int, AudioClip>(p.X, clip));
                    break;
                }
            }
            notes.Sort((a, b) => a.Key.CompareTo(b.Key));
            int count = Mathf.Min(notes.Count, 8);
            float gain = 0.82f / Mathf.Sqrt(Mathf.Max(1, count));
            for (int i = 0; i < count; i++) Fire(notes[i * notes.Count / count].Value, gain, grid);
            if (count > 0) LastEvent = "step" + count;

            // 글자나 덩어리를 밀 때
            int pushed = Mathf.Min(r.WordsPushed + r.ObjectsPushed, 3);
            for (int i = 0; i < pushed; i++) Fire(RuleSynth.Click(i % 3), 0.38f, AudioSettings.dspTime + 0.012 * (i + 1));

            // 규칙이 풀릴 때
            if (r.Broken.Count > 0 && r.Transformed == 0) { LastEvent = "broken"; Fire(RuleSynth.TapeStop(), 0.7f, 0); }

            // 규칙이 맞물릴 때: 다음 박에 큰 스탭 (그 순간 흐르는 코드의 3음, 5음, 7음 차례). 배경은 변하지 않는다.
            if (r.Formed.Count > 0)
            {
                LastEvent = "formed";
                double beat = NextBeat();
                var ct = RuleSynth.ChordTones(DegreeAt(beat));
                for (int i = 0; i < Mathf.Min(r.Formed.Count, 2); i++)
                {
                    formedCount++;
                    Fire(RuleSynth.Formed(ct[1 + (formedCount - 1) % 3] + 12), 0.8f, beat + i * 0.1);
                }
            }

            // 변신: 라이저로 한 박 끊고, 다음 박에 드롭
            if (r.Transformed > 0)
            {
                LastEvent = "transform";
                double now = AudioSettings.dspTime;
                double drop = NextGrid(1, 0.5);
                Fire(RuleSynth.Riser(), 0.75f, now);
                duckUntil = drop - 0.015; dropAt = drop;
                Fire(RuleSynth.Impact(), 0.95f, drop);
                Fire(RuleSynth.BigChord(DegreeAt(drop)), 0.85f, drop);
            }

            // 침묵에 닿아 사라짐
            if (r.YouRemoved > 0)
            {
                LastEvent = "removed";
                Fire(RuleSynth.Glitch(), 0.85f, 0);
            }
        }

        public void OnWin(RuleStage stage)
        {
            if (!Ready) return;
            LastEvent = "win";
            double gap = RuleSynth.SixteenthSamples / (double)RuleSynth.Rate;
            double t0 = NextGrid(4, Lead);
            var ct = RuleSynth.ChordTones(DegreeAt(t0));
            // 그 순간 흐르는 코드의 구성음이 하나씩 차례로 채워지고, 마지막 음에서 대형 코드가 터지며 새 신스가 합류한다
            for (int i = 0; i < ct.Length; i++) Fire(RuleSynth.Tone(Timbre.Glitter, ct[i] + 12), 0.6f, t0 + gap * i);
            double bloom = t0 + gap * (ct.Length - 1);
            Fire(RuleSynth.BigChord(DegreeAt(bloom)), 0.9f, bloom);
            Fire(RuleSynth.Impact(), 0.55f, bloom);
            int idx = IndexOf(stage);
            SetLayer(RuleSynth.LayerOfStage(idx), 1f, bloom);
            if (looping && idx == RuleStages.All.Length - 1)
            {
                // 마지막 스테이지: 한 마디 뒤 곡이 처음(Da Capo)부터, 네 신스가 모두 깔린 채 E♭maj7로 돌아온다
                double restart = bloom + BarSeconds;
                StartLoop(0, restart, stage);
                Fire(RuleSynth.BigChord(1), 0.95f, restart);
                Fire(RuleSynth.Impact(), 0.55f, restart);
                var home = RuleSynth.ChordTones(1);
                for (int i = 0; i < home.Length; i++) Fire(RuleSynth.Tone(Timbre.Glitter, home[i] + 12), 0.55f, restart + 0.09 * (i + 1));
            }
        }

        public void OnUndoOrReset(RuleWorld world)
        {
            if (!Ready) return;
            Fire(RuleSynth.TapeStop(), 0.4f, 0);
            // 도착 상태에서 되돌리면 방금 합류한 신스를 다시 뺀다 (앞 스테이지의 신스는 그대로)
            SetLayer(RuleSynth.LayerOfStage(stageIndex), 0f, 0);
        }
    }
}
