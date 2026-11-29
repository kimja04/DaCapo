using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>설명 팝업 안에서 실제 규칙과 이동 연출로 아이템 사용을 한 번 시연한다.</summary>
    internal sealed class ItemUsePreview
    {
        // 방향은 일반 이동 또는 조준 입력, null은 해당 아이템 선택/사용이다.
        readonly struct Example
        {
            public readonly string Layout;
            public readonly string Effect;
            public readonly Direction?[] Actions;

            public Example(string layout, string effect, params Direction?[] actions)
            {
                Layout = layout;
                Effect = effect;
                Actions = actions;
            }
        }

        readonly RectTransform frame;
        readonly StageTheme theme;
        readonly StarArt art;
        readonly AimState aim = new AimState();

        StarBoardView board;
        StarPuzzle puzzle;
        ItemKind item;
        Direction?[] actions;
        TravelPlan travel;
        int actionIndex;
        double elapsed, nextAt;

        public ItemUsePreview(RectTransform parent, StageTheme theme, StarArt art)
        {
            this.theme = theme;
            this.art = art;
            frame = UiFactory.Rect("ExampleBoard", parent);
            frame.anchorMin = new Vector2(0f, 0.5f);
            frame.anchorMax = new Vector2(1f, 0.5f);
            frame.sizeDelta = new Vector2(-160f, 296f);
            frame.anchoredPosition = new Vector2(0f, -12f);

            var backdrop = UiFactory.Img("Backdrop", frame, SpriteFactory.RoundedRect(22), theme.background, UnityEngine.UI.Image.Type.Sliced);
            UiFactory.Stretch(backdrop.rectTransform);
        }

        public string Show(ItemKind kind)
        {
            if (board != null)
            {
                board.gameObject.SetActive(false);
                Object.Destroy(board.gameObject);
            }

            item = kind;
            var example = ExampleFor(kind);
            actions = example.Actions;
            var map = StarMap.Parse(example.Layout, new StarSettings { budget = 16, minStarsToFinish = 1, repeatMaxMoves = 8 });
            puzzle = new StarPuzzle(map);

            var area = UiFactory.Rect("Board", frame);
            UiFactory.Stretch(area);
            area.offsetMin = new Vector2(28f, 24f);
            area.offsetMax = new Vector2(-28f, -24f);
            board = StarBoardView.Create(area, map, theme, art);
            elapsed = 0;
            nextAt = 1.0;
            actionIndex = 0;
            travel = null;
            aim.Cancel();
            board.Render(puzzle, aim, null);
            return example.Effect;
        }

        public void Tick(float delta)
        {
            if (board == null || (travel == null && actionIndex == actions.Length)) return;
            elapsed += delta;

            if (travel != null)
            {
                board.SetTravelTime(elapsed);
                if (elapsed < travel.EndTime) return;
                var completed = travel;
                travel = null;
                board.EndTravel();
                ApplyItem(completed.Target);
                board.PlayArrival(completed);
                board.Render(puzzle, aim, null);
                nextAt = elapsed + 0.48;
                return;
            }

            if (elapsed < nextAt) return;

            var direction = actions[actionIndex++];
            if (direction.HasValue)
            {
                if (aim.Active)
                {
                    if (aim.OnDirection(puzzle, direction.Value) && aim.Selected.HasValue)
                        BeginTravel(aim.Selected.Value);
                }
                else if (puzzle.TryMove(direction.Value)) board.PlayEnter(puzzle.Current);
            }
            else if (AimState.NeedsTarget(item)) aim.Begin(puzzle, item);
            else if (item == ItemKind.Repeat && !puzzle.InExcursion)
            {
                if (puzzle.TryUse(item)) board.PlayPulse(puzzle.Current, StarVisuals.ItemColor(item));
            }
            else
            {
                var destination = item == ItemKind.Repeat ? puzzle.ReturnPoint.Value : puzzle.Map.CellOf(puzzle.Map.StartIndex);
                BeginTravel(destination);
            }

            board.Render(puzzle, aim, null);
            nextAt = elapsed + 0.36;
        }

        void BeginTravel(Vector2Int target)
        {
            aim.Cancel();
            travel = StarTravel.Plan(puzzle, item, target, new TravelTiming { Now = elapsed, BeatSeconds = 0.64 },
                new TravelSettings { RewindFirstStep = 0.19f, RewindLastStep = 0.08f, RewindMaxSeconds = 1.1f });
            if (travel != null) board.BeginTravel(travel);
            else ApplyItem(target);
        }

        void ApplyItem(Vector2Int target)
        {
            if (item == ItemKind.Repeat) puzzle.TryReturn();
            else if (item == ItemKind.DaCapo) puzzle.TryUse(item);
            else puzzle.TryUse(item, target);
        }

        static Example ExampleFor(ItemKind item)
        {
            const Direction right = Direction.Right;
            const Direction up = Direction.Up;
            return item switch
            {
                ItemKind.Tie => new Example("_____\n_S~#*\n_____", "벽이나 지나온 한 칸을 건너 두 칸 앞에 착지해요.", right, null, right),
                ItemKind.Glissando => new Example("_______\n_S>*.*_\n_______", "한 방향으로 미끄러지며 지나가는 칸의 편지 조각을 모아요.", right, null, right),
                ItemKind.Syncopation => new Example("___#*_\n_SN##_\n______", "한 방향으로 두 칸, 옆 방향으로 한 칸 떨어진 곳에 착지해요.", right, null, right, up, right),
                ItemKind.Repeat => new Example("___*___\n_.S@.*.\n_______", "현재 칸을 기억했다가, 모은 편지 조각을 가지고 그 칸으로 돌아와요.", right, null, right, right, null),
                _ => new Example("___*___\n_..S.D_\n_______", "출발점으로 돌아가고, 지나온 길이 다시 열려요.", right, right, null)
            };
        }
    }
}
