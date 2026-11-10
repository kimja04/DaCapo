using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 화면 뒤쪽의 우주 느낌 배경(번진 빛, 소용돌이 고리, 별빛).
    ///
    /// 진행(SetProgress)에 따라 번진 빛과 고리의 색이 지나온 길의 색(초반 보라 → 끝 주황)으로
    /// 서서히 물듭니다. 색이 한 번에 툭 바뀌지 않고 부드럽게 이어지도록 Update에서 조금씩 따라갑니다.
    /// 나중에 BPM에 맞춰 반응하는 이펙트(M6)도 이 배경 요소들을 움직이는 방식으로 붙일 예정입니다.
    /// </summary>
    public class BackgroundView : MonoBehaviour
    {
        StageTheme theme;
        Image solid;
        readonly List<Image> tinted = new List<Image>();   // 진행 색으로 물드는 요소들
        readonly List<Color> baseColors = new List<Color>(); // 각 요소의 원래 색 (테마에 적힌 색)
        readonly List<Image> stars = new List<Image>();     // 박자에 맞춰 살짝 반짝이는 별빛
        float current, target;                              // 진행(0~1): 지금 보이는 값, 향해 가는 값

        /// <summary>박자 신호를 주는 오디오 담당. 연결하면 배경이 박자에 맞춰 뛴다. (비워 두어도 동작)</summary>
        public AudioConductor Conductor;

        public static BackgroundView Build(RectTransform root, StageTheme t, StageArt art=null)
        {
            var layer = UiFactory.Rect("Background", root);
            UiFactory.Stretch(layer);
            var view = layer.gameObject.AddComponent<BackgroundView>();
            view.Create(layer, t);
            if(art!=null&&art.background!=null)
            {
                for(int i=layer.childCount-1;i>=0;i--)Destroy(layer.GetChild(i).gameObject);
                view.tinted.Clear();view.baseColors.Clear();view.stars.Clear();
                view.solid=UiFactory.Img("BackgroundArt",layer,art.background,Color.white);
                UiFactory.Stretch(view.solid.rectTransform);view.customBackground=true;
            }
            return view;
        }

        /// <summary>진행 정도(0=시작, 1=마지막 박)를 알려 주면 배경이 그 색으로 서서히 바뀝니다.</summary>
        public void SetProgress(float progress)
        {
            target = Mathf.Clamp01(progress);
        }

        void Create(RectTransform layer, StageTheme t)
        {
            theme = t;

            solid = UiFactory.Img("Solid", layer, null, t.background);
            UiFactory.Stretch(solid.rectTransform);
            if(t.rehearsalRoom){RoomDecor.Build(layer);return;}

            // 번진 빛 (앵커 좌표: 화면 왼쪽 아래가 (0,0), 오른쪽 위가 (1,1))
            Blob(layer, new Vector2(0.125f, 0.833f), 820f, t.nebulaViolet);
            Blob(layer, new Vector2(0.896f, 0.130f), 900f, t.nebulaPink);
            Blob(layer, new Vector2(0.833f, 0.870f), 520f, t.nebulaOrange);
            Blob(layer, new Vector2(0.094f, 0.111f), 700f, t.nebulaViolet2);

            // 소용돌이 고리 (납작한 타원을 기울여서 겹쳐 그림)
            Ring(layer, new Vector2(0.177f, 0.778f), 600f, 184f, 22f, t.ringViolet);
            Ring(layer, new Vector2(0.177f, 0.778f), 480f, 136f, 22f, t.ringPink);
            Ring(layer, new Vector2(0.844f, 0.185f), 640f, 200f, 18f, t.ringPink);
            Ring(layer, new Vector2(0.844f, 0.185f), 500f, 144f, 18f, t.ringViolet);
            Ring(layer, new Vector2(0.917f, 0.741f), 360f, 112f, -16f, t.ringOrange);

            // 별빛 (색이 변하지 않음)
            Vector2[] starPositions =
            {
                new Vector2(0.313f, 0.926f), new Vector2(0.646f, 0.944f), new Vector2(0.771f, 0.796f),
                new Vector2(0.063f, 0.444f), new Vector2(0.948f, 0.444f), new Vector2(0.469f, 0.037f),
                new Vector2(0.208f, 0.056f)
            };
            foreach (var s in starPositions)
            {
                var star = UiFactory.Img("Star", layer, SpriteFactory.Circle(), t.star);
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = s;
                star.rectTransform.sizeDelta = new Vector2(7f, 7f);
                stars.Add(star);
            }

            Apply();
        }

        void Blob(Transform parent, Vector2 anchor, float diameter, Color color)
        {
            var img = UiFactory.Img("Nebula", parent, SpriteFactory.SoftCircle(), color);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = anchor;
            img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
            tinted.Add(img);
            baseColors.Add(color);
        }

        void Ring(Transform parent, Vector2 anchor, float width, float height, float angle, Color color)
        {
            var img = UiFactory.Img("Swirl", parent, SpriteFactory.Ring(0.008f, 0, 512), color);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = anchor;
            img.rectTransform.sizeDelta = new Vector2(width, height);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            tinted.Add(img);
            baseColors.Add(color);
        }

        // 매 프레임 Unity가 불러 줍니다. 목표 진행 색을 향해 조금씩 다가가고, 박자에 맞춰 살짝 뛰게 합니다.
        void Update()
        {
            if (Mathf.Abs(target - current) < 0.0005f)
            {
                current = target;
            }
            else
            {
                float rate = 4f / Mathf.Max(0.05f, theme.bgTransition);
                current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-Time.deltaTime * rate));
            }
            Apply();
        }

        // 현재 진행 색을 각 요소의 원래 색에 섞어서 칠하고, 박자 신호(Pulse)만큼 크기와 밝기를 키운다.
        void Apply()
        {
            if(customBackground||theme.rehearsalRoom)return;
            float pulse = Conductor != null ? Conductor.Pulse : 0f;
            Color progressColor = theme.PathColor(current);
            float scale = 1f + pulse * theme.pulseScale;
            float brighten = 1f + pulse * theme.pulseBrighten;

            for (int i = 0; i < tinted.Count; i++)
            {
                Color b = baseColors[i];
                Color mixed = Color.Lerp(b, new Color(progressColor.r, progressColor.g, progressColor.b, b.a), theme.bgShift);
                mixed.a = Mathf.Clamp01(b.a * brighten);
                tinted[i].color = mixed;
                tinted[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
            }
            solid.color = Color.Lerp(theme.background, progressColor, theme.bgBaseTint);

            for (int i = 0; i < stars.Count; i++)
            {
                Color s = theme.star;
                s.a = Mathf.Clamp01(s.a * (0.75f + 0.6f * pulse));
                stars[i].color = s;
            }
        }
        bool customBackground;
    }
}
