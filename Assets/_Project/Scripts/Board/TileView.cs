using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>칸의 현재 상태. Normal=아무도 안 지나감, Visited=지나온 길, Current=캐릭터가 서 있는 칸</summary>
    public enum TileState { Normal, Visited, Current }

    /// <summary>
    /// 맵의 블록 한 칸을 화면에 그리는 컴포넌트.
    /// 칸의 종류(Kind)와 상태(State)가 정해지면, 그에 맞는 색과 장식(벽 무늬, 도착 표시 등)을 알아서 보여 줍니다.
    ///
    /// [MonoBehaviour란?]
    /// GameObject에 붙여서 쓰는 "내가 만든 컴포넌트"의 기본 틀입니다.
    /// Start(), Update() 같은 이름의 함수를 만들어 두면 Unity가 알맞은 때에 자동으로 불러 줍니다.
    /// </summary>
    public class TileView : MonoBehaviour
    {
        public RectTransform Rect { get; private set; }
        public TileKind Kind { get; private set; }

        StageTheme theme;
        StageArt art;
        Text symbol,routeLabel;
        bool collected;
        Image feedbackTint;
        float feedbackTime=-1;
        Color feedbackColor;
        TileState state = TileState.Normal;
        Color pathColor;
        float size;

        // 칸 하나를 이루는 그림들 (아래에 있는 것부터 위로 겹쳐 그려짐)
        Image glow, fill, outline, wallMark, goalRing, goalDot, itemIcon;
        Image startRing, startDot, charDot, charShine, carriedRepeat;
        Image hintBox, hintArrow, goalBeam;
        bool dream, hintOn;
        Vector2Int hintDir;
        bool carryingRepeat;

        RectTransform top; // 꿈속 연습실: 아이템·힌트·캐릭터는 가구보다 위 층에 그린다

        public static TileView Create(Transform parent, string name, TileKind kind, StageTheme theme, StageArt art=null, RectTransform overlay=null)
        {
            var rt = UiFactory.Rect(name, parent);
            var view = rt.gameObject.AddComponent<TileView>();
            view.art=art;
            if(overlay!=null&&art!=null&&art.Dream)
            {
                view.top=UiFactory.Rect(name+"_Top",overlay);
                view.top.anchorMin=view.top.anchorMax=new Vector2(0f,1f);
                view.top.pivot=new Vector2(0.5f,0.5f);
            }
            view.Init(rt, kind, theme);
            return view;
        }

        void Init(RectTransform rt, TileKind kind, StageTheme theme)
        {
            Rect = rt;
            Kind = kind;
            Transform TP = top != null ? (Transform)top : rt;
            this.theme = theme;

            // 칸의 위치는 부모(격자)의 왼쪽 위 모서리에서 칸 "중심"까지의 거리로 정합니다.
            // (중심이 기준이어야 커졌다 작아지는 애니메이션이 제자리에서 자연스럽게 보임)
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            glow = UiFactory.Img("Glow", rt, SpriteFactory.SoftCircle(), Color.white);
            fill = UiFactory.Img("Fill", rt, null, Color.white, Image.Type.Sliced);
            UiFactory.Stretch(fill.rectTransform);
            outline = UiFactory.Img("Outline", rt, null, Color.white, Image.Type.Sliced);
            UiFactory.Stretch(outline.rectTransform);
            dream = art != null && art.Dream;
            if (dream)
            {
                hintBox = UiFactory.Img("HintBox", TP, art.hintBox, Color.white);
                hintBox.raycastTarget = false; hintBox.enabled = false;
                goalBeam = UiFactory.Img("GoalBeam", TP, art.goalBeam, Color.white);
                goalBeam.raycastTarget = false; goalBeam.enabled = false;
                goalBeam.rectTransform.pivot = new Vector2(0.5f, 0f);
            }

            wallMark = UiFactory.Img("WallMark", rt, SpriteFactory.Ring(0.11f, 8), Color.white);
            goalRing = UiFactory.Img("GoalRing", TP, SpriteFactory.Ring(0.07f), Color.white);
            goalDot = UiFactory.Img("GoalDot", TP, SpriteFactory.Circle(), Color.white);
            IconKind item = kind == TileKind.ItemRepeatStart ? IconKind.RepeatStart :
                kind == TileKind.ItemRepeatEnd ? IconKind.RepeatEnd : kind == TileKind.ItemPitchUp ? IconKind.PitchUp : IconKind.Rest;
            itemIcon = UiFactory.Img("ItemIcon", TP, SpriteFactory.Icon(item), Color.white);
            startRing = UiFactory.Img("StartRing", rt, SpriteFactory.Ring(0.09f), Color.white);
            startDot = UiFactory.Img("StartDot", rt, SpriteFactory.Circle(), Color.white);
            if (dream)
            {
                hintArrow = UiFactory.Img("HintArrow", TP, art.hintArrow, Color.white);
                hintArrow.raycastTarget = false; hintArrow.enabled = false;
            }
            charDot = UiFactory.Img("Character", TP, SpriteFactory.Circle(), Color.white);
            charShine = UiFactory.Img("CharacterShine", TP, SpriteFactory.Circle(), Color.white);
            carriedRepeat = UiFactory.Img("CarriedRepeat", TP, SpriteFactory.Icon(IconKind.RepeatStart), theme.accent);
            if(art!=null)
            {
                var itemSprite=art.Item(kind);if(itemSprite!=null){itemIcon.sprite=itemSprite;itemIcon.preserveAspect=true;}
                if(art.player!=null){charDot.sprite=art.player;charDot.preserveAspect=true;}
                if(art.start!=null){startRing.sprite=art.start;startRing.preserveAspect=true;}
                if(art.goal!=null){goalRing.sprite=art.goal;goalRing.preserveAspect=true;}
            }
            symbol=UiFactory.Label("ItemSymbol",TP,"D.C.",25,theme.accent,TextAnchor.MiddleCenter,FontStyle.Bold);
            UiFactory.Stretch(symbol.rectTransform);
            routeLabel=UiFactory.Label("RouteWeight",TP,"",19,Color.white,TextAnchor.UpperCenter,FontStyle.Bold);
            UiFactory.Stretch(routeLabel.rectTransform);
            feedbackTint=UiFactory.Img("RouteFeedbackFlash",rt,SpriteFactory.RoundedOutline(10,4),Color.clear,Image.Type.Sliced);
            UiFactory.Stretch(feedbackTint.rectTransform);feedbackTint.enabled=false;
            if(theme.rehearsalRoom && !dream && (art==null||(kind==TileKind.Wall?art.wall==null:art.floor==null)))
                RoomDecor.DecorateTile(rt,kind);

            Refresh(); // 크기가 정해지기 전에도 이상한 모양이 보이지 않도록 한 번 정리
        }

        // ---- 움직임 효과 (톡 튀기, 흔들기) ----
        const float PopDuration = 0.20f;   // 새 칸에 들어갈 때 톡 튀는 시간(초)
        const float ShakeDuration = 0.28f; // 막혔을 때 흔들리는 시간(초)
        Vector2 basePos;
        float popTime = -1f, shakeTime = -1f, lightTime = -1f; // -1 이면 재생 중이 아님
        Color baseFill, glowColor, flashColor;

        /// <summary>칸의 위치(격자 왼쪽 위 기준, 칸 중심)를 정합니다.</summary>
        public void SetPosition(Vector2 position)
        {
            basePos = position;
            Rect.anchoredPosition = position;
            if (top != null) top.anchoredPosition = position;
        }

        /// <summary>
        /// 캐릭터가 이 칸에 새로 들어왔을 때의 효과: 살짝 튀면서(Pop) 간접등처럼 빛이 켜졌다가 가라앉는다(Light).
        /// </summary>
        public void PlayEnter()
        {
            popTime = 0f;
            lightTime = 0f;
            if (top != null) top.SetAsLastSibling(); else transform.SetAsLastSibling(); // 빛 번짐이 이웃 칸 위로 보이게
        }

        /// <summary>막혔을 때 좌우로 흔들리는 효과</summary>
        public void Shake() { shakeTime = 0f; }

        public void SetCarryingRepeat(bool carrying) { carryingRepeat = carrying; Refresh(); }
        public void SetCollected(bool value){collected=value;}

        /// <summary>갈 수 있는 이웃 칸 표시. direction은 캐릭터가 이 칸으로 들어오는 방향(격자 좌표, 아래쪽이 +y)</summary>
        public void SetHint(bool on, Vector2Int direction)
        {
            hintOn = on && dream && hintBox != null; hintDir = direction;
            if (dream) Refresh();
        }
        public void SetRouteLabel(string text,Color color){routeLabel.text=text??"";routeLabel.color=color;}
        public void PlayFeedback(Color color){feedbackColor=color;feedbackTime=0;feedbackTint.enabled=true;feedbackTint.color=color;}

        void LateUpdate()
        {
            if (top == null) return;
            top.anchoredPosition = Rect.anchoredPosition; // 톡 튀기·흔들기 연출을 윗층에도 똑같이
            top.localScale = Rect.localScale;
        }

        // Update는 매 프레임 Unity가 불러 줍니다. 효과가 재생 중일 때만 움직임을 계산합니다.
        void Update()
        {
            if (hintOn)
            {
                float pulse = 0.82f + 0.18f * Mathf.Sin(Time.time * 5f);
                var hc = new Color(1f, 1f, 1f, pulse);
                hintBox.color = hc; hintArrow.color = hc;
            }
            if(feedbackTime>=0)
            {
                feedbackTime+=Time.deltaTime;
                var c=feedbackColor;c.a=Mathf.Clamp01(1-feedbackTime/.85f);feedbackTint.color=c;
                if(feedbackTime>=.85f){feedbackTime=-1;feedbackTint.enabled=false;}
            }
            if (popTime >= 0f)
            {
                popTime += Time.deltaTime;
                float t = Mathf.Clamp01(popTime / PopDuration);
                float s = Mathf.LerpUnclamped(0.8f, 1f, EaseOutBack(t));
                Rect.localScale = new Vector3(s, s, 1f);
                if (t >= 1f) { popTime = -1f; Rect.localScale = Vector3.one; }
            }
            if (lightTime >= 0f)
            {
                lightTime += Time.deltaTime;
                float t = Mathf.Clamp01(lightTime / Mathf.Max(0.05f, theme.lightDuration));
                float fade = (1f - t) * (1f - t);        // 처음엔 빠르게, 끝에서는 천천히 가라앉음
                float spread = 1f - (1f - t) * (1f - t); // 빛이 바깥으로 퍼져 나가는 정도
                float diameter = size * Mathf.Lerp(1.3f, theme.lightGlowSpread, spread);
                glow.enabled = true;
                glow.rectTransform.sizeDelta = new Vector2(diameter, diameter);
                Color g = glowColor;
                g.a = theme.lightGlowAlpha * fade;
                glow.color = g;
                fill.color = Color.Lerp(baseFill, flashColor, fade * theme.lightFlash);
                if (t >= 1f)
                {
                    lightTime = -1f;
                    glow.enabled = false;
                    fill.color = baseFill;
                }
            }
            if (shakeTime >= 0f)
            {
                shakeTime += Time.deltaTime;
                float t = Mathf.Clamp01(shakeTime / ShakeDuration);
                float offset = Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * size * 0.07f;
                Rect.anchoredPosition = basePos + new Vector2(offset, 0f);
                if (t >= 1f) { shakeTime = -1f; Rect.anchoredPosition = basePos; }
            }
        }

        // 목표를 살짝 넘어갔다가 돌아오는 느낌의 곡선 (t: 0~1)
        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        /// <summary>칸의 크기(화면 단위)를 정합니다. 맵 크기에 맞춰 BoardView가 불러 줍니다.</summary>
        public void SetSize(float newSize)
        {
            size = newSize;
            Rect.sizeDelta = new Vector2(newSize, newSize);
            if (top != null) top.sizeDelta = new Vector2(newSize, newSize);
            Refresh();
        }

        /// <summary>칸의 상태를 바꿉니다. Visited일 때는 지나온 길의 색(pathColor)도 함께 넘겨 주세요.</summary>
        public void SetState(TileState newState, Color newPathColor = default)
        {
            state = newState;
            pathColor = newPathColor;
            if (state == TileState.Normal)
            {
                // 처음부터/되돌리기로 길에서 빠진 칸은 진행 중인 효과를 즉시 멈춘다.
                popTime = lightTime = -1f;
                feedbackTime=-1;feedbackTint.enabled=false;
                Rect.localScale = Vector3.one;
            }
            if (state == TileState.Current) { if (top != null) top.SetAsLastSibling(); else transform.SetAsLastSibling(); } // 현재 칸이 이웃 칸 위에 그려지게
            Refresh();
        }

        // 종류 + 상태 + 크기를 보고 모든 그림의 모양과 색을 다시 정한다.
        void Refresh()
        {
            if (theme == null) return;

            int radius = dream?3:theme.rehearsalRoom?4:Mathf.Max(4, Mathf.RoundToInt(size * 0.17f));
            var tileSprite=art==null?null:Kind==TileKind.Wall?art.wall:art.floor;
            fill.sprite = tileSprite!=null?tileSprite:SpriteFactory.RoundedRect(radius);
            fill.type=tileSprite!=null?art.tileType:Image.Type.Sliced;

            Color fillColor = theme.floorFill;
            Color borderColor = theme.floorBorder;
            float stroke = 0.022f; // 테두리 두께 (칸 크기 대비 비율)
            bool showWall = false, showGoal = false, showItem = false, showStart = Kind == TileKind.Start, showChar = false;

            switch (Kind)
            {
                case TileKind.Wall:
                    fillColor = theme.wallFill;
                    stroke = 0f;
                    showWall = true;
                    break;
                case TileKind.Goal:
                    fillColor = theme.goalFill;
                    borderColor = theme.accent;
                    stroke = 0.043f;
                    showGoal = true;
                    break;
                case TileKind.ItemRest:
                case TileKind.ItemRepeatStart:
                case TileKind.ItemRepeatEnd:
                case TileKind.ItemPitchUp:
                case TileKind.ItemDaCapo:
                    borderColor = theme.accent;
                    stroke = 0.043f;
                    showItem = !collected;
                    break;
            }

            if(tileSprite!=null)fillColor=Color.white;

            if (state == TileState.Visited)
            {
                fillColor = Color.Lerp(tileSprite!=null?Color.white:theme.floorFill, pathColor, theme.visitedBlend);
                borderColor = pathColor;
                stroke = 0.043f;
                showWall = showGoal = showItem = false;
            }
            else if (state == TileState.Current)
            {
                // 현재 칸도 평소에는 지나온 길과 같은 차분한 색. 캐릭터 점으로만 위치를 알려 준다.
                fillColor = Color.Lerp(tileSprite!=null?Color.white:theme.floorFill, pathColor, theme.currentBlend);
                borderColor = Color.Lerp(pathColor, Color.white, 0.25f);
                stroke = 0.043f;
                showWall = showGoal = showItem = showStart = false;
                showChar = true;
            }

            if (dream)
            {
                // 통짜 맵 그림이 바닥을 이미 그리고 있으므로, 칸은 "지나온 길" 표시만 얇게 얹는다.
                fillColor = Color.clear;
                float border = 0.036f;
                if (state == TileState.Visited || state == TileState.Current)
                {
                    bool cur = state == TileState.Current;
                    fillColor = new Color(pathColor.r, pathColor.g, pathColor.b, cur ? 0.30f : 0.16f);
                    borderColor = Color.Lerp(pathColor, Color.white, 0.35f);
                    stroke = cur ? 0.046f : border;
                }
                else stroke = 0f;
            }
            baseFill = fillColor;
            glowColor = Color.Lerp(pathColor, Color.white, theme.lightColorWhiten);
            flashColor = Color.Lerp(pathColor, Color.white, 0.5f);
            if (dream) flashColor.a = 0.55f;
            if (lightTime < 0f) fill.color = fillColor; // 빛 효과 재생 중에는 효과가 색을 직접 조절한다
            outline.enabled = stroke > 0f;
            if (stroke > 0f)
            {
                int thick = Mathf.Max(2, Mathf.RoundToInt(size * stroke));
                // 꿈속 연습실은 모서리가 거의 각져서, 두께보다 반지름이 작으면 속이 꽉 차 버린다. 속을 비워 둔다.
                outline.sprite = SpriteFactory.RoundedOutline(dream ? Mathf.Max(radius, thick + 3) : radius, thick);
                outline.color = borderColor;
            }

            Mark(wallMark, showWall&&!dream&&!theme.rehearsalRoom&&tileSprite==null, size * 0.39f, theme.wallMark);
            bool ownGoal=art!=null&&art.goal!=null,ownStart=art!=null&&art.start!=null,ownPlayer=art!=null&&art.player!=null;
            bool ownItem=art!=null&&art.Item(Kind)!=null;
            Mark(goalRing, showGoal, size * (ownGoal?art.goalScale:0.61f), ownGoal?Color.white:theme.accent);
            Mark(goalDot, showGoal&&!ownGoal, size * 0.30f, theme.accent);
            Mark(itemIcon, showItem&&(Kind!=TileKind.ItemDaCapo||ownItem), size * (ownItem?art.itemScale:0.80f), ownItem?Color.white:theme.accent);
            symbol.enabled=showItem&&Kind==TileKind.ItemDaCapo&&!ownItem;
            symbol.fontSize=Mathf.Max(14,Mathf.RoundToInt(size*0.25f));
            Mark(carriedRepeat, carryingRepeat && showChar, size * 0.36f, theme.accent);
            carriedRepeat.rectTransform.anchoredPosition = new Vector2(size * 0.27f, size * 0.27f);
            Mark(startRing, showStart, size * (ownStart?art.startScale:0.48f), ownStart?(dream&&state==TileState.Normal?theme.pathStart:Color.white):theme.pathStart);
            Mark(startDot, showStart&&!ownStart, size * 0.17f, theme.pathStart);
            Mark(charDot, showChar, size * (ownPlayer?art.playerScale:0.43f), ownPlayer?Color.white:theme.playerBody);
            Mark(charShine, showChar&&!ownPlayer, size * 0.13f, theme.playerShine);
            charShine.rectTransform.anchoredPosition = new Vector2(-size * 0.065f, size * 0.065f);
            if (dream)
            {
                bool beam = Kind == TileKind.Goal && goalBeam.sprite != null;
                goalBeam.enabled = beam;
                if (beam) { goalBeam.rectTransform.sizeDelta = new Vector2(size, size * 5f); goalBeam.rectTransform.anchoredPosition = Vector2.zero; }
                hintBox.enabled = hintArrow.enabled = hintOn;
                if (hintOn)
                {
                    hintBox.rectTransform.sizeDelta = new Vector2(size, size);
                    hintArrow.rectTransform.sizeDelta = new Vector2(size * 0.476f, size * 0.476f);
                    hintArrow.rectTransform.anchoredPosition = new Vector2(-hintDir.x * size * 0.3333f, hintDir.y * size * 0.3333f);
                    hintArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(hintDir.y, hintDir.x) * Mathf.Rad2Deg);
                }
            }
            if (lightTime < 0f) glow.enabled = false; // 빛 번짐은 새 칸에 들어간 순간에만 보인다
        }

        static void Mark(Image img, bool visible, float diameter, Color color)
        {
            img.enabled = visible;
            if (!visible) return;
            img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
            img.color = color;
        }
    }
}
