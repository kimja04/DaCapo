using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 아이템 설명 묶음. 아이템 연습 스테이지들을 연결해 두면, 스테이지 안에서 아이템을 우클릭했을 때
    /// 그 연습 스테이지의 "게임 상 기능" 글(lessonEffect)을 다시 보여 줍니다. 글은 복사하지 않고 연습 스테이지에서 읽습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Item Guide", fileName = "ItemGuide")]
    public class ItemGuide : ScriptableObject
    {
        [Tooltip("아이템 연습 스테이지 (lessonItem으로 찾으므로 순서는 상관없음)")]
        public StarStage[] lessons = new StarStage[StarMap.ItemTypes];

        /// <summary>item을 가르치는 연습 스테이지의 제목과 게임 상 기능 설명. 없으면 false</summary>
        public bool TryGet(ItemKind item, out string title, out string effect)
        {
            title = StarVisuals.ItemName(item); effect = null;
            if (lessons == null) return false;
            foreach (var lesson in lessons)
            {
                if (lesson == null || !lesson.isItemLesson || lesson.lessonItem != item) continue;
                if (string.IsNullOrWhiteSpace(lesson.lessonEffect)) continue;
                if (!string.IsNullOrWhiteSpace(lesson.title)) title = lesson.title;
                effect = lesson.lessonEffect;
                return true;
            }
            return false;
        }
    }
}
