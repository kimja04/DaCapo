using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dacapo
{
    /// <summary>
    /// 입력(키보드, 마우스, 버튼)을 받아 PuzzleState(규칙)에 전달하고,
    /// 규칙의 결과를 화면(BoardView, HudView, ResultPanel)과 소리(AudioConductor)에 반영하는 "연결 담당".
    ///
    /// 조작:
    ///   이동    : 방향키 또는 W A S D (누르고 있으면 계속 이동), 또는 캐릭터 옆 칸을 마우스로 클릭
    ///   되돌리기: Backspace 또는 Z  /  처음부터: R  /  연주: 상단 ▶ 버튼 (화면 버튼과 같은 기능)
    /// </summary>
    public class GameController : MonoBehaviour
    {
        [Header("키를 누르고 있을 때")]
        [Tooltip("처음 누른 뒤 반복 이동이 시작되기까지 기다리는 시간(초)")]
        public float repeatDelay = 0.25f;
        [Tooltip("반복 이동 간격(초)")]
        public float repeatInterval = 0.12f;

        [Header("결과")]
        [Tooltip("결과 화면이 나타나기까지 기다리는 시간(초). 마지막 이동 효과를 보여 주기 위한 여유")]
        public float resultDelay = 0.6f;
        [Tooltip("성공하면 내가 만든 길을 자동으로 연주")]
        public bool autoPlayOnClear = true;

        [Header("디버그")]
        [Tooltip("이동 결과를 Console에 한글로 출력")]
        public bool logMoves = true;

        PuzzleState state;
        BoardView board;
        HudView hud;
        BackgroundView background;
        AudioConductor conductor;
        ResultPanel result;

        Direction? heldDir;   // 지금 누르고 있는 방향 (없으면 null)
        float holdTimer;
        Outcome shownOutcome = Outcome.Playing;
        Coroutine autoPlay;
        RouteFeedback routeFeedback;

        public void Init(PuzzleState puzzleState, BoardView boardView, HudView hudView,
            BackgroundView backgroundView, AudioConductor audioConductor, ResultPanel resultPanel)
        {
            state = puzzleState;
            board = boardView;
            hud = hudView;
            background = backgroundView;
            conductor = audioConductor;
            result = resultPanel;

            state.Changed += Render;
            state.MoveRejected += OnRejected;

            hud.UndoClicked += UndoMove;
            hud.ResetClicked += ResetPuzzle;
            hud.PlayClicked += TogglePerformance;

            result.ListenClicked += StartPerformance;
            result.UndoClicked += UndoMove;
            result.RetryClicked += ResetPuzzle;

            conductor.BeatStarted += OnBeatStarted;
            // 꿈속 연습실: 도착하면 색이 꽉 차오르고 음표가 떠오르는 장면을 먼저 보여 준 뒤 결과 카드를 띄운다.
            if (state.Stage.art != null && state.Stage.art.Dream) resultDelay = Mathf.Max(resultDelay, 2.6f);

            Render();
            if(state.Stage.routeFeedback)
            {
                routeFeedback=gameObject.AddComponent<RouteFeedback>();
                routeFeedback.Init(state,hud,board);
            }
        }

        // ---------------- 화면 갱신 ----------------

        // 규칙의 현재 상황을 화면에 그린다.
        void Render()
        {
            board.ShowState(state);
            hud.SetBeats(state.BeatsUsed, state.TotalBeats);
            hud.SetItems(state);
            // 진행도(0~1)에 맞춰 배경 색이 서서히 물든다.
            background.SetProgress(state.BeatsUsed / (float)Mathf.Max(1, state.TotalBeats));
            UpdateResult();
        }

        void UpdateResult()
        {
            var status = state.Status;
            if (status == shownOutcome) return;
            shownOutcome = status;

            if (autoPlay != null) { StopCoroutine(autoPlay); autoPlay = null; }

            if (status == Outcome.Playing)
            {
                result.Hide();
                return;
            }

            result.Show(status, state.BeatsUsed, state.TotalBeats, state.Stars, resultDelay);
            if (logMoves)
            {
                string stars = status == Outcome.Success
                    ? ", 별 " + state.Stars + "개 (별점 아이템 " + state.ItemsUsed + " / " + state.ItemsTotal + " 사용)"
                    : "";
                Debug.Log("결과: " + status + " (" + state.BeatsUsed + " / " + state.TotalBeats + " 박" + stars + ")");
            }
            if (status == Outcome.Success && autoPlayOnClear && !conductor.ContinuousMusicEnabled)
                autoPlay = StartCoroutine(PlayAfter(resultDelay + 0.3f));
        }

        IEnumerator PlayAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            autoPlay = null;
            if (state.Status == Outcome.Success) StartPerformance();
        }

        void OnRejected(MoveResult reason)
        {
            board.PlayReject(state.Current);
            conductor.PlayMoveRejected();
            if(routeFeedback!=null)routeFeedback.Reject(reason);
            if (!logMoves) return;
            switch (reason)
            {
                case MoveResult.OutOfBounds: Debug.Log("[이동 불가] 맵 밖입니다."); break;
                case MoveResult.Wall: Debug.Log("[이동 불가] 벽입니다."); break;
                case MoveResult.AlreadyVisited: Debug.Log("[이동 불가] 이미 밟은 칸입니다."); break;
                case MoveResult.NoBeatsLeft: Debug.Log("[이동 불가] 박을 모두 사용했습니다."); break;
                case MoveResult.Finished: Debug.Log("[이동 불가] 이미 도착했습니다. 되돌리기나 처음부터를 눌러 주세요."); break;
            }
        }

        // ---------------- 소리 ----------------

        void TogglePerformance()
        {
            if (conductor.IsPerforming) conductor.StopPerformance(false);
            else StartPerformance();
        }

        void StartPerformance()
        {
            if (state.BeatsUsed == 0) return;
            conductor.StartPerformance(state.Beats);
        }

        // 연주 중 n번째 박이 시작되면, 그 박의 칸에 간접등이 켜진다. (길이 곡이 되어 흐르는 느낌)
        void OnBeatStarted(int beat)
        {
            if (beat < 1 || beat > state.Beats.Count) return;
            var slot = state.Beats[beat - 1];
            if (slot.Kind == BeatKind.Move) board.PlayEnter(slot.Cell);
        }

        // ---------------- 입력 ----------------

        MoveResult TryMove(Direction dir)
        {
            int previousBeats = state.BeatsUsed;
            var moveResult = state.TryMove(dir);
            if (moveResult == MoveResult.Moved)
            {
                board.PlayEnter(state.Current);
                conductor.HandleMovement(state, previousBeats);
                if(routeFeedback!=null)routeFeedback.Analyze(true);
                if (logMoves && state.AtGoal)
                    Debug.Log("도착! " + state.BeatsUsed + " / " + state.TotalBeats + " 박");
            }
            return moveResult;
        }

        void UndoMove() { heldDir = null; if (state.Undo()) { conductor.UndoMovement(); if(routeFeedback!=null)routeFeedback.ResetBaseline(); } }
        void ResetPuzzle() { conductor.ResetMovement(); heldDir = null; state.Reset(); if(routeFeedback!=null)routeFeedback.ResetBaseline(); }

        void Update()
        {
            if (state == null) return;
            if (board != null && conductor != null) board.SetPulse(conductor.Pulse);
            UpdateKeyboard();
            UpdateMouse();
        }

        void UpdateKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if(routeFeedback!=null)
            {
                if(kb.f2Key.wasPressedThisFrame)routeFeedback.ToggleDebug();
                if(kb.f3Key.wasPressedThisFrame)routeFeedback.ToggleEnabled();
            }

            if (kb.backspaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame) { UndoMove(); return; }
            if (kb.rKey.wasPressedThisFrame) { ResetPuzzle(); return; }

            // 결과 화면이 떠 있을 때는 이동 입력을 받지 않는다.
            if (result.IsVisible) { heldDir = null; return; }

            Direction? pressed = PressedThisFrame(kb);
            if (pressed.HasValue)
            {
                heldDir = TryMove(pressed.Value) == MoveResult.Moved ? pressed : null;
                holdTimer = repeatDelay;
            }
            else if (heldDir.HasValue && IsHeld(kb, heldDir.Value))
            {
                holdTimer -= Time.deltaTime;
                if (holdTimer <= 0f)
                {
                    // 막히면 반복을 멈춘다 (계속 흔들리는 것을 방지)
                    if (TryMove(heldDir.Value) != MoveResult.Moved) heldDir = null;
                    holdTimer = repeatInterval;
                }
            }
            else
            {
                heldDir = null;
            }
        }

        void UpdateMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (result.IsVisible) return;
            if (!board.TryGetCell(mouse.position.ReadValue(), out var cell)) return;

            // 캐릭터 바로 옆(상하좌우) 칸을 눌렀을 때만 이동
            Vector2Int d = cell - state.Current;
            if (Mathf.Abs(d.x) + Mathf.Abs(d.y) != 1) return;
            Direction dir = d.y < 0 ? Direction.Up : d.y > 0 ? Direction.Down : d.x < 0 ? Direction.Left : Direction.Right;
            TryMove(dir);
        }

        static Direction? PressedThisFrame(Keyboard kb)
        {
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) return Direction.Up;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) return Direction.Down;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) return Direction.Left;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) return Direction.Right;
            return null;
        }

        static bool IsHeld(Keyboard kb, Direction d)
        {
            switch (d)
            {
                case Direction.Up: return kb.upArrowKey.isPressed || kb.wKey.isPressed;
                case Direction.Down: return kb.downArrowKey.isPressed || kb.sKey.isPressed;
                case Direction.Left: return kb.leftArrowKey.isPressed || kb.aKey.isPressed;
                default: return kb.rightArrowKey.isPressed || kb.dKey.isPressed;
            }
        }
    }
}
