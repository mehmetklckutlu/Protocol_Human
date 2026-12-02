using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tek bir ortam efekti noktası (piksel sanat). Elle sahneye de eklenebilir.
/// Tüm boyutlar oyun pikseli cinsindendir; konumlar piksel ızgarasına oturur.
/// </summary>
public class AmbientEmitter : MonoBehaviour
{
    [Tooltip("Efekt türü.")]
    public AmbientFxType type = AmbientFxType.Sparks;
    [Tooltip("Kare boyutu (dünya birimi). 0 = GridManager'dan al.")]
    public float cellSize = 0f;
    [Tooltip("Işık efektlerinin rengi (otomatik yerleştirmede karoya göre seçilir).")]
    public Color lightColor = new Color(0.4f, 1f, 0.6f, 1f);
    [Tooltip("Bu efektin sıklığı (1 = normal).")]
    [Range(0.2f, 3f)] public float rate = 1f;

    private float timer;
    private float seed = -1f;
    private int tileIdx = -1;
    private float px;
    private float sparkBurstLeft, sparkBurstTimer;
    private Vector2 sparkOrigin;
    // En yakın yürünebilir yola doğru yön (kardinal)
    private Vector2 towardRoad = Vector2.down;
    // Açık alanın (oda ortasının) yönü, çapraz olabilir — sis bu yöne yayılır
    private Vector2 towardOpen = Vector2.zero;

    // ---- Su: boru ekinin karo içindeki yeri (karonun sol üstünden piksel x, y)
    private static readonly Dictionary<int, Vector2Int> PipeJoints = new Dictionary<int, Vector2Int>
    {
        { 53, new Vector2Int(5, 20) },   // gri boru, sol flanş altı
        { 54, new Vector2Int(11, 20) },  // bakır boru, flanş altı
        { 45, new Vector2Int(15, 23) },  // çift boru, ek yeri altı
        { 21, new Vector2Int(14, 22) },  // dikey gri boru, ek yerinin sağ kenarı
        { 46, new Vector2Int(22, 6) },   // dikey bakır boru, üst ek
        { 59, new Vector2Int(18, 5) },   // dikey gri boru, üst flanş
    };
    private Vector2 waterOrigin;
    private int waterWobble;
    private float waterBeadTimer;

    // ---- Işıklar (bir karoda birden fazla LED olabilir)
    private class Led
    {
        public SpriteRenderer glow, core;
        public Color color;
        public float period, phase;
        public float flickerUntil, nextFlicker, flickerToggle;
        public bool flickerOn = true;
        public bool steadyBlink; // düzenli yan-sön (kırmızı/mavi kutu)
    }
    private readonly List<Led> leds = new List<Led>();

    // Tilemap'te karo döndürülmüş / aynalanmışsa piksel konumları da ona göre döner
    private Matrix4x4 tileMatrix = Matrix4x4.identity;

    public void Configure(AmbientFxType t, float cs, int tileIndex, float seed01, Matrix4x4 tileTransform)
    {
        tileMatrix = tileTransform;
        type = t;
        cellSize = cs;
        tileIdx = tileIndex;
        seed = seed01;
        if (t == AmbientFxType.PanelLight)
        {
            if (tileIndex == 47 || tileIndex == 60 || tileIndex == 62) lightColor = new Color(0.35f, 1f, 0.45f);
            else if (tileIndex == 30) lightColor = new Color(0.45f, 0.9f, 1f);
            else lightColor = seed01 < 0.5f ? new Color(1f, 0.35f, 0.25f) : new Color(1f, 0.8f, 0.3f);
        }
        else if (t == AmbientFxType.WallLamp)
        {
            lightColor = seed01 < 0.6f ? new Color(1f, 0.93f, 0.75f) : new Color(1f, 0.4f, 0.3f);
        }
    }

