using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Fan karolarının pervanesini döndürür (piksel sanat). Karonun pervane dairesini dokudan okuyup
/// her açı için en yakın piksel örneklemesiyle ayrı kareler üretir; böylece dönerken de pikseller
/// ızgarada kalır, bulanıklaşmaz. Kareler karonun üstüne bindirilir.
/// </summary>
public class FanSpin : MonoBehaviour
{
    [Tooltip("Saniyedeki tur sayısı.")]
    [Range(0f, 4f)] public float turnsPerSecond = 0.45f;
    [Tooltip("Tam tur kaç kareden oluşsun (çok olursa daha akıcı).")]
    [Range(8, 48)] public int frameCount = 24;

    // Karo numarası → pervane dairesinin merkezi (karonun sol üstünden piksel, kenar koordinatı) ve yarıçapı
    private static readonly Dictionary<int, Vector3> FanCircles = new Dictionary<int, Vector3>
    {
        { 22, new Vector3(16f, 16f, 10f) },
        { 23, new Vector3(16f, 16f, 10f) },
        { 55, new Vector3(16f, 16f, 5f) },
    };

    public static bool IsFanTile(int idx) => FanCircles.ContainsKey(idx);

    private static readonly Dictionary<Texture2D, Texture2D> readableCache = new Dictionary<Texture2D, Texture2D>();
    private static readonly Dictionary<string, Sprite[]> frameCache = new Dictionary<string, Sprite[]>();

    private Sprite[] frames;
    private SpriteRenderer sr;
    private float angle;
    private int dirSign = 1;

    /// <summary>AmbientFxManager çağırır.</summary>
    public void Setup(Tilemap tm, Vector3Int cell, Sprite tileSprite, int tileIdx, float seed01)
    {
        if (tileSprite == null || !FanCircles.TryGetValue(tileIdx, out Vector3 circle)) { enabled = false; return; }

        frames = GetFrames(tileSprite, tileIdx, circle);
        if (frames == null) { enabled = false; return; }

        float ppu = tileSprite.pixelsPerUnit;
        Matrix4x4 m = tm.GetTransformMatrix(cell);
        Vector3 scale = tm.transform.lossyScale;

        // Dairenin merkezi: karo merkezinden piksel farkı, karo dönüşümüne göre
        Vector3 local = new Vector3(circle.x - 16f, 16f - circle.y, 0f) / ppu;
        local = m.MultiplyVector(local);
        transform.position = tm.GetCellCenterWorld(cell) + Vector3.Scale(local, scale);
        transform.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1f);

        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        TilemapRenderer tr = tm.GetComponent<TilemapRenderer>();
        if (tr != null)
        {
            sr.sortingLayerID = tr.sortingLayerID;
            sr.sortingOrder = tr.sortingOrder + 1;
        }

        // Her fan biraz farklı hız / başlangıç açısıyla dönsün; bazıları ters
        angle = seed01 * 360f;
        turnsPerSecond *= Mathf.Lerp(0.75f, 1.3f, seed01);
        dirSign = seed01 < 0.3f ? -1 : 1;
    }

    private void Update()
    {
        if (frames == null || sr == null) return;
        AmbientFxManager mgr = AmbientFxManager.Instance;
        if (mgr != null && !mgr.IsOnScreen(transform.position, 2f)) return;

        angle = Mathf.Repeat(angle + dirSign * turnsPerSecond * 360f * Time.deltaTime, 360f);
        int f = Mathf.FloorToInt(angle / 360f * frames.Length) % frames.Length;
        if (sr.sprite != frames[f]) sr.sprite = frames[f];
    }

    // ------------------------------------------------------------------ kare üretimi

    private Sprite[] GetFrames(Sprite tileSprite, int tileIdx, Vector3 circle)
    {
        string key = tileSprite.GetInstanceID() + "_" + frameCount;
        if (frameCache.TryGetValue(key, out Sprite[] cached) && cached != null) return cached;

        Texture2D src = GetReadable(tileSprite.texture);
        if (src == null) return null;

        Rect r = tileSprite.textureRect;
        int tileW = Mathf.RoundToInt(r.width), tileH = Mathf.RoundToInt(r.height);
        float cx = circle.x, cy = circle.y, rad = circle.z;
        int D = Mathf.CeilToInt(rad * 2f);
        float ppu = tileSprite.pixelsPerUnit;

        // Karonun piksellerini (sol üstten) oku
        Color[,] px = new Color[tileW, tileH];
        for (int y = 0; y < tileH; y++)
            for (int x = 0; x < tileW; x++)
                px[x, y] = src.GetPixel(Mathf.RoundToInt(r.x) + x, Mathf.RoundToInt(r.y) + (tileH - 1 - y));

        Sprite[] result = new Sprite[frameCount];
        float ox = cx - D * 0.5f, oy = cy - D * 0.5f; // dairenin sol üst köşesi (karo pikseli)
        for (int f = 0; f < frameCount; f++)
        {
            float a = -f * Mathf.PI * 2f / frameCount;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Texture2D t = new Texture2D(D, D, TextureFormat.RGBA32, false);
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            for (int j = 0; j < D; j++)       // j: üstten satır
                for (int i = 0; i < D; i++)
                {
                    float dx = i + 0.5f - D * 0.5f, dy = j + 0.5f - D * 0.5f;
                    Color c = Color.clear;
                    if (dx * dx + dy * dy <= rad * rad)
                    {
                        // Ters döndürüp kaynak pikseli bul (en yakın komşu)
                        float sx = dx * ca - dy * sa, sy = dx * sa + dy * ca;
                        int tx = Mathf.FloorToInt(cx + sx), ty = Mathf.FloorToInt(cy + sy);
                        tx = Mathf.Clamp(tx, 0, tileW - 1); ty = Mathf.Clamp(ty, 0, tileH - 1);
                        c = px[tx, ty];
                        c.a = 1f;
                    }
                    t.SetPixel(i, D - 1 - j, c);
                }
            t.Apply();
            result[f] = Sprite.Create(t, new Rect(0, 0, D, D), new Vector2(0.5f, 0.5f), ppu);
            result[f].name = "FanFrame_" + tileIdx + "_" + f;
        }
        frameCache[key] = result;
        return result;
    }

    /// <summary>Tileset dokusu "Read/Write" kapalı olsa bile GPU üzerinden okunabilir kopyasını çıkarır.</summary>
    private static Texture2D GetReadable(Texture2D tex)
    {
        if (tex == null) return null;
        if (readableCache.TryGetValue(tex, out Texture2D cached) && cached != null) return cached;

        Texture2D copy;
        if (tex.isReadable)
        {
            copy = tex;
        }
        else
        {
            RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
        }
        readableCache[tex] = copy;
        return copy;
    }
}
