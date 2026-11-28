using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ana Menü arka planındaki gereksiz nesneleri (sol taraftaki varil/kutu ve küçük drone +
/// üst ekrandaki "[ SON OPERATOR BAGLANDI ]" yazısı) piksel-birebir temizler;
/// orijinal "PROTOCOL: HUMAN" harflerini keskin piksel-art olarak ekranın ortasına sabitler
/// ve sadece "HUMAN" kelimesine yumuşak fade geçişli renk animasyonu uygular.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class MainMenuBackdrop : MonoBehaviour
{
    private const string PreviewRootName = "_MenuBackdropRuntime";

    [Header("Başlık Görünümü")]
    [SerializeField] private float titleScale = 1.12f;
    [Tooltip("HUMAN yazısının renkler arasında yumuşak fade geçiş hızı.")]
    [SerializeField, Min(0.05f)] private float humanColorFadeSpeed = 0.35f;

    private static readonly Color[] HumanFadeColors =
    {
        new Color(0.20f, 0.95f, 1.00f, 1f), // Camgöbeği
        new Color(0.32f, 1.00f, 0.62f, 1f), // Neon Yeşil
        new Color(1.00f, 0.78f, 0.30f, 1f), // Kehribar / Altın
        new Color(1.00f, 0.36f, 0.42f, 1f), // Kızıl / Mercan
        new Color(0.72f, 0.48f, 1.00f, 1f), // Mor / Siber Eflatun
    };

    private struct LetterAnim
    {
        public SpriteRenderer sr;
        public bool isHumanWord;
    }

    private GameObject previewRoot;
    private Texture2D cleanedTex;
    private readonly List<Texture2D> letterTextures = new List<Texture2D>();
    private readonly List<LetterAnim> letters = new List<LetterAnim>();
    private bool built;

    private void OnEnable()
    {
        Build();
    }

    private void OnDisable()
    {
        Cleanup();
    }

    private void OnDestroy()
    {
        Cleanup();
    }

    private void Cleanup()
    {
        letters.Clear();

        if (previewRoot != null)
        {
            if (Application.isPlaying) Destroy(previewRoot);
            else DestroyImmediate(previewRoot);
            previewRoot = null;
        }

        if (cleanedTex != null)
        {
            if (Application.isPlaying) Destroy(cleanedTex);
            else DestroyImmediate(cleanedTex);
            cleanedTex = null;
        }

        for (int i = 0; i < letterTextures.Count; i++)
        {
            if (letterTextures[i] == null) continue;
            if (Application.isPlaying) Destroy(letterTextures[i]);
            else DestroyImmediate(letterTextures[i]);
        }
        letterTextures.Clear();
        built = false;
    }

    private void Build()
    {
        Cleanup();

        SpriteRenderer srcSr = GetComponent<SpriteRenderer>();
        if (srcSr == null || srcSr.sprite == null || srcSr.sprite.texture == null) return;

        Sprite srcSprite = srcSr.sprite;
        Texture2D readable = CopyReadable(srcSprite.texture);
        if (readable == null) return;

        int w = readable.width;
        int h = readable.height;
        Color32[] px = readable.GetPixels32();

        // 1) Monitör içi koyu arka plan rengini al (alt ekran boşluğundan: u=0.50, v=0.642)
        Color32 monitorBg = GetPx(px, w, h, Mathf.RoundToInt(0.50f * w), Mathf.RoundToInt(0.642f * h));

        // 2) Orijinal "PROTOCOL: HUMAN" harflerini monitörü temizlemeden önce piksel-birebir ayır
        int monX0 = Mathf.RoundToInt(0.185f * w);
        int monX1 = Mathf.RoundToInt(0.815f * w);
        int titleY0 = Mathf.RoundToInt(0.742f * h);
        int titleY1 = Mathf.RoundToInt(0.862f * h);
        int monY0 = Mathf.RoundToInt(0.640f * h);
        int monY1 = Mathf.RoundToInt(0.868f * h);

        previewRoot = new GameObject(PreviewRootName);
        previewRoot.hideFlags = HideFlags.DontSave;
        previewRoot.transform.SetParent(transform, false);

        Bounds bounds = srcSr.bounds;
        float ppu = srcSprite.pixelsPerUnit;

        ExtractTitleLetters(px, w, h, monX0, monX1, titleY0, titleY1, monY0, monY1, monitorBg, bounds, ppu);

        // 3) Üst monitörün içini tamamen temizle ("PROTOCOL: HUMAN" eski hali + "[ SON OPERATOR BAGLANDI ]" gider;
        //    4 mavi köşe işareti ve çerçeve bozulmaz)
        for (int y = monY0; y <= monY1; y++)
            for (int x = monX0; x <= monX1; x++)
                SetPx(px, w, h, x, y, monitorBg);

        // 4) Sol taraftaki küçük boyalı drone'u temizle (sağdaki simetrik temiz sütun/duvardan aynala)
        int droneX0 = Mathf.RoundToInt(0.108f * w);
        int droneX1 = Mathf.RoundToInt(0.194f * w);
        int droneY0 = Mathf.RoundToInt(0.415f * h);
        int droneY1 = Mathf.RoundToInt(0.572f * h);
        for (int y = droneY0; y <= droneY1; y++)
            for (int x = droneX0; x <= droneX1; x++)
            {
                int mirrorX = Mathf.Clamp(w - 1 - x, 0, w - 1);
                SetPx(px, w, h, x, y, GetPx(px, w, h, mirrorX, y));
            }

        // 5) Sol zemindeki boyalı kırmızı varili ("bomba") ve küçük kutuyu temizle
        int propX0 = Mathf.RoundToInt(0.246f * w);
        int propX1 = Mathf.RoundToInt(0.376f * w);
        int propY0 = Mathf.RoundToInt(0.235f * h);
        int propY1 = Mathf.RoundToInt(0.372f * h);
        int cleanWallX = Mathf.RoundToInt(0.240f * w);
        for (int y = propY0; y <= propY1; y++)
        {
            Color32 wallCol = GetPx(px, w, h, cleanWallX, y);
            for (int x = propX0; x <= propX1; x++)
                SetPx(px, w, h, x, y, wallCol);
        }

        cleanedTex = readable;
        cleanedTex.name = "MainMenu_CleanedBackdrop";
        cleanedTex.filterMode = FilterMode.Point;
        cleanedTex.wrapMode = TextureWrapMode.Clamp;
        cleanedTex.SetPixels32(px);
        cleanedTex.Apply(false);

        Sprite cleanSprite = Sprite.Create(
            cleanedTex,
            new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f),
            ppu,
            0,
            SpriteMeshType.FullRect);
        cleanSprite.name = "MainMenu_CleanedBackdrop_Sprite";

        GameObject bgGo = new GameObject("CleanedBackdrop");
        bgGo.hideFlags = HideFlags.DontSave;
        bgGo.transform.SetParent(previewRoot.transform, false);
        SpriteRenderer bgSr = bgGo.AddComponent<SpriteRenderer>();
        bgSr.sprite = cleanSprite;
        bgSr.sortingOrder = 0;

        built = true;
    }

    private void ExtractTitleLetters(
        Color32[] px, int w, int h,
        int x0, int x1, int ty0, int ty1,
        int monY0, int monY1, Color32 bg,
        Bounds bounds, float ppu)
    {
        bool IsFg(Color32 c)
        {
            int diff = Mathf.Abs(c.r - bg.r) + Mathf.Abs(c.g - bg.g) + Mathf.Abs(c.b - bg.b);
            return diff > 50;
        }

        List<Vector2Int> spans = new List<Vector2Int>();
        int curStart = -1;
        for (int x = x0; x <= x1; x++)
        {
            bool any = false;
            for (int y = ty0; y <= ty1; y++)
            {
                if (IsFg(GetPx(px, w, h, x, y))) { any = true; break; }
            }
            if (any && curStart < 0) curStart = x;
            else if (!any && curStart >= 0)
            {
                spans.Add(new Vector2Int(curStart, x - 1));
                curStart = -1;
            }
        }
        if (curStart >= 0) spans.Add(new Vector2Int(curStart, x1));
        if (spans.Count == 0) return;

        int allMinX = spans[0].x;
        int allMaxX = spans[spans.Count - 1].y;
        int allMinY = ty1, allMaxY = ty0;
        for (int x = allMinX; x <= allMaxX; x++)
            for (int y = ty0; y <= ty1; y++)
                if (IsFg(GetPx(px, w, h, x, y)))
                {
                    if (y < allMinY) allMinY = y;
                    if (y > allMaxY) allMaxY = y;
                }

        float titleCenterU = (allMinX + allMaxX + 1) * 0.5f / w;
        float titleCenterV = (allMinY + allMaxY + 1) * 0.5f / h;
        float targetCenterU = (x0 + x1 + 1) * 0.5f / w;
        float targetCenterV = (monY0 + monY1 + 1) * 0.5f / h;

        Vector3 targetWorldCenter = new Vector3(
            bounds.min.x + targetCenterU * bounds.size.x,
            bounds.min.y + targetCenterV * bounds.size.y,
            0f);

        for (int i = 0; i < spans.Count; i++)
        {
            int sx0 = spans[i].x;
            int sx1 = spans[i].y;
            int sy0 = ty1, sy1 = ty0;
            int cyanVotes = 0, totalFg = 0;

            for (int x = sx0; x <= sx1; x++)
                for (int y = ty0; y <= ty1; y++)
                {
                    Color32 c = GetPx(px, w, h, x, y);
                    if (!IsFg(c)) continue;
                    if (y < sy0) sy0 = y;
                    if (y > sy1) sy1 = y;
                    totalFg++;
                    if (c.b > c.r + 40 && c.g > c.r + 30) cyanVotes++;
                }

            if (sy1 < sy0 || totalFg == 0) continue;

            bool isHuman = cyanVotes > totalFg / 2;

            int gw = sx1 - sx0 + 1;
            int gh = sy1 - sy0 + 1;
            Color32[] gpx = new Color32[gw * gh];
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    Color32 c = GetPx(px, w, h, sx0 + x, sy0 + y);
                    if (!IsFg(c))
                    {
                        gpx[y * gw + x] = new Color32(0, 0, 0, 0);
                    }
                    else if (isHuman)
                    {
                        // HUMAN harflerini beyaz parlaklık maskesine çevir ki her renge canlı fade geçişi yapabilsin
                        byte lum = (byte)Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        gpx[y * gw + x] = new Color32(lum, lum, lum, 255);
                    }
                    else
                    {
                        gpx[y * gw + x] = c;
                    }
                }

            Texture2D gTex = new Texture2D(gw, gh, TextureFormat.RGBA32, false);
            gTex.name = "TitleGlyph_" + i;
            gTex.filterMode = FilterMode.Point;
            gTex.wrapMode = TextureWrapMode.Clamp;
            gTex.SetPixels32(gpx);
            gTex.Apply(false);
            letterTextures.Add(gTex);

            Sprite gSprite = Sprite.Create(gTex, new Rect(0, 0, gw, gh), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);

            float lu = (sx0 + sx1 + 1) * 0.5f / w;
            float lv = (sy0 + sy1 + 1) * 0.5f / h;
            Vector3 relWorld = new Vector3(
                (lu - titleCenterU) * bounds.size.x * titleScale,
                (lv - titleCenterV) * bounds.size.y * titleScale,
                0f);
            Vector3 worldPos = targetWorldCenter + relWorld;

            GameObject lGo = new GameObject("TitleLetter_" + i);
            lGo.hideFlags = HideFlags.DontSave;
            lGo.transform.SetParent(previewRoot.transform, false);
            lGo.transform.position = worldPos;
            lGo.transform.localScale = new Vector3(titleScale, titleScale, 1f);

            SpriteRenderer lSr = lGo.AddComponent<SpriteRenderer>();
            lSr.sprite = gSprite;
            lSr.sortingOrder = 2;
            lSr.color = isHuman ? HumanFadeColors[0] : Color.white;

            letters.Add(new LetterAnim
            {
                sr = lSr,
                isHumanWord = isHuman
            });
        }
    }

    private void Update()
    {
        if (!built || !Application.isPlaying) return;

        // Yazı tamamen sabit durur; sadece HUMAN kelimesi renkler arasında yumuşak fade geçişi yapar.
        int n = HumanFadeColors.Length;
        float pos = Mathf.Repeat(Time.unscaledTime * humanColorFadeSpeed, n);
        int idxA = Mathf.FloorToInt(pos) % n;
        int idxB = (idxA + 1) % n;
        float frac = pos - Mathf.Floor(pos);
        float smooth = frac * frac * (3f - 2f * frac);
        Color humanCol = Color.Lerp(HumanFadeColors[idxA], HumanFadeColors[idxB], smooth);

        for (int i = 0; i < letters.Count; i++)
        {
            LetterAnim la = letters[i];
            if (la.sr == null || !la.isHumanWord) continue;
            la.sr.color = humanCol;
        }
    }

    private static Texture2D CopyReadable(Texture2D source)
    {
        if (source == null) return null;
        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D tex = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        tex.Apply(false);

        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        return tex;
    }

    private static Color32 GetPx(Color32[] px, int w, int h, int x, int y)
    {
        x = Mathf.Clamp(x, 0, w - 1);
        y = Mathf.Clamp(y, 0, h - 1);
        return px[y * w + x];
    }

    private static void SetPx(Color32[] px, int w, int h, int x, int y, Color32 c)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return;
        px[y * w + x] = c;
    }
}
