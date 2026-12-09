using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 스테이지의 "분위기"(색, 폰트)를 담는 설정 파일.
    ///
    /// [ScriptableObject란?]
    /// 코드가 아니라 "데이터를 담는 파일(.asset)"을 만들 수 있게 해 주는 Unity 기능입니다.
    /// Project 창에서 이 파일을 클릭하면 Inspector에 아래 값들이 나타나고,
    /// 코드를 건드리지 않고 색을 바꿀 수 있습니다.
    /// 스테이지마다 다른 테마 파일을 만들어 StageData에 연결하면 분위기가 통째로 바뀝니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Stage Theme", fileName = "Theme")]
    public class StageTheme : ScriptableObject
    {
        [Header("프로토타입 연습실 표현")]
        public bool rehearsalRoom;
        // 0xRRGGBB 숫자를 Unity 색으로 바꿔 주는 도우미 (기본값을 읽기 쉽게 쓰려고 만든 것)
        static Color H(uint rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        [Header("모던 UI (밤하늘 + 연노랑): 켜면 정방형 맵 + 숨김 HUD + 별 파티클로 그려집니다")]
        public bool modernUi;
        [Tooltip("켜면 안개·얼룩·큰 빛번짐을 걷어 내고, 깊이 있는 세로 그라데이션 + 적은 수의 선명한 별 + 얇은 유리 반사로 그린다 (깔끔한 우주 스타일)")]
        public bool cleanSpace;
        [Tooltip("맵 바닥 판 색")]
        public Color mapBase = H(0x584638, 0.80f);
        [Tooltip("칸 사이 가는 선")]
        public Color mapLine = H(0xD7D3CD, 0.10f);
        [Tooltip("먹을 수 있는 별")]
        public Color starColor = H(0xF0CB7A);
        [Tooltip("남은 박 테두리, 플레이어 박자 링")]
        public Color ringColor = H(0xF2BD7F);
        [Tooltip("숫자와 버튼 자리를 만드는 별 파티클")]
        public Color particleColor = H(0xF2BD7F);
        [Tooltip("배경에 흩뿌려진 작은 별 (모이는 별과 같은 색)")]
        public Color dustColor = H(0xF2BD7F);
        [Tooltip("별과 선이 조명처럼 번지는 정도 (0 = 끔, 1 = 기본, 2 = 아주 강하게)")]
        [Range(0f, 2f)] public float glowStrength = 1f;
        [Tooltip("배경 안개빛, 가장자리 어두움(비네팅)의 세기 (0 = 끔)")]
        [Range(0f, 2f)] public float atmosphere = 1f;
        [Tooltip("별이 떠다니는 속도, 안개가 흐르는 속도 (0 = 정지)")]
        [Range(0f, 3f)] public float motion = 1f;
        [Tooltip("화면 전체에 깔리는 아주 옅은 필름 입자(그레인)의 세기 (0 = 끔)")]
        [Range(0f, 2f)] public float filmGrain = 1f;

        [Header("글꼴 (customFont를 비우면 컴퓨터에 설치된 한글 글꼴을 순서대로 찾아 사용)")]
        public Font customFont;
        public string[] osFontNames = { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" };

        [Header("배경")]
        public Color background = H(0x0C0818);
        public Color nebulaViolet = H(0x5B3FD0, 0.50f);
        public Color nebulaPink = H(0xC0408F, 0.40f);
        public Color nebulaOrange = H(0xFF6A4D, 0.22f);
        public Color nebulaViolet2 = H(0x7B4FE0, 0.32f);
        public Color ringViolet = H(0xB78CFF, 0.22f);
        public Color ringPink = H(0xF08BC0, 0.20f);
        public Color ringOrange = H(0xFF9A6B, 0.16f);
        public Color star = H(0xF1E9FF, 0.65f);
        [Tooltip("진행에 따라 번진 빛과 고리가 지나온 길 색(보라→주황)으로 물드는 정도 (0~1)")]
        [Range(0f, 1f)] public float bgShift = 0.6f;
        [Tooltip("진행에 따라 배경 바탕색이 살짝 물드는 정도 (0~1, 아주 작게)")]
        [Range(0f, 0.3f)] public float bgBaseTint = 0.06f;
        [Tooltip("배경 색이 새 진행 색으로 바뀌는 데 걸리는 시간(초). 클수록 천천히 변함")]
        public float bgTransition = 1.2f;

        [Header("박자에 맞춰 반응하는 배경 (BPM 이펙트)")]
        [Tooltip("박마다 번진 빛이 커지는 정도 (0.07 = 7%)")]
        public float pulseScale = 0.07f;
        [Tooltip("박마다 번진 빛이 밝아지는 정도")]
        public float pulseBrighten = 0.35f;
        [Tooltip("연주 중이 아닐 때의 반응 세기 (0이면 연주할 때만 반응, 1이면 연주 때와 같음)")]
        [Range(0f, 1f)] public float idlePulse = 0.4f;

        [Header("결과 화면 (클리어/실패)")]
        public Color resultDim = H(0x05030F, 0.62f);
        public Color resultCard = H(0x17103A);
        public Color resultBorder = H(0x5A46A6);
        public Color failColor = H(0xFF7B9C);
        [Tooltip("획득한 별 색")]
        public Color starOn = H(0xFFD27A);
        [Tooltip("획득하지 못한 별 색")]
        public Color starOff = H(0x3A2D66);

        [Header("블록")]
        public Color floorFill = H(0x1A1233);
        public Color floorBorder = H(0x2B1F52);
        public Color wallFill = H(0x07040F);
        public Color wallMark = H(0x3A2A6B);
        public Color goalFill = H(0x15325A);
        [Tooltip("도착점과 아이템 블록의 포인트 색")]
        public Color accent = H(0x7FD6FF);

        [Header("지나온 길 (출발 → 현재로 갈수록 색이 변함)")]
        public Color pathStart = H(0x8B6CF0);
        public Color pathMid = H(0xE85FA8);
        public Color pathEnd = H(0xFF8A5B);
        [Tooltip("첫 도돌이표부터 다음 기호 전까지의 경로 색")]
        public Color repeatPathColor = H(0x62D5BC);
        [Range(0f, 1f)] public float visitedBlend = 0.45f;

        [Header("현재 칸(캐릭터). 평소에는 밝은 표시 없이 캐릭터 점만 보임")]
        [Tooltip("현재 칸 색을 지나온 길 색에 얼마나 가깝게 할지 (바닥색 0 ~ 길 색 1)")]
        [Range(0f, 1f)] public float currentBlend = 0.6f;
        public Color playerBody = H(0xFFDCC2);
        public Color playerShine = H(0xFFFFFF, 0.9f);

        [Header("새 칸에 들어갈 때의 간접등 효과")]
        [Tooltip("빛이 켜졌다가 사라지기까지 걸리는 시간(초)")]
        public float lightDuration = 0.9f;
        [Tooltip("빛 번짐의 진하기 (0~1)")]
        [Range(0f, 1f)] public float lightGlowAlpha = 0.85f;
        [Tooltip("빛이 최대로 퍼졌을 때의 크기 (칸 크기의 몇 배)")]
        public float lightGlowSpread = 2.6f;
        [Tooltip("빛 색을 길 색에서 흰색 쪽으로 얼마나 밝게 할지 (0~1)")]
        [Range(0f, 1f)] public float lightColorWhiten = 0.35f;
        [Tooltip("칸 자체가 순간적으로 밝아지는 정도 (0~1)")]
        [Range(0f, 1f)] public float lightFlash = 0.6f;

        [Header("글자와 버튼")]
        public Color textPrimary = H(0xF6EEFF);
        public Color textMuted = H(0xA596D6);
        public Color buttonFill = H(0x21184A);
        public Color buttonBorder = H(0x5A46A6);
        public Color buttonIcon = H(0xF6EEFF);
        public Color playFill = H(0xFF8A5B);
        public Color playIcon = H(0x1A0B2E);

        /// <summary>t(0~1)에 해당하는 지나온 길의 색. 0=출발, 1=현재.</summary>
        public Color PathColor(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f
                ? Color.Lerp(pathStart, pathMid, t * 2f)
                : Color.Lerp(pathMid, pathEnd, (t - 0.5f) * 2f);
        }
    }
}
