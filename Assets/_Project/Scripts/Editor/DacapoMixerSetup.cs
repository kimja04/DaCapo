using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// DacapoMixer(오디오 믹서)를 만들고 소리를 그룹에 연결합니다 (docs/sound-design.md "오디오 믹서").
    ///
    ///   Master
    ///    ├ Backing  반주, 드럼 스템
    ///    ├ Melody   멜로디 스템, 조각 재생: Lowpass(노출 MelodyCutoff) + 볼륨(노출 MelodyVolume). 경로 이탈 효과용, 믹서 파일에 직접 넣음 (이 메뉴는 만들지 않음)
    ///    ├ Chords   칸별 코드: High Pass 150Hz → SFX Reverb(꺼짐) → 볼륨 -6dB
    ///    ├ SFX      피드백 효과음
    ///    ├ Menu     메인 화면 음악 (MenuAudio)
    ///    └ UI       UI 효과음 (MenuAudio)
    ///
    /// 믹서 파일이 없으면 에디터가 스크립트를 불러온 뒤 한 번 자동으로 만듭니다.
    /// 메뉴 Dacapo > Audio > Create Or Repair Mixer 로 다시 실행할 수 있습니다. 이미 있는 그룹·효과·값은 건드리지 않고 빠진 것만 채웁니다.
    ///
    /// Unity에는 믹서를 만드는 공개 API가 없어서 에디터 내부 클래스(UnityEditor.Audio.*)를 리플렉션으로 씁니다.
    /// Unity 버전이 바뀌어 실패하면 Console에 이유가 나오며, 그때는 Audio Mixer 창에서 직접 만들면 됩니다.
    /// </summary>
    public static class DacapoMixerSetup
    {
        public const string MixerPath = "Assets/_Project/Audio/DacapoMixer.mixer";
        static readonly string[] GroupNames = { "Backing", "Melody", "Chords", "SFX", "Menu", "UI" };
        const float ChordsVolumeDb = -6f;
        const float ChordsLowCutHz = 150f;
        const string AutoRunKey = "Dacapo.MixerSetup.AutoRunTried";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [InitializeOnLoadMethod]
        static void AutoCreateOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SessionState.GetBool(AutoRunKey, false)) return;
                if (File.Exists(MixerPath))
                {
                    // 파일이 있어도 그룹이 빠져 있으면(예: 나중에 추가한 Menu·UI) 한 번 채운다
                    var existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
                    if (existing == null) return;
                    bool missing = false;
                    foreach (var name in GroupNames) if (FindGroup(existing, name) == null) missing = true;
                    if (!missing) return;
                }
                SessionState.SetBool(AutoRunKey, true);
                Run();
            };
        }

        [MenuItem("Dacapo/Audio/Create Or Repair Mixer")]
        public static void Run()
        {
            try
            {
                var log = new List<string>();
                var mixer = CreateOrLoad(log);
                foreach (var name in GroupNames) EnsureGroup(mixer, name, log);
                SetUpChords(mixer, log);
                EditorUtility.SetDirty(mixer);
                AssetDatabase.SaveAssets();
                Connect(mixer, log);
                AssetDatabase.SaveAssets();
                Debug.Log("[DacapoMixer] " + (log.Count == 0 ? "바꿀 것이 없습니다. 이미 모두 준비되어 있습니다." : string.Join("\n", log)), mixer);
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Debug.LogError("[DacapoMixer] 믹서를 만들지 못했습니다: " + inner.Message +
                    "\nAudio Mixer 창에서 " + MixerPath + " 를 직접 만들고(Master 아래 Backing, Melody, Chords, SFX) 이 메뉴를 다시 실행하면 연결만 해 줍니다.\n" + inner);
            }
        }

        // ---------------- 믹서와 그룹 ----------------

        static Type EditorType(string name)
        {
            var type = typeof(Editor).Assembly.GetType("UnityEditor.Audio." + name);
            if (type == null) throw new InvalidOperationException("에디터 내부 클래스 UnityEditor.Audio." + name + " 를 찾을 수 없습니다.");
            return type;
        }

        static object Call(object target, string method, params object[] args)
        {
            var type = target as Type ?? target.GetType();
            foreach (var m in type.GetMethods(Any))
            {
                if (m.Name != method || m.GetParameters().Length != args.Length) continue;
                return m.Invoke(target is Type ? null : target, args);
            }
            throw new MissingMethodException(type.Name, method);
        }

        static object Get(object target, string property)
        {
            var p = target.GetType().GetProperty(property, Any);
            if (p == null) throw new MissingMemberException(target.GetType().Name, property);
            return p.GetValue(target);
        }

        static AudioMixer CreateOrLoad(List<string> log)
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer != null) return mixer;
            mixer = (AudioMixer)Call(EditorType("AudioMixerController"), "CreateMixerControllerAtPath", MixerPath);
            if (mixer == null) throw new InvalidOperationException("믹서 파일이 만들어지지 않았습니다.");
            log.Add("믹서를 만들었습니다: " + MixerPath);
            return mixer;
        }

        static AudioMixerGroup FindGroup(AudioMixer mixer, string name)
        {
            foreach (var group in mixer.FindMatchingGroups(name))
                if (group != null && group.name == name) return group;
            return null;
        }

        static AudioMixerGroup EnsureGroup(AudioMixer mixer, string name, List<string> log)
        {
            var group = FindGroup(mixer, name);
            if (group != null) return group;
            object created = Call(mixer, "CreateNewGroup", name, false);
            Call(mixer, "AddChildToParent", created, Get(mixer, "masterGroup"));
            try { Call(mixer, "AddGroupToCurrentView", created); } catch (Exception) { /* 보기 목록에 못 넣어도 그룹은 만들어진다 */ }
            log.Add("그룹을 만들었습니다: Master/" + name);
            return (AudioMixerGroup)created;
        }

        // ---------------- Chords 그룹: 로우컷, 리버브(꺼짐), 볼륨 ----------------

        static void SetUpChords(AudioMixer mixer, List<string> log)
        {
            var chords = FindGroup(mixer, "Chords");
            if (chords == null) throw new InvalidOperationException("Chords 그룹이 없습니다.");
            var snapshots = (Array)Get(mixer, "snapshots");
            if (snapshots == null || snapshots.Length == 0) throw new InvalidOperationException("믹서에 스냅샷이 없습니다.");

            bool addedAny = false;
            // 순서: High Pass → SFX Reverb → (원래 있던) Attenuation. 로우컷을 리버브 앞에 둔다.
            if (FindEffect(chords, "Highpass") == null)
            {
                var highpass = AddEffect(mixer, chords, "Highpass", 0);
                SetParameter(mixer, snapshots, highpass, "Highpass", "Cutoff freq", ChordsLowCutHz);
                log.Add("Chords: High Pass " + ChordsLowCutHz + "Hz 를 넣었습니다.");
                addedAny = true;
            }
            if (FindEffect(chords, "SFX Reverb") == null)
            {
                int index = FindEffect(chords, "Highpass") != null ? 1 : 0;
                var reverb = AddEffect(mixer, chords, "SFX Reverb", index);
                // 코드 음원에 이미 리버브가 있으므로 꺼 둔다: 원음 그대로, 잔향(Room)은 최소.
                SetParameter(mixer, snapshots, reverb, "SFX Reverb", "Dry Level", 0f);
                SetParameter(mixer, snapshots, reverb, "SFX Reverb", "Room", -10000f);
                log.Add("Chords: SFX Reverb 를 넣었습니다 (Room -10000mB = 꺼짐. Room을 올리면 잔향이 섞입니다).");
                addedAny = true;
            }
            // 볼륨은 효과를 처음 넣을 때만 정한다 (나중에 Mixer 창에서 바꾼 값을 덮어쓰지 않도록).
            if (addedAny)
            {
                foreach (var snapshot in snapshots) Call(chords, "SetValueForVolume", mixer, snapshot, ChordsVolumeDb);
                log.Add("Chords: 볼륨을 " + ChordsVolumeDb + "dB 로 맞췄습니다.");
            }
        }

        static string EffectName(object effect)
        {
            var p = effect.GetType().GetProperty("effectName", Any);
            string name = p != null ? p.GetValue(effect) as string : null;
            return string.IsNullOrEmpty(name) ? ((UnityEngine.Object)effect).name : name;
        }

        static object FindEffect(AudioMixerGroup group, string effectName)
        {
            foreach (var effect in (Array)Get(group, "effects"))
                if (effect != null && string.Equals(EffectName(effect), effectName, StringComparison.OrdinalIgnoreCase)) return effect;
            return null;
        }

        static object AddEffect(AudioMixer mixer, AudioMixerGroup group, string effectName, int index)
        {
            var names = (string[])Call(EditorType("MixerEffectDefinitions"), "GetAudioEffectNames");
            if (Array.IndexOf(names, effectName) < 0)
                throw new InvalidOperationException("'" + effectName + "' 효과가 없습니다. 사용할 수 있는 효과: " + string.Join(", ", names));
            var effect = (UnityEngine.Object)Activator.CreateInstance(EditorType("AudioMixerEffectController"), effectName);
            effect.hideFlags = HideFlags.HideInHierarchy;
            Call(group, "InsertEffect", effect, index);
            AssetDatabase.AddObjectToAsset(effect, mixer);
            Call(effect, "PreallocateGUIDs");
            return effect;
        }

        static void SetParameter(AudioMixer mixer, Array snapshots, object effect, string effectName, string parameter, float value)
        {
            // 실제 이름을 효과 정의에서 찾아 쓴다 (대소문자 차이 허용).
            var definitions = (Array)Call(EditorType("MixerEffectDefinitions"), "GetEffectParameters", effectName);
            var available = new List<string>();
            string actual = null;
            foreach (var definition in definitions)
            {
                var field = definition.GetType().GetField("name", Any);
                string name = field != null ? field.GetValue(definition) as string : null;
                if (name == null) continue;
                available.Add(name);
                if (string.Equals(name, parameter, StringComparison.OrdinalIgnoreCase)) actual = name;
            }
            if (actual == null)
                throw new InvalidOperationException("'" + effectName + "' 효과에 '" + parameter + "' 값이 없습니다. 있는 값: " + string.Join(", ", available));
            foreach (var snapshot in snapshots) Call(effect, "SetValueForParameter", mixer, snapshot, actual, value);
        }

        // ---------------- 소리 연결 ----------------

        static void Connect(AudioMixer mixer, List<string> log)
        {
            var backing = FindGroup(mixer, "Backing");
            var melody = FindGroup(mixer, "Melody");
            var chords = FindGroup(mixer, "Chords");
            var sfx = FindGroup(mixer, "SFX");

            foreach (var guid in AssetDatabase.FindAssets("t:StemSong"))
            {
                var song = AssetDatabase.LoadAssetAtPath<StemSong>(AssetDatabase.GUIDToAssetPath(guid));
                if (song == null) continue;
                bool changed = false;
                if (song.backingGroup == null && backing != null) { song.backingGroup = backing; changed = true; }
                if (song.melodyGroup == null && melody != null) { song.melodyGroup = melody; changed = true; }
                if (song.sfxGroup == null && sfx != null) { song.sfxGroup = sfx; changed = true; }
                if (!changed) continue;
                EditorUtility.SetDirty(song);
                log.Add("연결했습니다: " + song.name + " → Backing / Melody / SFX");
            }
            foreach (var guid in AssetDatabase.FindAssets("t:ChordCellTest"))
            {
                var test = AssetDatabase.LoadAssetAtPath<ChordCellTest>(AssetDatabase.GUIDToAssetPath(guid));
                if (test == null || test.chordsGroup != null || chords == null) continue;
                test.chordsGroup = chords;
                EditorUtility.SetDirty(test);
                log.Add("연결했습니다: " + test.name + " → Chords");
            }
        }
    }
}
