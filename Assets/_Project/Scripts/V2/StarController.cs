using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 입력과 연결 (기존 GameController와 별개).
    ///
    /// 조작 (docs/prototype-v2.md 3장)
    ///   이동      : 방향키 / WASD (누르고 있으면 계속), 옆 칸 클릭
    ///   아이템    : 숫자키 1~5 또는 슬롯 클릭 → 조준 모드 → 방향키 한 번으로 붙임줄·글리산도, 세 번으로 당김음 사용.
    ///               Esc로 취소. 후보 칸을 클릭해도 바로 사용(마우스 보조). 붙임줄·글리산도는 강조된 칸을 Enter나 같은 숫자키로도 확정
    ///               다카포·도돌이표는 바로 선택한다. 나들이 중 도돌이표(3)는 이동 전 취소, 이동 후 조기 복귀
    ///               아이템을 쓰면 이동 연출(박에 맞춰 이동·소리)이 끝난 뒤 실제로 적용됨. 연출 중에도 R·Shift+R은 받음
    ///   완주하기  : Enter 또는 버튼 (별이 조건을 채웠을 때)
    ///   체크포인트로 : R  (마지막 체크포인트, 그 자리에서 또 누르면 그 앞 … 마지막엔 처음. 결과 화면에서도)
    ///   처음부터     : Shift+R, Tab 아이콘, 결과 화면 버튼 (체크포인트 기록도 지움)
    ///   되돌리기(Z)는 없음 (2026-12-10). 체크포인트는 StarStage.checkpoints, docs/sound-design.md "악기 층 모드"
    /// </summary>
    public sealed partial class StarController : MonoBehaviour
    {
        [Header("키를 누르고 있을 때")]
        [Tooltip("처음 누른 뒤 반복 이동이 시작되기까지(초)")]
        public float repeatDelay = 0.25f;
        [Tooltip("반복 이동 간격(초)")]
        public float repeatInterval = 0.12f;
        [Header("아이템 이동 연출 (박에 맞춰 움직임)")]
        [Tooltip("다카포·도돌이표 복귀: 지나온 길을 되감을 때 첫 칸 걸리는 시간(초). 갈수록 빨라집니다.")]
        [Range(0.05f, 0.4f)] public float rewindFirstStepSeconds = 0.16f;
        [Tooltip("되감기 마지막 칸 걸리는 시간(초)")]
        [Range(0.02f, 0.2f)] public float rewindLastStepSeconds = 0.045f;
        [Tooltip("되감기 전체 시간 상한(초). 박 경계에 맞추느라 이보다 조금 길어질 수 있습니다.")]
        [Range(0.4f, 3f)] public float rewindMaxSeconds = 1.1f;
        [Tooltip("연출 시각을 소리보다 이만큼 늦게 그립니다(초). 소리가 스피커에서 나오는 지연에 맞춥니다.")]
        [Range(0f, 0.15f)] public float visualDelaySeconds = 0.04f;
        [Header("디버그")]
        public bool logActions = true;
        [Tooltip("칸에 코드 이름(Ebmaj7 등)을 보여 줄지. 실제 게임에서는 끄고, 소리 점검할 때만 켭니다.")]
        public bool showChordNames = false;

        StarPuzzle puzzle;
        StarBoardView board;
        StarHud hud;
        InventoryBar inventory;
        StarResultPanel result;
        /// <summary>켜면 완주해도 결과 화면을 띄우지 않는다 (튜토리얼이 본 스테이지로 바로 이어질 때)</summary>
        public bool SuppressResult;
        /// <summary>켜면 키보드·마우스 입력을 받지 않는다 (튜토리얼 → 본 스테이지로 넘어가는 동안)</summary>
        public bool HandoffLocked;
        StarAudio audioOut;
        ItemInfoPopup itemInfo;
        int itemInfoClosedFrame = -1;
        ItemGuide itemGuide;
        readonly AimState aim = new AimState();
        TravelPlan travel;          // 아이템 이동 연출 중이면 그 계획 (끝나면 퍼즐 행동을 실제로 적용)
        string travelLabel;
        double smoothDsp;
        bool smoothReady;
        const double SoundLookahead = 0.2;   // 코드를 이만큼 앞서 예약한다 (한꺼번에 예약하면 목소리가 모자람)
        const double TravelLead = 0.06;
        Direction? heldDir;
        float holdTimer;
        PlayStatus shownStatus = PlayStatus.Playing;

        public StarPuzzle Puzzle { get { return puzzle; } }
        public AimState Aim { get { return aim; } }
        /// <summary>조각 재생 모드의 인트로 동안 true: 이동·아이템·체크포인트로·처음부터·완주를 받지 않는다 (돌아가기 버튼은 그대로)</summary>
        public bool InputLocked { get { return HandoffLocked || (audioOut != null && audioOut.InputLocked); } }

        /// <summary>지금 화면의 컨트롤러 (자동 시연·테스트용)</summary>
        public static StarController Current { get; private set; }

        /// <summary>Esc 가 지금 할 일이 있는지 (아이템 설명 닫기, 조준 취소). 그러면 Esc 메뉴를 열지 않는다</summary>
        public bool WantsEsc { get { return ItemInfoOpen || aim.Active; } }

        public void Init(StarPuzzle p, StarBoardView b, StarHud h, InventoryBar inv, StarResultPanel r, StarAudio a)
        {
            Current = this;
            puzzle = p; board = b; hud = h; inventory = inv; result = r; audioOut = a;
            puzzle.Changed += Render;
            puzzle.Rejected += OnRejected;
            hud.CheckpointClicked += ReturnToCheckpoint;
            hud.RestartClicked += RestartPuzzle;
            hud.FinishClicked += Finish;
            inventory.SlotClicked += SelectItem;
            inventory.InfoClicked += ShowItemInfo;
            result.CheckpointClicked += ReturnToCheckpoint;
            result.RestartClicked += RestartPuzzle;
            if (audioOut != null) audioOut.Changed += Render;
            Render();
        }

        /// <summary>체크포인트를 연결한다 (R). 비어 있으면 R은 처음부터</summary>
        public void SetCheckpoints(CheckpointTracker tracker)
        {
            if (checkpoints != null) checkpoints.Reached -= OnCheckpointReached;
            checkpoints = tracker;
            if (checkpoints != null) checkpoints.Reached += OnCheckpointReached;
        }

        CheckpointTracker checkpoints;

        void OnCheckpointReached(int index, StageCheckpoint cp)
        {
            board.PlayPulse(puzzle.Current, StarVisuals.ReturnPoint);
        }

        /// <summary>아이템 시연 팝업과 선택적인 설명 에셋을 연결한다.</summary>
        public void SetItemInfo(ItemInfoPopup popup, ItemGuide guide)
        {
            itemInfo = popup; itemGuide = guide;
        }

        bool ItemInfoOpen { get { return itemInfo != null && itemInfo.IsVisible; } }

        /// <summary>
        /// 이 칸에 아직 줍지 않은 아이템이 있으면 그 아이템 (우클릭 설명용). 이미 주운 아이템 칸은 그림이 사라지므로 false.
        /// 다카포·도돌이표 복귀는 지나온 칸만 지우고 얻은 것은 그대로라(IsPicked 유지) 다시 뜨지 않고, 되돌리기로 줍기를 취소하면 다시 뜬다.
        /// </summary>
        bool ItemAtCell(Vector2Int cell, out ItemKind item)
        {
            item = default;
            var map = puzzle.Map;
            if (!map.InBounds(cell.x, cell.y) || puzzle.IsPicked(cell)) return false;
            return StarMap.TryItemOf(map.KindAt(cell.x, cell.y), out item);
        }

        // 우클릭한 곳이 아이템 바 슬롯이나 맵의 아이템 칸이면 그 아이템의 게임 상 기능 설명을 띄운다
        void TryShowItemInfo(Vector2 screenPoint)
        {
            ItemKind item;
            bool found = inventory.TryGetSlot(screenPoint, out item);
            Vector2Int cell;
            if (!found && board.TryGetCell(screenPoint, out cell))
                found = ItemAtCell(cell, out item);
            if (found) ShowItemInfo(item);
        }

        void ShowItemInfo(ItemKind item)
        {
            if (itemInfo == null || travel != null || result.IsVisible) return;
            heldDir = null;
            string title = StarVisuals.ItemName(item);
            string effect = null;
            if (itemGuide != null) itemGuide.TryGet(item, out title, out effect);
            itemInfo.Show(item, title, effect);
        }

        // ---------------- 화면 ----------------

        void Render()
        {
            if (puzzle == null) return;
            bool labels = showChordNames && audioOut != null && audioOut.Ready && audioOut.ShowLabels;
            board.Render(puzzle, aim, labels ? (System.Func<Vector2Int, string>)audioOut.NameAt : null);
            hud.Render(puzzle, aim);
            // F1로 테스트 키를 끄면 정보 줄도 숨긴다
            hud.SetTestInfo(audioOut == null ? "소리 없음" : audioOut.TestKeysOn ? audioOut.StatusText() : "");
            inventory.Render(puzzle, aim.Item);
            UpdateStatus();
        }

        void UpdateStatus()
        {
            var status = puzzle.Status;
            if (status == shownStatus) return;
            var before = shownStatus;
            shownStatus = status;
            if (status == PlayStatus.Finished && SuppressResult)
            {
                // 튜토리얼: 완주 표시 없이 LessonHandoff 가 본 스테이지로 이어 준다
                if (logActions) Debug.Log("[V2] 튜토리얼 완주");
            }
            else if (status == PlayStatus.Finished)
            {
                result.Show(puzzle.Stars, puzzle.StarsTotal, puzzle.Rating, puzzle.Map.Settings.starRatingThresholds != null ? puzzle.Map.Settings.starRatingThresholds.Length : 3);
                if (result.Modern == null && audioOut != null && audioOut.Ready && audioOut.SupportsReplay)
                {
                    result.SetProgress("경로 연주 준비 중  ·  Esc 건너뛰기");
                    audioOut.BeginReplay(puzzle, (played, total, cell) =>
                    {
                        board.PlayEnter(cell);
                        result.SetProgress($"경로 연주  {played} / {total}  ·  Esc 건너뛰기");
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
        bool Act(System.Func<bool> action, string label, bool travelPlayed = false)
        {
            int recordsBefore = puzzle.Records.Count;
            aim.Cancel();
            bool ok = action();
            if (!ok) { Render(); return false; }
            board.PlayEnter(puzzle.Current);
            if (audioOut != null) audioOut.OnAction(puzzle, recordsBefore, travelPlayed);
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
            if (InputLocked || travel != null || result.IsVisible || puzzle.IsFinished) return;
            if (puzzle.Count(item) == 0 && !(item == ItemKind.Repeat && puzzle.InExcursion)) return;
            heldDir = null;
            if (aim.Active && aim.Item == item)
            {
                // 붙임줄·글리산도의 기본 착지점을 같은 숫자키로도 확정한다.
                var chosen = aim.Selected;
                if (chosen.HasValue) UseAimed(chosen.Value);
                return;
            }
            if (!AimState.NeedsTarget(item))
            {
                if (item == ItemKind.Repeat && puzzle.CanCancelRepeat)
                {
                    aim.Cancel();
                    puzzle.TryUse(item);
                    return;
                }

                bool earlyReturn = item == ItemKind.Repeat && puzzle.InExcursion;
                string label = earlyReturn ? "조기 복귀" : StarVisuals.ItemName(item);
                if (item == ItemKind.DaCapo && BeginTravel(item, puzzle.Map.CellOf(puzzle.Map.StartIndex), label)) { Render(); return; }
                if (earlyReturn && puzzle.ReturnPoint.HasValue && BeginTravel(item, puzzle.ReturnPoint.Value, label)) { Render(); return; }
                bool placed = item == ItemKind.Repeat && !earlyReturn;
                if (Act(() => puzzle.TryUse(item), label) && placed) board.PlayPulse(puzzle.Current, StarVisuals.ItemColor(ItemKind.Repeat));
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
            aim.Cancel();
            string label = StarVisuals.ItemName(item);
            if (BeginTravel(item, target, label)) { Render(); return; }
            Act(() => puzzle.TryUse(item, target), label);
        }

        // ---------------- 아이템 이동 연출 ----------------

        // 연출 시계: 소리가 준비되면 오디오 dspTime(부드럽게 보정), 아니면 Time
        bool TravelOnDsp { get { return audioOut != null && audioOut.GridReady; } }

        void UpdateTravelClock(float deltaTime)
        {
            double dsp = AudioSettings.dspTime;
            if (!smoothReady || System.Math.Abs(smoothDsp - dsp) > 0.1) { smoothDsp = dsp; smoothReady = true; }
            else smoothDsp += deltaTime + (dsp - smoothDsp - deltaTime) * 0.15;
        }

        double TravelNow() { return TravelOnDsp ? smoothDsp : Time.timeAsDouble; }

        TravelTiming MakeTiming()
        {
            var tm = new TravelTiming { UseDsp = TravelOnDsp, Now = TravelNow(), Lead = TravelLead, BeatSeconds = 60.0 / 110.0 };
            if (TravelOnDsp)
            {
                tm.BeatSeconds = audioOut.BeatSeconds;
                tm.Grid = audioOut.GridTime;
            }
            return tm;
        }

        /// <summary>이동 연출을 시작합니다. 연출이 끝난 뒤에 퍼즐 행동을 적용합니다. 연출할 수 없으면 false (바로 적용하세요).</summary>
        bool BeginTravel(ItemKind item, Vector2Int target, string label)
        {
            var settings = new TravelSettings { RewindFirstStep = rewindFirstStepSeconds, RewindLastStep = rewindLastStepSeconds, RewindMaxSeconds = rewindMaxSeconds };
            var plan = StarTravel.Plan(puzzle, item, target, MakeTiming(), settings);
            if (plan == null) return false;
            heldDir = null;
            aim.Cancel();
            travel = plan;
            travelLabel = label;
            board.BeginTravel(plan);
            if (audioOut != null) { audioOut.OnItemUsed(); audioOut.OnTravelBegin(item, puzzle.Current, target); }
            AdvanceTravel(TravelNow());
            return true;
        }

        /// <summary>연출을 now 시각까지 진행합니다. 코드 예약, 그리기, 끝나면 퍼즐 행동 적용.</summary>
        void AdvanceTravel(double now)
        {
            var plan = travel;
            if (plan == null) return;
            while (plan.SoundsPlayed < plan.Sounds.Count && plan.Sounds[plan.SoundsPlayed].Time - now <= SoundLookahead)
            {
                var sound = plan.Sounds[plan.SoundsPlayed++];
                if (audioOut != null && plan.Times != null && TravelOnDsp) audioOut.PlayChordAt(sound.Cell, sound.High, sound.Time);
            }
            double visual = now - visualDelaySeconds;
            board.SetTravelTime(visual);
            if (visual >= plan.EndTime) FinishTravel();
        }

        void FinishTravel()
        {
            var plan = travel;
            string label = travelLabel;
            StopTravel(false);
            board.PlayArrival(plan);
            bool soundDone = TravelOnDsp;
            Act(() => ApplyTravel(plan), label, soundDone);
        }

        bool ApplyTravel(TravelPlan plan)
        {
            if (plan.Item == ItemKind.DaCapo) return puzzle.TryUse(ItemKind.DaCapo);
            if (plan.Item == ItemKind.Repeat) return puzzle.TryReturn();
            return puzzle.TryUse(plan.Item, plan.Target);
        }

        /// <summary>연출을 멈춥니다. silence = 아직 울리지 않은 예약 코드도 끊습니다 (체크포인트로·처음부터)</summary>
        void StopTravel(bool silence)
        {
            if (travel == null) return;
            travel = null;
            if (board != null) board.EndTravel();
            if (audioOut != null) audioOut.OnTravelStopped(silence);   // 조각 재생: 되돌리기로 취소하면 미리 요청한 조각도 취소
            if (silence && audioOut != null) audioOut.OnUndoOrReset();
        }

        void OnDisable() => StopTravel(false);

        void Finish()
        {
            if (InputLocked || travel != null || result.IsVisible) return;
            if (ItemInfoOpen || itemInfoClosedFrame == Time.frameCount) return;
            aim.Cancel();
            puzzle.Finish();
        }

        /// <summary>
        /// R: 마지막 체크포인트로 돌아간다. 이미 그 자리면 한 단계 앞 체크포인트로, 더 없으면 처음부터와 같음.
        /// 조각 재생 모드: 드럼은 계속, 체크포인트 뒤 조각은 취소·짧게 줄이고 다음 걸음은 체크포인트 다음 조각부터 (SyncTo).
        /// 악기 층 모드: 켜진 스템과 재생은 그대로.
        /// </summary>
        void ReturnToCheckpoint()
        {
            if (InputLocked) return;
            if (checkpoints == null || !checkpoints.CanStepBack) { RestartPuzzle(); return; }
            heldDir = null; aim.Cancel();
            StopTravel(true);
            if (audioOut != null) audioOut.OnUndoOrReset();
            checkpoints.StepBack();
            if (logActions) Debug.Log("[V2] 체크포인트 " + (checkpoints.ReachedIndex + 1) + "로 돌아감 → " + puzzle.Current + "  남은 이동 " + puzzle.BudgetLeft + ", 별 " + puzzle.Stars);
        }

        /// <summary>처음부터 다시 하기 (Shift+R, Tab 아이콘, 결과 화면). 체크포인트 기록도 지운다</summary>
        void RestartPuzzle()
        {
            if (InputLocked) return;
            heldDir = null; aim.Cancel();
            StopTravel(false);
            if (checkpoints != null) checkpoints.Clear();
            if (audioOut != null) { audioOut.OnUndoOrReset(); audioOut.OnRestart(); }
            puzzle.Reset();
            if (logActions) Debug.Log("[V2] 처음부터");
        }

        static bool ShiftHeld(Keyboard kb) { return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed; }

        // R / Shift+R 를 받았으면 true
        bool HandleRestartKeys(Keyboard kb)
        {
            if (kb == null || !kb.rKey.wasPressedThisFrame) return false;
            if (ShiftHeld(kb)) RestartPuzzle();
            else ReturnToCheckpoint();
            return true;
        }

        // ---------------- 입력 ----------------

        void Update()
        {
            if (puzzle == null) return;
            hud.Tick();
            if (HandoffLocked) return;   // 튜토리얼 → 본 스테이지로 넘어가는 동안은 입력을 받지 않는다
            UpdateTravelClock(Time.unscaledDeltaTime);
            if (InputLocked) { heldDir = null; return; }   // 인트로: 맵은 보이고 입력만 잠금
            var kb = Keyboard.current;
            if (travel != null)
            {
                if (EscMenu.Blocking || !HandleRestartKeys(kb)) AdvanceTravel(TravelNow());
                return;
            }
            if (EscMenu.Blocking) { heldDir = null; return; }   // Esc 메뉴가 떠 있음
            if (ItemInfoOpen)
            {
                heldDir = null;
                if (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                {
                    itemInfoClosedFrame = Time.frameCount;
                    itemInfo.Hide();
                }
                else itemInfo.Tick(Time.unscaledDeltaTime);
                return;
            }
            if (kb != null) UpdateKeyboard(kb);
            if (travel == null) UpdateMouse();
        }

        void UpdateKeyboard(Keyboard kb)
        {
            if (HandleRestartKeys(kb)) return;
            if (result.IsVisible)
            {
                heldDir = null;
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { result.TryStartStage(); return; }
                if (result.Modern == null && kb.escapeKey.wasPressedThisFrame && audioOut != null && audioOut.IsReplaying)
                {
                    audioOut.SkipReplay();
                    result.SetProgress("경로 연주 건너뜀");
                }
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame && aim.Active) { aim.Cancel(); Render(); return; }
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (aim.Selected.HasValue) UseAimed(aim.Selected.Value);
                else if (!aim.Active) Finish();
                return;
            }
            for (int i = 0; i < StarMap.ItemTypes; i++)
                if (NumberPressed(kb, i + 1)) { SelectItem(InventoryBar.ItemAtSlot(i)); return; }

            Direction? pressed = PressedThisFrame(kb);
            if (aim.Active)
            {
                heldDir = null;
                if (!pressed.HasValue) return;
                AimDirection(pressed.Value);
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

        void AimDirection(Direction direction)
        {
            if (!aim.OnDirection(puzzle, direction))
            {
                board.PlayReject(puzzle.Current);
                if (audioOut != null) audioOut.OnRejected();
                return;
            }

            if (aim.Selected.HasValue) UseAimed(aim.Selected.Value);
            else Render();
        }

        void UpdateMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null || result.IsVisible) return;
            if (mouse.rightButton.wasPressedThisFrame) { TryShowItemInfo(mouse.position.ReadValue()); return; }
            if (!mouse.leftButton.wasPressedThisFrame) return;
            var screenPoint = mouse.position.ReadValue();
            if (inventory.TryGetSlot(screenPoint, out _) || !board.TryGetCell(screenPoint, out var cell)) return;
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
