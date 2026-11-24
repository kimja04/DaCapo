using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Rules
{
    /// <summary>
    /// 글자와 안내 화면. 판 위(스테이지 이름, 코드, 새 글자), 판 아래(지금 규칙, 조작 안내), 클리어 카드, 주인공이 없을 때의 알림.
    /// 좌표는 1920x1080 기준이고 판은 화면 가운데에서 약간 아래(중심 y -40)에 놓입니다.
    /// </summary>
    public sealed class RuleHud : MonoBehaviour
    {
        static Color H(uint rgb, float a = 1f) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a); }

        StageTheme theme;
        RectTransform root, chipLayer, clearCard, toast;
        Text stageLabel, title, hook, chord, newWords, hint, keys, moves, clearTitle, clearSub, clearChord, clearKeys, toastText, noteText;
        Image dim;
        float clearT, toastT;
        bool clearShown;
        readonly List<Image> dots = new List<Image>();

        public static RuleHud Build(RectTransform canvasRoot, StageTheme theme)
        {
            var layer = UiFactory.Rect("Hud", canvasRoot); UiFactory.Stretch(layer);
            var hud = layer.gameObject.AddComponent<RuleHud>();
            hud.Create(layer, theme);
            return hud;
        }

        Text Make(string name, string text, int size, Color c, TextAnchor anchor, Vector2 pos, float width, FontStyle style = FontStyle.Normal, RectTransform parent = null)
        {
            var t = UiFactory.Label(name, parent != null ? parent : root, text, size, c, anchor, style);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(anchor == TextAnchor.MiddleLeft ? 0f : anchor == TextAnchor.MiddleRight ? 1f : 0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, size * 1.6f);
            rt.anchoredPosition = pos;
            return t;
        }

        void Create(RectTransform layer, StageTheme t)
        {
            root = layer; theme = t;
            Color gold = theme.accent, text = theme.textPrimary, muted = theme.textMuted;
            const float L = -650f, R = 650f;
            stageLabel = Make("Stage", "STAGE 1", 26, gold, TextAnchor.MiddleLeft, new Vector2(L, 484f), 600f, FontStyle.Bold);
            title = Make("Title", "", 56, text, TextAnchor.MiddleLeft, new Vector2(L, 430f), 900f, FontStyle.Bold);
            hook = Make("Hook", "", 25, muted, TextAnchor.MiddleLeft, new Vector2(L, 372f), 1300f);
            chord = Make("Chord", "", 36, theme.starColor, TextAnchor.MiddleRight, new Vector2(R, 484f), 600f, FontStyle.Bold);
            newWords = Make("NewWords", "", 26, text, TextAnchor.MiddleRight, new Vector2(R, 430f), 700f);
            moves = Make("Moves", "", 24, muted, TextAnchor.MiddleRight, new Vector2(R, 372f), 500f);

            chipLayer = UiFactory.Rect("Chips", root);
            chipLayer.anchorMin = chipLayer.anchorMax = new Vector2(0.5f, 0.5f);
            chipLayer.sizeDelta = new Vector2(1300f, 70f);
            chipLayer.anchoredPosition = new Vector2(0f, -442f);
            hint = Make("Hint", "", 22, muted, TextAnchor.MiddleCenter, new Vector2(0f, -490f), 1500f);
            keys = Make("Keys", "방향키 / WASD 이동     Z 되돌리기     R 처음부터     N / P 다음 / 이전 스테이지", 20, new Color(muted.r, muted.g, muted.b, 0.75f), TextAnchor.MiddleCenter, new Vector2(0f, -522f), 1500f);

            // 스테이지 점 (맨 위 가운데)
            for (int i = 0; i < RuleStages.All.Length; i++)
            {
                var dot = UiFactory.Img("Dot" + i, root, SpriteFactory.Circle(), gold);
                var rt = dot.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(14f, 14f);
                rt.anchoredPosition = new Vector2((i - (RuleStages.All.Length - 1) * 0.5f) * 30f, 508f);
                dots.Add(dot);
            }

            // 주인공이 사라졌을 때, 힌트 알림
            toast = UiFactory.Rect("Toast", root);
            toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 0.5f);
            toast.sizeDelta = new Vector2(760f, 76f);
            toast.anchoredPosition = new Vector2(0f, -40f);
            var tb = UiFactory.Img("Bg", toast, SpriteFactory.RoundedRect(18), new Color(0.04f, 0.05f, 0.09f, 0.92f), Image.Type.Sliced); UiFactory.Stretch(tb.rectTransform);
            var to = UiFactory.Img("Ol", toast, SpriteFactory.RoundedOutline(18, 3), gold, Image.Type.Sliced); UiFactory.Stretch(to.rectTransform);
            toastText = Make("T", "", 28, text, TextAnchor.MiddleCenter, Vector2.zero, 740f, FontStyle.Bold, toast);
            toast.gameObject.SetActive(false);

            // 클리어 카드
            dim = UiFactory.Img("Dim", root, null, theme.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.gameObject.SetActive(false);
            clearCard = UiFactory.Rect("Clear", root);
            clearCard.anchorMin = clearCard.anchorMax = new Vector2(0.5f, 0.5f);
            clearCard.sizeDelta = new Vector2(820f, 440f);
            clearCard.anchoredPosition = new Vector2(0f, -10f);
            var cb = UiFactory.Img("Bg", clearCard, SpriteFactory.RoundedRect(26), theme.resultCard, Image.Type.Sliced); UiFactory.Stretch(cb.rectTransform);
            var co = UiFactory.Img("Ol", clearCard, SpriteFactory.RoundedOutline(26, 3), theme.resultBorder, Image.Type.Sliced); UiFactory.Stretch(co.rectTransform);
            clearTitle = Make("CT", "CLEAR", 78, theme.starColor, TextAnchor.MiddleCenter, new Vector2(0f, 120f), 780f, FontStyle.Bold, clearCard);
            clearSub = Make("CS", "", 34, text, TextAnchor.MiddleCenter, new Vector2(0f, 38f), 780f, FontStyle.Bold, clearCard);
            clearChord = Make("CC", "", 30, gold, TextAnchor.MiddleCenter, new Vector2(0f, -22f), 780f, FontStyle.Normal, clearCard);
            noteText = Make("CN", "", 24, muted, TextAnchor.MiddleCenter, new Vector2(0f, -78f), 780f, FontStyle.Normal, clearCard);
            clearKeys = Make("CK", "", 26, text, TextAnchor.MiddleCenter, new Vector2(0f, -150f), 780f, FontStyle.Bold, clearCard);
            clearCard.gameObject.SetActive(false);
        }

        public void SetStage(int index, RuleStage s)
        {
            stageLabel.text = "STAGE " + (index + 1);
            title.text = s.Title;
            hook.text = s.Hook;
            chord.text = s.Chord;
            newWords.text = "새 글자  " + s.NewWords;
            hint.text = s.Hint;
            for (int i = 0; i < dots.Count; i++)
            {
                var c = theme.accent; c.a = i == index ? 1f : 0.28f;
                dots[i].color = c;
                dots[i].rectTransform.sizeDelta = i == index ? new Vector2(18f, 18f) : new Vector2(12f, 12f);
            }
            HideClear();
        }

        public void SetMoves(int moves_) { moves.text = moves_ + "수"; }

        /// <summary>지금 성립한 문장을 아래에 칩으로 보여 준다.</summary>
        public void SetRules(RuleWorld world)
        {
            for (int i = chipLayer.childCount - 1; i >= 0; i--) Destroy(chipLayer.GetChild(i).gameObject);
            var names = new List<string>();
            foreach (var s in world.Sentences)
                names.Add(s.Prop == RuleWorld.Equals
                    ? RuleWorld.NameOf(s.Noun, true) + " = " + RuleWorld.NameOf(s.Target, true)
                    : RuleWorld.NameOf(s.Noun, true) + " " + RuleWorld.NameOf(s.Prop, true));
            // 같은 문장이 겹치면 한 줄로 합친다. 앞의 오브젝트는 판 위와 같은 그림으로 보여 준다.
            var uniq = new List<string>();
            var icon = new List<int>();
            foreach (var s in world.Sentences)
            {
                string n = s.Prop == RuleWorld.Equals
                    ? RuleWorld.NameOf(s.Noun, true) + " = " + RuleWorld.NameOf(s.Target, true)
                    : RuleWorld.NameOf(s.Noun, true) + " " + RuleWorld.NameOf(s.Prop, true);
                if (!uniq.Contains(n)) { uniq.Add(n); icon.Add(s.Noun); }
            }
            const float w = 230f, gap = 14f;
            float total = uniq.Count * w + Mathf.Max(0, uniq.Count - 1) * gap;
            for (int i = 0; i < uniq.Count; i++)
            {
                float x = -total * 0.5f + w * 0.5f + i * (w + gap) + 1300f * 0.5f;
                var bg = UiFactory.Img("Chip", chipLayer, SpriteFactory.RoundedRect(14), theme.buttonFill, Image.Type.Sliced);
                var rt = bg.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(w, 58f);
                rt.anchoredPosition = new Vector2(x, 0f);
                var ol = UiFactory.Img("Ol", rt, SpriteFactory.RoundedOutline(14, 2), theme.buttonBorder, Image.Type.Sliced); UiFactory.Stretch(ol.rectTransform);
                var holder = UiFactory.Rect("Icon", rt);
                holder.anchorMin = holder.anchorMax = new Vector2(0f, 0.5f);
                holder.sizeDelta = new Vector2(100f, 100f);
                holder.anchoredPosition = new Vector2(34f, 0f);
                holder.localScale = Vector3.one * 0.5f;
                RuleIcons.Draw(holder, icon[i], 100f);
                var tx = UiFactory.Label("T", rt, uniq[i], 28, theme.accent, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiFactory.Stretch(tx.rectTransform);
                tx.rectTransform.offsetMin = new Vector2(60f, 0f);
            }
            if (uniq.Count > 0)
            {
                var lab = UiFactory.Label("Lab", chipLayer, "지금 규칙", 20, theme.textMuted, TextAnchor.MiddleRight);
                lab.rectTransform.anchorMin = lab.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                lab.rectTransform.pivot = new Vector2(1f, 0.5f);
                lab.rectTransform.sizeDelta = new Vector2(150f, 30f);
                lab.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + 1300f * 0.5f - 18f, 0f);
            }
        }

        public void Toast(string message, float seconds = 2.4f)
        {
            toastText.text = message;
            toast.gameObject.SetActive(true);
            toastT = seconds;
        }

        public void HideToast() { toastT = 0f; toast.gameObject.SetActive(false); }

        public void ShowClear(RuleStage s, int moveCount, bool hasNext)
        {
            clearShown = true; clearT = 0f;
            dim.gameObject.SetActive(true); clearCard.gameObject.SetActive(true);
            clearSub.text = s.Title;
            clearChord.text = s.Chord + " 완성";
            noteText.text = moveCount + "수로 클리어";
            clearKeys.text = hasNext ? "Enter  다음 스테이지        R  다시" : "Enter  처음으로        R  다시";
            clearCard.localScale = Vector3.one * 0.85f;
        }

        public void HideClear()
        {
            clearShown = false;
            if (dim != null) dim.gameObject.SetActive(false);
            if (clearCard != null) clearCard.gameObject.SetActive(false);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (clearShown)
            {
                clearT += dt;
                float k = Mathf.Clamp01(clearT / 0.35f);
                float e = 1f - Mathf.Pow(1f - k, 3f);
                clearCard.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, e);
                var d = theme.resultDim; d.a *= e; dim.color = d;
            }
            if (toastT > 0f)
            {
                toastT -= dt;
                if (toastT <= 0f) toast.gameObject.SetActive(false);
            }
        }
    }
}
