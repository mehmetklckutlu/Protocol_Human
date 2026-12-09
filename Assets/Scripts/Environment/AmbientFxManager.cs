using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Ortam efektleri: kablolardan kıvılcım, borulardan su damlası, havalandırmalardan sis,
/// panellerde / lambalarda tık tık yanıp sönen ışıklar.
///
/// Sahnede AmbientFxManager yoksa oyun sahnelerinde (GridManager olan) kendiliğinden oluşur ve
/// tilemap'leri tarayıp uygun karolara efekt koyar. Ayarları değiştirmek için sahneye boş bir obje
/// ekleyip AmbientFxManager bileşenini koyabilirsin. Elle efekt koymak için herhangi bir objeye
/// AmbientEmitter ekleyip türünü seç.
///
/// ParticleSystem / materyal kullanmaz: küçük piksel kareleri SpriteRenderer ile çizer, böylece
/// her render pipeline'da aynı görünür ve piksel sanatla uyumlu kalır.
/// </summary>
public class AmbientFxManager : MonoBehaviour
{
    public static AmbientFxManager Instance { get; private set; }

    [Header("Otomatik Yerleştirme (tileset karolarına göre)")]
    [Tooltip("Açık: oyun başında duvar karolarını tarayıp kablolara, borulara, havalandırmalara efekt koyar.")]
    public bool autoPlace = true;
    [Tooltip("Kablo karolarının yüzde kaçında kıvılcım çıksın.")]
    [Range(0f, 1f)] public float kivilcimOrani = 0.27f;
    [Tooltip("Boru karolarının yüzde kaçından su sızsın.")]
    [Range(0f, 1f)] public float suOrani = 0.30f;
    [Tooltip("(Kullanılmıyor) Sis, odaya bakan ve boru yanında olmayan tüm havalandırmalardan çıkar.")]
    [Range(0f, 1f)] public float sisOrani = 1f;
    [Tooltip("Panel / bağlantı kutusu karolarının yüzde kaçında ışık yanıp sönsün.")]
    [Range(0f, 1f)] public float panelIsikOrani = 0.3f;
    [Tooltip("Düz duvarlarda rastgele tık tık eden lamba olasılığı (çok küçük tut).")]
    [Range(0f, 0.1f)] public float lambaOrani = 0.006f;
    [Tooltip("Aynı türden iki efekt arasında en az kaç kare olsun.")]
    [Range(0, 20)] public int ayniTurArasi = 5;
    [Tooltip("Herhangi iki efekt arasında en az kaç kare olsun.")]
    [Range(0, 10)] public int herEfektArasi = 3;

    [Tooltip("Fan karolarının pervaneleri dönsün.")]
    public bool fanlarDonsun = true;

    [Header("Piksel")]
    [Tooltip("Bir karede kaç piksel var (tileset 32x32). Efektler bu piksel ızgarasına oturur.")]
    public int pixelsPerCell = 32;

    [Header("Genel")]
    [Tooltip("Tüm efektlerin yoğunluğu / sıklığı (1 = normal).")]
    [Range(0.2f, 3f)] public float intensity = 1f;
    [Tooltip("Aynı anda en fazla kaç parçacık olsun (performans).")]
    [Range(50, 1500)] public int maxParticles = 500;

    // Tileset karo numaraları (Human Protocol Tileset-ENSON_N)
    private static readonly HashSet<int> CableTiles = new HashSet<int> { 8, 9, 17, 32, 33, 39, 61 };
    private static readonly HashSet<int> PipeTiles = new HashSet<int> { 21, 45, 46, 53, 54, 59 }; // sadece eki / flanşı olan borular
    private static readonly HashSet<int> VentTiles = new HashSet<int> { 10, 11, 12, 13, 18, 22, 23, 26, 29, 34, 42, 50, 55, 58 };
    private static readonly HashSet<int> PanelTiles = new HashSet<int> { 30, 38, 44, 47, 60, 62 };
    private static readonly HashSet<int> PlainWallTiles = new HashSet<int> { 1, 3, 5, 24, 43, 52, 57 };
    private const int AlwaysBlinkPanelTile = 38;
    private const string TilesetPrefix = "Human Protocol Tileset-ENSON_";

    // ------------------------------------------------------------------ parçacık havuzu

