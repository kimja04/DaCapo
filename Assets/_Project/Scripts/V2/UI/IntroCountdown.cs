using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 인트로 카운트다운 (조각 재생 모드의 인트로, 악기 층 모드의 시작 구간. docs/sound-design.md).
    /// 인트로 끝 countdownBeats박 동안 맵 가운데에 4, 3, 2, 1을 박에 맞춰 띄웁니다. 시각은 FragmentSongPlayer의 오디오 시계를 따릅니다.
    /// 숫자는 캐릭터 박자 가이드(StarBoardView.Guide)와 같은 박·같은 곡선으로 뜁니다. 캐릭터는 인트로 내내 박을 표시하므로 카운트다운 뒤에도 끊기지 않습니다.
    /// 카운트다운이 끝나고 이동 잠금이 풀리면 스스로 사라집니다.
    /// </summary>
    public sealed class IntroCountdown : MonoBehaviour
    {
        ICountdownSource player;
        Text label;
        RectTransform labelRect;
        Color color;

        public static IntroCountdown Create(RectTransform area, ICountdownSource player, StageTheme theme)
        {
            var root = UiFactory.Rect("IntroCountdown", area);
            UiFactory.Stretch(root);
            var view = root.gameObject.AddComponent<IntroCountdown>();
            view.player = player;
            view.color = theme != null ? theme.textPrimary : Color.white;
            view.label = UiFactory.Label("Number", root, "", 240, view.color, TextAnchor.MiddleCenter, FontStyle.Bold);
            view.labelRect = view.label.rectTransform;
            UiFactory.Stretch(view.labelRect);
            var shadow = view.label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(4f, -4f);
            view.label.enabled = false;
            return view;
        }

        void Update()
        {
            if (player == null || (player is Object o && o == null)) { Destroy(gameObject); return; }
            float phase;
            int n = player.CountdownNumber(out phase);
            if (n <= 0)
            {
                label.enabled = false;
                if (player.Ready && !player.InputLocked) Destroy(gameObject);
                else if (!player.Ready && !player.InputLocked) Destroy(gameObject);   // 음원 문제로 시작하지 못함
                return;
            }
            label.enabled = true;
            label.text = n.ToString();
            // 박이 시작할 때 크게 들어와 줄어들고, 박 끝에서 흐려진다.
            // 캐릭터 박자 가이드와 같은 곡선 (FragmentSongPlayer.Pulse = (1 - 박 진행)^3)이라 카운트다운에서 게임으로 박 표시가 이어진다
            float pop = Mathf.Pow(1f - phase, 3f);
            labelRect.localScale = Vector3.one * (1f + 0.22f * pop);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, phase));
            label.color = new Color(color.r, color.g, color.b, color.a * fade);
        }
    }
}
