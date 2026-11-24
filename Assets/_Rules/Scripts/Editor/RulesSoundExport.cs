using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Dacapo.Rules.EditorTools
{
    /// <summary>
    /// Dacapo > Rules > Export Sound Preview : 게임을 켜지 않고도 들어 볼 수 있게 소리를 WAV로 저장합니다.
    ///   프로젝트 폴더의 소리미리듣기/ 에
    ///   - 스테이지별 "플레이 중 배경 → 클리어로 신스가 합류하는 순간" (01~04)
    ///   - 1~4를 이어 붙인 전체 (05)
    ///   - 걷는 소리와 이벤트 데모 (06, 07), 겹별 파일을 씁니다.
    /// 배치 실행: Unity -batchmode -quit -nographics -projectPath . -executeMethod Dacapo.Rules.EditorTools.RulesSoundExport.Run
    /// </summary>
    public static class RulesSoundExport
    {
        const string OutDir = "소리미리듣기";
        const int Loop = RuleSynth.LoopSamples;
        const int Bar = RuleSynth.BarSamples;
        const int Beat = RuleSynth.BeatSamples;
        const int Six = RuleSynth.SixteenthSamples;

        static readonly string[] LayerNames = { "비트", "신스1_패드", "신스2_아르페지오", "신스3_베이스", "신스4_리드" };
        static readonly string[] StageNames = { "E♭maj7", "Cm7", "Fm7", "B♭7에서_E♭maj7로" };
        static readonly int[] StageDeg = { 1, 6, 2, 5 };

        [MenuItem("Dacapo/Rules/Export Sound Preview")]
        public static void Run()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(OutDir + "/겹별");
            foreach (var f in Directory.GetFiles(OutDir, "*.wav")) File.Delete(f);
            foreach (var f in Directory.GetFiles(OutDir + "/겹별", "*.wav")) File.Delete(f);
            foreach (var sub in new[] { "스템별" }) if (Directory.Exists(OutDir + "/" + sub)) Directory.Delete(OutDir + "/" + sub, true);

            var log = new StringBuilder();
            var started = DateTime.Now;
            var set = RuleSynth.BuildLayerSet();
            log.AppendLine("배경음 겹 생성 " + (DateTime.Now - started).TotalSeconds.ToString("F1") + "초 (곡 하나 x 5겹)");
            log.AppendLine("기본 음량: " + string.Join(", ", Array.ConvertAll(set.Gain, g => g.ToString("F2"))));

            for (int i = 0; i < RuleSynth.LayerCount; i++) Save(OutDir + "/겹별/" + (i + 1) + "_" + LayerNames[i] + ".wav", set.Data[i], log);

            // 01~04: 스테이지 k를 하는 동안의 배경(앞 스테이지 신스까지) 4마디 → 클리어 → 새 신스가 합류한 배경 4마디
            var stageClips = new float[4][];
            for (int k = 0; k < 4; k++)
            {
                stageClips[k] = RenderStage(set, k, 4, k == 3 ? 7 : 4);
                string who = k == 0 ? "비트만" : "비트와_앞신스" + k + "개";
                Save(OutDir + "/0" + (k + 1) + "_스테이지" + (k + 1) + "_" + who + "에서_클리어로_신스" + (k + 1) + "합류_" + StageNames[k] + ".wav", stageClips[k], log);
            }

            // 05: 네 스테이지를 이어 붙인 전체
            int totalFrames = 0;
            foreach (var c in stageClips) totalFrames += c.Length / 2;
            var all = new float[totalFrames * 2];
            int at = 0;
            foreach (var c in stageClips) { Array.Copy(c, 0, all, at * 2, c.Length); at += c.Length / 2; }
            Save(OutDir + "/05_전체_스테이지1부터4까지_이어붙이기.wav", all, log);

            // 06: 걷는 소리 - 신스 둘이 쌓인 배경 위에서, 네 음색이 한 코드씩 맡아 걷는다 (그 순간 흐르는 코드의 구성음)
            var walk = new float[Loop * 2];
            for (int l = 0; l < 3; l++) AddLayer(walk, set, RuleSynth.LayerBeat + l, 0, Loop, 0, 1f, 0);
            Timbre[] ts = { Timbre.Pluck, Timbre.Glitter, Timbre.Sub, Timbre.Stab };
            for (int t = 0; t < ts.Length; t++)
                for (int k = 0; k < 8; k++)
                {
                    int bar = t * 2;
                    int deg = RuleSynth.DegreeAtBar(bar);
                    int midi = RuleSynth.MidiForColumn(1 + k, deg) + (ts[t] == Timbre.Glitter ? 12 : ts[t] == Timbre.Sub ? -12 : 0);
                    AddClip(walk, RuleSynth.Tone(ts[t], midi), bar * Bar + k * Six * 4, 0.85f);
                }
            Save(OutDir + "/06_걷는소리_네음색이_코드마다_걷기.wav", walk, log);

            // 07: 이벤트 데모 (스테이지 3 배경): 문장 완성 → 끊김 → 변신 드롭 → 침묵 글리치
            var demo = new float[Loop * 2];
            for (int l = 0; l < 4; l++) AddLayer(demo, set, l, 0, Loop, 0, 1f, 0);
            var ct1 = RuleSynth.ChordTones(RuleSynth.DegreeAtBar(1));
            AddClip(demo, RuleSynth.Formed(ct1[1] + 12), 1 * Bar, 0.8f);                         // 문장 완성
            AddClip(demo, RuleSynth.TapeStop(), 2 * Bar + Beat, 0.7f);                           // 문장 끊김
            AddClip(demo, RuleSynth.Riser(), 4 * Bar - 2 * Beat + 5000, 0.75f);                  // 변신: 라이저
            AddClip(demo, RuleSynth.Impact(), 4 * Bar, 0.95f);                                   // 드롭
            AddClip(demo, RuleSynth.BigChord(RuleSynth.DegreeAtBar(4)), 4 * Bar, 0.85f);
            AddClip(demo, RuleSynth.Glitch(), 6 * Bar + Beat, 0.85f);                            // 침묵에 닿아 사라짐
            Save(OutDir + "/07_이벤트데모_완성_끊김_변신드롭_침묵.wav", demo, log);

            File.WriteAllText(OutDir + "/보고서.txt", log.ToString());
            Debug.Log("[소리 미리듣기]\n" + log);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>
        /// 스테이지 k(0부터)의 한 장면: 그 스테이지의 코드 마디에서 시작해 preBars 동안 (앞 스테이지 신스 + 비트)가 흐르고,
        /// 클리어(구성음이 차례로 채워지고 대형 코드) 뒤 새 신스가 합류해 postBars 동안 이어진다.
        /// 마지막 스테이지는 클리어 한 마디 뒤 곡이 처음(E♭maj7)부터 모든 신스로 다시 시작한다.
        /// </summary>
        static float[] RenderStage(RuleSynth.LayerSet set, int k, int preBars, int postBars)
        {
            int startBar = RuleSynth.BarOfDegree(StageDeg[k]);
            int pre = preBars * Bar;
            int total = pre + postBars * Bar;
            bool last = k == 3;
            int restart = last ? pre + Bar : total;
            var buf = new float[total * 2];
            int newLayer = RuleSynth.LayerOfStage(k);
            for (int layer = 0; layer < RuleSynth.LayerCount; layer++)
            {
                bool isNew = layer == newLayer;
                int from = isNew ? pre : 0;
                // 곡 위치: 스테이지 코드 마디에서 시작
                bool on = layer == RuleSynth.LayerBeat || layer < newLayer || isNew;
                if (!on) continue;
                AddLayer(buf, set, layer, from, restart, (startBar * Bar + from) % Loop, 1f, isNew ? 6615 : 0);
                if (last) AddLayer(buf, set, layer, restart, total, 0, 1f, 0);
            }
            int clearBar = (startBar + preBars) % RuleSynth.Bars;
            var tones = RuleSynth.ChordTones(RuleSynth.DegreeAtBar(clearBar));
            for (int i = 0; i < tones.Length; i++) AddClip(buf, RuleSynth.Tone(Timbre.Glitter, tones[i] + 12), pre + i * Six, 0.6f);
            AddClip(buf, RuleSynth.BigChord(RuleSynth.DegreeAtBar(clearBar)), pre + 3 * Six, 0.9f);
            AddClip(buf, RuleSynth.Impact(), pre + 3 * Six, 0.55f);
            if (last)
            {
                AddClip(buf, RuleSynth.BigChord(1), restart, 0.95f);
                AddClip(buf, RuleSynth.Impact(), restart, 0.55f);
                var home = RuleSynth.ChordTones(1);
                for (int i = 0; i < home.Length; i++) AddClip(buf, RuleSynth.Tone(Timbre.Glitter, home[i] + 12), restart + (i + 1) * 3969, 0.55f);
            }
            return buf;
        }

        /// <summary>한 겹을 buf의 [from,to) 프레임에 더한다. loopPos는 from에서의 곡 위치(프레임), rampFrames > 0이면 from에서 서서히 커진다.</summary>
        static void AddLayer(float[] buf, RuleSynth.LayerSet set, int layer, int from, int to, int loopPos, float mix, int rampFrames)
        {
            float g = set.Gain[layer] * mix * 0.95f;
            var d = set.Data[layer];
            for (int f = from; f < to && f < buf.Length / 2; f++)
            {
                int pos = (loopPos + (f - from)) % Loop;
                float r = rampFrames > 0 ? Mathf.Min(1f, (f - from) / (float)rampFrames) : 1f;
                buf[f * 2] += d[pos * 2] * g * r;
                buf[f * 2 + 1] += d[pos * 2 + 1] * g * r;
            }
        }

        static void AddClip(float[] buf, AudioClip clip, int frame, float volume)
        {
            var d = new float[clip.samples];
            clip.GetData(d, 0);
            int total = buf.Length / 2;
            for (int i = 0; i < d.Length && frame + i < total; i++)
            {
                if (frame + i < 0) continue;
                buf[(frame + i) * 2] += d[i] * volume;
                buf[(frame + i) * 2 + 1] += d[i] * volume;
            }
        }

        static void Save(string path, float[] stereo, StringBuilder log)
        {
            float peak = 0f; double sum = 0;
            foreach (float v in stereo) { peak = Mathf.Max(peak, Mathf.Abs(v)); sum += v * v; }
            float rms = Mathf.Sqrt((float)(sum / stereo.Length));
            float scale = peak > 0.97f ? 0.97f / peak : 1f;   // 미리듣기 파일만 찌그러지지 않게 (게임 안 음량은 따로 맞춤)
            using (var fs = new FileStream(path, FileMode.Create))
            using (var w = new BinaryWriter(fs))
            {
                int dataBytes = stereo.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + dataBytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(RuleSynth.Rate); w.Write(RuleSynth.Rate * 4); w.Write((short)4); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(dataBytes);
                foreach (float v in stereo) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * scale * 32767f), -32767, 32767));
            }
            log.AppendLine(Path.GetFileName(path) + "  " + (stereo.Length / 2f / RuleSynth.Rate).ToString("F1") + "초  최대 " + peak.ToString("F2") + "  평균 " + rms.ToString("F3") + (scale < 1f ? "  (저장 때 " + scale.ToString("F2") + "배로 줄임)" : ""));
        }
    }
}
