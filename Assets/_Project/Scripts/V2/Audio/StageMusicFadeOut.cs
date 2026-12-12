using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 스테이지에서 나갈 때 스테이지 음악 페이드아웃 (docs/sound-design.md "스테이지에서 나갈 때").
    /// 화면 전환(워프·씬 로드)이 시작되면 StarAudio가 소리 물체들을 여기로 넘깁니다. 씬이 바뀌어도 사라지지 않는 곳으로 옮기고,
    /// 모든 AudioSource 뒤에 StemGain을 하나씩 더 붙여 샘플 단위로 줄인 뒤, 다 줄면 멈추고 지웁니다.
    /// 재생기들은 계속 돌므로(반복 이음매·조각 예약) 줄어드는 동안 소리가 끊기지 않습니다.
    /// </summary>
    public sealed class StageMusicFadeOut : MonoBehaviour
    {
        const double Lead = 0.03;   // 오디오 버퍼보다 조금 뒤에서 줄이기 시작
        float endReal;
        System.IDisposable owned;   // 다 줄면 정리할 것 (사운드 팩 모드의 코드 음원)

        /// <summary>objects를 씬 밖으로 옮겨 seconds 동안 줄이고 지웁니다</summary>
        public static void Begin(IList<GameObject> objects, float seconds, System.IDisposable dispose = null)
        {
            if (objects == null || objects.Count == 0) { if (dispose != null) dispose.Dispose(); return; }
            var root = new GameObject("StageMusicFadeOut");
            DontDestroyOnLoad(root);
            var fade = root.AddComponent<StageMusicFadeOut>();
            fade.endReal = Time.realtimeSinceStartup + seconds + 0.2f;
            fade.owned = dispose;
            double start = AudioSettings.dspTime + Lead;
            var env = new GainEnvelope(1f).WithRamp(start, Mathf.Max(0.05f, seconds), 0f);
            foreach (var go in objects)
            {
                if (go == null) continue;
                go.transform.SetParent(root.transform, false);
                foreach (var source in go.GetComponentsInChildren<AudioSource>(true))
                    source.gameObject.AddComponent<StemGain>().Envelope = env;   // 같은 물체에 이미 StemGain이 있어도 곱해진다
            }
        }

        void Update()
        {
            if (Time.realtimeSinceStartup < endReal) return;
            foreach (var source in GetComponentsInChildren<AudioSource>(true)) source.Stop();
            if (owned != null) { owned.Dispose(); owned = null; }
            Destroy(gameObject);
        }
    }
}
