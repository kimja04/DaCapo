using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>컷신 글씨체 세 개를 담는 에셋 (Resources/StoryFonts.asset). 없으면 컴퓨터 글꼴로 대신한다.</summary>
    public sealed class StoryFonts : ScriptableObject
    {
        public Font pen;
        public Font myeongjo;
        public Font myeongjoBold;

        static StoryFonts data;
        static Font os;

        static StoryFonts Data
        {
            get { if (data == null) data = Resources.Load<StoryFonts>("StoryFonts"); return data; }
        }

        /// <summary>안내 글씨와 대체용: 컴퓨터에 설치된 한글 글꼴</summary>
        public static Font Ui
        {
            get
            {
                if (os == null) os = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 64);
                return os;
            }
        }

        public static Font Pen { get { return Data != null && Data.pen != null ? Data.pen : Ui; } }
        public static Font Myeongjo { get { return Data != null && Data.myeongjo != null ? Data.myeongjo : Ui; } }
        public static Font MyeongjoBold { get { return Data != null && Data.myeongjoBold != null ? Data.myeongjoBold : Ui; } }
    }
}
