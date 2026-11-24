using System.Collections.Generic;

namespace Dacapo.Rules
{
    /// <summary>스테이지 하나의 정보. 배치는 C++ 탐색기로 풀이와 "꼭 필요한 글자"를 확인한 것입니다.</summary>
    public sealed class RuleStage
    {
        public string Title;
        public string Hook;
        public string Chord;          // 화면에 쓸 이름
        public int Degree;            // HomeJazz 팩의 코드 도수 (1 Ebmaj7, 2 Fm7, 3 Gm7, 4 Abmaj7, 5 Bb7, 6 Cm7)
        public int ResolveDegree;     // 클리어 때 이어서 울릴 코드 (0이면 없음)
        public string NewWords;
        public string Hint;
        public string Layout;
        public string Solution;       // 최단 풀이 (U D L R)
    }

    public static class RuleStages
    {
        public static readonly RuleStage[] All =
        {
            new RuleStage
            {
                Title = "주인공 교체", Chord = "E♭maj7", Degree = 1, NewWords = "연주 · 높게",
                Hook = "음표는 쉼표 강을 못 건넌다. 건너편의 고음을 주인공으로 만든다.",
                Hint = "연주 글자를 다른 오브젝트 옆으로 옮기면 그 오브젝트가 내가 된다.",
                Layout = "w 쉼표 0 0;w 침묵 1 0;w 화음 11 0;w 마침 12 0;o 쉼표 5 0;o 쉼표 5 1;o 쉼표 5 2;o 쉼표 5 3;o 쉼표 5 4;o 쉼표 5 5;o 쉼표 5 6;" +
                         "w 음표 1 3;w 연주 2 3;w 고음 3 5;o 음표 3 2;o 고음 7 5;o 화음 12 3;o 저음 11 3;o 저음 12 2;o 저음 12 4;w 저음 9 2;w 낮게 10 2;w 높게 10 4",
                Solution = "DDRDLLDLUURRRUUDRUR"
            },
            new RuleStage
            {
                Title = "목표 교체", Chord = "Cm7", Degree = 6, NewWords = "마침",
                Hook = "화음은 쉼표에 갇혀 절대 못 간다. 그러면 내가 목표가 된다.",
                Hint = "마침 글자가 붙은 오브젝트가 목표다. 주인공이 마침이 되면 걷지 않아도 끝난다.",
                Layout = "w 쉼표 11 6;w 침묵 12 6;w 음표 11 0;w 연주 12 0;o 쉼표 0 3;o 쉼표 1 3;o 쉼표 2 3;o 쉼표 3 3;o 쉼표 4 3;o 쉼표 4 0;o 쉼표 4 2;" +
                         "o 쉼표 1 4;o 쉼표 1 5;o 쉼표 1 6;o 쉼표 2 4;o 쉼표 2 6;o 쉼표 3 4;o 쉼표 3 5;o 쉼표 3 6;o 화음 2 5;w 화음 1 0;w 마침 1 1;o 저음 4 1;" +
                         "w 저음 6 4;w 낮게 7 4;w 높게 9 4;o 음표 10 5",
                Solution = "LURULLULDUULLLLDLLLURRRRRRRRRR"
            },
            new RuleStage
            {
                Title = "변신", Chord = "Fm7", Degree = 2, NewWords = "=",
                Hook = "건널 수 없는 쉼표 강 전체를 음표로 바꾼다. 강이 전부 내가 된다.",
                Hint = "A = B 는 A가 모두 B로 바뀐다. 바뀐 것도 연주 규칙을 따른다.",
                Layout = "w 쉼표 0 0;w 침묵 1 0;o 쉼표 6 0;o 쉼표 6 1;o 쉼표 5 1;o 쉼표 5 2;o 쉼표 5 3;o 쉼표 5 4;o 쉼표 6 4;o 쉼표 7 4;o 쉼표 7 5;o 쉼표 8 5;o 쉼표 8 6;" +
                         "w 음표 0 5;w 연주 0 6;w 쉼표 3 3;w = 1 2;o 음표 4 5;o 화음 7 1;w 화음 9 2;w 마침 11 4",
                Solution = "UULLLRUULDDRDLDRRRRULL"
            },
            new RuleStage
            {
                Title = "이중주", Chord = "B♭7 → E♭maj7", Degree = 5, ResolveDegree = 1, NewWords = "연주 겹치기",
                Hint = "연주 글자 하나를 두 문장이 함께 쓸 수 있다. 둘이 같이 움직인다.",
                Hook = "연주 하나를 두 문장이 나눠 쓴다. 두 명을 한 번에 움직여 별 두 개를 동시에 밟는다.",
                Layout = "w 쉼표 0 6;w 침묵 1 6;o 쉼표 0 3;o 쉼표 1 3;o 쉼표 2 3;o 쉼표 3 3;o 쉼표 4 3;o 쉼표 5 3;o 쉼표 6 3;o 쉼표 7 3;o 쉼표 8 3;o 쉼표 9 3;o 쉼표 10 3;o 쉼표 11 3;o 쉼표 12 3;" +
                         "w 음표 0 1;w 연주 1 1;w 고음 4 0;o 음표 3 2;w 화음 11 0;w 마침 12 1;o 화음 8 1;o 고음 9 4;o 화음 4 5;o 저음 7 1;o 저음 9 1;o 저음 5 4;o 저음 3 6;o 저음 10 5",
                Solution = "URRULLLRRRRRRRRRLLLDLLLLL"
            },
        };
    }
}
