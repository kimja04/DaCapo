using System;
using Dacapo.Story;
using Dacapo.V2;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// Esc 메뉴. 어느 화면에서나 Esc 를 누르면 화면이 어두워지고 인트로의 DaCapo 와 같은 글씨로 버튼이 뜬다.
    ///  - 스테이지 플레이 중: Back to Map, Quit Game
    ///  - 맵·스토리 컷신·엔딩·인트로: Quit Game 만
    /// 다시 Esc 를 누르거나 빈 곳을 누르면 닫힌다. Esc 로 닫는 창(아이템 설명, 선택 창)과 아이템 조준이 열려 있으면 그것부터 닫는다.
    /// 메뉴가 떠 있는 동안 다른 화면은 키·마우스를 받지 않는다 (Blocking 을 확인). 음악과 화면 연출은 계속된다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]      // 다른 화면이 같은 프레임의 Esc·클릭을 읽기 전에 열고 닫는다
    public sealed class EscMenu : MonoBehaviour
    {
        const int FontSize = 110;
        const float Gap = 170f;

        sealed class Entry { public RectTransform hit; public Text text; public Action act; public float hover; }

        static EscMenu instance;
        static UnityEngine.Object mapOwner;     // 맵으로 돌아갈 수 있는 화면의 주인 (씬과 함께 사라지면 무효)
        static Action mapReturn;
        static int closedFrame = -1;

        Canvas canvas;
        Entry map, quit;
        bool open;

        /// <summary>true 면 다른 화면은 입력을 받지 않는다 (메뉴가 열려 있거나 이번 프레임에 닫힘)</summary>
        public static bool Blocking { get { return (instance != null && instance.open) || Time.frameCount == closedFrame; } }

        /// <summary>스테이지가 "맵으로 돌아가기"를 알려 준다. owner 가 사라지면(씬을 벗어나면) 버튼도 없어진다</summary>
        public static void SetMapReturn(UnityEngine.Object owner, Action back) { mapOwner = owner; mapReturn = back; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (instance != null) return;
            var go = new GameObject("EscMenu");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<EscMenu>();
            SceneManager.sceneLoaded += (scene, mode) => { if (instance != null) instance.Close(); };
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (open) Close();
                else if (!OtherWindowOpen()) Open();
                return;
            }
            if (open) UpdateButtons();
        }

        static bool OtherWindowOpen()
        {
            if (StarController.Current != null && StarController.Current.WantsEsc) return true;
            var popup = FindAnyObjectByType<StageSelectPopup>();
            return popup != null && popup.IsVisible;
        }

        void Open()
        {
            if (canvas == null) Build();
            // 스테이지 위에 컷신이 떠 있으면 컷신 화면으로 본다
            bool toMap = mapOwner != null && mapReturn != null && FindAnyObjectByType<PianoDive>() == null;
            map.hit.gameObject.SetActive(toMap);
            map.hit.anchoredPosition = new Vector2(0f, Gap * 0.5f);
            quit.hit.anchoredPosition = new Vector2(0f, toMap ? -Gap * 0.5f : 0f);
            map.hover = quit.hover = 0f;
            canvas.gameObject.SetActive(true);
            open = true;
            UpdateButtons();
        }

        void Close()
        {
            if (!open) return;
            open = false;
            closedFrame = Time.frameCount;
            canvas.gameObject.SetActive(false);
        }

        void UpdateButtons()
        {
            var mouse = Mouse.current;
            // 뗄 때 반응한다: 누를 때 닫으면 같은 클릭이 아래 화면의 버튼까지 누른다
            bool click = mouse != null && mouse.leftButton.wasReleasedThisFrame;
            bool onButton = false;
            foreach (var e in new[] { map, quit })
            {
                if (!e.hit.gameObject.activeSelf) continue;
                bool over = mouse != null && RectTransformUtility.RectangleContainsScreenPoint(e.hit, mouse.position.ReadValue(), null);
                e.hover = Mathf.MoveTowards(e.hover, over ? 1f : 0f, Time.unscaledDeltaTime * 6f);
                e.text.color = new Color(1f, 1f, 1f, 0.7f + 0.3f * e.hover);
                e.text.rectTransform.localScale = Vector3.one * (1f + 0.07f * e.hover);
                if (!over) continue;
                onButton = true;
                if (click) { MenuAudio.Click(); Close(); e.act(); return; }
            }
            if (click && !onButton) Close();
        }

        void Build()
        {
            canvas = UiFactory.CreateCanvas();
            canvas.transform.SetParent(transform, false);
            canvas.sortingOrder = 30000;            // 컷신(5000)과 전환 화면보다 위
            var root = (RectTransform)canvas.transform;
            var dim = UiFactory.Img("Dim", root, null, new Color(0.015f, 0.02f, 0.05f, 0.88f));
            dim.raycastTarget = true;               // 아래 화면의 버튼이 눌리지 않게
            UiFactory.Stretch(dim.rectTransform);
            map = MakeEntry(root, "Back to Map", () => { var back = mapReturn; if (mapOwner != null && back != null) back(); });
            quit = MakeEntry(root, "Quit Game", Quit);
            canvas.gameObject.SetActive(false);
        }

        // 글씨만 있는 버튼: 인트로의 이름처럼 큰 이탤릭 세리프에 아래로 갈수록 옅어지는 색
        static Entry MakeEntry(RectTransform root, string label, Action act)
        {
            var hit = UiFactory.Rect(label, root);
            hit.anchorMin = hit.anchorMax = hit.pivot = new Vector2(0.5f, 0.5f);
            hit.sizeDelta = new Vector2(760f, 140f);
            var rect = UiFactory.Rect("Text", hit);
            UiFactory.Stretch(rect);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = PianoDive.TitleFont();
            text.fontStyle = PianoDive.TitleStyle;
            text.fontSize = FontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = label;
            rect.gameObject.AddComponent<PianoTitleGradient>();
            return new Entry { hit = hit, text = text, act = act };
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
