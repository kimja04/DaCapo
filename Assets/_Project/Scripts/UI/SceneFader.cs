using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 화면 전환: 지금 화면이 어둡게 가라앉았다가(페이드 아웃) 다음 씬을 불러오고, 새 화면이 서서히 밝아집니다(페이드 인).
    /// 어디서든 SceneFader.Go("씬 이름") 한 줄로 부릅니다. 씬은 File > Build Profiles(빌드 설정)의 씬 목록에 들어 있어야 합니다.
    /// 전환 중에 다시 부르면 무시합니다. 전환용 검은 막은 씬이 바뀌어도 사라지지 않게(DontDestroyOnLoad) 두었다가 끝나면 지웁니다.
    /// </summary>
    public sealed class SceneFader : MonoBehaviour
    {
        static SceneFader running;
        Image cover;

        /// <summary>기본 전환 색: 밤하늘 배경과 같은 아주 어두운 남색</summary>
        public static readonly Color DefaultColor = new Color(0.03f, 0.03f, 0.06f, 1f);

        public static bool Busy { get { return running != null; } }

        public static void Go(string sceneName, float fadeOut = 0.7f, float fadeIn = 0.8f)
        {
            if (running != null) return;
            MenuAudio.SceneChanging(sceneName);   // 종이 넘김 소리, 스테이지로 가면 메인 음악을 지금부터 줄임
            var go = new GameObject("SceneFader", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;                 // 모든 화면 위
            var fader = go.AddComponent<SceneFader>();
            fader.cover = UiFactory.Img("Cover", go.transform, null, new Color(DefaultColor.r, DefaultColor.g, DefaultColor.b, 0f));
            UiFactory.Stretch(fader.cover.rectTransform);
            fader.cover.raycastTarget = true;            // 전환 중에는 클릭이 아래로 새지 않게
            running = fader;
            fader.StartCoroutine(fader.Run(sceneName, fadeOut, fadeIn));
        }

        IEnumerator Run(string sceneName, float fadeOut, float fadeIn)
        {
            yield return Fade(0f, 1f, fadeOut);
            var load = SceneManager.LoadSceneAsync(sceneName);
            if (load == null) { Debug.LogError("SceneFader: 씬을 찾지 못했습니다 (빌드 설정의 씬 목록 확인): " + sceneName); }
            else while (!load.isDone) yield return null;
            yield return null;                           // 새 씬의 Start가 화면을 만들 한 프레임
            yield return Fade(1f, 0f, fadeIn);
            running = null;
            Destroy(gameObject);
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, seconds));
                k = k * k * (3f - 2f * k);
                var c = cover.color; c.a = Mathf.Lerp(from, to, k); cover.color = c;
                yield return null;
            }
            var end = cover.color; end.a = to; cover.color = end;
        }

        void OnDestroy() { if (running == this) running = null; }
    }
}
