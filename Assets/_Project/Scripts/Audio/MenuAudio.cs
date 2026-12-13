using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 메인 화면 음악 + UI 효과음 (docs/sound-design.md "메인 음악과 UI 효과음"). 씬이 바뀌어도 살아 있는 하나뿐인 재생기.
    ///  - 메인 음악: 시작 화면·허브·선택·스토리에서 이어서 재생. 튜토리얼·스테이지로 갈 때 fadeOutSeconds에 줄이고 멈춤,
    ///    나오면 멈춘 위치부터 returnFadeInSeconds에 다시. 곡 끝은 반복 시작과 짧게 겹쳐 이어 붙임 (소스 2개를 번갈아 씀)
    ///  - 스테이지 음악(조각 재생·사운드 팩)은 QuietAtDsp(메인 음악 페이드가 끝나는 시각) 뒤에 시작해 겹치지 않음
    ///  - UI 효과음: 모든 Button에 클릭 소리를 자동으로 연결. 씬 전환(종이 넘김)·선택 창 열기/닫기는 부르는 곳에서 직접
    ///    같은 프레임에 겹치면 씬 전환 > 선택 창 > 클릭 하나만 울림
    /// Resources/MenuAudioSettings가 없으면 아무것도 하지 않습니다.
    /// </summary>
    public sealed class MenuAudio : MonoBehaviour
    {
        static MenuAudio instance;

        MenuAudioSettings cfg;
        readonly AudioSource[] music = new AudioSource[2];
        readonly StemGain[] gains = new StemGain[2];
        int cur;
        GainEnvelope master = new GainEnvelope(0f);       // 두 소스 공통 (페이드인·아웃)
        enum State { Off, Playing, FadingOut }
        State state;
        double nextLoopAt = double.NaN;                    // 다음 반복을 이어 붙일 시각
        double fadeEndAt = double.NaN;
        double quietAt = double.NegativeInfinity;
        int resumeSample = -1;                             // 멈춘 위치 (-1 = 처음 틀기 전)

        readonly AudioSource[] uiSources = new AudioSource[4];   // UI 효과음 (돌려 씀: 소리마다 음높이를 따로 정함)
        int uiNext;
        AudioSource lastClick;
        int clickFrame = -1, popupFrame = -1, pageFrame = -1;
        float clickTime;
        int transitionFrame = -1;                          // 화면 전환 종이 넘김을 요청한 프레임 (LateUpdate에서 시각을 정함)
        float nextScan;

        const double Lead = 0.08;                          // 예약 여유 (오디오 버퍼보다 길게)

        /// <summary>메인 음악이 완전히 줄어드는 dspTime. 이 시각 전에 스테이지 음악을 시작하지 말 것. 꺼져 있으면 -∞</summary>
        public static double QuietAtDsp { get { return instance != null ? instance.quietAt : double.NegativeInfinity; } }

        /// <summary>씬 전환이 시작될 때 (SceneChanging). 인자 = 가는 씬. 스테이지 음악(StarAudio)이 이때 페이드아웃을 시작한다</summary>
        public static event System.Action<string> Leaving;

        /// <summary>스테이지에서 나갈 때 스테이지 음악 페이드아웃 시간(초). 설정이 없으면 1.5</summary>
        public static float StageMusicFadeOutSeconds { get { return instance != null && instance.cfg != null ? instance.cfg.stageMusicFadeOutSeconds : 1.5f; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var settings = Resources.Load<MenuAudioSettings>("MenuAudioSettings");
            if (settings == null) { Debug.Log("[메인 음악] Resources/MenuAudioSettings가 없어 메인 음악·UI 효과음을 쓰지 않습니다."); return; }
            var go = new GameObject("MenuAudio");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MenuAudio>();
            instance.Init(settings);
        }

        void Init(MenuAudioSettings settings)
        {
            cfg = settings;
            var musicGroup = cfg.Group(cfg.musicGroupName);
            var uiGroup = cfg.Group(cfg.uiGroupName);
            if (cfg.mixer != null && (musicGroup == null || uiGroup == null))
                Debug.LogWarning("[메인 음악] 믹서 " + cfg.mixer.name + "에 '" + cfg.musicGroupName + "'·'" + cfg.uiGroupName +
                    "' 그룹이 없어 믹서 없이 출력합니다. 메뉴 Dacapo > Audio > Create Or Repair Mixer를 실행하세요.", cfg.mixer);
            for (int i = 0; i < 2; i++)
            {
                var child = new GameObject("Music" + (i == 0 ? "A" : "B"));
                child.transform.SetParent(transform, false);
                var s = child.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.priority = 0;
                s.outputAudioMixerGroup = musicGroup;
                s.clip = cfg.music;
                music[i] = s;
                gains[i] = child.AddComponent<StemGain>();
                gains[i].Master = master;
            }
            for (int i = 0; i < uiSources.Length; i++) uiSources[i] = NewUiSource("UiSfx" + (i + 1), uiGroup);
            if (cfg.music != null) cfg.music.LoadAudioData();
            // Play 진입 때 도메인을 다시 불러오지 않는 설정이라(Enter Play Mode Options) 이전 Play의 구독이 남지 않게 정적 함수로 넣고 OnDestroy에서 뺀다
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            Apply(SceneManager.GetActiveScene().name, true);
        }

        AudioSource NewUiSource(string name, UnityEngine.Audio.AudioMixerGroup group)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var s = child.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f; s.ignoreListenerPause = true;
            s.outputAudioMixerGroup = group;
            return s;
        }

        static void OnActiveSceneChanged(Scene from, Scene to) { if (instance != null) instance.Apply(to.name, true); }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        }

        // ---------------- 씬 ----------------

        /// <summary>
        /// 씬 전환을 시작할 때 부릅니다 (SceneFader·워프·허브·결과 화면). 종이 넘김 소리를 내고,
        /// 가는 곳이 스테이지면 메인 음악을 지금부터 줄입니다 (불러오는 동안 줄어들어 스테이지 인트로와 겹치지 않음).
        /// 메뉴로 돌아갈 때의 다시 틀기는 새 씬이 열린 뒤에 합니다 (스테이지 음악과 겹치지 않게).
        /// </summary>
        public static void SceneChanging(string targetScene)
        {
            Leaving?.Invoke(targetScene);
            if (instance == null) return;
            instance.RequestTransitionPage();
            instance.Apply(targetScene, false);
        }

        void Apply(string sceneName, bool arrived)
        {
            if (cfg == null) return;
            bool want = !cfg.IsMusicOff(sceneName) && cfg.music != null;
            if (!want) { if (state == State.Playing) FadeOut(cfg.fadeOutSeconds); return; }
            if (!arrived) return;
            if (state != State.Playing) StartMusic(resumeSample < 0 ? cfg.firstFadeInSeconds : cfg.returnFadeInSeconds);
        }

        // ---------------- 메인 음악 ----------------

        int LoopStartSample { get { return Mathf.Clamp(Mathf.RoundToInt(cfg.loopStartSeconds * cfg.music.frequency), 0, Mathf.Max(0, cfg.music.samples - 1)); } }

        /// <summary>sample부터 끝까지 울릴 때, 반복을 이어 붙일 시각</summary>
        double LoopAt(double startDsp, int sample)
        {
            return startDsp + (cfg.music.samples - sample) / (double)cfg.music.frequency - cfg.loopCrossfadeSeconds;
        }

        void StartMusic(double fadeIn)
        {
            double now = AudioSettings.dspTime;
            double at = now + Lead;
            if (state == State.FadingOut)
            {
                // 줄어드는 중에 돌아옴: 멈추지 않고 그 자리에서 다시 키운다
                SetMaster(master.Pruned(now).WithRamp(at, Mathf.Max(0.05f, (float)fadeIn), 1f));
            }
            else
            {
                var clip = cfg.music;
                int loopStart = LoopStartSample;
                int sample = loopStart;
                // 멈춘 위치부터. 곡 끝 겹침 구간 안이면 반복 시작부터
                int latest = clip.samples - Mathf.RoundToInt((cfg.loopCrossfadeSeconds + (float)fadeIn + 1f) * clip.frequency);
                if (cfg.resumeFromStop && resumeSample >= loopStart && resumeSample < latest) sample = resumeSample;
                var s = music[cur];
                music[1 - cur].Stop();
                s.Stop();
                s.timeSamples = sample;
                gains[cur].Envelope = new GainEnvelope(1f);
                SetMaster(new GainEnvelope(0f).WithRamp(at, Mathf.Max(0.05f, (float)fadeIn), 1f));
                s.PlayScheduled(at);
                nextLoopAt = LoopAt(at, sample);
                Debug.Log("[메인 음악] " + clip.name + " " + (sample / (float)clip.frequency).ToString("F1") + "초부터, 페이드인 " + fadeIn.ToString("0.#") + "초");
            }
            state = State.Playing;
            quietAt = double.NegativeInfinity;
            fadeEndAt = double.NaN;
        }

        void FadeOut(double seconds)
        {
            double now = AudioSettings.dspTime;
            double at = now + Lead;
            SetMaster(master.Pruned(now).WithRamp(at, seconds, 0f));
            fadeEndAt = at + seconds;
            quietAt = fadeEndAt;
            state = State.FadingOut;
            Debug.Log("[메인 음악] 페이드아웃 " + seconds.ToString("0.#") + "초 (스테이지 음악은 그 뒤에 시작)");
        }

        void SetMaster(GainEnvelope env)
        {
            master = env;
            gains[0].Master = env;
            gains[1].Master = env;
        }

        void Update()
        {
            if (cfg == null) return;
            double now = AudioSettings.dspTime;
            float vol = cfg.musicVolume;
            if (music[0].volume != vol) { music[0].volume = vol; music[1].volume = vol; }

            if (state == State.FadingOut && now >= fadeEndAt + 0.02)
            {
                resumeSample = music[cur].isPlaying ? music[cur].timeSamples : LoopStartSample;
                music[0].Stop(); music[1].Stop();
                state = State.Off;
                nextLoopAt = double.NaN;
                quietAt = double.NegativeInfinity;
            }
            if (state != State.Off && !double.IsNaN(nextLoopAt) && now + 1.0 >= nextLoopAt) ScheduleLoop(now);

            // 새로 생긴 버튼에 클릭 소리 연결 (팝업처럼 나중에 만들어지는 것 포함)
            if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 0.3f; HookButtons(); }
        }

        /// <summary>곡 끝: 다른 소스로 반복 시작 위치부터 이어 붙이고, 앞 소스는 loopCrossfadeSeconds 동안 줄인다</summary>
        void ScheduleLoop(double now)
        {
            double at = System.Math.Max(nextLoopAt, now + Lead);
            int next = 1 - cur;
            int loopStart = LoopStartSample;
            var s = music[next];
            s.Stop();
            s.timeSamples = loopStart;
            gains[next].Envelope = new GainEnvelope(0f).WithRamp(at, 0.05, 1f);
            s.PlayScheduled(at);
            gains[cur].Envelope = gains[cur].Envelope.Pruned(now).WithRamp(at, cfg.loopCrossfadeSeconds, 0f);
            music[cur].SetScheduledEndTime(at + cfg.loopCrossfadeSeconds + 0.05);
            cur = next;
            nextLoopAt = LoopAt(at, loopStart);
        }

        // ---------------- UI 효과음 ----------------

        /// <summary>버튼 클릭. Button에는 자동으로 연결되므로, Button이 아닌 직접 만든 클릭 처리에서만 부르면 됩니다</summary>
        public static void Click() { if (instance != null) instance.PlayClick(); }
        /// <summary>같은 클릭 소리를 작게 (volume = 칸 볼륨에 곱하는 값)</summary>
        public static void Click(float volume) { if (instance != null) instance.PlayClick(volume); }
        /// <summary>스테이지 선택 창 열기</summary>
        public static void SelectOpen() { if (instance != null) instance.PlayPopup(true); }
        /// <summary>스테이지 선택 창 닫기</summary>
        public static void SelectClose() { if (instance != null) instance.PlayPopup(false); }
        /// <summary>종이 넘김 소리만 (씬 전환 없이: 컷신 글 넘기기, 결과 화면 편지, 아이템 설명). volume = 칸 볼륨에 곱하는 값</summary>
        public static void PageSound(float volume = 1f) { if (instance != null) instance.PlayPage(volume); }

        void PlayClick(float volume = 1f)
        {
            int f = Time.frameCount;
            // 같은 프레임에 선택 창·종이 넘김(전환 아닌 것)이 있으면 클릭은 생략. 화면 전환은 클릭 + 0.15초 뒤 종이 넘김이라 생략하지 않음
            if (clickFrame == f || popupFrame == f || pageFrame == f) return;
            var s = Play(cfg.uiSfx != null ? cfg.uiSfx.click : null, volume);
            if (s != null) { clickFrame = f; clickTime = Time.unscaledTime; lastClick = s; }
        }

        /// <summary>
        /// 화면 전환 종이 넘김: 같은 프레임에 클릭이 있었으면 클릭 0.15초 뒤, 없으면 바로.
        /// Button은 원래 처리(전환 요청)가 클릭 소리보다 먼저 불리므로, 프레임 끝(LateUpdate)에서 클릭 여부를 보고 시각을 정한다
        /// </summary>
        void RequestTransitionPage()
        {
            if (transitionFrame >= 0) return;   // 이번 프레임에 이미 요청됨
            transitionFrame = Time.frameCount;
        }

        void LateUpdate()
        {
            if (cfg == null) return;
            if (transitionFrame < 0) return;
            // 오디오 시계로 예약한다: 바로 뒤 씬 불러오기로 화면이 멈춰도 0.15초 뒤에 정확히 울림
            float delay = clickFrame == transitionFrame ? Mathf.Max(0f, clickTime + TransitionPageDelay - Time.unscaledTime) : 0f;
            transitionFrame = -1;
            Play(cfg.uiSfx != null ? cfg.uiSfx.page : null, 1f, delay);
        }

        const float TransitionPageDelay = 0.15f;   // 화면 전환 버튼: 클릭 뒤 종이 넘김까지

        void StopClickThisFrame(int f) { if (clickFrame == f && lastClick != null) lastClick.Stop(); }

        void PlayPopup(bool open)
        {
            int f = Time.frameCount;
            if (popupFrame == f || pageFrame == f) return;
            StopClickThisFrame(f);
            if (Play(cfg.uiSfx != null ? (open ? cfg.uiSfx.selectOpen : cfg.uiSfx.selectClose) : null, 1f) != null) popupFrame = f;
        }

        void PlayPage(float volume = 1f)
        {
            int f = Time.frameCount;
            if (pageFrame == f) return;
            StopClickThisFrame(f);
            if (Play(cfg.uiSfx != null ? cfg.uiSfx.page : null, volume) != null) pageFrame = f;
        }

        /// <summary>소스를 돌려 쓰며 한 번 울림. 음높이는 ±uiPitchRandom 무작위 (같은 소리가 반복되는 티를 줄임)</summary>
        AudioSource Play(UiSfxSlot slot, float volume, float delay = 0f)
        {
            if (slot == null || slot.clip == null) return null;
            var s = uiSources[uiNext];
            uiNext = (uiNext + 1) % uiSources.Length;
            float r = Mathf.Clamp(cfg.uiPitchRandom, 0f, 0.5f);
            s.Stop();
            s.pitch = 1f + Random.Range(-r, r);
            s.clip = slot.clip;
            s.volume = Mathf.Clamp01(slot.volume * cfg.uiVolume * volume);
            if (delay > 0f) s.PlayScheduled(AudioSettings.dspTime + delay); else s.Play();
            return s;
        }

        void HookButtons()
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mark = b.GetComponent<UiClickSound>();
                if (mark == null) mark = b.gameObject.AddComponent<UiClickSound>();
                if (mark.hooked || mark.mute) continue;
                mark.hooked = true;
                var target = mark;
                b.onClick.AddListener(() => { if (!target.mute) Click(); });
            }
        }
    }
}
