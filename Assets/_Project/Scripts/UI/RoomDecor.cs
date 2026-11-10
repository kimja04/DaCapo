using UnityEngine;
using UnityEngine.UI;
namespace Dacapo
{
    /// <summary>그림 도착 전 참조 화면의 색감/가구 배치를 보여주는 교체 가능한 임시 UI.</summary>
    public static class RoomDecor
    {
        static Color C(string hex){ColorUtility.TryParseHtmlString(hex,out var c);return c;}
        static Image Box(Transform parent,string name,Vector2 min,Vector2 max,Color c)
        {
            var im=UiFactory.Img(name,parent,null,c);var r=im.rectTransform;r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return im;
        }
        static RectTransform Area(Transform parent,string name,Vector2 center,Vector2 size)
        {var r=UiFactory.Rect(name,parent);r.anchorMin=r.anchorMax=center;r.sizeDelta=size;return r;}
        public static void Build(RectTransform root)
        {
            Box(root,"WoodFloor",Vector2.zero,new Vector2(1,0.86f),C("#302218"));
            for(int i=0;i<22;i++)
            {
                float y=i*0.86f/22;Box(root,"FloorPlank",new Vector2(0,y),new Vector2(1,y+0.034f),i%2==0?C("#3C2B20"):C("#35271E"));
                for(int j=0;j<5;j++){float x=(j+(i%2)*0.5f)/5;Box(root,"Joint",new Vector2(x,y),new Vector2(x+0.001f,y+0.034f),C("#221910"));}
            }
            Box(root,"Wall",new Vector2(0,.86f),Vector2.one,C("#203031"));
            for(int i=0;i<40;i++)Box(root,"Wallpaper",new Vector2(i/40f,.86f),new Vector2(i/40f+.011f,1),C("#243637"));
            Box(root,"WoodBeam",new Vector2(0,.835f),new Vector2(1,.86f),C("#5A4030"));
            var shelf=Area(root,"Bookcase",new Vector2(.06f,.58f),new Vector2(165,230));DecorateTile(shelf,TileKind.Wall);
            var piano=Area(root,"Piano",new Vector2(.94f,.48f),new Vector2(170,200));
            Box(piano,"PianoBody",Vector2.zero,Vector2.one,C("#201B18"));Box(piano,"Score",new Vector2(.33f,.7f),new Vector2(.7f,.9f),C("#EFE6CD"));
            for(int i=0;i<12;i++){float x=.05f+i*.075f;Box(piano,"Ivory",new Vector2(x,.12f),new Vector2(x+.068f,.48f),C("#F0E7CE"));if(i%3!=2)Box(piano,"Ebony",new Vector2(x+.043f,.31f),new Vector2(x+.081f,.48f),C("#1D1C19"));}
            var caption=UiFactory.Label("PrototypeLabel",root,"FINAL STAGE / REHEARSAL ROOM",20,C("#BCAA8A"),TextAnchor.LowerLeft);
            caption.rectTransform.anchorMin=caption.rectTransform.anchorMax=new Vector2(0,0);caption.rectTransform.pivot=Vector2.zero;caption.rectTransform.anchoredPosition=new Vector2(32,5);caption.rectTransform.sizeDelta=new Vector2(650,25);
        }
        public static void DecorateTile(RectTransform tile,TileKind kind)
        {
            var root=UiFactory.Rect("PlaceholderDecoration",tile);UiFactory.Stretch(root);
            if(kind==TileKind.Wall)
            {
                Box(root,"ShelfFrame",new Vector2(.13f,.1f),new Vector2(.87f,.9f),C("#573A23"));
                string[] colors={"#506D5A","#9E4E3B","#C09044","#456A7C","#705378"};
                for(int y=0;y<3;y++)
                {
                    float a=.17f+y*.23f;Box(root,"Shelf",new Vector2(.18f,a),new Vector2(.82f,a+.027f),C("#241B13"));
                    for(int x=0;x<5;x++){float b=.2f+x*.12f;Box(root,"Book",new Vector2(b,a+.03f),new Vector2(b+.085f,a+.16f+(x%2)*.035f),C(colors[(x+y)%5]));}
                }
            }
            else
            {
                for(int i=1;i<4;i++)Box(root,"Grain",new Vector2(.06f,i*.23f),new Vector2(.94f,i*.23f+.009f),new Color(.2f,.12f,.06f,.26f));
                // 장식은 아이템/캐릭터 뒤, 타일 바탕 앞에 배치.
            }
            root.SetSiblingIndex(2);
        }
    }
}