    private void Start()
    {
        if (cellSize <= 0f) cellSize = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;
        if (seed < 0f) seed = Random.value;
        AmbientFxManager m = AmbientFxManager.Instance;
        px = m != null ? m.Px(cellSize) : cellSize / 32f;
        timer = seed * 2f;
        FindRoadDirection();

        if (type == AmbientFxType.Drip)
        {
            Vector2Int j = PipeJoints.TryGetValue(tileIdx, out Vector2Int jj) ? jj : new Vector2Int(16, 20);
            waterOrigin = TilePixel(j.x, j.y);
        }
        else if (type == AmbientFxType.PanelLight)
        {
            if (tileIdx == 38)
            {
                // Fuse yuvalarının yanındaki kutu: soldaki büyük yuvarlak KIRMIZI, sağ üstteki kare MAVİ
                Led red = AddLed(TilePixelRect(11, 16, 2, 3), RotSize(2, 3), new Color(1f, 0.2f, 0.15f), 8);
                red.steadyBlink = true; red.period = 1.1f; red.phase = seed;
                Led blue = AddLed(TilePixelRect(19, 9, 2, 2), RotSize(2, 2), new Color(0.35f, 0.75f, 1f), 6);
                blue.steadyBlink = true; blue.period = 0.7f; blue.phase = seed + 0.5f;
            }
            else
            {
                Vector3 p = transform.position + new Vector3(Mathf.Round((seed - 0.5f) * 10f) * px,
                                                             Mathf.Round((seed * 7f % 1f - 0.5f) * 10f) * px, 0f);
                AddLed(Snap(p) + new Vector3(px * 0.5f, px * 0.5f, 0f), new Vector2Int(1, 1), lightColor, 6);
            }
        }
        else if (type == AmbientFxType.WallLamp)
        {
            Vector3 p = Snap(transform.position + new Vector3(0f, 9f * px, 0f));
            AddLed(p + new Vector3(0f, px * 0.5f, 0f), new Vector2Int(4, 1), lightColor, 14);
        }
    }

    /// <summary>Karo içi piksel koordinatını (sol üstten, merkezden ölçülen vektör) karo dönüşümüne göre çevirir.</summary>
    private Vector2 TileVec(float x, float y)
    {
        float ppc = cellSize / px; // karodaki piksel sayısı (32)
        Vector3 v = new Vector3(x - ppc * 0.5f, ppc * 0.5f - y, 0f);
        v = tileMatrix.MultiplyVector(v);
        return new Vector2(v.x, v.y) * px;
    }

    /// <summary>Karonun sol üstünden (x, y) pikselinin SOL ALT köşesinin dünya konumu (parçacıklar buradan ızgaraya oturur).</summary>
    private Vector2 TilePixel(int x, int y)
    {
        Vector2 center = (Vector2)transform.position + TileVec(x + 0.5f, y + 0.5f);
        return center - new Vector2(px * 0.5f, px * 0.5f);
    }

    /// <summary>Karoda (x, y) sol üst köşeli w x h piksellik alanın merkezi.</summary>
    private Vector3 TilePixelRect(int x, int y, int w, int h)
    {
        return (Vector2)transform.position + TileVec(x + w * 0.5f, y + h * 0.5f);
    }

    /// <summary>w x h boyutunun karo dönüşümünden sonraki hali (90 derecede en/boy yer değiştirir).</summary>
    private Vector2Int RotSize(int w, int h)
    {
        Vector3 a = tileMatrix.MultiplyVector(new Vector3(w, 0f, 0f));
        Vector3 b = tileMatrix.MultiplyVector(new Vector3(0f, h, 0f));
        return new Vector2Int(Mathf.RoundToInt(Mathf.Abs(a.x) + Mathf.Abs(b.x)), Mathf.RoundToInt(Mathf.Abs(a.y) + Mathf.Abs(b.y)));
    }

    private Led AddLed(Vector3 center, Vector2Int sizePx, Color col, int glowN)
    {
        Led l = new Led { color = col };
        l.glow = MakeSr("Glow", AmbientFxManager.PixelBlob(glowN), new Vector2(glowN * px, glowN * px), 3, center);
        l.core = MakeSr("Core", RuntimeArt.Square, new Vector2(sizePx.x * px, sizePx.y * px), 3, center);
        // Parıltı ızgaraya otursun (çift boyutlu bulut piksel köşesine)
        l.glow.transform.position = Snap(center);
        l.nextFlicker = Time.time + Random.Range(0.5f, 3f);
        leds.Add(l);
        return l;
    }