    private struct Particle
    {
        public SpriteRenderer sr;
        public Vector2 pos, vel;
        public float gravity, drag, age, life;
        public float size0, size1, alphaPeak;
        public Color c0, c1;
        public bool fadeIn, splashOnEnd;
        public float floorY;
        public Vector2 stretch; // x/y oranı
        public float px;        // piksel boyu (ızgaraya oturtmak için)
        public int blobN;       // 0 = düz kare, >0 = piksel bulut (çapı size0→size1 piksel, her karede tam piksel)
        public int lastBlob;
    }

    private readonly List<Particle> live = new List<Particle>();
    private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    private Transform particleRoot;

    private static readonly Dictionary<int, Sprite> blobCache = new Dictionary<int, Sprite>();

    /// <summary>
    /// Piksel sanat parıltı/bulut sprite'ı: n x n doku, Point filtre, kademeli (3 basamak) saydamlık.
    /// Sprite boyu 1 birim; ölçek = n * piksel boyu verilirse her doku pikseli tam bir oyun pikseli olur.
    /// </summary>
    public static Sprite PixelBlob(int n)
    {
        n = Mathf.Clamp(n, 2, 32);
        if (blobCache.TryGetValue(n, out Sprite cached) && cached != null) return cached;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Point;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = d < 0.4f ? 1f : d < 0.7f ? 0.55f : d < 1f ? 0.22f : 0f;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        Sprite sp = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        sp.name = "AmbientPixelBlob" + n;
        blobCache[n] = sp;
        return sp;
    }

    /// <summary>Bir oyun pikselinin dünya boyu.</summary>
    public float Px(float cellSize) => cellSize / Mathf.Max(1, pixelsPerCell);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AfterFirstScene() => EnsureForActiveScene();

    private static void OnSceneLoaded(Scene s, LoadSceneMode m) => EnsureForActiveScene();

    private static void EnsureForActiveScene()
    {
        if (FindFirstObjectByType<AmbientFxManager>() != null) return;
        if (FindFirstObjectByType<GridManager>() == null) return; // ana menü vb. sahnelerde çalışma
        new GameObject("AmbientFx").AddComponent<AmbientFxManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        particleRoot = new GameObject("AmbientParticles").transform;
        particleRoot.SetParent(transform, false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (autoPlace) AutoPlace();
    }

    // ------------------------------------------------------------------ otomatik yerleştirme

    private void AutoPlace()
    {
        var placed = new Dictionary<AmbientFxType, List<Vector2Int>>();
        var allPlaced = new List<Vector2Int>();
        Tilemap[] maps = FindObjectsByType<Tilemap>(FindObjectsSortMode.None);
        int count = 0;

        foreach (Tilemap tm in maps)
        {
            if (tm == null || !tm.gameObject.activeInHierarchy) continue;
            BoundsInt b = tm.cellBounds;
            Grid grid = tm.layoutGrid;
            float cs = grid != null ? grid.cellSize.x * Mathf.Abs(tm.transform.lossyScale.x) : 1f;

            foreach (Vector3Int c in b.allPositionsWithin)
            {
                Sprite sp = tm.GetSprite(c);
                if (sp == null) continue;
                int idx = TileIndex(sp.name);
                if (idx < 0) continue;

                // Fanların pervanesi her zaman döner (sisten bağımsız)
                if (fanlarDonsun && FanSpin.IsFanTile(idx))
                {
                    GameObject fanGo = new GameObject("Fx_Fan");
                    fanGo.transform.SetParent(transform, false);
                    fanGo.AddComponent<FanSpin>().Setup(tm, c, sp, idx, Hash01(new Vector2Int(c.x, c.y), 7));
                }

                AmbientFxType type;
                float chance;
                if (CableTiles.Contains(idx)) { type = AmbientFxType.Sparks; chance = kivilcimOrani; }
                else if (PipeTiles.Contains(idx)) { type = AmbientFxType.Drip; chance = suOrani; }
                else if (VentTiles.Contains(idx))
                {
                    // Sis: odaya / yola bakan (çaprazdan bile) havalandırmalardan çıkar,
                    // borunun hemen yanındakilerden çıkmaz
                    if (!HasWalkableNeighbor(tm, c) || HasPipeNeighbor(maps, c)) continue;
                    type = AmbientFxType.Steam; chance = 1f;
                }
                else if (PanelTiles.Contains(idx)) { type = AmbientFxType.PanelLight; chance = panelIsikOrani; }
                else if (PlainWallTiles.Contains(idx)) { type = AmbientFxType.WallLamp; chance = lambaOrani; }
                else continue;

                Vector2Int cell = new Vector2Int(c.x, c.y);
                // Kırmızı / mavi ışıklı kutu (karo 38, fuse yuvalarının yanındakiler) her zaman yanıp söner
                bool always = idx == AlwaysBlinkPanelTile || type == AmbientFxType.Steam;
                if (!always && Hash01(cell, (int)type) > chance) continue;
                Vector3 world = tm.GetCellCenterWorld(c);
                if (!IsWallCell(world)) continue; // yürünebilir zemine efekt koyma
                if (!placed.TryGetValue(type, out var list)) placed[type] = list = new List<Vector2Int>();
                if (!always && (TooClose(list, cell, ayniTurArasi) || TooClose(allPlaced, cell, herEfektArasi))) continue;
                list.Add(cell);
                allPlaced.Add(cell);

                GameObject go = new GameObject("Fx_" + type);
                go.transform.SetParent(transform, false);
                go.transform.position = world;
                AmbientEmitter e = go.AddComponent<AmbientEmitter>();
                e.Configure(type, cs, idx, Hash01(cell, 99), tm.GetTransformMatrix(c));
                count++;
            }
        }
        if (count > 0) Debug.Log("[AmbientFx] " + count + " ortam efekti yerleştirildi.");
    }

    private static readonly Vector3Int[] Dir4 = { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };

    /// <summary>Kenar komşularından birinde (herhangi bir tilemap'te) boru karosu var mı?</summary>
    private static bool HasPipeNeighbor(Tilemap[] maps, Vector3Int c)
    {
        foreach (Vector3Int d in Dir4)
            foreach (Tilemap tm in maps)
            {
                if (tm == null) continue;
                Sprite sp = tm.GetSprite(c + d);
                if (sp == null) continue;
                int i = TileIndex(sp.name);
                if (PipeTiles.Contains(i) || i == 20) return true;
            }
        return false;
    }

    /// <summary>8 komşudan biri (çapraz dahil) yürünebilir zemin mi? (oda köşesindeki havalandırmalar için)</summary>
    private static bool HasWalkableNeighbor(Tilemap tm, Vector3Int c)
    {
        GridManager gm = GridManager.Instance;
        if (gm == null) return true;
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector3 w = tm.GetCellCenterWorld(new Vector3Int(c.x + dx, c.y + dy, c.z));
                Node n = gm.GetNode(gm.GetGridPosition(w));
                if (n != null && n.isWalkable) return true;
            }
        return false;
    }

