using UnityEngine;
using UnityEngine.InputSystem;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 입력과 연결 (기존 GameController와 별개).
    ///
    /// 조작 (docs/prototype-v2.md 3장)
    ///   이동      : 방향키 / WASD (누르고 있으면 계속), 옆 칸 클릭
    ///   아이템    : 숫자키 1~5 또는 슬롯 클릭 → 조준 모드 → 방향키 또는 강조된 칸 클릭. Esc 또는 같은 숫자키로 취소
    ///               다카포·도돌이표는 고르는 즉시 발동. 나들이 중 도돌이표(5)는 취소 또는 조기 복귀
    ///   완주하기  : Enter 또는 버튼 (별이 조건을 채웠을 때)
    ///   되돌리기  : Z / Backspace,  처음부터: R  (결과 화면에서도)
    /// </summary>
    public sealed class StarController : MonoBehaviour
    {
        [Header("키를 누르고 있을 때")]
        [Tooltip("처음 누른 뒤 반복 이동이 시작되기까지(초)")]
        public float repeatDelay = 0.25f;
        [Tooltip("반복 이동 간격(초)")]
        public float repeatInterval = 0.12f;
        [Header("당김음")]
        [Tooltip("세 칸 경로를 따라 이동하는 시간(초)")]
        [Range(0.15f, 0.8f)] public float syncopationTravelSeconds = 0.42f;
        [Header("디버그")]
        public bool logActions = true;
        [Tooltip("칸에 코드 이름(Ebmaj7 등)을 보여 줄지. 실제 게임에서는 끄고, 소리 점검할 때만 켭니다.")]
        public bool showChordNames = false;

        StarPuzzle puzzle;
        StarBoardView board;
        StarHud hud;
        InventoryBar inventory;
        StarResultPanel result;
        StarAudio audioOut;
        readonly AimState aim = new AimState();
        Vector2Int[] syncopationPath;
        float syncopationElapsed;
        Direction? heldDir;
        float holdTimer;
        PlayStatus shownStatus = PlayStatus.Playing;

        public StarPuzzle Puzzle { get { return puzzle; } }
        public AimState Aim { get { return aim; } }

        public void Init(StarPuzzle p, StarBoardView b, StarHud h, InventoryBar inv, StarResultPanel r, StarAudio a)
        {
            puzzle = p; board = b; hud = h; inventory = inv; result = r; audioOut = a;
            puzzle.Changed += Render;
            puzzle.Rejected += OnRejected;
            hud.UndoClicked += Undo;
            hud.ResetClicked += ResetPuzzle;
            hud.FinishClicked += Finish;
            inventory.SlotClicked += SelectItem;
            result.UndoClicked += Undo;
            result.RetryClicked += ResetPuzzle;
            if (audioOut != null) audioOut.Changed += Render;
            Render();
        }

        // ---------------- 화면 ----------------

        void Render()
        {
            if (puzzle == null) return;
            bool labels = showChordNames && audioOut != null && audioOut.Ready && audioOut.ShowLabels;
            board.Render(puzzle, aim, labels ? (System.Func<Vector2Int, string>)audioOut.NameAt : null);
            hud.Render(puzzle, aim);
            hud.SetTestInfo(audioOut != null ? audioOut.StatusText() : "소리 없음");
            inventory.Render(puzzle, aim.Item);
            UpdateStatus();
        }

        void UpdateStatus()
        {
            var status = puzzle.Status;
            if (status == shownStatus) return;
            var before = shownStatus;
            shownStatus = status;
            if (status == PlayStatus.Finished)
            {
                result.Show(puzzle.Stars, puzzle.StarsTotal, puzzle.Rating, puzzle.Map.Settings.starRatingThresholds != null ? puzzle.Map.Settings.starRatingThresholds.Length : 3);
                if (audioOut != null && audioOut.Ready)
                {
                    result.SetProgress("경로 연주 준비 중  ·  Esc 건너뛰기");
                    audioOut.BeginReplay(puzzle, (beat, total, cell) =>
                    {
                        board.PlayEnter(cell);
                        result.SetProgress($"경로 연주  {beat} / {total}박  ·  Esc 건너뛰기");
                    }, () => result.SetProgress("경로 연주 완료"));
                }
                if (logActions) Debug.Log("[V2] 완주: 별 " + puzzle.Stars + " / " + puzzle.StarsTotal + ", 별점 " + puzzle.Rating + ", 이동 " + puzzle.BudgetUsed + " / " + puzzle.Map.Budget);
            }
            else if (before == PlayStatus.Finished) result.Hide();
            if (status == PlayStatus.Failed)
            {
                if (audioOut != null) audioOut.OnFailed();
                if (logActions) Debug.Log("[V2] 실패: 더 진행할 수 없고 별이 모자랍니다 (" + puzzle.Stars + "개).");
            }
            if (status == PlayStatus.Blocked && logActions) Debug.Log("[V2] 더 진행할 수 없습니다. 완주하기를 누를 수 있습니다.");
        }

        // ---------------- 행동 ----------------

        /// <summary>퍼즐 행동 하나를 실행하고 성공하면 효과와 소리를 냅니다.</summary>
        bool Act(System.Func<bool> action, string label)
        {
            int recordsBefore = puzzle.Records.Count;
            aim.Cancel();
            bool ok = action();
            if (!ok) { Render(); return false; }
            board.PlayEnter(puzzle.Current);
            if (audioOut != null) audioOut.OnAction(puzzle, recordsBefore);
            if (logActions)
                Debug.Log("[V2] " + label + " → " + puzzle.Current + "  남은 이동 " + puzzle.BudgetLeft + ", 별 " + puzzle.Stars +
                    (puzzle.LastStep.AutoReturned ? "  (자동 복귀)" : "") + (puzzle.InExcursion ? "  (나들이 남은 행동 " + puzzle.ExcursionLeft + ")" : ""));
            Render();
            return true;
        }

        void OnRejected(RejectReason reason)
        {
            board.PlayReject(puzzle.Current);
            if (audioOut != null) audioOut.OnRejected();
            if (logActions) Debug.Log("[V2] 거부: " + reason);
        }

        void SelectItem(ItemKind item)
        {
            if (!inventory.HasSlot(item) || syncopationPath != null || result.IsVisible || puzzle.IsFinished) return;
            heldDir = null;
            if (aim.Active && aim.Item == item) { aim.Cancel(); Render(); return; } // 같은 숫자키 = 취소
            if (!AimState.NeedsTarget(item))
            {
                if (item == ItemKind.Repeat && puzzle.CanCancelRepeat)
                {
                    aim.Cancel();
                    puzzle.TryUse(item);
                    return;
                }
                string label = item == ItemKind.Repeat && puzzle.InExcursion ? "조기 복귀" : StarVisuals.ItemName(item);
                Act(() => puzzle.TryUse(item), label);
                return;
            }
            if (!aim.Begin(puzzle, item))
            {
                // 쓸 수 있는 대상이 없으면 조준 모드에 들어가지 않는다
                if (audioOut != null) audioOut.OnRejected();
                if (logActions) Debug.Log("[V2] " + StarVisuals.ItemName(item) + ": 쓸 수 있는 대상이 없습니다.");
            }
            Render();
        }

        void UseAimed(Vector2Int target)
        {
            var item = aim.Item.Value;
            if (item == ItemKind.Syncopation)
            {
                syncopationPath = new Vector2Int[aim.Path.Count + 1];
                syncopationPath[0] = puzzle.Current;
                aim.Path.CopyTo(syncopationPath, 1);
                syncopationElapsed = 0f;
                heldDir = null;
                aim.Cancel();
                board.BeginSyncopationTravel(syncopationPath);
                Render();
                return;
            }
            Act(() => puzzle.TryUse(item, target), StarVisuals.ItemName(item));
        }

        void AdvanceSyncopation(float deltaTime)
        {
            float duration = Mathf.Max(0.01f, syncopationTravelSeconds);
            if (syncopationElapsed >= duration)
            {
                var target = syncopationPath[syncopationPath.Length - 1];
                StopSyncopationTravel();
                Act(() => puzzle.TryUse(ItemKind.Syncopation, target), StarVisuals.ItemName(ItemKind.Syncopation));
                return;
            }
            syncopationElapsed = Mathf.Min(duration, syncopationElapsed + deltaTime);
            board.SetSyncopationProgress(Mathf.SmoothStep(0f, 1f, syncopationElapsed / duration));
        }

        void StopSyncopationTravel()
        {
            if (syncopationPath == null) return;
            syncopationPath = null;
            if (board != null) board.EndSyncopationTravel();
        }

        void OnDisable() => StopSyncopationTravel();

        void Finish()
        {
            if (syncopationPath != null || result.IsVisible) return;
            aim.Cancel();
            puzzle.Finish();
        }

        void Undo()
        {
            heldDir = null; aim.Cancel();
            if (syncopationPath != null)
            {
                StopSyncopationTravel();
                Render();
                return;
            }
            if (puzzle.Undo()) { if (audioOut != null) audioOut.OnUndoOrReset(); }
            else Render();
        }

        void ResetPuzzle()
        {
            heldDir = null; aim.Cancel();
            StopSyncopationTravel();
            if (audioOut != null) audioOut.OnUndoOrReset();
            puzzle.Reset();
        }

        // ---------------- 입력 ----------------

        void Update()
        {
            if (puzzle == null) return;
            hud.Tick();
            var kb = Keyboard.current;
            if (syncopationPath != null)
            {
                if (kb != null && kb.rKey.wasPressedThisFrame) ResetPuzzle();
                else if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame))
                    Undo();
                else AdvanceSyncopation(Time.deltaTime);
                return;
            }
            if (kb != null) UpdateKeyboard(kb);
            if (syncopationPath == null) UpdateMouse();
        }

        void UpdateKeyboard(Keyboard kb)
        {
            if (kb.zKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) { Undo(); return; }
            if (kb.rKey.wasPressedThisFrame) { ResetPuzzle(); return; }
            if (result.IsVisible)
            {
                heldDir = null;
                if (kb.escapeKey.wasPressedThisFrame && audioOut != null && audioOut.IsReplaying)
                {
                    audioOut.SkipReplay();
                    result.SetProgress("경로 연주 건너뜀");
                }
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame && aim.Active) { aim.Cancel(); Render(); return; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Finish(); return; }
            for (int i = 0; i < StarMap.ItemTypes; i++)
                if (NumberPressed(kb, i + 1)) { SelectItem((ItemKind)i); return; }

            Direction? pressed = PressedThisFrame(kb);
            if (aim.Active)
            {
                heldDir = null;
                if (!pressed.HasValue) return;
                bool rejected;
                var target = aim.OnDirection(puzzle, pressed.Value, out rejected);
                if (target.HasValue) UseAimed(target.Value);
                else
                {
                    if (rejected) { board.PlayReject(puzzle.Current); if (audioOut != null) audioOut.OnRejected(); }
                    Render(); // 당김음 입력 경로와 남은 착지 후보 갱신
                }
                return;
            }

            if (pressed.HasValue)
            {
                var d = pressed.Value;
                heldDir = Act(() => puzzle.TryMove(d), "이동 " + d) ? pressed : null;
                holdTimer = repeatDelay;
            }
            else if (heldDir.HasValue && IsHeld(kb, heldDir.Value))
            {
                holdTimer -= Time.deltaTime;
                if (holdTimer <= 0f)
                {
                    var d = heldDir.Value;
                    if (!Act(() => puzzle.TryMove(d), "이동 " + d)) heldDir = null;
                    holdTimer = repeatInterval;
                }
            }
            else heldDir = null;
        }

        void UpdateMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || result.IsVisible) return;
            Vector2Int cell;
            if (!board.TryGetCell(mouse.position.ReadValue(), out cell)) return;
            if (aim.Active)
            {
                var target = aim.OnClick(cell);
                if (target.HasValue) UseAimed(target.Value);
                return;
            }
            var delta = cell - puzzle.Current;
            if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) != 1) return;
            var dir = delta.y < 0 ? Direction.Up : delta.y > 0 ? Direction.Down : delta.x < 0 ? Direction.Left : Direction.Right;
            Act(() => puzzle.TryMove(dir), "이동 " + dir);
        }

        static bool NumberPressed(Keyboard kb, int n)
        {
            switch (n)
            {
                case 1: return kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame;
                case 2: return kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame;
                case 3: return kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame;
                case 4: return kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame;
                default: return kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame;
            }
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
