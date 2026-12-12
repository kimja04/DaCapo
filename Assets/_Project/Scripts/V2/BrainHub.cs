using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace Dacapo.V2
{
    public sealed class BrainHub : MonoBehaviour
    {
        [Serializable]
        public class Node
        {
            public StarStage stage;
            public string sceneName;
            public StarStage itemLesson;
            [Tooltip("본 스테이지를 클리어하기 전의 이미지")]
            public Sprite nodeImage;
            [Tooltip("본 스테이지를 클리어한 뒤의 이미지. 비우면 공통 클리어 이미지를 사용합니다.")]
            public Sprite clearedNodeImage;
            public Sprite stageBackground;
            [Tooltip("뇌 이미지 기준 위치 (왼쪽 아래 0,0 / 오른쪽 위 1,1)")]
            public Vector2 anchor;
            [Tooltip("노드를 눌렀을 때 뜨는 선택 창의 편지지 그림")]
            public Sprite letterImage;
        }

        public StageTheme theme;
        public Sprite brainImage;
        public Node tutorial;
        public Node[] nodes;
        [Tooltip("개별 클리어 이미지가 없는 스테이지에 사용할 공통 이미지")]
        public Sprite defaultClearedNodeImage;
        [Header("스테이지 선택 창")]
        [Tooltip("아이템 아이콘·편지 조각(별)·다이아몬드 그림 (StarArt 파일). 비우면 글자와 도형으로 그림")]
        public StarArt art;
        public StageSelectPopup.Settings popupSettings = new StageSelectPopup.Settings();

        Canvas selection;
        StageSelectPopup popup;
        bool loading;

        void Start()
        {
            StarBootstrap.EnsureEventSystem();
            UiFactory.SetFont(theme);
            if (Camera.main != null) Camera.main.backgroundColor = theme.background;
            selection = UiFactory.CreateCanvas();
            selection.transform.SetParent(transform, false);
            var root = (RectTransform)selection.transform;

            // 이미지와 버튼을 같은 비율의 영역에 놓아 화면 크기가 달라져도 위치가 일치한다.
            var area = UiFactory.Rect("BrainMapArea", root);
            area.anchorMin = new Vector2(0.04f, 0.12f);
            area.anchorMax = new Vector2(0.96f, 0.84f);
            area.offsetMin = area.offsetMax = Vector2.zero;
            var picture = UiFactory.Img("BrainImage", area, brainImage, Color.white);
            var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = brainImage != null ? brainImage.rect.width / brainImage.rect.height : 1.8f;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            picture.enabled = brainImage != null;

            for (int i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                if (node == null || node.stage == null) continue;
                var sprite = NodeSprite(node, out bool showClearBadge);
                var pin = MakeButton(picture.rectTransform, "Stage" + (i + 1), (i + 1).ToString("00"),
                    theme, sprite, new Vector2(96, 96), () => Open(node));
                pin.anchorMin = pin.anchorMax = node.anchor;
                if (showClearBadge) AddClearBadge(pin);
                var name = UiFactory.Label("Name", pin, node.stage.title, 25, theme.textPrimary, TextAnchor.UpperCenter);
                name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                name.rectTransform.pivot = new Vector2(0.5f, 1f);
                name.rectTransform.anchoredPosition = new Vector2(0, -8);
                name.rectTransform.sizeDelta = new Vector2(220, 42);
            }

            // 선택 창 (X 버튼 위치는 popupSettings.closeButtonPos로 화면에 고정)
            popup = StageSelectPopup.Create(root, theme, art, popupSettings);
        }

        Sprite NodeSprite(Node node, out bool showClearBadge)
        {
            bool cleared = !string.IsNullOrEmpty(node.sceneName) && bestStars.ContainsKey(node.sceneName);
            var clearedSprite = node.clearedNodeImage != null ? node.clearedNodeImage : defaultClearedNodeImage;
            showClearBadge = cleared && clearedSprite == null;
            return cleared && clearedSprite != null ? clearedSprite : node.nodeImage;
        }

        void AddClearBadge(RectTransform pin)
        {
            var badge = UiFactory.Img("ClearBadge", pin, SpriteFactory.RoundedRect(12), theme.playFill, Image.Type.Sliced);
            var rect = badge.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, 31f);
            rect.sizeDelta = new Vector2(96f, 34f);
            var label = UiFactory.Label("Label", rect, "클리어", 21, theme.playIcon, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(label.rectTransform);
        }

        // 게임이 켜져 있는 동안만 기억하는 클리어 기록 (게임을 켤 때 비움)
        static readonly HashSet<string> completedLessons = new HashSet<string>();
        static readonly Dictionary<string, int> bestStars = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetLessonProgress()
        {
            completedLessons.Clear();
            bestStars.Clear();
        }

        /// <summary>본 스테이지를 완주했을 때: 더 많은 별을 얻었으면 기록을 갱신</summary>
        internal static void RecordStars(string sceneName, int stars)
        {
            int old;
            if (!bestStars.TryGetValue(sceneName, out old) || stars > old) bestStars[sceneName] = stars;
        }

        internal static bool LessonCleared(string sceneName) { return completedLessons.Contains(sceneName); }
        internal static int BestStars(string sceneName) { int v; return bestStars.TryGetValue(sceneName, out v) ? v : 0; }
        internal static void MarkLessonCleared(string sceneName) { completedLessons.Add(sceneName); }

        // 노드를 누르면 바로 씬으로 가지 않고 선택 창을 띄운다 (튜토리얼 / 본 스테이지)
        void Open(Node node)
        {
            if (loading || !Application.CanStreamedLevelBeLoaded(node.sceneName)) return;
            popup.Show(MakeEntry(node));
        }

        internal StageSelectPopup.Entry MakeEntry(Node node)
        {
            var lesson = node.itemLesson;
            // 잠금 여부는 "연습 스테이지가 연결돼 있는가"로만 정한다 (씬을 불러올 수 있는지는 누를 때 확인)
            bool hasLesson = lesson != null && tutorial != null;
            return new StageSelectPopup.Entry
            {
                letter = node.letterImage,
                itemName = lesson != null ? lesson.title : node.stage.title,
                item = lesson != null ? lesson.lessonItem : ItemKind.DaCapo,
                // 연습 스테이지가 없는 노드는 본 스테이지를 바로 열어 둔다
                lessonCleared = !hasLesson || LessonCleared(node.sceneName),
                bestStars = BestStars(node.sceneName),
                totalStars = node.stage.Map.StarsTotal,
                openLesson = () =>
                {
                    if (!hasLesson || loading || !Application.CanStreamedLevelBeLoaded(tutorial.sceneName)) return;
                    loading = true; LoadNode(tutorial, node);
                },
                openStage = () => { if (!loading) { loading = true; LoadNode(node); } },
            };
        }

        static void LoadNode(Node node, Node practiceFor = null)
        {
            void ConfigureStage(Scene scene, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= ConfigureStage;
                if (scene.name != node.sceneName) return;
                var game = FindAnyObjectByType<StarBootstrap>();
                if (game == null) return;
                if (node.stageBackground != null) game.background = node.stageBackground;
                if (practiceFor != null)
                {
                    game.stage = practiceFor.itemLesson;
                    game.onLessonCompleted = () => completedLessons.Add(practiceFor.sceneName);
                    game.startAfterLesson = () => LoadNode(practiceFor);   // 결과 화면 "본 스테이지 시작 (Enter)"
                }
                else game.onStageFinished = stars => RecordStars(node.sceneName, stars);   // 본 스테이지 최고 별 기록
            }
            SceneManager.sceneLoaded += ConfigureStage;
            MenuAudio.SceneChanging(node.sceneName);   // 종이 넘김 소리 + 메인 음악 페이드아웃 시작
            SceneManager.LoadScene(node.sceneName);
        }

        internal static void AddReturnButton(RectTransform root, StageTheme theme, Action back)
        {
            var rect = MakeButton(root, "BrainMapButton", "맵 선택", theme, null, new Vector2(156, 58), back);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-48, -20);
        }

        static RectTransform MakeButton(RectTransform parent, string name, string label, StageTheme theme,
            Sprite sprite, Vector2 size, Action onClick)
        {
            var image = UiFactory.Img(name, parent, sprite != null ? sprite : SpriteFactory.RoundedRect(20),
                sprite != null ? Color.white : theme.buttonFill, sprite != null ? Image.Type.Simple : Image.Type.Sliced);
            image.preserveAspect = sprite != null;
            image.raycastTarget = true;
            image.rectTransform.sizeDelta = size;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());
            var text = UiFactory.Label("Label", image.transform, label, 32, theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(text.rectTransform);
            return image.rectTransform;
        }
    }
}
