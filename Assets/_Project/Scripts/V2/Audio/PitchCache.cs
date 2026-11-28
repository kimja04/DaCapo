using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 높은 버전(^ 이후) 코드 음원을 미리 만들어 두는 곳.
    /// 음높이 변환 계산은 무거워서(코드 6개에 0.7초) 게임 화면이 뜨는 순간 하면 화면이 멈춘다.
    /// 스테이지 선택 화면이 뜰 때 Warm 으로 계산을 다른 스레드에서 돌려 두고, 다 되면 메인 스레드에서 클립으로 만든다.
    /// SoundPackSource 는 여기 있는 클립을 그대로 쓰고 지우지 않는다 (씬이 바뀌어도 남는다).
    /// </summary>
    public static class PitchCache
    {
        sealed class Job { public AudioClip source; public float semitones; public Task<float[]> task; }
        static readonly Dictionary<(AudioClip, float), AudioClip> ready = new Dictionary<(AudioClip, float), AudioClip>();
        static readonly List<Job> pending = new List<Job>();
        static Pump pump;

        public static AudioClip Get(AudioClip clip, float semitones)
        {
            if (clip == null) return null;
            Finish(clip, semitones);   // 계산이 끝났는데 아직 클립으로 안 만든 것이 있으면 지금 만든다
            return ready.TryGetValue((clip, semitones), out var c) && c != null ? c : null;
        }

        /// <summary>스테이지가 쓸 높은 버전 음원 계산을 뒤에서 시작한다 (이미 있거나 계산 중이면 건너뜀)</summary>
        public static void Warm(StarStage stage)
        {
            if (stage == null || stage.pitchUpSemitones == 0) return;
            var pack = stage.soundPack;
            if (pack == null && stage.sound != null) foreach (var p in stage.sound.packs) if (p != null) { pack = p; break; }
            if (pack == null) return;
            var instruments = pack.Instruments();
            if (instruments.Count == 0) return;
            for (int degree = 1; degree <= pack.DegreeCount; degree++)
            {
                var highs = pack.ClipsFor(instruments[0], degree, true);
                foreach (var low in pack.ClipsFor(instruments[0], degree, false))
                {
                    if (low.clip == null || highs.Exists(h => h.pattern == low.pattern)) continue;
                    Start(low.clip, stage.pitchUpSemitones);
                }
            }
        }

        static void Start(AudioClip clip, float semitones)
        {
            if (ready.ContainsKey((clip, semitones)) || pending.Exists(j => j.source == clip && j.semitones == semitones)) return;
            clip.LoadAudioData();
            var input = new float[clip.samples * clip.channels];
            if (!clip.GetData(input, 0)) return;
            int channels = clip.channels;
            pending.Add(new Job { source = clip, semitones = semitones, task = Task.Run(() => Dacapo.PitchAudio.ShiftSamples(input, channels, semitones)) });
            if (pump == null)
            {
                var go = new GameObject("PitchCachePump");
                Object.DontDestroyOnLoad(go);
                pump = go.AddComponent<Pump>();
            }
        }

        static void Finish(AudioClip clip, float semitones)
        {
            var job = pending.Find(j => j.source == clip && j.semitones == semitones);
            if (job == null) return;
            job.task.Wait();   // 아직 안 끝났으면 기다린다 (대부분은 이미 끝나 있다)
            Store(job);
        }

        static void Store(Job job)
        {
            pending.Remove(job);
            if (job.task.IsFaulted || job.task.Result == null) return;
            var c = job.source;
            var variant = AudioClip.Create(c.name + "_Pitch" + job.semitones, c.samples, c.channels, c.frequency, false);
            variant.SetData(job.task.Result, 0);
            ready[(c, job.semitones)] = variant;
        }

        /// <summary>끝난 계산을 프레임마다 하나씩 클립으로 만든다</summary>
        sealed class Pump : MonoBehaviour
        {
            void Update()
            {
                var done = pending.Find(j => j.task.IsCompleted);
                if (done != null) Store(done);
            }
        }
    }
}
