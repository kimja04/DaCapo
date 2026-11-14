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
    public partial class BackgroundView : MonoBehaviour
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
                if(art.noteGlyphs!=null&&art.noteGlyphs.Length>0)view.BuildNotes(layer,art.noteGlyphs);
            }
            return view;
        }

        /// <summary>진행 정도(0=시작, 1=마지막 박)를 알려 주면 배경이 그 색으로 서서히 바뀝니다.</summary>
        public void SetProgress(float progress)
        {
            target = Mathf.Clamp01(progress);
        }

        // ---- 꿈속에 떠다니는 음표: 기억이 돌아올수록(진행도) 개수와 선명도가 늘어난다 ----
        class FloatNote{public Image img;public Vector2 anchor;public float phase,baseAlpha;public int order;}
        readonly List<FloatNote> notes=new List<FloatNote>();
        const int NoteMax=36,NoteMin=12;
        static float Hash(float a,float b){float t=Mathf.Sin(a*127.1f+b*311.7f)*43758.5453f;return t-Mathf.Floor(t);}

        void BuildNotes(RectTransform layer,Sprite[] glyphs)
        {
            var root=UiFactory.Rect("FloatingNotes",layer);UiFactory.Stretch(root);
            Color[] palette={Color.white}; // 배경 음표는 모두 흰색
            int made=0;
            for(int i=0;i<500&&made<NoteMax;i++)
            {
                float x=40+Hash(i,21)*1840f,y=150+Hash(i,22)*880f; // 1920x1080 기준 좌표(위에서 아래로)
                if(x>320&&x<1600&&y>150&&y<960)continue;            // 맵 자리는 비워 둔다
                if(y<190&&((x>40&&x<620)||x>1030))continue;         // 상단 HUD 자리
                if(y>940&&x>480&&x<1440)continue;                   // 하단 안내 글자 자리
                float sz=7+Hash(i,23)*15,rot=(Hash(i,27)-.5f)*40f;
                var img=UiFactory.Img("Note",root,glyphs[Mathf.Min(glyphs.Length-1,Mathf.FloorToInt(Hash(i,26)*3))],palette[Mathf.FloorToInt(Hash(i,24)*palette.Length)]);
                var rt=img.rectTransform;
                var a=new Vector2(x/1920f,1f-y/1080f);
                rt.anchorMin=rt.anchorMax=a;rt.pivot=new Vector2(20f/110f,0.375f);
                rt.sizeDelta=new Vector2(110f,80f)*(sz/14f)*1.0f;
                rt.localRotation=Quaternion.Euler(0,0,-rot);
                img.raycastTarget=false;
                notes.Add(new FloatNote{img=img,anchor=a,phase=Hash(i,28)*6.28f,baseAlpha=.5f+Hash(i,25)*.5f,order=made});
                made++;
            }
        }

        void UpdateNotes()
        {
            if(notes.Count==0)return;
            int show=Mathf.Min(notes.Count,NoteMin+Mathf.FloorToInt(current*24f));
            float alphaBase=.20f+.62f*current;
            float pulse=Conductor!=null?Conductor.Pulse:0f;      // 박마다 1→0
            alphaBase*=1f+pulse*.6f;
            var pulseScale=Vector3.one*(1f+pulse*.3f);
            foreach(var n in notes)
            {
                bool on=n.order<show;
                n.img.enabled=on;
                if(!on)continue;
                var c=n.img.color;c.a=Mathf.Clamp01(alphaBase*n.baseAlpha);n.img.color=c;
                var rt=n.img.rectTransform;
                rt.localScale=pulseScale;
                rt.anchoredPosition=new Vector2(Mathf.Sin(Time.time*.45f+n.phase)*7f,Mathf.Sin(Time.time*.6f+n.phase*1.7f)*10f);
            }
        }

        void Create(RectTransform layer, StageTheme t)
        {
            theme = t;

            solid = UiFactory.Img("Solid", layer, null, t.background);
            UiFactory.Stretch(solid.rectTransform);
            if(t.modernUi){BuildModern(layer);return;}   // 모던 UI: BackgroundView.Modern.cs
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
            if (theme != null && theme.modernUi) { UpdateModern(); return; }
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
            UpdateNotes();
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
