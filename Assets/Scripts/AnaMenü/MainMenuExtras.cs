using UnityEngine;

/// <summary>
/// Ana Menü'deki "AYARLAR" butonu için OYNA ve ÇIKIŞ butonlarıyla birebir aynı piksel-art dilinde
/// (metalik çerçeve, 4 amber köşe perçini, iki yanda dikey parlak amber şerit ve gömülü piksel AYARLAR yazısı)
/// tek parça sprite üretir. Hem Edit Mode'da hem Play Mode'da hem de build'de sorunsuz çalışır.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class MainMenuExtras : MonoBehaviour
{
    private static Sprite cachedAyarlarButton;

    private void OnEnable()
    {
        Apply();
    }

    private void Awake()
    {
        Apply();
    }

    private void Apply()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;
        sr.sprite = GetAyarlarButtonSprite();
        if (sr.sortingOrder < 1) sr.sortingOrder = 1;
    }

    /// <summary>
    /// 134x40 piksel (40 PPU = 3.35 x 1.0 dünya birimi): OYNA ve ÇIKIŞ butonlarıyla aynı ölçü ve piksel-art stili.
    /// </summary>
    public static Sprite GetAyarlarButtonSprite()
    {
        if (cachedAyarlarButton != null) return cachedAyarlarButton;

        const int w = 134, h = 40;
        Color32[] px = new Color32[w * h];

        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 outline = new Color32(9, 13, 18, 255);
        Color32 frameHi = new Color32(84, 98, 114, 255);
        Color32 frameMid = new Color32(52, 62, 74, 255);
        Color32 frameDark = new Color32(30, 38, 48, 255);
        Color32 bodyTop = new Color32(20, 28, 38, 255);
        Color32 bodyBot = new Color32(15, 22, 30, 255);
        Color32 innerShadow = new Color32(11, 16, 22, 255);

        Color32 amberGlow = new Color32(255, 184, 51, 255);
        Color32 amberBright = new Color32(255, 232, 132, 255);
        Color32 amberDark = new Color32(176, 108, 22, 255);

        Color32 textWhite = new Color32(238, 246, 252, 255);
        Color32 textShade = new Color32(170, 188, 204, 255);
        Color32 textDrop = new Color32(8, 12, 18, 255);

        void SetTop(int x, int ty, Color32 c)
        {
            if (x < 0 || x >= w || ty < 0 || ty >= h) return;
            px[(h - 1 - ty) * w + x] = c;
        }

        // 1) Dış yuvarlatılmış dikdörtgen gövde (OYNA / ÇIKIŞ ile aynı form)
        for (int ty = 0; ty < h; ty++)
        {
            for (int x = 0; x < w; x++)
            {
                bool cutCorner = (x <= 1 || x >= w - 2) && (ty <= 1 || ty >= h - 2);
                if (cutCorner) { SetTop(x, ty, clear); continue; }

                bool outerEdge = x == 0 || x == w - 1 || ty == 0 || ty == h - 1 ||
                                 ((x == 2 || x == w - 3) && (ty <= 1 || ty >= h - 2)) ||
                                 ((ty == 2 || ty == h - 3) && (x <= 1 || x >= w - 2));
                if (outerEdge) { SetTop(x, ty, outline); continue; }

                // Metalik çerçeve (3 px kalınlık)
                if (x <= 3 || x >= w - 4 || ty <= 3 || ty >= h - 4)
                {
                    if (ty == 1 || ty == 2) SetTop(x, ty, frameHi);
                    else if (ty == h - 2 || ty == h - 3) SetTop(x, ty, frameDark);
                    else SetTop(x, ty, frameMid);
                    continue;
                }

                // İç panel oluğu
                if (x == 4 || x == w - 5 || ty == 4 || ty == h - 5)
                {
                    SetTop(x, ty, outline);
                    continue;
                }

                // Koyu iç yüzey
                if (ty == 5) SetTop(x, ty, innerShadow);
                else SetTop(x, ty, ty < h / 2 ? bodyTop : bodyBot);
            }
        }

        // 2) 4 köşede küçük parlak amber noktalar (OYNA'daki mavi / ÇIKIŞ'taki turuncu köşe perçinleri gibi)
        int[] rx = { 6, w - 8 };
        int[] ry = { 6, h - 8 };
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                SetTop(rx[i], ry[j], amberGlow);
                SetTop(rx[i] + 1, ry[j], amberGlow);
                SetTop(rx[i], ry[j] + 1, amberDark);
                SetTop(rx[i] + 1, ry[j] + 1, amberDark);
            }

        // 3) Sol ve sağda dikey ışıklı amber barlar (OYNA / ÇIKIŞ ile birebir simetrik)
        int[] barX = { 9, w - 13 };
        for (int b = 0; b < 2; b++)
        {
            int bx = barX[b];
            for (int ty = 10; ty <= 29; ty++)
                for (int dx = 0; dx < 4; dx++)
                {
                    bool edge = dx == 0 || dx == 3 || ty == 10 || ty == 29;
                    if (edge) SetTop(bx + dx, ty, outline);
                    else if (ty <= 14) SetTop(bx + dx, ty, amberBright);
                    else if (ty >= 26) SetTop(bx + dx, ty, amberDark);
                    else SetTop(bx + dx, ty, amberGlow);
                }
        }

        // 4) Ortada keskin piksel-art "AYARLAR" yazısı (5x7 glifler, 2x ölçek, gölgeli)
        string[][] glyphs =
        {
            // A
            new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            // Y
            new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." },
            // A
            new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            // R
            new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
            // L
            new[] { "#...", "#...", "#...", "#...", "#...", "#...", "####" },
            // A
            new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" },
            // R
            new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
        };

        const int scale = 2;
        const int gap = 2;
        int totalW = 0;
        for (int i = 0; i < glyphs.Length; i++)
            totalW += glyphs[i][0].Length * scale + (i > 0 ? gap : 0);

        int startX = (w - totalW) / 2;
        int startY = (h - 7 * scale) / 2;

        // Önce koyu düşme gölgesi
        int curX = startX;
        for (int g = 0; g < glyphs.Length; g++)
        {
            string[] rows = glyphs[g];
            int gw = rows[0].Length;
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < gw; c++)
                {
                    if (rows[r][c] != '#') continue;
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                            SetTop(curX + c * scale + sx + 2, startY + r * scale + sy + 2, textDrop);
                }
            curX += gw * scale + gap;
        }

        // Sonra beyaz harf gövdesi (alt satır hafif metalik gölge)
        curX = startX;
        for (int g = 0; g < glyphs.Length; g++)
        {
            string[] rows = glyphs[g];
            int gw = rows[0].Length;
            for (int r = 0; r < rows.Length; r++)
                for (int c = 0; c < gw; c++)
                {
                    if (rows[r][c] != '#') continue;
                    Color32 col = r >= 5 ? textShade : textWhite;
                    for (int sy = 0; sy < scale; sy++)
                        for (int sx = 0; sx < scale; sx++)
                            SetTop(curX + c * scale + sx, startY + r * scale + sy, col);
                }
            curX += gw * scale + gap;
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "Buton_Ayarlar_Sprite";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply(false);

        cachedAyarlarButton = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 40f, 0, SpriteMeshType.FullRect);
        cachedAyarlarButton.name = tex.name;
        return cachedAyarlarButton;
    }
}
