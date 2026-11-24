using UnityEngine;
using UnityEngine.InputSystem;

namespace Dacapo.Rules
{
    /// <summary>
    /// 규칙 퍼즐의 입력과 연결.
    ///   이동 방향키 / WASD (누르고 있으면 계속),  Z / Backspace 되돌리기,  R 처음부터,
    ///   N / P 다음 / 이전 스테이지,  클리어 뒤 Enter / Space 다음 스테이지
    /// </summary>
    public sealed class RulesController : MonoBehaviour
    {
        [Tooltip("처음 누른 뒤 반복 이동이 시작되기까지(초)")]
        public float repeatDelay = 0.24f;
        [Tooltip("반복 이동 간격(초)")]
        public float repeatInterval = 0.11f;
        [Tooltip("클리어 카드가 뜨기까지(초)")]
        public float clearDelay = 1.1f;

        RuleWorld world = new RuleWorld();
        RuleBoardView board;
        RuleHud hud;
        RuleAudio audioOut;
        int stageIndex;
        bool cleared, cardShown;
        float clearAt;
        Dir? held;
        float holdTimer;

        public RuleWorld World { get { return world; } }
        public int StageIndex { get { return stageIndex; } }
        public bool Cleared { get { return cleared; } }
        public RuleAudio Audio { get { return audioOut; } }

        public static RulesController Current { get; private set; }

        public void Init(RuleBoardView b, RuleHud h, RuleAudio a, int startStage)
        {
            board = b; hud = h; audioOut = a; Current = this;
            LoadStage(Mathf.Clamp(startStage, 0, RuleStages.All.Length - 1));
        }

        public void LoadStage(int index)
        {
            stageIndex = (index % RuleStages.All.Length + RuleStages.All.Length) % RuleStages.All.Length;
            var stage = RuleStages.All[stageIndex];
            world.Load(stage.Layout);
            cleared = false; cardShown = false;
            board.Show(world, null, true);
            hud.SetStage(stageIndex, stage);
            hud.SetMoves(0);
            hud.SetRules(world);
            hud.HideToast();
            if (audioOut != null) { audioOut.SetDegree(stage.Degree); audioOut.StartStage(stage, world); }
        }

        /// <summary>한 칸 움직이고 결과를 화면과 소리에 반영합니다. (사람이 누르는 키와 자동 검사가 같이 씁니다)</summary>
        public MoveReport TryMove(Dir dir)
        {
            if (cleared) return new MoveReport { Outcome = MoveOutcome.Blocked };
            var report = world.Move(dir);
            if (report.Outcome == MoveOutcome.Blocked)
            {
                if (audioOut != null) audioOut.OnMove(world, report);
                if (!world.HasYou) hud.Toast("주인공이 없다.  Z 로 되돌리거나 R 로 처음부터");
                return report;
            }
            board.Show(world, report, false);
            hud.SetRules(world);
            hud.SetMoves(world.Moves);
            if (audioOut != null) audioOut.OnMove(world, report);
            if (report.Won)
            {
                cleared = true; clearAt = Time.unscaledTime + clearDelay;
                if (audioOut != null) audioOut.OnWin(RuleStages.All[stageIndex]);
            }
            else if (!world.HasYou) hud.Toast("주인공이 사라졌다.  Z 로 되돌리기");
            else hud.HideToast();
            return report;
        }

        public void Undo()
        {
            bool had = world.Undo();
            if (!had) return;
            cleared = false; cardShown = false; hud.HideClear(); hud.HideToast();
            board.Show(world, null, false);
            hud.SetRules(world); hud.SetMoves(world.Moves);
            if (audioOut != null) audioOut.OnUndoOrReset(world);
        }

        public void ResetStage()
        {
            world.Reset();
            cleared = false; cardShown = false; hud.HideClear(); hud.HideToast();
            board.Show(world, null, true);
            hud.SetRules(world); hud.SetMoves(0);
            if (audioOut != null) { audioOut.OnUndoOrReset(world); audioOut.StartStage(RuleStages.All[stageIndex], world); }
        }

        void Update()
        {
            if (cleared && !cardShown && Time.unscaledTime >= clearAt)
            {
                cardShown = true;
                hud.ShowClear(RuleStages.All[stageIndex], world.Moves, stageIndex + 1 < RuleStages.All.Length);
            }
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.zKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { Undo(); return; }
            if (kb.rKey.wasPressedThisFrame) { ResetStage(); return; }
            if (kb.nKey.wasPressedThisFrame) { LoadStage(stageIndex + 1); return; }
            if (kb.pKey.wasPressedThisFrame) { LoadStage(stageIndex - 1); return; }
            if (cleared && cardShown && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) { LoadStage(stageIndex + 1); return; }

            Dir? pressed = null;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) pressed = Dir.Up;
            else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) pressed = Dir.Down;
            else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) pressed = Dir.Left;
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) pressed = Dir.Right;
            if (pressed.HasValue) { held = pressed; holdTimer = repeatDelay; TryMove(pressed.Value); return; }

            if (held.HasValue)
            {
                if (!IsHeld(kb, held.Value)) { held = null; return; }
                holdTimer -= Time.unscaledDeltaTime;
                if (holdTimer <= 0f) { holdTimer = repeatInterval; TryMove(held.Value); }
            }
        }

        static bool IsHeld(Keyboard kb, Dir d)
        {
            switch (d)
            {
                case Dir.Up: return kb.upArrowKey.isPressed || kb.wKey.isPressed;
                case Dir.Down: return kb.downArrowKey.isPressed || kb.sKey.isPressed;
                case Dir.Left: return kb.leftArrowKey.isPressed || kb.aKey.isPressed;
                default: return kb.rightArrowKey.isPressed || kb.dKey.isPressed;
            }
        }
    }
}