    /// <summary>
    /// Efektler ortadaki yola dönük olsun: 4 yönde en yakın yürünebilir kareyi bul.
    /// </summary>
    private void FindRoadDirection()
    {
        GridManager gm = GridManager.Instance;
        if (gm == null) return;
        Vector2Int c = gm.GetGridPosition(transform.position);

        // Çevredeki yürünebilir karelerin ağırlıklı ortalaması → odanın ortasına doğru yön
        Vector2 sum = Vector2.zero;
        const int R = 6;
        for (int dx = -R; dx <= R; dx++)
            for (int dy = -R; dy <= R; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Node n = gm.GetNode(c + new Vector2Int(dx, dy));
                if (n == null || !n.isWalkable) continue;
                Vector2 v = new Vector2(dx, dy);
                sum += v / v.sqrMagnitude; // yakın kareler daha etkili
            }
        towardOpen = sum.sqrMagnitude > 0.0001f ? sum.normalized : Vector2.zero;

        Vector2Int[] dirs = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
        // Eşitlikte hep aynı yön seçilmesin diye başlangıç yönünü seed'e göre kaydır
        int start = Mathf.FloorToInt(seed * 4f) % 4;
        for (int d = 1; d <= 6; d++)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2Int dir = dirs[(start + i) % 4];
                Node n = gm.GetNode(c + dir * d);
                if (n != null && n.isWalkable)
                {
                    towardRoad = dir;
                    return;
                }
            }
        }
    }

    private Vector3 Snap(Vector3 p) => new Vector3(Mathf.Round(p.x / px) * px, Mathf.Round(p.y / px) * px, 0f);

    private SpriteRenderer MakeSr(string n, Sprite s, Vector2 worldSize, int order, Vector3 pos)
    {
        GameObject go = new GameObject(n);
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(worldSize.x, worldSize.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    private void Update()
    {
        AmbientFxManager m = AmbientFxManager.Instance;
        if (m == null) return;

        bool onScreen = m.IsOnScreen(transform.position, cellSize * 2f);
        foreach (Led l in leds) { l.glow.enabled = onScreen; l.core.enabled = onScreen; }
        if (!onScreen) return;

        float k = Mathf.Max(0.05f, m.intensity * rate);
        switch (type)
        {
            case AmbientFxType.Sparks: UpdateSparks(m, k); break;
            case AmbientFxType.Drip: UpdateWater(m, k); break;
            case AmbientFxType.Steam: UpdateSteam(m, k); break;
            default: UpdateLights(); break;
        }
    }

    // ---- Kıvılcım: rastgele aralıklarla kısa piksel patlamaları
    private void UpdateSparks(AmbientFxManager m, float k)
    {
        float dt = Time.deltaTime * k;

        // Devam eden kıvılcım nöbeti: 0.6-1.4 sn boyunca aynı noktadan art arda çakar
        if (sparkBurstLeft > 0f)
        {
            sparkBurstLeft -= dt;
            sparkBurstTimer -= dt;
            if (sparkBurstTimer <= 0f)
            {
                sparkBurstTimer = Random.Range(0.08f, 0.22f);
                SparkBurst(m, sparkOrigin, Random.Range(3, 7));
            }
            return;
        }

        timer -= dt;
        if (timer > 0f) return;
        timer = Random.Range(2f, 5.5f);

        // Kıvılcım, karonun yola bakan kenarına yakın çıkar
        Vector2 side = new Vector2(-towardRoad.y, towardRoad.x);
        sparkOrigin = (Vector2)transform.position + (towardRoad * Random.Range(4, 11) + side * Random.Range(-9, 10)) * px;
        SparkBurst(m, sparkOrigin, Random.Range(6, 11));
        sparkBurstLeft = Random.Range(0.6f, 1.4f);
        sparkBurstTimer = Random.Range(0.08f, 0.2f);
    }

    private void SparkBurst(AmbientFxManager m, Vector2 o, int n)
    {
        m.Emit(o, Vector2.zero, 0.12f, 5f, 4f, new Color(1f, 0.95f, 0.7f, 0.9f), new Color(1f, 0.8f, 0.4f, 0.5f),
               0f, 0f, 9, px, blobN: 1);

        float baseAng = Mathf.Atan2(towardRoad.y, towardRoad.x);
        for (int i = 0; i < n; i++)
        {
            // Yola doğru ±70 derecelik yelpaze
            float ang = baseAng + Random.Range(-70f, 70f) * Mathf.Deg2Rad;
            float sp = Random.Range(35f, 90f) * px;
            Vector2 v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp;
            Color c0 = Random.value < 0.5f ? new Color(1f, 1f, 0.85f, 1f) : new Color(1f, 0.85f, 0.35f, 1f);
            Color c1 = new Color(1f, 0.45f, 0.1f, 1f);
            m.Emit(o, v, Random.Range(0.45f, 0.9f), 1f, 1f, c0, c1, -45f * px, 1.8f, 9, px);
        }
    }

    // ---- Su: boru ekinden sızıp duvardan aşağı süzülen ince ıslak çizgi
    private void UpdateWater(AmbientFxManager m, float k)
    {
        float dt = Time.deltaTime * k;
        timer -= dt;
        waterBeadTimer -= dt;

        // Su sadece borunun olduğu karonun içinde akar: ekten karonun yola bakan kenarına kadar (piksel)
        float runLen = WaterRunLength();

        // Sürekli ince akış: yavaşça aşağı kayan 1 piksellik koyu-mavi parçalar
        if (timer <= 0f)
        {
            timer = Random.Range(0.05f, 0.09f);
            // Akarken ara sıra 1 piksel yana kayar
            if (Random.value < 0.04f) waterWobble = Mathf.Clamp(waterWobble + (Random.value < 0.5f ? -1 : 1), -1, 1);
            Vector2 o = waterOrigin;
            float speed = Random.Range(9f, 14f) * px;
            Color c = new Color(0.35f, 0.55f, 0.75f, 0.7f);
            m.EmitWallTrickle(o, towardRoad, speed, runLen * px, waterWobble, c, px);
        }

        // Ara sıra parlak bir damla ekten kopup çizgi boyunca hızla iner
        if (waterBeadTimer <= 0f)
        {
            waterBeadTimer = Random.Range(0.8f, 2.2f);
            Color b = new Color(0.75f, 0.92f, 1f, 1f);
            m.EmitWallTrickle(waterOrigin, towardRoad, Random.Range(22f, 32f) * px, runLen * px, waterWobble, b, px, bead: true);
        }
    }

    /// <summary>Ekten, akış yönünde karonun kenarına kadar kalan piksel (kenara 1 piksel kala biter).</summary>
    private float WaterRunLength()
    {
        float half = cellSize * 0.5f;
        Vector2 c = transform.position;
        Vector2 o = waterOrigin; // pikselin sol alt köşesi
        float d;
        if (towardRoad.x < -0.5f) d = o.x - (c.x - half);
        else if (towardRoad.x > 0.5f) d = (c.x + half) - (o.x + px);
        else if (towardRoad.y > 0.5f) d = (c.y + half) - (o.y + px);
        else d = o.y - (c.y - half);
        return Mathf.Max(2f, Mathf.Round(d / px) - 1f);
    }

    // ---- Sis: havalandırmadan çıkıp odanın ortasına doğru yayılan piksel duman
    private void UpdateSteam(AmbientFxManager m, float k)
    {
        timer -= Time.deltaTime * k;
        if (timer > 0f) return;
        timer = Random.Range(0.3f, 0.55f);

        Vector2 dir = towardOpen.sqrMagnitude > 0.01f ? towardOpen : towardRoad;
        Vector2 side = new Vector2(-dir.y, dir.x);
        Vector2 o = (Vector2)transform.position + new Vector2(Random.Range(-6, 7), Random.Range(-6, 7)) * px;

        // Ana yöne ±35 derecelik yelpaze: içeriye doğru yavaşça yayılan bulutlar
        float ang = Random.Range(-35f, 35f) * Mathf.Deg2Rad;
        Vector2 d = dir * Mathf.Cos(ang) + side * Mathf.Sin(ang);
        Vector2 v = d * Random.Range(6f, 12f) * px;

        // Yumuşak piksel bulut: küçük başlar, süzülürken büyür ve incelir
        Color c = new Color(0.8f, 0.87f, 0.93f, Random.Range(0.14f, 0.22f));
        Color c1 = new Color(0.68f, 0.76f, 0.84f, c.a);
        float s0 = Random.Range(4, 7);
        float s1 = s0 + Random.Range(6, 11);
        m.Emit(o, v, Random.Range(3f, 5f), s0, s1, c, c1, 0f, 0.2f, 4, px, blobN: 1, fadeIn: true);
    }

    // ---- Işıklar
    private void UpdateLights()
    {
        float now = Time.time;
        bool lamp = type == AmbientFxType.WallLamp;

        foreach (Led l in leds)
        {
            float level;
            if (l.steadyBlink)
            {
                // Düzenli yanıp sönme (yarı süre yanık, yarı süre sönük)
                float t = Mathf.Repeat(now / l.period + l.phase, 1f);
                level = t < 0.5f ? 1f : 0.08f;
            }
            else
            {
                if (now >= l.nextFlicker && now >= l.flickerUntil)
                {
                    l.flickerUntil = now + Random.Range(0.25f, lamp ? 1.1f : 0.6f);
                    l.nextFlicker = l.flickerUntil + Random.Range(lamp ? 1.5f : 1f, lamp ? 6f : 5f);
                    l.flickerToggle = 0f;
                }
                if (now < l.flickerUntil)
                {
                    if (now >= l.flickerToggle)
                    {
                        l.flickerOn = !l.flickerOn;
                        l.flickerToggle = now + Random.Range(0.03f, 0.09f);
                    }
                    level = l.flickerOn ? 1f : 0f;
                }
                else
                {
                    l.flickerOn = true;
                    level = lamp ? 1f : (Mathf.Sin(now * (2f + seed * 3f)) > -0.3f ? 1f : 0.5f);
                }
            }

            Color g = l.color; g.a = (lamp ? 0.4f : 0.5f) * level;
            Color cc = Color.Lerp(l.color, Color.white, level > 0.9f ? 0.35f : 0f);
            cc.a = level > 0.01f ? Mathf.Max(0.25f, level) : 0.15f;
            l.glow.color = g;
            l.core.color = cc;
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = type == AmbientFxType.Sparks ? Color.yellow
                     : type == AmbientFxType.Drip ? Color.cyan
                     : type == AmbientFxType.Steam ? Color.white : Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.2f);
    }
}
