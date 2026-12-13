using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 소리 담당 (docs/prototype-v2.md 6-2). 퍼즐 행동을 받아 백킹·코드·효과음으로 바꿉니다.
    /// 음원은 사운드 팩(SoundPack)에서 가져옵니다. 팩 하나를 자식 오브젝트 하나에 올리므로 팩 전환은 통째로 바꿉니다.
    ///
    /// | 상황 | 소리 |
    /// | 시작 | 백킹 루프 (팩의 startBar부터) |
    /// | 이동, 붙임줄, 당김음, 글리산도 | 도착 칸 코드 (글리산도 연쇄는 6단계) |
    /// | 다카포 | 출발 칸 코드 |  | 조기 복귀 | 복귀 지점 코드 |
    /// | 자동 복귀 | 밟은 칸 코드를 울린 뒤 autoReturnTiming에 복귀 지점 코드 |
    /// | ^ 이후 | 높은 버전 |  | 별·아이템 획득, 아이템 사용 | 효과음 |
    /// | 거부 | 약한 불협화음 |  | 실패 | 강한 불협화음 |
    ///
    /// 플레이 중 F5 백킹 / F6 코드 타이밍 / F7 배치(규칙·직접) / F8 칸 위 코드 이름 / F9 팩 / F10 악기 / F11 시드 다시 뽑기
    /// (설정 파일은 바뀌지 않음). F12만 지금 시드를 스테이지 에셋에 저장합니다.
    ///
    /// 스테이지의 musicMode가 Fragments면 조각 재생 모드 (FragmentSongPlayer, docs/sound-design.md "조각 재생 모드"):
    /// 팩의 백킹·코드는 쓰지 않고 효과음만 팩에서 가져옵니다. 조각 번호는 퍼즐의 쓴 예산(+ 진행 중인 아이템 연출의 예산)에 맞춥니다.
    /// F5~F12 테스트 키는 이 모드에서 쓰지 않습니다.
    ///
    /// musicMode가 Layers면 악기 층 모드 (LayerSongPlayer, docs/sound-design.md "악기 층 모드"):
    /// 스템을 모두 동시에 반복하고, 별을 먹을 때마다 다음 스템을 다음 마디에 켭니다.
    /// 경로 이탈 효과·조각·코드는 쓰지 않고, 효과음은 팩에서 가져옵니다. R(체크포인트로)은 음악을 건드리지 않습니다.
    /// </summary>
    public sealed class StarAudio : MonoBehaviour
    {
        StarStage stage;
        StarMap map;
        StarSoundSettings settings;
        readonly List<SoundPack> packs = new List<SoundPack>();
        int packIndex;
        List<string> instruments = new List<string>();
        int instrumentIndex;

        GameObject rig;
        SoundPackSource source;
        PackBackingPlayer backing;
        PackChordPlayer chords;
        StarSfx sfx;
        Coroutine replay;
        bool resultAudio;
        internal const float ReplayDelaySeconds = 1f;
        internal const double ReplaySpeed = 1.7;
        const double ReplayFade = 0.25;
        ChordBoard board;

        public event Action Changed;
        public StarChordTiming Timing { get; private set; }
        public ChordBacking Backing { get; private set; }
        public bool ShowLabels { get; private set; }
        /// <summary>테스트 정보 줄과 F5~F12 키가 켜져 있는지. F1로 켜고 끈다. 스테이지에 들어갈 때마다 StarSoundSettings.testKeysOnStart로 시작</summary>
        public bool TestKeysOn { get; private set; } = true;
        public bool IsReplaying => replay != null || (fragments != null && fragments.IsReplaying);
        /// <summary>완주 후 "다시 듣기"를 쓸 수 있는지 (악기 층 모드는 음악이 계속 흐르므로 없음)</summary>
        public bool SupportsReplay => layers == null;
        public bool Ready { get; private set; }
        public SoundPack Pack { get { return packs.Count > 0 ? packs[packIndex] : null; } }
        public string Instrument { get { return source != null ? source.Instrument : ""; } }
        public IReadOnlyList<SoundPack> Packs { get { return packs; } }
        public PackChordPlayer Chords { get { return chords; } }
        public PackBackingPlayer BackingPlayer { get { return backing; } }
        public StarSfx Sfx { get { return sfx; } }
        public ChordBoard Board { get { return board; } }

        // ---- 조각 재생 모드 ----
        FragmentSongPlayer fragments;
        StarPuzzle puzzle;
        int travelBudget;          // 진행 중인 아이템 연출이 쓸 예산 (연출이 시작될 때 조각을 미리 요청)
        Coroutine fragmentCells;

        // ---- 정답 경로 (경로 이탈) ----
        AnswerRoute route;
        AnswerRoute.Step? travelStep;   // 진행 중인 아이템 연출의 걸음 (기록이 생기기 전)
        /// <summary>정답 경로에서 벗어난 걸음 수 (경로 위면 0, 정답 경로가 없으면 늘 0)</summary>
        public int OffRouteSteps { get; private set; }
        /// <summary>조각 재생 모드인지 (스테이지의 musicMode = Fragments이고 곡이 있음)</summary>
        public bool FragmentMode { get { return fragments != null; } }
        public FragmentSongPlayer Fragments { get { return fragments; } }
        /// <summary>인트로·시작 구간 동안 이동을 잠글지 (조각 재생 모드의 인트로, 악기 층 모드의 시작 구간)</summary>
        public bool InputLocked { get { return (fragments != null && fragments.InputLocked) || (layers != null && layers.InputLocked); } }
        /// <summary>박마다 1에서 0으로 줄어드는 값 (화면 박동)</summary>
        public float Pulse { get { return fragments != null ? fragments.Pulse : layers != null ? layers.Pulse : backing != null ? backing.Pulse : 0f; } }
        /// <summary>격자 박(조각 재생: 조각이 시작될 수 있는 박, 악기 층: 마디 첫 박)에서만 1에서 0으로 줄어드는 값. 그 밖의 모드는 0</summary>
        public float AccentPulse { get { return fragments != null ? fragments.AccentPulse : layers != null ? layers.AccentPulse : 0f; } }
        /// <summary>박자 가이드 설정 (조각 재생·악기 층 모드의 곡에 있음). 없으면 null = 기존 박 표시</summary>
        public BeatGuide Guide
        {
            get
            {
                if (fragments != null && fragments.Song != null) return fragments.Song.beatGuide;
                if (layers != null && layers.Song != null) return layers.Song.freeTempo ? GuideOff : layers.Song.beatGuide;
                return null;
            }
        }
        static readonly BeatGuide GuideOff = new BeatGuide { enabled = false };   // 템포 고정 아님: 박자 가이드 끔

        // ---- 악기 층 모드 ----
        LayerSongPlayer layers;
        CheckpointTracker checkpoints;
        bool wasFinished;
        int starStems;   // 악기 층 모드: 별 몇 개째의 스템까지 켰는지
        /// <summary>악기 층 모드인지 (스테이지의 musicMode = Layers이고 곡이 재생 가능)</summary>
        public bool LayerMode { get { return layers != null; } }
        public LayerSongPlayer Layers { get { return layers; } }

        public bool Init(StarStage starStage)
        {
            MenuAudio.Leaving -= OnLeaving;
            MenuAudio.Leaving += OnLeaving;
            stage = starStage;
            map = stage.Map;
            settings = stage.sound;
            route = AnswerRoute.ForStage(stage);
            if (route.Problem != null) Debug.LogWarning("StarAudio: [" + stage.name + "] Answer Route " + route.Problem, stage);
            if (stage.musicMode == StageMusicMode.Fragments)
            {
                if (stage.fragmentSong != null && stage.fragmentSong.IsPlayable) return InitFragments();
                // 곡을 아직 넣지 않은 스테이지: 사운드 팩으로 대신 재생 (곡 에셋을 넣으면 조각 재생 모드)
                Debug.Log("StarAudio: [" + stage.name + "] 조각 재생 모드인데 Fragment Song이 비어 있거나 음원 칸(인트로·드럼·조각)이 비어 있어 사운드 팩으로 재생합니다.", stage);
            }
            if (stage.musicMode == StageMusicMode.Layers)
            {
                if (stage.layerSong != null && stage.layerSong.IsPlayable) return InitLayers();
                Debug.Log("StarAudio: [" + stage.name + "] 악기 층 모드인데 Layer Song이 비어 있거나 스템의 이름·음원 칸이 비어 있어 사운드 팩으로 재생합니다.", stage);
            }
            if (settings == null) { Debug.LogWarning("StarAudio: StarStage의 Sound 칸이 비어 있어 소리 없이 진행합니다.", stage); return false; }
            Backing = settings.backing; ShowLabels = settings.showLabels; // 코드 타이밍은 LoadPack에서 팩의 기본값으로
            TestKeysOn = settings.testKeysOnStart;   // 따로 기억하지 않으므로 스테이지마다 이 값으로 다시 시작
            board = new ChordBoard(stage);

            packs.Clear();
            if (stage.soundPack != null) packs.Add(stage.soundPack);
            foreach (var p in settings.packs) if (p != null && !packs.Contains(p)) packs.Add(p);
            if (packs.Count == 0)
            {
                Debug.LogWarning("StarAudio: 사운드 팩이 없습니다. 메뉴 Dacapo > Audio > Migrate HomeJazz Pack 또는 Rebuild Sound Packs를 실행하세요.", stage);
                return false;
            }
            return LoadPack(0, null);
        }

        // 조각 재생 모드: 곡 재생기 + 팩의 효과음만
        bool InitFragments()
        {
            ShowLabels = false;
            TestKeysOn = settings != null && settings.testKeysOnStart;
            board = new ChordBoard(stage);
            if (stage.fragmentSong == null)
            {
                Debug.LogWarning("StarAudio: 조각 재생 모드인데 StarStage의 Fragment Song이 비어 있어 소리 없이 진행합니다.", stage);
                return false;
            }
            var player = new GameObject("FragmentSong_" + stage.fragmentSong.name);
            player.transform.SetParent(transform, false);
            fragments = player.AddComponent<FragmentSongPlayer>();
            bool ok = fragments.Init(stage.fragmentSong, map.Budget);
            if (stage.soundPack != null)
            {
                packs.Clear(); packs.Add(stage.soundPack);
                rig = new GameObject("Sfx_" + stage.soundPack.DisplayName);
                rig.transform.SetParent(transform, false);
                sfx = rig.AddComponent<StarSfx>();
                sfx.Init(stage.soundPack, stage.soundPack.sfxGroup);
                // 경로 이탈 3단계부터 조각 사이에 섞는 불협화음 = 벽에 막힐 때 나는 소리 (곡 에셋에 따로 넣으면 그것)
                fragments.SetDissonance(stage.soundPack.sfxSoft, stage.soundPack.sfxGroup);
            }
            else Debug.LogWarning("StarAudio: Sound Pack이 비어 있어 효과음 없이 진행합니다.", stage);
            Ready = ok;
            return ok;
        }

        // 악기 층 모드의 아이템 효과음: 곡 에셋의 공용 세트(ItemSfxSet) 우선, 그 칸이 비면 팩의 공통 아이템 사용 효과음
        AudioSource layerItemSource;

        void InitLayerItemSfx()
        {
            if (stage.layerSong.itemSfx == null) return;
            var go = new GameObject("LayerItemSfx");
            go.transform.SetParent(transform, false);
            layerItemSource = go.AddComponent<AudioSource>();
            layerItemSource.playOnAwake = false; layerItemSource.loop = false; layerItemSource.spatialBlend = 0f; layerItemSource.priority = 32;
            // 조각 재생 모드와 같이 사운드 팩의 SFX 그룹 (팩이 없으면 곡 에셋의 효과음 그룹)
            layerItemSource.outputAudioMixerGroup = stage.soundPack != null && stage.soundPack.sfxGroup != null ? stage.soundPack.sfxGroup : stage.layerSong.sfxGroup;
            foreach (ItemKind k in System.Enum.GetValues(typeof(ItemKind)))
                for (int u = 0; u < 2; u++)
                {
                    var slot = stage.layerSong.ItemSfxOf(k, u == 0);
                    if (slot != null) slot.clip.LoadAudioData();
                }
        }

        /// <summary>악기 층 모드 아이템 효과음. fallbackToPack = 세트에 음원이 없을 때 팩의 공통 아이템 사용 효과음을 낼지</summary>
        // 아이템 사용 효과음은 2026-12-14에 뺌 (뜬금없게 들림). 다시 넣으려면 true
        static readonly bool layerItemSfxOn = false;

        void PlayLayerItemSfx(ItemKind item, bool up, bool fallbackToPack)
        {
            if (!layerItemSfxOn) return;
            var slot = stage.layerSong != null ? stage.layerSong.ItemSfxOf(item, up) : null;
            if (slot != null && layerItemSource != null) { layerItemSource.PlayOneShot(slot.clip, slot.volume); return; }
            if (fallbackToPack && sfx != null) sfx.Play(SfxKind.ItemUse);
        }

        // 악기 층 모드: 스템 재생기 + 팩의 효과음만 (아이템 효과음은 곡 에셋의 공용 세트 우선)
        bool InitLayers()
        {
            ShowLabels = false;
            TestKeysOn = settings != null && settings.testKeysOnStart;
            board = new ChordBoard(stage);
            var player = new GameObject("LayerSong_" + stage.layerSong.name);
            player.transform.SetParent(transform, false);
            layers = player.AddComponent<LayerSongPlayer>();
            bool ok = layers.Init(stage.layerSong);
            InitLayerItemSfx();
            if (stage.soundPack != null)
            {
                packs.Clear(); packs.Add(stage.soundPack);
                rig = new GameObject("Sfx_" + stage.soundPack.DisplayName);
                rig.transform.SetParent(transform, false);
                sfx = rig.AddComponent<StarSfx>();
                sfx.Init(stage.soundPack, stage.soundPack.sfxGroup);
            }
            else Debug.LogWarning("StarAudio: Sound Pack이 비어 있어 효과음 없이 진행합니다.", stage);
            Ready = ok;
            return ok;
        }

        /// <summary>체크포인트를 연결합니다. 도달하면 효과음 (악기 층 모드의 스템은 먹은 별 개수로 켬: EnableStarStems)</summary>
        public void AttachCheckpoints(CheckpointTracker tracker)
        {
            if (checkpoints != null) checkpoints.Reached -= OnCheckpoint;
            checkpoints = tracker;
            if (checkpoints != null) checkpoints.Reached += OnCheckpoint;
        }

        void OnCheckpoint(int index, StageCheckpoint cp)
        {
            if (layers != null)
            {
                layers.PlayCheckpointSfx(cp.sfx, cp.sfxVolume, stage.soundPack != null ? stage.soundPack.sfxGroup : null);
            }
            else if (cp.sfx != null)
            {
                if (checkpointSfx == null)
                {
                    var go = new GameObject("CheckpointSfx");
                    go.transform.SetParent(transform, false);
                    checkpointSfx = go.AddComponent<AudioSource>();
                    checkpointSfx.playOnAwake = false; checkpointSfx.spatialBlend = 0f;
                    checkpointSfx.outputAudioMixerGroup = stage.soundPack != null ? stage.soundPack.sfxGroup : null;
                }
                checkpointSfx.PlayOneShot(cp.sfx, cp.sfxVolume);
            }
            Debug.Log("[체크포인트] " + (index + 1) + "번 도달 (걸음 " + cp.step + ")");
            if (TestKeysOn) Changed?.Invoke();
        }

        AudioSource checkpointSfx;   // 악기 층이 아닌 모드에서 체크포인트 효과음

        /// <summary>처음부터 다시 하기 (Shift+R): 악기 층 모드는 스템을 처음 상태로 (재생은 계속)</summary>
        public void OnRestart()
        {
            if (layers != null) layers.ResetToInitial();
            starStems = 0;
        }

        /// <summary>퍼즐을 연결합니다. 조각 재생 모드는 퍼즐이 바뀔 때마다(행동·체크포인트로·처음부터) 조각 번호를 쓴 예산에 맞춥니다.</summary>
        public void AttachPuzzle(StarPuzzle p)
        {
            if (puzzle != null) puzzle.Changed -= SyncFragments;
            puzzle = p;
            if (puzzle != null) puzzle.Changed += SyncFragments;
            SyncFragments();
        }

        // 퍼즐이 바뀔 때: 벗어난 걸음 수를 다시 세고, 조각 재생 모드면 조각 번호를 맞춘다 (새 조각은 이 걸음 수를 기억)
        void SyncFragments()
        {
            if (puzzle == null) return;
            int before = OffRouteSteps;
            OffRouteSteps = route != null ? route.OffSteps(puzzle.Records, map, travelStep) : 0;
            if (fragments != null) fragments.SyncTo(puzzle.BudgetUsed + travelBudget, OffRouteSteps, LastStepItem());
            if (layers != null) EnableStarStems();
            // 악기 층 모드: 완주하면 모든 스템을 켬 (곡 에셋의 Enable All On Clear)
            if (layers != null && puzzle.IsFinished && !wasFinished && layers.Song.enableAllOnClear) layers.EnableAll();
            wasFinished = puzzle.IsFinished;
            if (before != OffRouteSteps && TestKeysOn) Changed?.Invoke();
        }

        // 악기 층 모드: 어느 길로 먹든, n번째 별을 먹으면 Checkpoints n번째 칸의 Stems를 켠다.
        // R(체크포인트로)로 별이 줄어도 켠 악기는 그대로 두고, 처음부터(Shift+R)에서만 처음 상태로 돌린다
        void EnableStarStems()
        {
            var list = stage.checkpoints;
            if (list == null) return;
            while (starStems < list.Count && starStems < puzzle.Stars)
            {
                var cp = list[starStems++];
                if (cp == null || cp.stems == null || cp.stems.Count == 0) continue;
                layers.Enable(cp.stems);
                Debug.Log("[악기 층] 별 " + starStems + "개 → 스템 켬: " + string.Join(", ", cp.stems));
                if (TestKeysOn) Changed?.Invoke();
            }
        }

        // 마지막 걸음에 쓴 아이템 (진행 중인 연출이 있으면 그 아이템). 붙임줄·글리산도 효과용
        ItemKind? LastStepItem()
        {
            ActionKind kind;
            if (travelStep.HasValue) kind = travelStep.Value.Kind;
            else
            {
                var records = puzzle.Records;
                int i = records.Count - 1;
                while (i >= 0 && records[i].Auto) i--;
                if (i < 0) return null;
                kind = records[i].Kind;
            }
            ItemKind item;
            return StarRules.ItemOf(kind, out item) ? item : (ItemKind?)null;
        }

        /// <summary>아이템 이동 연출 시작 (조각 재생 모드: 그 아이템이 쓸 예산만큼 조각을 미리 요청). from → to = 연출의 출발·도착 칸</summary>
        public void OnTravelBegin(ItemKind item, Vector2Int from, Vector2Int to)
        {
            travelStep = AnswerRoute.StepOfItem(item, from, to);
            travelBudget = fragments != null ? BudgetCost(item) : 0;
            SyncFragments();
            if (fragments != null)
            {
                // 아이템 효과음: 쓰는 순간 바로 (곡 에셋의 칸. 비면 소리 없음)
                fragments.PlayItemSfx(item, IsUpward(to - from));
                travelItemSfxPlayed = true;
                if (fragments.Mood != null) fragments.Mood.OnItemUsed(item);
            }
            else if (layers != null && Ready)
            {
                // 악기 층 모드: 공용 세트의 아이템 효과음 (칸이 비면 팩의 공통 아이템 사용 효과음)
                PlayLayerItemSfx(item, IsUpward(to - from), true);
                travelItemSfxPlayed = true;
            }
        }

        bool travelItemSfxPlayed;   // 연출 시작 때 아이템 효과음을 냈으면 행동 적용(OnAction) 때 다시 내지 않음

        /// <summary>글리산도 방향: 오른쪽·위(화면 위 = y 감소)면 올라가는 글리산도</summary>
        static bool IsUpward(Vector2Int delta) { return delta.x > 0 || (delta.x == 0 && delta.y < 0); }

        /// <summary>아이템 이동 연출 끝. cancelled = 되돌리기로 취소 (미리 요청한 조각도 취소)</summary>
        public void OnTravelStopped(bool cancelled)
        {
            travelStep = null;
            travelBudget = 0;
            if (cancelled) { travelItemSfxPlayed = false; SyncFragments(); }
        }

        /// <summary>아이템이 쓰는 예산 (StarRules.ApplyUnchecked와 같은 규칙: 붙임줄·당김음·글리산도 1, 다카포·도돌이표 0)</summary>
        static int BudgetCost(ItemKind item)
        {
            return item == ItemKind.Tie || item == ItemKind.Syncopation || item == ItemKind.Glissando ? 1 : 0;
        }

        static int BudgetCost(ActionRecord r)
        {
            if (r.Auto) return 0;
            return r.Kind == ActionKind.Move || r.Kind == ActionKind.Tie || r.Kind == ActionKind.Syncopation || r.Kind == ActionKind.Glissando ? 1 : 0;
        }

        // ---------------- 팩 ----------------

        bool LoadPack(int index, string instrument)
        {
            UnloadRig();
            packIndex = index;
            var pack = packs[index];
            Timing = pack.chordTiming; // 팩을 불러올 때(F9 포함) 그 팩의 기본 타이밍으로. F6으로 바꾼 값은 다음 팩 전환까지 유지
            instruments = pack.Instruments();
            if (instruments.Count == 0) { Debug.LogWarning("StarAudio: 팩 '" + pack.DisplayName + "'에 코드 음원이 없습니다. Rebuild Sound Packs를 실행하세요.", pack); Ready = false; Changed?.Invoke(); return false; }
            instrumentIndex = Mathf.Max(0, instrument != null ? instruments.IndexOf(instrument) : 0);

            rig = new GameObject("Pack_" + pack.DisplayName);
            rig.transform.SetParent(transform, false);
            sfx = rig.AddComponent<StarSfx>();
            sfx.Init(pack, pack.sfxGroup);
            backing = rig.AddComponent<PackBackingPlayer>();
            if (pack.UsesDrumLoops)
            {
                // 드럼 루프 팩: backing_drums_main_*를 drumLoopBars마디마다 이어 붙인다 (backing_full이 있어도 루프가 우선)
                var loopClips = new List<AudioClip>(); foreach (var d in pack.drumLoops) if (d != null && d.clip != null) loopClips.Add(d.clip);
                var fillClips = new List<AudioClip>(); foreach (var d in pack.drumFills) if (d != null && d.clip != null) fillClips.Add(d.clip);
                var loopClock = new BarClock(pack.bpm, pack.beatsPerBar, pack.firstBeatSeconds, loopClips[0].frequency);
                if (!backing.InitLoops(loopClips, fillClips, pack.drumLoopBars, loopClock, pack.loopStartBar, pack.backingGroup, settings.patternSeed)) { Ready = false; return false; }
            }
            else
            {
                if (pack.backingFull == null) { Debug.LogWarning("StarAudio: 팩 '" + pack.DisplayName + "'에 backing_full도 드럼 루프도 없습니다.", pack); Ready = false; Changed?.Invoke(); return false; }
                var clock = new BarClock(pack.bpm, pack.beatsPerBar, pack.firstBeatSeconds, pack.backingFull.frequency);
                if (!backing.Init(pack.backingFull, pack.backingDrums, clock, pack.loopStartBar, pack.loopEndBar, pack.backingGroup)) { Ready = false; return false; }
            }

            source = MakeSource(pack, instruments[instrumentIndex]);
            chords = rig.AddComponent<PackChordPlayer>();
            chords.Init(source, backing, pack.chordsGroup, settings.fadeSeconds, settings.patternSeed);
            chords.Configure(pack.chordStepBeats, pack.fillOffsetBeats, pack.fillSkipChance);

            board.Rebuild(source.DegreeCount, pack.chordRules, pack.HomeDegree);
            ApplyBacking();
            backing.Play(pack.startBar);
            Ready = true;
            return true;
        }

        SoundPackSource MakeSource(SoundPack pack, string instrument)
        {
            var started = Time.realtimeSinceStartup;
            var s = new SoundPackSource(pack, instrument, stage.pitchUpSemitones);
            Debug.Log("[V2 소리] 팩 " + pack.DisplayName + ", 악기 " + instrument + ": 코드 " + s.DegreeCount + "개" +
                (s.TotalFillCount > 0 ? " (fill " + s.TotalFillCount + "개)" : "") + ", 높은 버전 " +
                (s.ProvidedHighCount > 0 ? "파일 " + s.ProvidedHighCount + "개 + " : "") + "생성 " + s.GeneratedHighCount + "개 (" +
                ((Time.realtimeSinceStartup - started) * 1000f).ToString("F0") + "ms)");
            return s;
        }

        void UnloadRig()
        {
            if (source != null) { source.Dispose(); source = null; }
            if (rig != null) Destroy(rig);
            rig = null; backing = null; chords = null; sfx = null;
        }

        void SwitchInstrument()
        {
            if (!Ready || instruments.Count <= 1) { Debug.Log("[V2 소리] 이 팩에는 악기가 " + instruments.Count + "개뿐입니다."); return; }
            instrumentIndex = (instrumentIndex + 1) % instruments.Count;
            var old = source;
            source = MakeSource(Pack, instruments[instrumentIndex]);
            chords.SetSource(source); // 백킹은 끊지 않는다
            if (old != null) old.Dispose();
        }

        // ---------------- 칸 정보 ----------------

        /// <summary>칸의 코드 도수. 없으면 0</summary>
        public int DegreeAt(Vector2Int c) { return board != null ? board.DegreeAt(c) : 0; }

        public string NameAt(Vector2Int c) { return source != null ? source.NameOf(DegreeAt(c)) : ""; }

        // ---------------- 퍼즐 이벤트 ----------------

        // ---------------- 이동 연출용 (박에 맞춘 시각과 코드 예약) ----------------

        /// <summary>박 단위 시각을 쓸 수 있는지 (소리 준비됨 + 백킹 재생 중)</summary>
        public bool GridReady
        {
            get
            {
                if (fragments != null) return Ready && fragments.GridReady;
                if (layers != null) return Ready && layers.GridReady;
                return Ready && backing != null && backing.IsStarted;
            }
        }
        public double BeatSeconds
        {
            get
            {
                if (fragments != null) return fragments.BeatSeconds;
                if (layers != null) return layers.BeatSeconds;
                return backing != null && backing.Clock != null ? backing.Clock.BeatSeconds : 60.0 / 110.0;
            }
        }
        /// <summary>after 이후 처음 오는 박 분할 경계 (divisions: 1 박, 2 8분음표, 4 16분음표)</summary>
        public double GridTime(double after, int divisions)
        {
            if (fragments != null) return fragments.GridTime(after, divisions);
            if (layers != null) return layers.GridTime(after, divisions);
            return backing != null ? backing.NextGridTime(after, divisions) : after;
        }

        /// <summary>그 칸의 코드를 time(dspTime)에 울리도록 예약합니다. (조각 재생·악기 층 모드에서는 코드를 울리지 않음)</summary>
        public void PlayChordAt(Vector2Int cell, bool high, double time)
        {
            if (!Ready || fragments != null || layers != null) return;
            int degree = DegreeAt(cell);
            int pattern = chords.PlayAt(degree, high, time);
            travelNotes.Add(new TravelNote { Cell = cell, Degree = degree, Pattern = pattern, Fill = chords.LastFill });
        }

        // 이동 연출이 낸 코드 (OnAction(travelPlayed)에서 경로 기록에 옮긴다). 연출 시작·되돌리기·처음부터에 비운다.
        struct TravelNote { public Vector2Int Cell; public int Degree; public int Pattern; public int Fill; }
        readonly List<TravelNote> travelNotes = new List<TravelNote>();

        /// <summary>이동 연출이 시작될 때의 아이템 사용 효과음</summary>
        /// (조각 재생 모드는 팩의 공통 효과음 대신 곡 에셋의 아이템별 효과음을 OnTravelBegin에서 냄)
        /// (악기 층 모드도 OnTravelBegin에서 아이템별 효과음을 냄: 곡 에셋의 공용 세트 우선)
        public void OnItemUsed() { travelNotes.Clear(); if (Ready && sfx != null && fragments == null && layers == null) sfx.Play(SfxKind.ItemUse); }

        // 행동 기록에 칸별 도수와 착지 패턴을 남긴다. 이동 연출이 이미 울렸으면 그때 쓴 도수·패턴을 그대로 옮긴다.
        void RecordTravel(ActionRecord r, ref int noteCursor)
        {
            r.Degrees = new int[r.Cells.Length];
            int last = r.Cells.Length - 1;
            for (int c = 0; c < r.Cells.Length; c++)
            {
                var cell = map.CellOf(r.Cells[c]);
                r.Degrees[c] = DegreeAt(cell);
                if (r.Kind == ActionKind.RepeatStart) continue;
                // 연출의 소리는 기록의 칸 순서대로 나 있다 (글리산도는 지나간 칸마다, 나머지는 착지 칸 하나)
                for (int n = noteCursor; n < travelNotes.Count; n++)
                {
                    if (travelNotes[n].Cell != cell) continue;
                    r.Degrees[c] = travelNotes[n].Degree;
                    if (c == last && travelNotes[n].Pattern >= 0) { r.LandingPattern = travelNotes[n].Pattern; r.LandingFill = travelNotes[n].Fill; }
                    noteCursor = n + 1;
                    break;
                }
            }
        }

        /// <summary>
        /// 행동 하나가 끝난 뒤. recordsBefore = 행동 전 기록 수.
        /// travelPlayed = 이동 연출이 이미 코드와 아이템 효과음을 박에 맞춰 냈으면 true (별·아이템 획득 효과음만 냄)
        /// </summary>
        public void OnAction(StarPuzzle puzzle, int recordsBefore, bool travelPlayed = false)
        {
            if (!Ready) return;
            var step = puzzle.LastStep;
            var records = puzzle.Records;
            if (fragments != null)
            {
                // 조각은 퍼즐이 바뀔 때(SyncFragments) 이미 요청됐다. 여기서는 효과음만.
                // 아이템 효과음: 연출 없이 바로 적용된 아이템(도돌이표 놓기 등)만. 연출이 있었으면 시작 때 이미 냄. 자동 복귀는 소리 없음
                bool alreadyPlayed = travelPlayed || travelItemSfxPlayed;
                travelItemSfxPlayed = false;
                for (int i = recordsBefore; i < records.Count && !alreadyPlayed; i++)
                {
                    var r = records[i];
                    ItemKind usedItem;
                    if (r.Auto) continue;
                    if (r.Kind == ActionKind.RepeatReturn) usedItem = ItemKind.Repeat;   // 조기 복귀 (연출 없이 적용된 경우)
                    else if (!StarRules.ItemOf(r.Kind, out usedItem)) continue;
                    fragments.PlayItemSfx(usedItem, IsUpward(map.CellOf(r.Cell) - map.CellOf(r.From)));
                    if (fragments.Mood != null) fragments.Mood.OnItemUsed(usedItem);
                }
                PlayPickupSfx(step);
                return;
            }
            if (layers != null)
            {
                // 악기 층 모드: 음악은 체크포인트가 바꾼다. 여기서는 효과음만 (연출이 있었으면 아이템 효과음은 시작 때 냄)
                // 조각 재생 모드와 같이 공용 세트 우선: 연출 없이 바로 적용된 아이템(도돌이표 놓기 등)과 조기 복귀. 자동 복귀는 소리 없음
                bool layerAlready = travelPlayed || travelItemSfxPlayed;
                travelItemSfxPlayed = false;
                for (int i = recordsBefore; i < records.Count && !layerAlready; i++)
                {
                    var r = records[i];
                    ItemKind used;
                    if (r.Auto) continue;
                    // 조기 복귀는 세트에 도돌이표 소리가 있을 때만 (예전에도 팩 효과음은 내지 않았음)
                    if (r.Kind == ActionKind.RepeatReturn) PlayLayerItemSfx(ItemKind.Repeat, false, false);
                    else if (StarRules.ItemOf(r.Kind, out used)) PlayLayerItemSfx(used, IsUpward(map.CellOf(r.Cell) - map.CellOf(r.From)), true);
                }
                PlayPickupSfx(step);
                return;
            }
            if (travelPlayed)
            {
                // 소리는 이미 났다. 기록만 남긴다 (완주 재생이 같은 도수·패턴을 쓰도록)
                int cursor = 0;
                for (int i = recordsBefore; i < records.Count; i++) RecordTravel(records[i], ref cursor);
                travelNotes.Clear();
            }
            for (int i = recordsBefore; i < records.Count && !travelPlayed; i++)
            {
                var r = records[i];
                ItemKind used;
                if (StarRules.ItemOf(r.Kind, out used)) sfx.Play(SfxKind.ItemUse);
                r.Degrees = new int[r.Cells.Length];
                for (int cell = 0; cell < r.Cells.Length; cell++)
                    r.Degrees[cell] = DegreeAt(map.CellOf(r.Cells[cell]));
                if (r.Kind == ActionKind.RepeatStart) continue; // 제자리: 코드는 그대로 울리게 둔다
                int last = r.Cells.Length - 1;
                int degree = r.Degrees[last];
                bool high = r.IsHigh(last);
                r.LandingPattern = r.Auto ? chords.PlayAt(degree, high, chords.BoundaryAfterNow(settings.autoReturnTiming))
                    : chords.Play(degree, high, Timing);
                r.LandingFill = chords.LastFill;
            }
            PlayPickupSfx(step);
        }

        // 별·아이템 획득 효과음
        void PlayPickupSfx(StepInfo step)
        {
            if (sfx == null) return;
            if (step.Gained != 0)
            {
                bool star = false, item = false;
                for (int p = 0; p < map.PickupCount; p++)
                {
                    if ((step.Gained & (1UL << p)) == 0) continue;
                    var kind = map.KindAt(map.CellOfPickup(p));
                    if (kind == CellKind.Star) star = true;
                    else if (kind != CellKind.PitchUp) item = true;
                }
                if (star) sfx.Play(SfxKind.Star);
                if (item) sfx.Play(SfxKind.Item);
            }
        }

        public void OnRejected() { if (sfx != null) sfx.Play(SfxKind.Soft); }
        public void OnFailed() { if (sfx != null) sfx.Play(SfxKind.Hard); }
        internal struct ReplayNote
        {
            public Vector2Int Cell;
            public double Offset;
            public int Record, Degree, Pattern, Fill;
            public bool High;
        }

        public void BeginReplay(StarPuzzle puzzle, Action<int, int, Vector2Int> onCell, Action onEnd)
        {
            BeginReplay(puzzle, onCell, onEnd, null);
        }

        internal void BeginReplay(StarPuzzle puzzle, Action<int, int, Vector2Int> onCell, Action onEnd,
            Action<double, IReadOnlyList<ReplayNote>> onStart)
        {
            if (!Ready || replay != null || layers != null) return;   // 악기 층 모드는 다시 듣기 없음 (SupportsReplay)
            if (fragments != null) { BeginFragmentReplay(puzzle, onCell, onEnd, onStart); return; }
            resultAudio = true;
            replay = StartCoroutine(ReplayRoute(puzzle.Records, onCell, onEnd, onStart));
        }

        // 조각 재생 모드의 다시 듣기: 조각 1~N을 이어서. 칸 표시는 조각 번호(쓴 예산)에 맞춘다
        void BeginFragmentReplay(StarPuzzle p, Action<int, int, Vector2Int> onCell, Action onEnd, Action<double, IReadOnlyList<ReplayNote>> onStart)
        {
            if (fragments.IsReplaying) return;
            var records = p.Records;
            var notes = BuildFragmentNotes(records, fragments.ReplaySpacing);
            resultAudio = true;
            fragments.BeginReplay(p.BudgetUsed, start =>
            {
                onStart?.Invoke(start, notes);
                if (onCell != null) fragmentCells = StartCoroutine(FragmentCells(notes, start, records.Count, onCell));
            }, () =>
            {
                fragmentCells = null;
                onEnd?.Invoke();
            });
        }

        List<ReplayNote> BuildFragmentNotes(IReadOnlyList<ActionRecord> records, double spacing)
        {
            var notes = new List<ReplayNote>();
            int number = 0;
            for (int i = 0; i < records.Count; i++)
            {
                var r = records[i];
                int cost = BudgetCost(r);
                number += cost;
                // 예산을 쓴 행동은 그 조각이 시작할 때, 예산을 안 쓴 행동(자동 복귀 등)은 직전 조각 가운데쯤
                double at = Math.Max(0, number - 1) * spacing + (cost == 0 && number > 0 ? spacing * 0.5 : 0);
                double span = cost > 0 ? spacing : spacing * 0.5;
                int n = r.Cells.Length;
                for (int j = 0; j < n; j++)
                    notes.Add(new ReplayNote { Cell = map.CellOf(r.Cells[j]), Offset = at + span * j / n, Record = i, Pattern = -1, Fill = -1 });
            }
            return notes;
        }

        IEnumerator FragmentCells(List<ReplayNote> notes, double start, int total, Action<int, int, Vector2Int> onCell)
        {
            foreach (var note in notes)
            {
                while (AudioSettings.dspTime < start + note.Offset) yield return null;
                onCell(note.Record + 1, total, note.Cell);
            }
            fragmentCells = null;
        }

        List<ReplayNote> BuildReplayNotes(IReadOnlyList<ActionRecord> records, double fillOffset, out double end)
        {
            var notes = new List<ReplayNote>();
            double beat = BeatSeconds / ReplaySpeed;
            end = 0;
            for (int i = 0; i < records.Count; i++)
            {
                var record = records[i];
                for (int j = 0; j < record.Cells.Length; j++)
                {
                    var cell = map.CellOf(record.Cells[j]);
                    int degree = record.Degrees != null ? record.Degrees[j] : DegreeAt(cell);
                    bool landing = j == record.Cells.Length - 1;
                    bool high = record.IsHigh(j);
                    int pattern = landing ? record.LandingPattern : 0;
                    if (pattern < 0 || pattern >= source.PatternCount(degree)) pattern = 0;
                    int fill = landing && source.FillClip(degree, record.LandingFill, high) != null ? record.LandingFill : -1;
                    notes.Add(new ReplayNote { Cell = cell, Offset = end, Record = i, Degree = degree, Pattern = pattern, Fill = fill, High = high });
                    end += landing ? beat : beat / 4.0;
                    if (fill >= 0) end += fillOffset;
                }
            }
            return notes;
        }

        IEnumerator ReplayRoute(IReadOnlyList<ActionRecord> records, Action<int, int, Vector2Int> onCell, Action onEnd,
            Action<double, IReadOnlyList<ReplayNote>> onStart)
        {
            // 자동 완주는 마지막 이동의 OnAction보다 먼저 통지된다.
            yield return new WaitForSecondsRealtime(ReplayDelaySeconds);
            chords.Silence();
            backing.Play(backing.LoopStartBar);
            while (!backing.IsStarted) yield return null;
            double start = backing.SegmentStartDsp;
            double replayBeat = backing.Clock.BeatSeconds / ReplaySpeed;
            double fillOffset = replayBeat * (Pack != null ? Math.Max(0f, Pack.fillOffsetBeats) : 1f);
            var notes = BuildReplayNotes(records, fillOffset, out double duration);
            onStart?.Invoke(start, notes);
            foreach (var note in notes)
            {
                double when = start + note.Offset;
                while (AudioSettings.dspTime < when - 0.09) yield return null;
                chords.PlayPatternAt(note.Degree, note.Pattern, note.High, when);
                if (note.Fill >= 0) chords.PlayFillAt(note.Degree, note.Fill, note.High, when + fillOffset);
                if (onCell == null) continue;
                while (AudioSettings.dspTime < when) yield return null;
                onCell(note.Record + 1, records.Count, note.Cell);
            }
            double end = start + duration;
            backing.FadeOut(end, ReplayFade);
            while (AudioSettings.dspTime < end) yield return null;
            chords.Silence();
            while (AudioSettings.dspTime < end + ReplayFade) yield return null;
            backing.Stop();
            replay = null;
            onEnd?.Invoke();
        }

        public void SkipReplay()
        {
            if (fragments != null)
            {
                if (fragmentCells != null) { StopCoroutine(fragmentCells); fragmentCells = null; }
                fragments.SkipReplay();
                return;
            }
            if (replay == null) return;
            StopCoroutine(replay);
            replay = null;
            chords.Silence();
            backing.FadeOut(backing.EarliestTime, ReplayFade);
        }

        public void OnUndoOrReset()
        {
            if (chords != null) chords.Silence();
            travelNotes.Clear();
            if (fragments != null)
            {
                // 조각 번호는 퍼즐이 바뀔 때 SyncFragments가 맞춘다. 결과 화면에서 돌아오면 다시 듣기를 멈추고 드럼을 다시 켠다
                if (!resultAudio) return;
                SkipReplay();
                resultAudio = false;
                fragments.ResumeGameplay();
                return;
            }
            if (!resultAudio) return;
            SkipReplay();
            resultAudio = false;
            backing.Play(Pack.startBar);
        }

        // ---------------- 테스트 전환 ----------------

        void ApplyBacking()
        {
            if (backing == null) return;
            if (Backing == ChordBacking.DrumsOnly && !backing.HasDrums)
            {
                Debug.LogWarning("StarAudio: 이 팩에는 드럼 음원이 없어 드럼+베이스로 재생합니다.");
                Backing = ChordBacking.DrumsAndBass;
            }
            backing.SetDrumsOnly(Backing == ChordBacking.DrumsOnly);
        }

        public string StatusText()
        {
            bool fallback = fragments == null && stage != null && stage.musicMode == StageMusicMode.Fragments && (stage.fragmentSong == null || !stage.fragmentSong.IsPlayable);
            bool layerFallback = layers == null && stage != null && stage.musicMode == StageMusicMode.Layers && (stage.layerSong == null || !stage.layerSong.IsPlayable);
            return (fallback ? "[조각 곡·음원 없음 → 사운드 팩]  " : "") + (layerFallback ? "[악기 층 곡·음원 없음 → 사운드 팩]  " : "") +
                MusicStatusText() + RouteStatusText() + (checkpoints != null ? checkpoints.StatusText() : "");
        }

        // 정답 경로가 있는 스테이지: 벗어난 걸음 수
        string RouteStatusText()
        {
            if (route == null || route.IsEmpty) return "";
            return "  ·  경로 이탈 " + OffRouteSteps + "걸음" + (route.RouteCount > 1 ? " (정답 경로 " + route.RouteCount + "개)" : "") +
                (route.Problem != null ? " (정답 경로에 읽지 못한 걸음 있음)" : "");
        }

        string MusicStatusText()
        {
            if (fragments != null) return fragments.StatusText() + (sfx == null ? "  ·  효과음 없음" : "");
            if (layers != null) return layers.StatusText() + (sfx == null ? "  ·  효과음 없음" : "");
            if (settings == null || packs.Count == 0) return "소리 없음 (StarStage의 Sound·Sound Pack 확인)";
            string pack = Pack.DisplayName + (packs.Count > 1 ? " " + (packIndex + 1) + "/" + packs.Count : "");
            string inst = Instrument + (instruments.Count > 1 ? " " + (instrumentIndex + 1) + "/" + instruments.Count : "");
            string b = Backing == ChordBacking.DrumsOnly ? "드럼만" : "드럼+베이스";
            string t = Timing == StarChordTiming.Immediate ? "이동 즉시" : Timing == StarChordTiming.NextBeat ? "다음 박" :
                Timing == StarChordTiming.NextBar ? "다음 마디" : "다음 " + Mathf.Max(1, Mathf.RoundToInt(Pack.ChordBeats)) + "박";
            return "팩: " + pack + " (F9)  ·  악기: " + inst + " (F10)  ·  백킹: " + b + " (F5)  ·  타이밍: " + t + " (F6)  ·  코드 이름 " +
                (ShowLabels ? "켬" : "끔") + " (F8)  ·  " + board.StatusText() + (Ready ? "" : "  ※ 팩 문제로 소리 없음");
        }

        void Announce()
        {
            Debug.Log("[V2 소리] " + StatusText());
            Changed?.Invoke();
        }

        /// <summary>F1: 테스트 정보 줄과 F5~F12 키를 켜고 끈다 (파일에는 저장하지 않음)</summary>
        public void ToggleTestKeys()
        {
            TestKeysOn = !TestKeysOn;
            Announce();   // Changed → 화면을 다시 그려 줄을 숨기거나 보인다
        }

        void Update()
        {
            var kb = Keyboard.current;
            // F1은 다른 조건보다 먼저 받는다 (결과 재생 중이거나 팩에 문제가 있어도 줄을 숨길 수 있게)
            if (kb != null && kb.f1Key.wasPressedThisFrame) ToggleTestKeys();
            // F2 (조각 재생 모드, 디버그): 경로 이탈 단계를 끔 → 1 → 2 → 3 → 4 → 끔으로 강제. 믹서 값은 Console에
            if (kb != null && fragments != null && !resultAudio && kb.f2Key.wasPressedThisFrame) { fragments.DebugCycleOffRoute(); if (TestKeysOn) Changed?.Invoke(); }
            if (resultAudio || fragments != null || layers != null) return;   // 조각 재생·악기 층 모드는 F5~F12를 쓰지 않음
            if (kb == null || settings == null || packs.Count == 0) return;
            if (!TestKeysOn) return;   // 꺼져 있으면 아래 F5~F12를 모두 무시한다
            if (kb.f9Key.wasPressedThisFrame)
            {
                if (packs.Count > 1) { LoadPack((packIndex + 1) % packs.Count, null); Announce(); }
                else Debug.Log("[V2 소리] 전환할 다른 팩이 없습니다 (StarSoundSettings의 Packs).");
                return;
            }
            if (!Ready) return;
            if (kb.f10Key.wasPressedThisFrame) { SwitchInstrument(); Announce(); }
            if (kb.f5Key.wasPressedThisFrame)
            {
                Backing = Backing == ChordBacking.DrumsAndBass ? ChordBacking.DrumsOnly : ChordBacking.DrumsAndBass;
                ApplyBacking(); Announce();
            }
            if (kb.f6Key.wasPressedThisFrame) { Timing = (StarChordTiming)(((int)Timing + 1) % 4); Announce(); }
            if (kb.f8Key.wasPressedThisFrame) { ShowLabels = !ShowLabels; Announce(); }
            if (kb.f7Key.wasPressedThisFrame) { chords.Silence(); board.ToggleMode(); Announce(); }
            if (kb.f11Key.wasPressedThisFrame) { chords.Silence(); board.Reseed(); Announce(); }
            if (kb.f12Key.wasPressedThisFrame)
            {
                string message;
                if (board.SaveSeed(out message)) Debug.Log("[V2 배치] " + message);
                else Debug.LogWarning("[V2 배치] " + message);
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// 화면 전환이 시작됨 (목차로·맵 선택 등, MenuAudio.SceneChanging): 스테이지 음악·효과음 물체를 씬 밖으로 넘겨
        /// Stage Music Fade Out Seconds(메인 음악 설정, 1.5초) 동안 줄이고 멈춘다. 씬이 바뀔 때까지 기다리지 않음
        /// </summary>
        void OnLeaving(string targetScene)
        {
            MenuAudio.Leaving -= OnLeaving;
            var objects = new List<GameObject>();
            foreach (Transform child in transform)
                if (child.GetComponentInChildren<AudioSource>(true) != null) objects.Add(child.gameObject);
            StageMusicFadeOut.Begin(objects, MenuAudio.StageMusicFadeOutSeconds, source);
            source = null;   // 넘겼으니 여기서 정리하지 않음
            Debug.Log("[스테이지 음악] 화면 전환 → " + MenuAudio.StageMusicFadeOutSeconds.ToString("0.##") + "초 페이드아웃 (" + targetScene + ")");
        }

        void OnDestroy()
        {
            MenuAudio.Leaving -= OnLeaving;
            if (source != null) source.Dispose();
            if (puzzle != null) puzzle.Changed -= SyncFragments;
            if (checkpoints != null) checkpoints.Reached -= OnCheckpoint;
        }
    }
}
