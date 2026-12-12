namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// HomeJazz 사운드 팩의 위치. 옛 음원(Audio/Chords, Audio/Stage01)을 이 팩으로 옮기던 도구는
    /// 옮기기가 끝나고 옛 음원을 지우면서 함께 정리했습니다 (docs/prototype-v2.md 6-1).
    /// </summary>
    public static class HomeJazzMigration
    {
        public const string PackFolder = SoundPackBuilder.PacksRoot + "/HomeJazz";
        public const string PackPath = PackFolder + "/HomeJazz.asset";
    }
}
