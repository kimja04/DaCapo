using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 문서 종류별 종이 만들기 (신문, 편지, 공문서, 평가서, 추천서, 티켓, 편지 묶음, 악보집).
    /// 글씨는 모두 2배로 그리고 0.5배로 줄여 보여 준다 (기울어진 종이 위에서도 글자 모서리가 매끈하다).
    /// 종이 크기는 내용 길이에 맞춰 정하되 화면 높이(1080)의 70%(756)를 넘기지 않는다.
    /// </summary>
    public sealed partial class DocumentScreen
    {
        const float Hi = 2f;
        const float MaxPaperH = 756f;
        static readonly Color PenRed = StoryArt.Hex("9A2F28");
        static readonly Color SealRed = StoryArt.Hex("B83A2E", 0.78f);
        static readonly Color RopeColor = StoryArt.Hex("B59A6A");

        // ------------------------------------------------------------------ 글씨 도우미
        /// <summary>글씨 하나를 만든다. box 는 보이는 크기(그림 단위). 내부에서는 2배 크기로 만들고 0.5배로 줄인다.</summary>
        static Text T(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor, Vector2 pos, Vector2 box,
            bool wrap = false, float lineSpacing = 1f, FontStyle style = FontStyle.Normal)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.localScale = new Vector3(1f / Hi, 1f / Hi, 1f);
            rt.sizeDelta = box * Hi;
            rt.anchoredPosition = pos;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = Mathf.RoundToInt(size * Hi);
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = true;
            t.lineSpacing = lineSpacing;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>폭에 맞춰 줄바꿈되는 글 한 단락을 위(top)에서부터 놓고 높이를 돌려준다.</summary>
        Text Para(Transform parent, string text, Font font, int size, Color color, float left, float top, float width,
            float spacing, out float height, FontStyle style = FontStyle.Normal, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            height = MeasureH(text, font, size, width, spacing, style);
            var t = T(parent, "Para", font, size, color, anchor, new Vector2(left + width / 2f, top - height / 2f), new Vector2(width, height), true, spacing, style);
            t.text = text;
            return t;
        }

        float MeasureH(string text, Font font, int size, float width, float spacing = 1f, FontStyle style = FontStyle.Normal)
        {
            meas.font = font; meas.fontSize = Mathf.RoundToInt(size * Hi); meas.fontStyle = style; meas.lineSpacing = spacing;
            meas.supportRichText = true;
            meas.alignment = TextAnchor.UpperLeft;
            meas.horizontalOverflow = HorizontalWrapMode.Wrap;
            meas.verticalOverflow = VerticalWrapMode.Overflow;
            meas.rectTransform.sizeDelta = new Vector2(width * Hi, 100f);
            meas.text = text;
            float h = meas.preferredHeight / Hi;
            ResetMeas();
            return h;
        }

        float MeasureW(string text, Font font, int size, FontStyle style = FontStyle.Normal)
        {
            meas.font = font; meas.fontSize = Mathf.RoundToInt(size * Hi); meas.fontStyle = style; meas.lineSpacing = 1f;
            meas.supportRichText = true;
            meas.horizontalOverflow = HorizontalWrapMode.Overflow;
            meas.rectTransform.sizeDelta = new Vector2(4000f, 100f);
            meas.text = text;
            float w = meas.preferredWidth / Hi;
            ResetMeas();
            return w;
        }

        void ResetMeas()
        {
            meas.horizontalOverflow = HorizontalWrapMode.Overflow;
            meas.rectTransform.sizeDelta = new Vector2(4000f, 100f);
            meas.text = "";
        }

        /// <summary>한 줄을 폭에 맞게 줄바꿈한다 (공백에서 우선 끊고, 없으면 글자 단위).</summary>
        List<string> WrapRows(string text, Font font, int size, float maxW)
        {
            var rows = new List<string>();
            string cur = "";
            int lastSpace = -1;
            for (int i = 0; i < text.Length; i++)
            {
                cur += text[i];
                if (text[i] == ' ') lastSpace = cur.Length - 1;
                if (cur.Length > 1 && MeasureW(cur, font, size) > maxW)
                {
                    if (lastSpace > 0) { rows.Add(cur.Substring(0, lastSpace)); cur = cur.Substring(lastSpace + 1); }
                    else { rows.Add(cur.Substring(0, cur.Length - 1)); cur = cur.Substring(cur.Length - 1); }
                    lastSpace = cur.LastIndexOf(' ');
                }
            }
            if (cur.Length > 0) rows.Add(cur);
            return rows;
        }

        static float Jitter(int a, int b)
        {
            float v = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        // ------------------------------------------------------------------ 안내 표시 (오른쪽 아래 글씨, 오른쪽 위 점)
        void BuildHud()
        {
            hint = T(root, "Hint", StoryFonts.Pen, 36, Hint, TextAnchor.MiddleRight, Vector2.zero, new Vector2(900f, 56f));
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            hint.rectTransform.pivot = new Vector2(1f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(-60f, 40f);
            hint.text = "";
            counterRoot = UiFactory.Rect("Counter", root);
            counterRoot.anchorMin = counterRoot.anchorMax = new Vector2(1f, 1f);
            counterRoot.pivot = new Vector2(1f, 1f);
            counterRoot.anchoredPosition = new Vector2(-60f, -50f);
            counterRoot.sizeDelta = new Vector2(300f, 20f);
            // 글자 폭을 재는 보이지 않는 글씨
            meas = T(root, "Measure", StoryFonts.Pen, 58, new Color(0, 0, 0, 0), TextAnchor.MiddleLeft, Vector2.zero, new Vector2(4000f, 100f));
        }

        /// <summary>문서가 2장 이상일 때만 작은 점으로 보여 준다. 지금 장은 밝고 나머지는 흐리다.</summary>
        void SetCounter(int index, int total)
        {
            for (int i = counterRoot.childCount - 1; i >= 0; i--) Destroy(counterRoot.GetChild(i).gameObject);
            if (total < 2) return;
            for (int i = 0; i < total; i++)
            {
                var dot = UiFactory.Img("Dot" + i, counterRoot, SpriteFactory.Circle(), i == index ? StoryArt.Hex("E8D9B8", 0.9f) : StoryArt.Hex("E8D9B8", 0.3f));
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                dot.rectTransform.sizeDelta = new Vector2(11f, 11f);
                dot.rectTransform.anchoredPosition = new Vector2(-6f - (total - 1 - i) * 20f, 0f);
            }
        }

        // ------------------------------------------------------------------ 종이 틀
        /// <summary>그림자와 종이 바탕 없이 위치와 투명도만 가진 틀 (편지 묶음처럼 여러 장이 겹친 물건용)</summary>
        Paper MakeShell(Vector2 size, Vector2 pos, float rot)
        {
            var p = new Paper();
            p.root = UiFactory.Rect("Paper", paperLayer);
            p.root.sizeDelta = size;
            p.root.anchoredPosition = pos;
            p.root.localRotation = Quaternion.Euler(0f, 0f, rot);
            p.home = pos;
            p.baseRot = rot;
            p.group = p.root.gameObject.AddComponent<CanvasGroup>();
            p.group.alpha = preview ? 1f : 0f;
            p.sheet = p.root;
            return p;
        }

        Paper BuildPaper(StoryDocument d)
        {
            switch (d.kind)
            {
                case DocKind.Newspaper: return BuildNewspaper(d);
                case DocKind.Letter: return BuildLetter(d, false);
                case DocKind.ReplyLetter: return BuildLetter(d, true);
                case DocKind.Official: return BuildOfficial(d);
                case DocKind.Report: return BuildReport(d);
                case DocKind.Recommendation: return BuildRecommendation(d);
                case DocKind.Ticket: return BuildTicket(d);
                case DocKind.Bundle: return BuildBundle(d);
            }
            return BuildOfficial(d);
        }

        /// <summary>접힌 자국: 어두운 줄 위에 밝은 줄을 붙여 살짝 들린 느낌</summary>
        static void Fold(RectTransform sheet, float y, float w)
        {
            var dark = UiFactory.Img("FoldDark", sheet, null, new Color(0f, 0f, 0f, 0.10f));
            dark.rectTransform.sizeDelta = new Vector2(w, 3f);
            dark.rectTransform.anchoredPosition = new Vector2(0f, y - 1f);
            var light = UiFactory.Img("FoldLight", sheet, null, new Color(1f, 1f, 1f, 0.26f));
            light.rectTransform.sizeDelta = new Vector2(w, 1.5f);
            light.rectTransform.anchoredPosition = new Vector2(0f, y + 1.2f);
        }

        /// <summary>붉은 글자 직인. 네 글자면 두 글자씩 두 줄로 쓴다.</summary>
        RectTransform Seal(Paper p, RectTransform parent, Vector2 pos, float size, string label, float rot)
        {
            var seal = UiFactory.Rect("Seal", parent);
            seal.sizeDelta = new Vector2(size, size);
            seal.anchoredPosition = pos;
            seal.localRotation = Quaternion.Euler(0f, 0f, rot);
            var ring = UiFactory.Img("Ring", seal, SpriteFactory.Ring(0.07f), SealRed);
            UiFactory.Stretch(ring.rectTransform);
            var ring2 = UiFactory.Img("Ring2", seal, SpriteFactory.Ring(0.02f), new Color(SealRed.r, SealRed.g, SealRed.b, 0.5f));
            UiFactory.Stretch(ring2.rectTransform);
            ring2.rectTransform.offsetMin = new Vector2(size * 0.1f, size * 0.1f);
            ring2.rectTransform.offsetMax = new Vector2(-size * 0.1f, -size * 0.1f);
            string text = label != null && label.Length == 4 ? label.Substring(0, 2) + "\n" + label.Substring(2) : label;
            var t = T(seal, "Label", StoryFonts.MyeongjoBold, Mathf.RoundToInt(size * 0.24f), SealRed, TextAnchor.MiddleCenter, Vector2.zero,
                new Vector2(size * 0.8f, size * 0.7f), true, 0.95f);
            t.text = text;
            var cg = seal.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = preview || p == null ? 1f : 0f;
            if (p != null) p.seals.Add(seal);
            return seal;
        }

        // ------------------------------------------------------------------ 표
        static string[][] ParseRows(IList<string> rows)
        {
            var list = new List<string[]>();
            if (rows != null) foreach (var r in rows) { if (!string.IsNullOrEmpty(r)) list.Add(StoryDocs.Fill(r).Split('|')); }
            return list.ToArray();
        }

        float[] RowHeights(string[][] cells, float[] colW, int fs, float minH, int headerFs = 0)
        {
            var hs = new float[cells.Length];
            for (int r = 0; r < cells.Length; r++)
            {
                float h = minH;
                for (int c = 0; c < colW.Length && c < cells.Length; c++)
                {
                    if (c >= cells[r].Length) continue;
                    bool bold = c == 0 || (headerFs > 0 && r == 0);
                    int size = headerFs > 0 && r == 0 ? headerFs : fs;
                    float ch = MeasureH(cells[r][c], bold ? StoryFonts.MyeongjoBold : StoryFonts.Myeongjo, size, colW[c] - 36f, 1.25f) + 30f;
                    if (ch > h) h = ch;
                }
                hs[r] = h;
            }
            return hs;
        }

        static float Sum(float[] a) { float s = 0f; foreach (var v in a) s += v; return s; }

        void DrawTable(RectTransform s, float cx, float top, float[] colW, float[] rowH, string[][] cells, int fs, int headerFs = 0)
        {
            float tw = Sum(colW), th = Sum(rowH), left = cx - tw / 2f;
            var grid = new Color(Ink.r, Ink.g, Ink.b, 0.6f);
            float y = top;
            for (int r = 0; r < cells.Length; r++)
            {
                bool header = headerFs > 0 && r == 0;
                var fill = UiFactory.Img("Fill", s, null, new Color(Ink.r, Ink.g, Ink.b, header ? 0.10f : 0.055f));
                fill.rectTransform.sizeDelta = new Vector2(header ? tw : colW[0], rowH[r]);
                fill.rectTransform.anchoredPosition = new Vector2(header ? cx : left + colW[0] / 2f, y - rowH[r] / 2f);
                Rule(s, cx, y, tw, 1.6f, grid);
                float x = left;
                for (int c = 0; c < colW.Length && c < cells[r].Length; c++)
                {
                    bool bold = c == 0 || header;
                    var t = T(s, "Cell", bold ? StoryFonts.MyeongjoBold : StoryFonts.Myeongjo, header ? headerFs : fs, Ink,
                        bold ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft,
                        new Vector2(x + colW[c] / 2f, y - rowH[r] / 2f), new Vector2(colW[c] - 36f, rowH[r]), true, 1.25f);
                    t.text = cells[r][c];
                    x += colW[c];
                }
                y -= rowH[r];
            }
            Rule(s, cx, y, tw, 1.6f, grid);
            float vx = left;
            for (int c = 0; c <= colW.Length; c++)
            {
                Rule(s, vx, top - th / 2f, 1.6f, th, grid);
                if (c < colW.Length) vx += colW[c];
            }
        }

        /// <summary>공문서·평가서 머리글: 기관 문장, 기관명, 문서 번호, 두 줄 선. 선 아래 y 를 돌려준다.</summary>
        float Header(RectTransform s, StoryDocument d, float W, float top, float m, bool hospital)
        {
            float cy = top - m - 31f;
            var em = UiFactory.Img("Emblem", s, StoryArt.Emblem(hospital), new Color(Ink.r, Ink.g, Ink.b, 0.82f));
            em.rectTransform.sizeDelta = new Vector2(62f, 62f);
            em.rectTransform.anchoredPosition = new Vector2(-W / 2f + m + 31f, cy);
            var name = T(s, "Issuer", StoryFonts.MyeongjoBold, 27, Ink, TextAnchor.MiddleLeft, new Vector2(-W / 2f + m + 78f + 170f, cy), new Vector2(340f, 40f));
            name.text = d.issuer;
            var serial = T(s, "Serial", StoryFonts.Myeongjo, 18, new Color(Ink.r, Ink.g, Ink.b, 0.75f), TextAnchor.MiddleRight, new Vector2(W / 2f - m - 130f, cy), new Vector2(260f, 30f));
            serial.text = d.serial;
            float ry = cy - 31f - 14f;
            Rule(s, 0f, ry, W - 2f * m, 3f, new Color(Ink.r, Ink.g, Ink.b, 0.85f));
            Rule(s, 0f, ry - 7f, W - 2f * m, 1f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            return ry - 7f;
        }

        // ------------------------------------------------------------------ 신문
        Paper BuildNewspaper(StoryDocument d)
        {
            const float W = 900f, M = 44f, Gap = 30f;
            float inner = W - 2f * M, colW = (inner - Gap) / 2f;
            const int BodySize = 20;
            const float BodySpacing = 1.38f, ParaGap = 14f;

            string title = StoryDocs.Fill(d.title);
            float titleH = MeasureH(title, StoryFonts.MyeongjoBold, 44, inner, 1.12f);
            float headH = M + 84f + 10f + 36f + 14f;

            bool photo = !string.IsNullOrEmpty(d.caption);
            float photoH = photo ? colW * 390f / 768f : 0f;
            float capH = photo ? MeasureH(StoryDocs.Fill(d.caption), StoryFonts.Myeongjo, 16, colW, 1.2f) + 14f : 0f;
            float photoBlock = photo ? photoH + capH + 10f : 0f;

            var paraH = new float[d.lines.Length];
            float total = photoBlock;
            for (int i = 0; i < d.lines.Length; i++)
            {
                paraH[i] = MeasureH(StoryDocs.Fill(d.lines[i]), StoryFonts.Myeongjo, BodySize, colW, BodySpacing);
                total += paraH[i] + ParaGap;
            }
            // 왼쪽 단이 전체의 절반을 넘기 전까지 채우고 나머지는 오른쪽 단으로
            int split = 0; float leftH = photoBlock;
            while (split < d.lines.Length && (leftH < total / 2f || split == 0 && !photo))
            {
                leftH += paraH[split] + ParaGap;
                split++;
            }
            float rightH = 0f;
            for (int i = split; i < d.lines.Length; i++) rightH += paraH[i] + ParaGap;
            float colH = Mathf.Max(leftH, rightH);
            // 오른쪽 단에 여유가 있으면 옆 기사(흐린 글)를 채운다
            float sideBlock = 116f;
            int sides = 0;
            float capacity = MaxPaperH - headH - titleH - 22f - M;
            float target = Mathf.Max(colH, 300f);
            while (sides < (d.extra == null ? 0 : d.extra.Length) && rightH + sideBlock <= Mathf.Min(target, capacity) + 0.1f)
            {
                rightH += sideBlock; sides++;
            }
            colH = Mathf.Max(leftH, rightH);
            float H = Mathf.Clamp(headH + titleH + 22f + colH + M, 600f, MaxPaperH);

            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -10f), -1.6f, PaperSprite(NewsTop, NewsBottom, d), Color.white);
            var s = p.sheet;
            float top = H / 2f - M;

            // 제호 줄과 두 줄 선
            var mast = T(s, "Masthead", StoryFonts.MyeongjoBold, 62, Ink, TextAnchor.MiddleCenter, new Vector2(0f, top - 40f), new Vector2(620f, 90f));
            mast.text = d.masthead;
            if (!string.IsNullOrEmpty(d.leftMeta))
            {
                var l = T(s, "LeftMeta", StoryFonts.Myeongjo, 21, Ink, TextAnchor.MiddleLeft, new Vector2(-inner / 2f + 130f, top - 40f), new Vector2(260f, 36f));
                l.text = d.leftMeta;
            }
            if (!string.IsNullOrEmpty(d.rightMeta))
            {
                var r = T(s, "RightMeta", StoryFonts.Myeongjo, 21, Ink, TextAnchor.MiddleRight, new Vector2(inner / 2f - 130f, top - 40f), new Vector2(260f, 36f));
                r.text = d.rightMeta;
            }
            Rule(s, 0f, top - 84f, inner, 3f, new Color(Ink.r, Ink.g, Ink.b, 0.9f));
            Rule(s, 0f, top - 91f, inner, 1f, new Color(Ink.r, Ink.g, Ink.b, 0.75f));
            var dateT = T(s, "Date", StoryFonts.Myeongjo, 17, new Color(Ink.r, Ink.g, Ink.b, 0.8f), TextAnchor.MiddleCenter, new Vector2(0f, top - 110f), new Vector2(inner, 26f));
            dateT.text = d.date;
            Rule(s, 0f, top - 126f, inner, 1f, new Color(Ink.r, Ink.g, Ink.b, 0.35f));

            // 제목
            float cursor = top - 142f, h;
            Para(s, title, StoryFonts.MyeongjoBold, 44, Ink, -inner / 2f, cursor, inner, 1.12f, out h);
            cursor -= h + 22f;

            // 단 사이 세로선
            Rule(s, 0f, cursor - colH / 2f, 1f, colH, new Color(Ink.r, Ink.g, Ink.b, 0.35f));

            float lx = -inner / 2f, rx = Gap / 2f;
            float ly = cursor, ry = cursor;
            if (photo)
            {
                var frame = UiFactory.Img("PhotoFrame", s, null, new Color(Ink.r, Ink.g, Ink.b, 0.55f));
                frame.rectTransform.sizeDelta = new Vector2(colW + 3f, photoH + 3f);
                frame.rectTransform.anchoredPosition = new Vector2(lx + colW / 2f, ly - photoH / 2f);
                var ph = UiFactory.Img("Photo", s, d.id == "news_child" ? StoryArt.PhotoChild() : StoryArt.Photo(), Color.white);
                ph.rectTransform.sizeDelta = new Vector2(colW, photoH);
                ph.rectTransform.anchoredPosition = new Vector2(lx + colW / 2f, ly - photoH / 2f);
                ly -= photoH + 6f;
                float ch;
                Para(s, StoryDocs.Fill(d.caption), StoryFonts.Myeongjo, 16, new Color(Ink.r, Ink.g, Ink.b, 0.8f), lx, ly, colW, 1.2f, out ch);
                ly -= ch + 18f;
            }
            for (int i = 0; i < d.lines.Length; i++)
            {
                float bx = i < split ? lx : rx;
                float by = i < split ? ly : ry;
                float ph2;
                Para(s, StoryDocs.Fill(d.lines[i]), StoryFonts.Myeongjo, BodySize, Ink, bx, by, colW, BodySpacing, out ph2);
                if (i < split) ly -= ph2 + ParaGap; else ry -= ph2 + ParaGap;
            }
            // 옆 기사: 읽히지 않아도 되는 배경 (작은 제목과 회색 글줄)
            for (int k = 0; k < sides; k++)
            {
                var st = T(s, "SideTitle", StoryFonts.MyeongjoBold, 19, new Color(Ink.r, Ink.g, Ink.b, 0.6f), TextAnchor.UpperLeft,
                    new Vector2(rx + colW / 2f, ry - 14f), new Vector2(colW, 28f));
                st.text = d.extra[k];
                for (int b = 0; b < 5; b++)
                {
                    float bw = colW * (b == 4 ? 0.55f : 0.92f + 0.08f * Jitter(k, b));
                    var bar = UiFactory.Img("Bar", s, null, new Color(Ink.r, Ink.g, Ink.b, 0.16f));
                    bar.rectTransform.sizeDelta = new Vector2(bw, 6f);
                    bar.rectTransform.anchoredPosition = new Vector2(rx + bw / 2f, ry - 40f - b * 14f);
                }
                ry -= sideBlock;
            }
            if (d.age > 0.4f) Fold(s, 0f, W - 20f);
            return p;
        }

        // ------------------------------------------------------------------ 편지 / 답장
        Paper BuildLetter(StoryDocument d, bool reply)
        {
            bool last = d.special == DocSpecial.Last, happy = d.special == DocSpecial.Happy;
            float W = reply ? 600f : 720f;
            int fs = reply ? 46 : 50;
            float step = reply ? 54f : (last ? 70f : 58f);
            float innerW = W - (reply ? 130f : 160f);

            // 줄 나누기: 넘치면 글씨를 조금 줄여 다시 나눈다
            List<string> rows = null;
            float H = 0f;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                rows = new List<string>();
                foreach (var line in d.lines) rows.AddRange(WrapRows(StoryDocs.Fill(line), StoryFonts.Pen, fs, innerW));
                int n = rows.Count + (string.IsNullOrEmpty(d.signature) ? 0 : 1);
                H = n * step + 250f;
                if (H <= MaxPaperH) break;
                fs -= 3; step -= 4f;
            }
            H = Mathf.Clamp(H, 600f, MaxPaperH);

            Color ink = reply ? PenBrown : PenBlue;
            if (last) ink = new Color(ink.r, ink.g, ink.b, 0.72f);
            Color ruleColor = reply ? StoryArt.Hex("8C6E46", 0.25f) : StoryArt.Hex("5A78AA", 0.20f);
            Sprite sprite;
            if (reply) sprite = PaperSprite(StoryArt.Hex("F0E4C6"), StoryArt.Hex("E2D2AC"), d);
            else if (happy) sprite = PaperSprite(HappyTop, HappyBottom, d);
            else sprite = PaperSprite(PaperTop, PaperBottom, d);

            Vector2 pos = reply ? new Vector2(440f, -10f) : new Vector2(0f, -10f);
            float rot = reply ? 3f : -2.5f;
            var p = MakePaper(new Vector2(W, H), pos, rot, sprite, Color.white);
            var s = p.sheet;

            // 줄과 세로 여백선, 접힌 자국
            float firstRule = H / 2f - 150f;
            int ruleCount = Mathf.FloorToInt((H - 190f) / step);
            for (int i = 0; i < ruleCount; i++) Rule(s, 0f, firstRule - i * step, W - 90f, 2f, ruleColor);
            Rule(s, -W / 2f + 84f, 0f, 2f, H - 30f, StoryArt.Hex("B85A50", 0.18f));
            Fold(s, H / 6f, W - 4f);
            Fold(s, -H / 6f, W - 4f);

            // 오른쪽 위 손글씨 날짜
            if (!string.IsNullOrEmpty(d.date))
            {
                var date = T(s, "Date", StoryFonts.Pen, 36, new Color(ink.r, ink.g, ink.b, 0.85f * ink.a), TextAnchor.MiddleRight,
                    new Vector2(W / 2f - 60f - 120f, H / 2f - 72f), new Vector2(240f, 50f));
                date.text = d.date;
                p.Add(date);
            }

            for (int r = 0; r < rows.Count; r++) MakeRow(p, s, rows[r], r, firstRule, step, innerW, fs, ink, TextAnchor.MiddleLeft, last);
            if (!string.IsNullOrEmpty(d.signature))
                MakeRow(p, s, StoryDocs.Fill(d.signature), rows.Count, firstRule, step, innerW, fs + 4, ink, TextAnchor.MiddleRight, last);

            if (happy)
            {
                // 여백의 음표 낙서
                Doodle(s, new Vector2(W / 2f - 100f, -H / 2f + 120f), 12f, ink);
                Doodle(s, new Vector2(W / 2f - 160f, -H / 2f + 80f), -8f, ink);
                Doodle(s, new Vector2(-W / 2f + 130f, -H / 2f + 70f), 6f, ink);
            }
            if (last)
            {
                // 마른 눈물이 번진 자국
                var blot = UiFactory.Img("Blot", s, SpriteFactory.SoftCircle(), new Color(0.25f, 0.28f, 0.45f, 0.20f));
                blot.rectTransform.sizeDelta = new Vector2(46f, 40f);
                blot.rectTransform.anchoredPosition = new Vector2(W / 2f - 150f, firstRule - 2f * step + 6f);
            }
            return p;
        }

        void MakeRow(Paper p, RectTransform sheet, string text, int row, float firstRule, float step, float innerW, int size, Color ink, TextAnchor anchor, bool shaky)
        {
            var t = T(sheet, "Row" + row, StoryFonts.Pen, size, ink, anchor,
                new Vector2(anchor == TextAnchor.MiddleRight ? -14f : 16f, firstRule - row * step + step / 2f + 2f), new Vector2(innerW, step), false);
            t.text = text;
            if (shaky)
            {
                // 가장 무너진 때: 줄이 조금씩 흔들리고 비뚤어진다
                float j = Jitter(row, 3);
                t.rectTransform.anchoredPosition += new Vector2((j - 0.5f) * 14f, 0f);
                t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (j - 0.5f) * 1.6f);
            }
            p.Add(t);
        }

        static void Doodle(RectTransform sheet, Vector2 pos, float rot, Color ink)
        {
            var c = new Color(ink.r, ink.g, ink.b, 0.5f);
            var root = UiFactory.Rect("Note", sheet);
            root.anchoredPosition = pos;
            root.localRotation = Quaternion.Euler(0f, 0f, rot);
            var head = UiFactory.Img("Head", root, SpriteFactory.Circle(), c);
            head.rectTransform.sizeDelta = new Vector2(22f, 16f);
            head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            var stem = UiFactory.Img("Stem", root, null, c);
            stem.rectTransform.sizeDelta = new Vector2(2.6f, 44f);
            stem.rectTransform.anchoredPosition = new Vector2(10f, 22f);
            var flag = UiFactory.Img("Flag", root, null, c);
            flag.rectTransform.sizeDelta = new Vector2(16f, 3f);
            flag.rectTransform.anchoredPosition = new Vector2(18f, 40f);
            flag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
        }

        // ------------------------------------------------------------------ 공문서 / 진단서 / 입학 허가서 / 가정통신문
        Paper BuildOfficial(StoryDocument d)
        {
            const float W = 780f, M = 52f;
            bool hospital = !string.IsNullOrEmpty(d.issuer) && d.issuer.Contains("병원");
            float bodyW = W - 2f * M;

            string[][] cells = ParseRows(d.extra);
            float[] colW = { 190f, bodyW - 190f };
            float[] rowH = RowHeights(cells, colW, 24, 60f);
            float tableH = Sum(rowH);

            var bodyH = new float[d.lines.Length];
            float bodySum = 0f;
            for (int i = 0; i < d.lines.Length; i++)
            {
                bodyH[i] = MeasureH(StoryDocs.Fill(d.lines[i]), StoryFonts.Myeongjo, 24, bodyW - 24f, 1.5f);
                bodySum += bodyH[i] + 18f;
            }
            bool hasTo = !string.IsNullOrEmpty(d.to);
            float need = 138f + 112f + (hasTo ? 54f : 0f) + (cells.Length > 0 ? tableH + 28f : 0f) + bodySum + 200f + 30f;
            float H = Mathf.Clamp(need, 540f, MaxPaperH);

            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -10f), -1f, PaperSprite(OfficialTop, OfficialBottom, d), Color.white);
            var s = p.sheet;
            float top = H / 2f;
            float cur = Header(s, d, W, top, M, hospital) - 14f;

            var title = T(s, "Title", StoryFonts.MyeongjoBold, 40, Ink, TextAnchor.MiddleCenter, new Vector2(0f, cur - 40f), new Vector2(W - 2f * M, 64f));
            title.text = StoryDocs.Fill(d.title);
            cur -= 112f;

            if (hasTo)
            {
                var to = T(s, "To", StoryFonts.Myeongjo, 24, Ink, TextAnchor.MiddleLeft, new Vector2(0f, cur - 12f), new Vector2(bodyW, 36f));
                to.text = StoryDocs.Fill(d.to);
                cur -= 54f;
            }
            if (cells.Length > 0)
            {
                DrawTable(s, 0f, cur, colW, rowH, cells, 24);
                cur -= tableH + 28f;
            }
            for (int i = 0; i < d.lines.Length; i++)
            {
                float h;
                Para(s, StoryDocs.Fill(d.lines[i]), StoryFonts.Myeongjo, 24, Ink, -bodyW / 2f + 12f, cur, bodyW - 24f, 1.5f, out h);
                cur -= bodyH[i] + 18f;
            }

            // 아래: 날짜, 서명, 직인, 양식 번호
            if (!string.IsNullOrEmpty(d.date))
            {
                var date = T(s, "Date", StoryFonts.Myeongjo, 24, Ink, TextAnchor.MiddleCenter, new Vector2(0f, -H / 2f + 158f), new Vector2(bodyW, 36f));
                date.text = d.date;
            }
            if (!string.IsNullOrEmpty(d.signature))
            {
                float sy = -H / 2f + 98f;
                var sig = T(s, "Signature", StoryFonts.Myeongjo, 26, Ink, TextAnchor.MiddleRight, new Vector2(W / 2f - M - 100f - 190f, sy), new Vector2(380f, 44f));
                sig.text = StoryDocs.Fill(d.signature);
                Seal(p, s, new Vector2(W / 2f - M - 50f, sy), 96f, d.memo ?? "직인", -6f);
            }
            var form = T(s, "Form", StoryFonts.Myeongjo, 15, new Color(Ink.r, Ink.g, Ink.b, 0.4f), TextAnchor.MiddleLeft,
                new Vector2(-W / 2f + M + 130f, -H / 2f + 30f), new Vector2(260f, 22f));
            form.text = hospital ? "서식 제12호 (2016. 3. 개정)" : "양식 제3호 (2010. 1. 개정)";
            if (d.age > 0.5f) Fold(s, -H / 6f, W - 4f);
            return p;
        }

        // ------------------------------------------------------------------ 평가서 (표)
        Paper BuildReport(StoryDocument d)
        {
            const float W = 780f, M = 52f;
            float bodyW = W - 2f * M;
            var cells = new List<string[]>();
            if (d.extra != null && d.extra.Length > 0) cells.Add(StoryDocs.Fill(d.extra[0]).Split('|'));
            foreach (var line in d.lines) cells.Add(StoryDocs.Fill(line).Split('|'));
            float[] colW = { 200f, 110f, bodyW - 310f };
            float[] rowH = RowHeights(cells.ToArray(), colW, 26, 78f, 22);
            float tableH = Sum(rowH);
            float need = 138f + 100f + tableH + 40f + 180f + 110f + 30f;
            float H = Mathf.Clamp(need, 600f, MaxPaperH);

            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -10f), -1f, PaperSprite(OfficialTop, OfficialBottom, d), Color.white);
            var s = p.sheet;
            float top = H / 2f;
            float cur = Header(s, d, W, top, M, false) - 14f;

            var title = T(s, "Title", StoryFonts.MyeongjoBold, 36, Ink, TextAnchor.MiddleCenter, new Vector2(0f, cur - 36f), new Vector2(W - 2f * M, 60f));
            title.text = StoryDocs.Fill(d.title);
            cur -= 100f;
            DrawTable(s, 0f, cur, colW, rowH, cells.ToArray(), 26, 22);
            cur -= tableH + 40f;

            if (!string.IsNullOrEmpty(d.memo))
            {
                var lab = T(s, "MemoLabel", StoryFonts.Myeongjo, 20, new Color(Ink.r, Ink.g, Ink.b, 0.7f), TextAnchor.MiddleLeft,
                    new Vector2(-bodyW / 2f + 80f, cur - 8f), new Vector2(160f, 30f));
                lab.text = "평가자 메모";
                var memo = T(s, "Memo", StoryFonts.Pen, 52, PenRed, TextAnchor.MiddleLeft, new Vector2(-bodyW / 2f + 24f + 210f, cur - 66f), new Vector2(420f, 70f));
                memo.text = StoryDocs.Fill(d.memo);
                memo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
                p.Add(memo);
                float mw = MeasureW(memo.text, StoryFonts.Pen, 52);
                var under = UiFactory.Img("Underline", s, null, new Color(PenRed.r, PenRed.g, PenRed.b, 0.7f));
                under.rectTransform.sizeDelta = new Vector2(mw + 10f, 2.5f);
                under.rectTransform.anchoredPosition = new Vector2(-bodyW / 2f + 24f + (mw + 10f) / 2f, cur - 96f);
                under.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
                cur -= 120f;
            }
            if (!string.IsNullOrEmpty(d.signature))
            {
                float sy = -H / 2f + 84f;
                var lab = T(s, "SigLabel", StoryFonts.Myeongjo, 22, Ink, TextAnchor.MiddleRight, new Vector2(W / 2f - M - 200f - 80f, sy), new Vector2(200f, 36f));
                lab.text = StoryDocs.Fill(d.signature);
                var sig = T(s, "Sig", StoryFonts.Pen, 54, PenNavy, TextAnchor.MiddleCenter, new Vector2(W / 2f - M - 100f, sy + 4f), new Vector2(200f, 70f));
                sig.text = "김 서 윤";
                sig.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
                p.Add(sig);
                Rule(s, W / 2f - M - 100f, sy - 24f, 190f, 1.5f, new Color(Ink.r, Ink.g, Ink.b, 0.6f));
            }
            if (d.age > 0.5f) Fold(s, -H / 6f, W - 4f);
            return p;
        }

        // ------------------------------------------------------------------ 추천서
        Paper BuildRecommendation(StoryDocument d)
        {
            const float W = 900f, H = 756f;
            bool half = d.special == DocSpecial.RecHalf, full = d.special == DocSpecial.RecFull;
            const float Cut = 0.60f;
            Sprite sprite = half || full ? StoryArt.PaperTorn(true, Cut) : PaperSprite(PaperTop, PaperBottom, d);
            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -15f), 0f, sprite, half || full ? TornTint : Color.white, !(half || full));
            var s = p.sheet;
            float top = H / 2f;

            // 양식 머리글
            if (!string.IsNullOrEmpty(d.issuer))
            {
                var em = UiFactory.Img("Emblem", s, StoryArt.Emblem(false), new Color(Ink.r, Ink.g, Ink.b, 0.75f));
                em.rectTransform.sizeDelta = new Vector2(44f, 44f);
                em.rectTransform.anchoredPosition = new Vector2(-W / 2f + 70f + 22f, top - 50f);
                var iss = T(s, "Issuer", StoryFonts.Myeongjo, 22, new Color(Ink.r, Ink.g, Ink.b, 0.8f), TextAnchor.MiddleLeft,
                    new Vector2(-W / 2f + 70f + 56f + 240f, top - 50f), new Vector2(480f, 34f));
                iss.text = d.issuer;
            }
            var title = T(s, "Title", StoryFonts.MyeongjoBold, 52, Ink, TextAnchor.MiddleCenter, new Vector2(0f, top - 112f), new Vector2(W - 200f, 80f));
            title.text = d.title;
            Rule(s, 0f, top - 160f, W - 140f, 2f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));

            const int fs = 42;
            float step = 62f, y0 = top - 205f, innerW = 760f;
            int row = 0;
            for (int i = 0; i < d.lines.Length; i++)
            {
                bool prewritten = i < 2;
                foreach (var rowText in WrapRows(StoryDocs.Fill(d.lines[i]), StoryFonts.Pen, fs, innerW))
                {
                    var t = T(s, "Row" + row, StoryFonts.Pen, fs, PenNavy, TextAnchor.MiddleLeft,
                        new Vector2(0f, y0 - row * step - (full && row >= 2 ? 60f : 0f)), new Vector2(innerW, step));
                    t.text = rowText;
                    if (full && !prewritten) p.Add(t);
                    row++;
                }
            }

            if (full)
            {
                // 찢긴 아래쪽 조각: 위쪽 조각과 같은 선으로 맞물린다. 새 줄과 서명이 이 위에 쓰인다.
                var piece = UiFactory.Rect("BottomPiece", p.root);
                UiFactory.Stretch(piece);
                piece.SetSiblingIndex(p.sheet.GetSiblingIndex()); // 위쪽 조각 바로 아래 층
                p.bottomPiece = piece;
                p.bottomGroup = piece.gameObject.AddComponent<CanvasGroup>();
                p.bottomGroup.alpha = preview ? 1f : 0f;
                if (!preview) piece.anchoredPosition = new Vector2(0f, -260f);
                var pshadow = UiFactory.Img("Shadow", piece, StoryArt.PaperTorn(false, Cut), new Color(0f, 0f, 0f, 0.3f));
                UiFactory.Stretch(pshadow.rectTransform);
                pshadow.rectTransform.anchoredPosition = new Vector2(6f, -10f);
                var pimg = UiFactory.Img("Piece", piece, StoryArt.PaperTorn(false, Cut), TornTint);
                UiFactory.Stretch(pimg.rectTransform);

                // 인쇄된 칸: 작성일, 추천인 서명줄
                float sy = -H / 2f + 120f;
                var dateT = T(piece, "Date", StoryFonts.Myeongjo, 22, new Color(Ink.r, Ink.g, Ink.b, 0.85f), TextAnchor.MiddleLeft,
                    new Vector2(-W / 2f + 80f + 190f, sy + 78f), new Vector2(380f, 34f));
                dateT.text = "작성일  " + d.date;
                var lab = T(piece, "SigLabel", StoryFonts.Myeongjo, 26, Ink, TextAnchor.MiddleLeft, new Vector2(-250f, sy), new Vector2(160f, 50f));
                lab.text = "추천인";
                Rule(piece, 70f, sy - 28f, 440f, 2f, new Color(Ink.r, Ink.g, Ink.b, 0.6f));
                var name = T(piece, "SigName", StoryFonts.Pen, 62, PenNavy, TextAnchor.MiddleCenter, new Vector2(70f, sy + 4f), new Vector2(440f, 90f));
                name.text = StoryDocs.Fill(d.signature);
                p.nameText = name;
                p.nameGlow = null;
                if (!preview) name.enabled = false;

                // 새로 써지는 줄은 아래 조각 위로 올라가야 하므로 조각 안으로 옮긴다
                for (int i = 0; i < p.items.Count; i++) p.items[i].t.transform.SetParent(piece, false);
            }
            return p;
        }

        // ------------------------------------------------------------------ 티켓
        Paper BuildTicket(StoryDocument d)
        {
            const float W = 770f, H = 240f;
            var p = MakePaper(new Vector2(W, H), new Vector2(-285f, 50f), -7f, PaperSprite(TicketTop, TicketBottom, d), Color.white);
            var s = p.sheet;
            float split = -W / 2f + W * 0.72f;
            for (float y = -H / 2f + 12f; y < H / 2f - 6f; y += 18f) Rule(s, split, y, 3f, 9f, new Color(Ink.r, Ink.g, Ink.b, 0.45f));
            // 떼는 선의 위아래 홈
            var notch = StoryArt.Hex("2A1E14");
            foreach (float ny in new[] { H / 2f, -H / 2f })
            {
                var n = UiFactory.Img("Notch", s, SpriteFactory.Circle(), notch);
                n.rectTransform.sizeDelta = new Vector2(30f, 30f);
                n.rectTransform.anchoredPosition = new Vector2(split, ny);
            }
            var head = T(s, "Head", StoryFonts.Myeongjo, 25, new Color(Ink.r, Ink.g, Ink.b, 0.85f), TextAnchor.MiddleLeft, new Vector2(-W / 2f + 40f + 215f, H / 2f - 40f), new Vector2(430f, 36f));
            head.text = d.title;
            var big = T(s, "Big", StoryFonts.MyeongjoBold, 54, Ink, TextAnchor.MiddleLeft, new Vector2(-W / 2f + 40f + 240f, 6f), new Vector2(480f, 90f));
            big.text = StoryDocs.Fill(d.lines[0]);
            var seat = T(s, "Seat", StoryFonts.Myeongjo, 25, new Color(Ink.r, Ink.g, Ink.b, 0.9f), TextAnchor.MiddleLeft, new Vector2(-W / 2f + 40f + 215f, -H / 2f + 42f), new Vector2(430f, 36f));
            seat.text = d.lines.Length > 1 ? StoryDocs.Fill(d.lines[1]) : "";
            var stub = T(s, "Stub", StoryFonts.Myeongjo, 25, Ink, TextAnchor.MiddleCenter, new Vector2(split + (W / 2f - split) / 2f, 20f), new Vector2(W / 2f - split - 20f, 40f));
            stub.text = StoryDocs.Fill(d.signature);
            // 바코드 느낌의 줄
            float bx = split + 24f;
            for (int i = 0; i < 12; i++)
            {
                float w = (i % 3 == 0) ? 4f : 2f;
                Rule(s, bx, -H / 2f + 46f, w, 38f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
                bx += w + 8f;
            }
            return p;
        }

        // ------------------------------------------------------------------ 편지 묶음 (프롤로그)
        Paper BuildBundle(StoryDocument d)
        {
            var p = MakeShell(new Vector2(640f, 440f), new Vector2(30f, -20f), -3f);
            var s = p.sheet;
            const float EW = 560f, EH = 360f;
            string[] years = d.extra ?? new string[0];
            const int count = 8;
            for (int i = count - 1; i >= 0; i--)
            {
                bool top = i == 0;
                bool unopened = i < 2;
                var env = UiFactory.Rect("Envelope" + i, s);
                env.sizeDelta = new Vector2(EW, EH);
                float jx = top ? 0f : (Jitter(i, 1) - 0.5f) * 80f, jy = top ? 0f : (Jitter(i, 2) - 0.5f) * 56f;
                env.anchoredPosition = new Vector2(jx, jy + (top ? 0f : 14f));
                env.localRotation = Quaternion.Euler(0f, 0f, top ? 3f : (Jitter(i, 3) - 0.5f) * 18f);

                var sh = UiFactory.Img("Shadow", env, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.5f), Image.Type.Sliced);
                sh.rectTransform.anchorMin = Vector2.zero; sh.rectTransform.anchorMax = Vector2.one;
                sh.rectTransform.offsetMin = new Vector2(-24f, -46f); sh.rectTransform.offsetMax = new Vector2(40f, 14f);

                float tone = 0.9f + (Jitter(i, 4) - 0.5f) * 0.14f;
                var topC = new Color(0.86f, 0.78f, 0.62f) * tone;
                var botC = new Color(0.79f, 0.70f, 0.53f) * tone;
                topC.a = botC.a = 1f;
                Sprite body = unopened ? StoryArt.Paper2(topC, botC, d.age, 40 + i) : StoryArt.PaperTorn(false, 0.9f);
                var bodyImg = UiFactory.Img("Body", env, body, unopened ? Color.white : new Color(0.86f * tone, 0.77f * tone, 0.60f * tone, 1f));
                UiFactory.Stretch(bodyImg.rectTransform);

                // 덮개: 뜯지 않은 봉투는 아래로 향한 삼각형, 열린 봉투는 안쪽 그림자 띠
                if (unopened)
                {
                    var flap = UiFactory.Img("Flap", env, StoryArt.Triangle(), new Color(0.50f, 0.40f, 0.26f, 0.22f));
                    flap.rectTransform.anchorMin = flap.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                    flap.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    flap.rectTransform.sizeDelta = new Vector2(190f, EW);
                    flap.rectTransform.anchoredPosition = new Vector2(0f, -95f);
                    flap.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    foreach (float sgn in new[] { -1f, 1f })
                    {
                        var edge = UiFactory.Img("FlapEdge", env, null, new Color(0.30f, 0.22f, 0.12f, 0.35f));
                        float len = Mathf.Sqrt(EW * EW / 4f + 190f * 190f);
                        edge.rectTransform.anchorMin = edge.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                        edge.rectTransform.sizeDelta = new Vector2(len, 2f);
                        edge.rectTransform.anchoredPosition = new Vector2(sgn * EW / 4f, -95f);
                        edge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -sgn * Mathf.Atan2(190f, EW / 2f) * Mathf.Rad2Deg);
                    }
                }
                else
                {
                    var inner = UiFactory.Img("Inside", env, null, new Color(0.28f, 0.20f, 0.10f, 0.35f));
                    inner.rectTransform.anchorMin = new Vector2(0f, 1f); inner.rectTransform.anchorMax = new Vector2(1f, 1f);
                    inner.rectTransform.pivot = new Vector2(0.5f, 1f);
                    inner.rectTransform.sizeDelta = new Vector2(-24f, 26f);
                    inner.rectTransform.anchoredPosition = new Vector2(0f, -EH * 0.1f + 6f);
                }

                // 우표와 소인
                bool detailed = top;
                string stamp = top ? d.date : (i - 1 < years.Length ? years[i - 1] : "");
                if (detailed || !string.IsNullOrEmpty(stamp))
                {
                    float sc = detailed ? 1f : 0.7f;
                    var tag = UiFactory.Img("Stamp", env, SpriteFactory.RoundedRect(4), StoryArt.Hex("F2E8D2", 0.95f), Image.Type.Sliced);
                    tag.rectTransform.sizeDelta = new Vector2(78f * sc, 94f * sc);
                    tag.rectTransform.anchoredPosition = new Vector2(EW / 2f - 70f * sc, EH / 2f - 74f * sc);
                    var art = UiFactory.Img("Art", tag.transform, null, StoryArt.Hex("3E5E8A", 0.9f));
                    art.rectTransform.sizeDelta = new Vector2(62f * sc, 78f * sc);
                    for (int k = 0; k < 5; k++)
                    {
                        var key = UiFactory.Img("Key", art.transform, null, new Color(1f, 1f, 1f, 0.85f));
                        key.rectTransform.sizeDelta = new Vector2(6f * sc, 26f * sc);
                        key.rectTransform.anchoredPosition = new Vector2((k - 2) * 10f * sc, -18f * sc);
                    }
                    var ring = UiFactory.Img("PostMark", env, SpriteFactory.Ring(0.06f), new Color(Ink.r, Ink.g, Ink.b, 0.5f));
                    ring.rectTransform.sizeDelta = new Vector2(112f * sc, 112f * sc);
                    ring.rectTransform.anchoredPosition = new Vector2(EW / 2f - 128f * sc, EH / 2f - 92f * sc);
                    var ptxt = T(ring.transform, "Date", StoryFonts.Myeongjo, detailed ? 16 : 15, new Color(Ink.r, Ink.g, Ink.b, 0.55f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(100f * sc, 60f * sc), true, 1f);
                    ptxt.text = stamp.Replace(".", ".\n");
                    for (int w = 0; w < 3; w++)
                    {
                        var wave = UiFactory.Img("Wave", env, null, new Color(Ink.r, Ink.g, Ink.b, 0.4f));
                        wave.rectTransform.sizeDelta = new Vector2(110f * sc, 2f);
                        wave.rectTransform.anchoredPosition = new Vector2(EW / 2f - 230f * sc, EH / 2f - (66f + w * 14f) * sc);
                        wave.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2f * (w - 1));
                    }
                }
                if (top)
                {
                    var to = T(env, "To", StoryFonts.Pen, 52, PenNavy, TextAnchor.MiddleLeft, new Vector2(-115f, -72f), new Vector2(250f, 80f));
                    to.text = StoryDocs.Fill(d.to);
                    to.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2f);
                    Rule(env, -115f, -114f, 250f, 1.5f, new Color(Ink.r, Ink.g, Ink.b, 0.35f));
                    var from = T(env, "From", StoryFonts.Myeongjo, 15, new Color(Ink.r, Ink.g, Ink.b, 0.45f), TextAnchor.MiddleLeft,
                        new Vector2(-EW / 2f + 40f + 60f, -EH / 2f + 34f), new Vector2(120f, 24f));
                    from.text = "보내는 사람";
                }
            }

            // 삼베 끈: 가로 하나, 세로 하나, 교차점에 매듭
            Rope(s, new Vector2(0f, -8f), new Vector2(EW + 60f, 9f), -1f);
            Rope(s, new Vector2(40f, 0f), new Vector2(9f, EH + 60f), 1.5f);
            var knot = UiFactory.Img("Knot", s, SpriteFactory.Circle(), RopeColor * 0.9f);
            knot.rectTransform.sizeDelta = new Vector2(30f, 30f);
            knot.rectTransform.anchoredPosition = new Vector2(40f, -8f);
            var knot2 = UiFactory.Img("Knot2", s, SpriteFactory.Circle(), RopeColor * 0.7f);
            knot2.rectTransform.sizeDelta = new Vector2(18f, 18f);
            knot2.rectTransform.anchoredPosition = new Vector2(44f, -12f);
            foreach (float a in new[] { -28f, 22f })
            {
                var tail = UiFactory.Img("Tail", s, null, RopeColor * 0.85f);
                tail.rectTransform.sizeDelta = new Vector2(50f, 7f);
                tail.rectTransform.anchoredPosition = new Vector2(66f, -22f - a * 0.4f);
                tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a - 20f);
            }
            return p;
        }

        static void Rope(RectTransform parent, Vector2 pos, Vector2 size, float rot)
        {
            var sh = UiFactory.Img("RopeShadow", parent, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.45f), Image.Type.Sliced);
            sh.rectTransform.sizeDelta = size + new Vector2(30f, 30f);
            sh.rectTransform.anchoredPosition = pos + new Vector2(6f, -10f);
            sh.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
            var rope = UiFactory.Img("Rope", parent, null, RopeColor);
            rope.rectTransform.sizeDelta = size;
            rope.rectTransform.anchoredPosition = pos;
            rope.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
            var hi = UiFactory.Img("RopeHi", rope.transform, null, new Color(1f, 1f, 1f, 0.22f));
            bool horizontal = size.x > size.y;
            hi.rectTransform.anchorMin = horizontal ? new Vector2(0f, 0.55f) : new Vector2(0.55f, 0f);
            hi.rectTransform.anchorMax = horizontal ? new Vector2(1f, 0.9f) : new Vector2(0.9f, 1f);
            hi.rectTransform.offsetMin = hi.rectTransform.offsetMax = Vector2.zero;
        }

        // ------------------------------------------------------------------ 악보집 (엔딩)
        RectTransform BuildBook()
        {
            var book = UiFactory.Rect("Book", paperLayer);
            book.sizeDelta = new Vector2(845f, 800f);
            book.anchoredPosition = new Vector2(-420f, -20f);
            var shadow = UiFactory.Img("Shadow", book, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.62f), Image.Type.Sliced);
            shadow.rectTransform.anchorMin = Vector2.zero; shadow.rectTransform.anchorMax = Vector2.one;
            shadow.rectTransform.offsetMin = new Vector2(-26f, -54f); shadow.rectTransform.offsetMax = new Vector2(46f, 18f);
            var cover = UiFactory.Img("Cover", book, StoryArt.Cloth(), StoryArt.Hex("231E1A"));
            UiFactory.Stretch(cover.rectTransform);
            var sheen = UiFactory.Img("Sheen", book, StoryArt.VGradient(new Color(1f, 1f, 1f, 0.07f), new Color(0f, 0f, 0f, 0.18f)), Color.white);
            UiFactory.Stretch(sheen.rectTransform);
            var spine = UiFactory.Img("Spine", book, null, new Color(0f, 0f, 0f, 0.5f));
            spine.rectTransform.anchorMin = new Vector2(0f, 0f); spine.rectTransform.anchorMax = new Vector2(0f, 1f);
            spine.rectTransform.pivot = new Vector2(0f, 0.5f);
            spine.rectTransform.sizeDelta = new Vector2(26f, 0f);
            spine.rectTransform.anchoredPosition = Vector2.zero;
            var spineHi = UiFactory.Img("SpineHi", book, null, new Color(1f, 1f, 1f, 0.10f));
            spineHi.rectTransform.anchorMin = new Vector2(0f, 0f); spineHi.rectTransform.anchorMax = new Vector2(0f, 1f);
            spineHi.rectTransform.pivot = new Vector2(0f, 0.5f);
            spineHi.rectTransform.sizeDelta = new Vector2(2f, 0f);
            spineHi.rectTransform.anchoredPosition = new Vector2(26f, 0f);
            var pages = UiFactory.Img("Pages", book, null, StoryArt.Hex("D8CDB4", 0.9f));
            pages.rectTransform.anchorMin = new Vector2(1f, 0f); pages.rectTransform.anchorMax = new Vector2(1f, 1f);
            pages.rectTransform.pivot = new Vector2(1f, 0.5f);
            pages.rectTransform.sizeDelta = new Vector2(12f, -40f);
            pages.rectTransform.anchoredPosition = new Vector2(-2f, 0f);
            // 아래로 늘어진 리본 책갈피
            var ribbon = UiFactory.Img("Ribbon", book, null, StoryArt.Hex("7A1F24"));
            ribbon.rectTransform.anchorMin = ribbon.rectTransform.anchorMax = new Vector2(0.62f, 0f);
            ribbon.rectTransform.pivot = new Vector2(0.5f, 1f);
            ribbon.rectTransform.sizeDelta = new Vector2(18f, 70f);
            ribbon.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            var vcut = UiFactory.Img("Notch", ribbon.transform, StoryArt.Triangle(), StoryArt.Hex("231E1A"));
            vcut.rectTransform.anchorMin = vcut.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            vcut.rectTransform.sizeDelta = new Vector2(16f, 18f);
            vcut.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            vcut.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // 금박 제목과 틀
            var gold = StoryArt.Hex("C9A86A");
            var frame = UiFactory.Img("Frame", book, SpriteFactory.RoundedOutline(8, 2), new Color(gold.r, gold.g, gold.b, 0.5f), Image.Type.Sliced);
            frame.rectTransform.anchorMin = Vector2.zero; frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = new Vector2(50f, 28f); frame.rectTransform.offsetMax = new Vector2(-30f, -28f);
            var label = T(book, "BookTitle", StoryFonts.MyeongjoBold, 52, new Color(gold.r, gold.g, gold.b, 0.85f), TextAnchor.MiddleCenter, new Vector2(10f, 300f), new Vector2(700f, 90f));
            label.text = "D a C a p o";
            var label2 = T(book, "BookSub", StoryFonts.Myeongjo, 24, new Color(gold.r, gold.g, gold.b, 0.6f), TextAnchor.MiddleCenter, new Vector2(10f, 240f), new Vector2(700f, 50f));
            label2.text = "다시 처음부터, 한 번 더";
            Rule(book, 10f, 205f, 360f, 1.5f, new Color(gold.r, gold.g, gold.b, 0.55f));
            return book;
        }
    }
}