    private static bool IsWallCell(Vector3 world)
    {
        GridManager gm = GridManager.Instance;
        if (gm == null) return true;
        Node n = gm.GetNode(gm.GetGridPosition(world));
        return n == null || !n.isWalkable;
    }

    private static bool TooClose(List<Vector2Int> list, Vector2Int c, int spacing)
    {
        if (spacing <= 0) return false;
        foreach (Vector2Int o in list)
            if (Mathf.Max(Mathf.Abs(o.x - c.x), Mathf.Abs(o.y - c.y)) <= spacing) return true;
        return false;
    }

    private static int TileIndex(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName) || !spriteName.StartsWith(TilesetPrefix)) return -1;
        return int.TryParse(spriteName.Substring(TilesetPrefix.Length), out int n) ? n : -1;
    }

    /// <summary>Kareye göre sabit (her oyunda aynı) 0-1 arası değer.</summary>
    public static float Hash01(Vector2Int c, int salt)
    {
        unchecked
        {
            uint h = (uint)(c.x * 73856093) ^ (uint)(c.y * 19349663) ^ (uint)(salt * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }

    // ------------------------------------------------------------------ parçacık API

    /// <summary>
    /// Savaşta vurulan birimden piksel kıvılcım saçar. Hasar arttıkça kıvılcım çoğalır; kritik vuruşta
    /// daha büyük parlar. Hasarın tamamı kalkana geldiyse kıvılcımlar mavi olur.
    /// </summary>
    public static void HitSparks(Vector3 pos, int damage, int absorbed, bool crit)
    {
        if (damage <= 0 && absorbed <= 0) return;
        AmbientFxManager m = Instance;
        if (m == null)
        {
            m = FindFirstObjectByType<AmbientFxManager>();
            if (m == null) m = new GameObject("AmbientFx").AddComponent<AmbientFxManager>();
        }
        float cs = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;
        float px = m.Px(cs);
        bool shieldOnly = damage <= 0;

        // Drone'un gövdesinden çıksın (tam merkez yerine biraz rastgele)
        Vector2 o = (Vector2)pos + new Vector2(Random.Range(-4, 5), Random.Range(-2, 6)) * px;

        Color flash = shieldOnly ? new Color(0.6f, 0.9f, 1f, 0.95f) : new Color(1f, 0.95f, 0.7f, 0.95f);
        Color flashEnd = shieldOnly ? new Color(0.3f, 0.7f, 1f, 0.4f) : new Color(1f, 0.7f, 0.3f, 0.4f);
        float flashSize = crit ? 16f : 12f;
        m.Emit(o, Vector2.zero, crit ? 0.22f : 0.16f, flashSize, flashSize - 3f, flash, flashEnd, 0f, 0f, 11, px, blobN: 1);
        // Parlak çekirdek
        m.Emit(o, Vector2.zero, crit ? 0.12f : 0.08f, crit ? 6f : 4f, 2f, Color.white, flash, 0f, 0f, 12, px, blobN: 1);

        int total = Mathf.Max(damage, absorbed);
        int n = Mathf.Clamp(14 + total / 2, 14, 30);
        if (crit) n = Mathf.RoundToInt(n * 1.6f);
        for (int i = 0; i < n; i++)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float sp = Random.Range(70f, crit ? 190f : 150f) * px;
            Vector2 v = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * sp + new Vector2(0f, 20f * px);
            Color c0, c1;
            if (shieldOnly)
            {
                c0 = Random.value < 0.5f ? new Color(0.85f, 0.97f, 1f, 1f) : new Color(0.45f, 0.85f, 1f, 1f);
                c1 = new Color(0.2f, 0.5f, 1f, 1f);
            }
            else
            {
                c0 = Random.value < 0.5f ? new Color(1f, 1f, 0.85f, 1f) : new Color(1f, 0.85f, 0.35f, 1f);
                c1 = new Color(1f, 0.4f, 0.1f, 1f);
            }
            float size = Random.value < (crit ? 0.65f : 0.45f) ? 2f : 1f;
            m.Emit(o, v, Random.Range(0.5f, 1f), size, 1f, c0, c1, -70f * px, 2.2f, 11, px);
        }

        // Yavaşça düşüp sönen közler: vuruştan sonra bir süre daha görünür kalır
        int embers = crit ? 8 : 5;
        for (int i = 0; i < embers; i++)
        {
            Vector2 v = new Vector2(Random.Range(-30f, 30f), Random.Range(10f, 40f)) * px;
            Color e0 = shieldOnly ? new Color(0.5f, 0.85f, 1f, 1f) : new Color(1f, 0.6f, 0.2f, 1f);
            Color e1 = shieldOnly ? new Color(0.2f, 0.4f, 0.9f, 1f) : new Color(0.8f, 0.2f, 0.05f, 1f);
            m.Emit(o, v, Random.Range(0.9f, 1.5f), 2f, 1f, e0, e1, -55f * px, 1.2f, 11, px);
        }
    }

    public bool IsOnScreen(Vector3 p, float margin)
    {
        Camera cam = Camera.main;
        if (cam == null || !cam.orthographic) return true;
        float h = cam.orthographicSize + margin, w = h * cam.aspect + margin;
        Vector3 cp = cam.transform.position;
        return Mathf.Abs(p.x - cp.x) <= w && Mathf.Abs(p.y - cp.y) <= h;
    }

    /// <summary>
    /// Parçacık üretir. size0/size1 PİKSEL cinsindendir (1 = tek piksel). px = bir pikselin dünya boyu.
    /// blobN > 0 ise piksel bulut sprite'ı kullanılır; çapı size0'dan size1'e piksel piksel büyür.
    /// </summary>
    public void Emit(Vector2 pos, Vector2 vel, float life, float size0, float size1,
                     Color c0, Color c1, float gravity, float drag, int order, float px,
                     int blobN = 0, bool fadeIn = false, Vector2? stretch = null,
                     bool splashOnEnd = false, float floorY = float.NegativeInfinity)
    {
        if (live.Count >= maxParticles) return;

        SpriteRenderer sr = pool.Count > 0 ? pool.Pop() : null;
        if (sr == null)
        {
            GameObject go = new GameObject("p");
            go.transform.SetParent(particleRoot, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        sr.gameObject.SetActive(true);
        sr.sprite = blobN > 0 ? PixelBlob(blobN) : RuntimeArt.Square;
        sr.sortingOrder = order;

        Particle p = new Particle
        {
            sr = sr, pos = pos, vel = vel, gravity = gravity, drag = drag, age = 0f, life = Mathf.Max(0.02f, life),
            size0 = size0, size1 = size1, c0 = c0, c1 = c1, alphaPeak = c0.a, fadeIn = fadeIn,
            stretch = stretch ?? Vector2.one, splashOnEnd = splashOnEnd, floorY = floorY,
            px = Mathf.Max(0.0001f, px), blobN = blobN
        };
        Apply(ref p, 0f);
        live.Add(p);
    }

    private static void Apply(ref Particle p, float t)
    {
        float px = p.px;
        // Boyut tam piksel sayısına yuvarlanır (en az 1 piksel)
        float pixels = Mathf.Max(1f, Mathf.Round(Mathf.Lerp(p.size0, p.size1, t)));
        float sx = Mathf.Max(1f, Mathf.Round(pixels * p.stretch.x)) * px;
        float sy = Mathf.Max(1f, Mathf.Round(pixels * p.stretch.y)) * px;
        if (p.blobN > 0)
        {
            // Bulut her boyutta kendi n x n piksel dokusunu kullanır → büyürken de piksel sanat kalır
            int n = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(p.size0, p.size1, t)), 2, 32);
            if (n != p.lastBlob) { p.sr.sprite = PixelBlob(n); p.lastBlob = n; }
            sx = sy = n * px;
        }
        // Konum piksel ızgarasına oturur
        float x = Mathf.Round(p.pos.x / px) * px, y = Mathf.Round(p.pos.y / px) * px;
        if (Mathf.RoundToInt(sx / px) % 2 == 1) x += px * 0.5f;
        if (Mathf.RoundToInt(sy / px) % 2 == 1) y += px * 0.5f;
        p.sr.transform.position = new Vector3(x, y, 0f);
        p.sr.transform.localScale = new Vector3(sx, sy, 1f);
        Color c = Color.Lerp(p.c0, p.c1, t);
        float a = p.fadeIn ? Mathf.Sin(t * Mathf.PI) * p.alphaPeak : c.a * (1f - t * t);
        // Saydamlık da kademeli (piksel sanat hissi)
        c.a = Mathf.Round(a * 8f) / 8f;
        p.sr.color = c;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Particle p = live[i];
            p.age += dt;
            p.vel.y += p.gravity * dt;
            if (p.drag > 0f) p.vel *= Mathf.Max(0f, 1f - p.drag * dt);
            p.pos += p.vel * dt;

            bool hitFloor = p.pos.y <= p.floorY;
            if (p.age >= p.life || hitFloor)
            {
                if (p.splashOnEnd) Splash(p.pos, p.px, p.c0);
                p.sr.gameObject.SetActive(false);
                pool.Push(p.sr);
                live.RemoveAt(i);
                continue;
            }
            Apply(ref p, p.age / p.life);
            live[i] = p;
        }
    }

    /// <summary>
    /// Duvardan yola doğru süzülen su: 1 piksel genişlik, dir yönünde sabit hızla akar, runLen sonunda söner.
    /// origin bir pikselin sol alt köşesidir; wobble yanlara -1/0/+1 piksel kaydırır.
    /// </summary>
    public void EmitWallTrickle(Vector2 origin, Vector2 dir, float speed, float runLen, int wobble, Color c, float px, bool bead = false)
    {
        Vector2 side = new Vector2(-dir.y, dir.x);
        Vector2 o = origin + side * (wobble * px);
        float life = runLen / Mathf.Max(0.0001f, speed);
        Vector2 beadStretch = Mathf.Abs(dir.x) > 0.5f ? new Vector2(2f, 1f) : new Vector2(1f, 2f);
        Emit(o, dir * speed, life, 1f, 1f, c, c, 0f, 0f, 4, px,
             stretch: bead ? beadStretch : (Vector2?)null);
    }

    private void Splash(Vector2 pos, float px, Color col)
    {
        int n = Random.Range(1, 3);
        for (int k = 0; k < n; k++)
        {
            Vector2 v = new Vector2(Random.Range(-12f, 12f), Random.Range(6f, 14f)) * px;
            Color c = col; c.a *= 0.8f;
            Emit(pos, v, Random.Range(0.12f, 0.22f), 1f, 1f, c, c, -200f * px, 0f, 4, px);
        }
    }
}

public enum AmbientFxType
{
    Sparks,     // kablolardan kıvılcım
    Drip,       // borunun yanından sızan / akan su
    Steam,      // havalandırmadan sis / buhar
    PanelLight, // panel / kutu üstünde tık tık eden küçük ışık
    WallLamp,   // duvarda arada bir bozuk lamba gibi titreyen ışık
}
