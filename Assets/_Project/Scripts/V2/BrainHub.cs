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
            public Sprite nodeImage;
            public Sprite stageBackground;
            [Tooltip("뇌 이미지 기준 위치 (왼쪽 아래 0,0 / 오른쪽 위 1,1)")]
            public Vector2 anchor;
        }

        public StageTheme theme;
        public Sprite brainImage;
        public Node tutorial;
        public Node[] nodes;

        Canvas selection;
        bool loading;

        void Start()
        {
            StarBootstrap.EnsureEventSystem();
            UiFactory.SetFont(theme);
            if (Camera.main != null) Camera.main.backgroundColor = theme.background;
            selection = UiFactory.CreateCanvas();
            selection.transform.SetParent(transform, false);
            var root = (RectTransform)selection.transform;
            var title = UiFactory.Label("Title", root, "뇌 스테이지", 54, theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 0.93f);
            title.rectTransform.sizeDelta = new Vector2(620f, 80f);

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
                var pin = MakeButton(picture.rectTransform, "Stage" + (i + 1), (i + 1).ToString("00"),
                    theme, node.nodeImage, new Vector2(96, 96), () => Open(node));
                pin.anchorMin = pin.anchorMax = node.anchor;
                var name = UiFactory.Label("Name", pin, node.stage.title, 25, theme.textPrimary, TextAnchor.UpperCenter);
                name.rectTransform.anchorMin = name.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                name.rectTransform.pivot = new Vector2(0.5f, 1f);
                name.rectTransform.anchoredPosition = new Vector2(0, -8);
                name.rectTransform.sizeDelta = new Vector2(220, 42);
            }
        }

        static readonly HashSet<string> completedLessons = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLessonProgress()
        {
            completedLessons.Clear();
        }

        void Open(Node node)
        {
            if (loading || !Application.CanStreamedLevelBeLoaded(node.sceneName)) return;
            loading = true;
            bool needsLesson = node.itemLesson != null && tutorial != null &&
                Application.CanStreamedLevelBeLoaded(tutorial.sceneName) && !completedLessons.Contains(node.sceneName);
            if (needsLesson) LoadNode(tutorial, node);
            else LoadNode(node);
        }

        static void LoadNode(Node node, Node practiceFor = null)
        {
            if (node.stageBackground != null || practiceFor != null)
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
                        game.startAfterLesson = () => LoadNode(practiceFor);
                    }
                }
                SceneManager.sceneLoaded += ConfigureStage;
            }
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
