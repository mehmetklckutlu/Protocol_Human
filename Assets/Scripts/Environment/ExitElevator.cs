using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Üst girintideki bozuk Çıkış Asansörü.
/// - Yanındaki 3 ayrı mekanizmaya (FuelFuseSocket) G, K ve E yakıtları takılır.
/// - 3 yakıt takılıp gerekli Hurda feda edilince asansör tamir olur ve kapısı açılır.
/// - Tamir olan asansöre girildiğinde PH-01 yukarı çıkar ve oyun kazanılır (GameWinUI).
/// </summary>
public class ExitElevator : MonoBehaviour
{
    public static ExitElevator Instance { get; private set; }
    public static event Action OnStateChanged;

    [Header("Boyut")]
    [Range(2, 5)] public int widthInCells = 3;
    [Range(2, 4)] public int heightInCells = 2;

    [Header("Tamir Gereksinimleri")]
    [Tooltip("Asansörü tamir etmek için feda edilecek hurda miktarı.")]
    [Min(0)] public int requiredScrap = 250;
    [Tooltip("Tamir işleminin süresi (saniye).")]
    [Min(0.2f)] public float repairDuration = 1.5f;

    [Header("Görünüm")]
    [SerializeField] private Color hoverTint = new Color(1f, 0.92f, 0.7f, 1f);
    [SerializeField] private Color readyTint = new Color(0.75f, 1f, 0.88f, 1f);

    public bool IsRepaired { get; private set; }
    public bool IsBusy => busy;
    public bool ContainsCell(Vector2Int cell) => footprintSet.Contains(cell);

    // Sahnede ayrı FuelFuseSocket mekanizmaları yoksa (yedek durum) burada tutulan takılı durum
    private readonly bool[] fallbackInstalled = new bool[FuelInventory.TotalTypes];

    private GridManager gm;
    private readonly List<Vector2Int> footprint = new List<Vector2Int>();
    private readonly HashSet<Vector2Int> footprintSet = new HashSet<Vector2Int>();
    private Vector2Int bottomLeftCell;
    private Vector2Int entryCell;

    private Transform cabRoot;
    private SpriteRenderer cabSr;
    private SpriteRenderer leftGateSr;
    private SpriteRenderer rightGateSr;
    private Transform leftGate;
    private Transform rightGate;
    private SpriteRenderer beaconL;
    private SpriteRenderer beaconR;
    private SpriteRenderer entryGlow;
    private readonly SpriteRenderer[] tubeSockets = new SpriteRenderer[FuelInventory.TotalTypes];

    private float gateBaseOffset;
    private float gateSlideDistance;
    private bool busy;
    private bool finished;
    private AudioSource repairLoop;

    public void Configure(Vector3 worldCenter, int width = 3, int height = 2, int scrap = 250)
    {
        widthInCells = Mathf.Clamp(width, 2, 5);
        heightInCells = Mathf.Clamp(height, 2, 4);
        requiredScrap = Mathf.Max(0, scrap);
        transform.position = new Vector3(worldCenter.x, worldCenter.y, 0f);
    }

    public bool HasPhysicalSockets => FuelFuseSocket.HasAnyElevatorSocket();

    public bool IsFuelInstalled(FuelType type)
    {
        if (HasPhysicalSockets) return FuelFuseSocket.IsElevatorTypeInstalled(type);
        return fallbackInstalled[(int)type];
    }

    public int InstalledCount
    {
        get
        {
            int n = 0;
            if (IsFuelInstalled(FuelType.G)) n++;
            if (IsFuelInstalled(FuelType.K)) n++;
            if (IsFuelInstalled(FuelType.E)) n++;
            return n;
        }
    }

    public bool AllFuelsInstalled => InstalledCount >= FuelInventory.TotalTypes;

    public bool CanRepairNow => !IsRepaired && !busy && AllFuelsInstalled && ScrapInventory.Count >= requiredScrap;

    public void NotifySocketUpdated()
    {
        RefreshSockets();
        OnStateChanged?.Invoke();
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (repairLoop != null) Sfx.StopLoop(repairLoop, 0.1f);
    }

    private void Start()
    {
        gm = GridManager.Instance;
        if (gm == null) { enabled = false; return; }

        ResolveFootprint();
        BuildVisuals();
        SetFootprintWalkable(false);
        SetGateOpen(0f);
        RefreshSockets();
        OnStateChanged?.Invoke();
    }

    private void ResolveFootprint()
    {
        footprint.Clear();
        footprintSet.Clear();

        float cs = gm.CellSize;
        int wc = Mathf.Clamp(widthInCells, 2, 5);
        int hc = Mathf.Clamp(heightInCells, 2, 4);

        Vector3 blProbe = new Vector3(
            transform.position.x - (wc - 1) * 0.5f * cs,
            transform.position.y - (hc - 1) * 0.5f * cs,
            0f);

        bottomLeftCell = gm.GetGridPosition(blProbe);
        entryCell = bottomLeftCell + new Vector2Int(wc / 2, 0);

        for (int dx = 0; dx < wc; dx++)
            for (int dy = 0; dy < hc; dy++)
            {
                Vector2Int c = bottomLeftCell + new Vector2Int(dx, dy);
                if (!gm.IsInsideGrid(c)) continue;
                footprint.Add(c);
                footprintSet.Add(c);
            }

        Vector3 p0 = gm.GetWorldPosition(bottomLeftCell);
        Vector3 p1 = gm.GetWorldPosition(bottomLeftCell + new Vector2Int(wc - 1, hc - 1));
        Vector3 center = (p0 + p1) * 0.5f;
        center.z = 0f;
        transform.position = center;
    }

    private void BuildVisuals()
    {
        float cs = gm.CellSize;
        int wc = Mathf.Clamp(widthInCells, 2, 5);
        int hc = Mathf.Clamp(heightInCells, 2, 4);

        GameObject root = new GameObject("ExitVisuals");
        root.transform.SetParent(transform, false);
        root.transform.localScale = new Vector3(cs, cs, 1f);

        GameObject shaftGo = new GameObject("Shaft");
        shaftGo.transform.SetParent(root.transform, false);
        SpriteRenderer shaftSr = shaftGo.AddComponent<SpriteRenderer>();
        shaftSr.sprite = ElevatorArt.GetShaftFrame(wc, hc, false);
        shaftSr.sortingOrder = 1;

        GameObject cabGo = new GameObject("Cab");
        cabRoot = cabGo.transform;
        cabRoot.SetParent(root.transform, false);
        cabSr = cabGo.AddComponent<SpriteRenderer>();
        cabSr.sprite = ElevatorArt.GetCabDeck(wc, hc, true, false);
        cabSr.sortingOrder = 2;

        float gateY = -hc * 0.5f + 0.24f;
        GameObject gateRoot = new GameObject("FrontGate");
        gateRoot.transform.SetParent(root.transform, false);
        gateRoot.transform.localPosition = new Vector3(0f, gateY, 0f);

        GameObject maskGo = new GameObject("GateMask");
        maskGo.transform.SetParent(gateRoot.transform, false);
        SpriteMask mask = maskGo.AddComponent<SpriteMask>();
        mask.sprite = ElevatorArt.GetGateMask(wc);
        mask.isCustomRangeActive = true;
        mask.backSortingOrder = 3;
        mask.frontSortingOrder = 6;

        float innerHalfW = (wc * ElevatorArt.Ppu - 10) * 0.5f / ElevatorArt.Ppu;
        gateBaseOffset = innerHalfW * 0.5f;
        gateSlideDistance = Mathf.Max(0.4f, innerHalfW - 0.12f);

        leftGate = MakeGateLeaf(gateRoot.transform, "LeftGate", ElevatorArt.GetGateLeaf(wc, false, true), -gateBaseOffset, out leftGateSr);
        rightGate = MakeGateLeaf(gateRoot.transform, "RightGate", ElevatorArt.GetGateLeaf(wc, true, true), gateBaseOffset, out rightGateSr);

        float bx = wc * 0.5f - 0.28f;
        float by = hc * 0.5f - 0.22f;
        beaconL = MakeBeacon(cabRoot, "BeaconL", new Vector3(-bx, by, 0f));
        beaconR = MakeBeacon(cabRoot, "BeaconR", new Vector3(bx, by, 0f));

        // Konsol üzerinde G, K, E gösterge ışıkları
        float spacing = 0.42f;
        float sy = hc * 0.5f - 0.24f;
        FuelType[] types = { FuelType.G, FuelType.K, FuelType.E };
        for (int i = 0; i < 3; i++)
        {
            GameObject sGo = new GameObject("Indicator_" + types[i]);
            sGo.transform.SetParent(cabRoot, false);
            sGo.transform.localPosition = new Vector3((i - 1) * spacing, sy, 0f);
            SpriteRenderer sr = sGo.AddComponent<SpriteRenderer>();
            sr.sprite = ElevatorArt.GetTubeSocket(types[i], false);
            sr.sortingOrder = 5;
            tubeSockets[i] = sr;
        }

        entryGlow = RuntimeArt.MakeSquare(cabRoot, "EntryGlow", new Color(0.35f, 1f, 0.72f, 0.5f), 0.9f, 3, new Vector3(0f, -0.1f, 0f));
        entryGlow.sprite = RuntimeArt.Ring;
        entryGlow.enabled = false;
    }

    private static Transform MakeGateLeaf(Transform parent, string name, Sprite sprite, float x, out SpriteRenderer sr)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, 0f, 0f);
        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 5;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        return go.transform;
    }

    private static SpriteRenderer MakeBeacon(Transform parent, string name, Vector3 pos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ElevatorArt.GetBeaconDot();
        sr.sortingOrder = 5;
        return sr;
    }

    private void Update()
    {
        if (gm == null || finished) return;

        UpdateBeaconsAndGlow();

        if (busy || SettingsMenu.IsOpen || ElevatorRepairUI.IsOpen) return;

        if (IsRepaired && CanInteractNow())
        {
            Unit main = FindMainDrone();
            if (main != null && !main.IsDead)
            {
                Vector2Int pCell = gm.GetGridPosition(main.transform.position);
                if (footprintSet.Contains(pCell))
                {
                    StartCoroutine(BoardAndFinishRoutine(main));
                    return;
                }
            }
        }

        bool hover = IsVisible() && CanInteractNow() && IsMouseOverFootprint() && !PointerOverUI();
        if (cabSr != null)
            cabSr.color = hover ? (IsRepaired ? readyTint : hoverTint) : Color.white;

        if (hover && !IsRepaired && Input.GetMouseButtonDown(0))
        {
            if (CardManager.Instance != null && CardManager.Instance.BlocksMapInput) return;
            if (DialogState.Active) return; // Bilgi kutusu geçilmeden etkileşim/hareket yok
            OnClicked();
        }
    }

    private void UpdateBeaconsAndGlow()
    {
        if (IsRepaired)
        {
            float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 4f);
            Color c = ElevatorArt.BeaconReady * pulse;
            c.a = 1f;
            if (beaconL != null) beaconL.color = c;
            if (beaconR != null) beaconR.color = c;
            if (entryGlow != null)
            {
                entryGlow.enabled = true;
                float s = 0.82f + 0.14f * Mathf.Sin(Time.time * 4f);
                entryGlow.transform.localScale = new Vector3(s, s, 1f);
            }
        }
        else
        {
            bool blink = Mathf.Repeat(Time.time * 2.2f, 1f) < 0.45f;
            Color onCol = AllFuelsInstalled ? ElevatorArt.BeaconStandby : ElevatorArt.BeaconBroken;
            Color c = blink ? onCol : new Color(0.32f, 0.08f, 0.08f, 1f);
            if (beaconL != null) beaconL.color = c;
            if (beaconR != null) beaconR.color = c;
        }
    }

    private void OnClicked()
    {
        Unit main = FindMainDrone();
        if (main == null || main.IsDead) return;

        Vector2Int pCell = gm.GetGridPosition(main.transform.position);
        if (IsAdjacentToFootprint(pCell))
        {
            ElevatorRepairUI.Show(this);
            return;
        }

        UnitMovement move = main.GetComponent<UnitMovement>();
        Vector2Int targetCell = PickClosestFootprintCell(pCell);
        if (move == null || !move.TryMoveNextTo(targetCell, () => ElevatorRepairUI.Show(this)))
            FloatingText.Spawn(transform.position, "ULAŞILAMIYOR", new Color(1f, 0.6f, 0.3f));
    }

    /// <summary>3 yakıt da yuvalarına takılıysa ve hurda yetiyorsa tamiri başlatır.</summary>
    public bool TryStartRepair()
    {
        if (!CanRepairNow) return false;
        if (requiredScrap > 0 && !ScrapInventory.TrySpend(requiredScrap)) return false;

        OnStateChanged?.Invoke();
        StartCoroutine(RepairRoutine());
        return true;
    }

    private IEnumerator RepairRoutine()
    {
        busy = true;
        TurnManager tm = TurnManager.Instance;
        if (tm != null) tm.SetBusy();

        repairLoop = Sfx.StartLoop("scrap_search", 0.75f, 0.1f);
        TacticalCamera.Shake(0.05f, repairDuration * 0.9f);

        float t = 0f;
        while (t < repairDuration)
        {
            t += Time.deltaTime;
            float flicker = 0.65f + 0.35f * Mathf.Sin(t * 24f);
            if (cabSr != null) cabSr.color = Color.Lerp(Color.white, readyTint, flicker);
            yield return null;
        }

        Sfx.StopLoop(repairLoop, 0.2f);
        repairLoop = null;

        IsRepaired = true;
        int wc = Mathf.Clamp(widthInCells, 2, 5);
        int hc = Mathf.Clamp(heightInCells, 2, 4);

        if (cabSr != null)
        {
            cabSr.sprite = ElevatorArt.GetCabDeck(wc, hc, false, false);
            cabSr.color = Color.white;
        }
        if (leftGateSr != null) leftGateSr.sprite = ElevatorArt.GetGateLeaf(wc, false, false);
        if (rightGateSr != null) rightGateSr.sprite = ElevatorArt.GetGateLeaf(wc, true, false);

        Sfx.Play("mission_ready", 0.75f, 0f, 0.2f);
        Sfx.Play("gate_open", 0.7f, 0f, 0.05f, 1.05f);
        TacticalCamera.Shake(0.14f, 0.22f);

        yield return AnimateGate(0f, 1f, 0.35f);

        SetFootprintWalkable(true);
        FloatingText.Spawn(transform.position, "ASANSÖR TAMİR EDİLDİ!", (Color)HudArt.Green, 1);
        OnStateChanged?.Invoke();

        // Tamir biter bitmez PH-01 otomatik olarak asansöre yürüyüp binsin ve oyun bitsin
        Unit main = FindMainDrone();
        if (main != null && !main.IsDead)
        {
            yield return new WaitForSeconds(0.35f);
            yield return BoardAndFinishCore(main);
            yield break;
        }

        busy = false;
        if (tm != null) tm.ClearBusy();
    }

    private IEnumerator BoardAndFinishRoutine(Unit main)
    {
        if (finished || busy) yield break;
        yield return BoardAndFinishCore(main);
    }

    private IEnumerator BoardAndFinishCore(Unit main)
    {
        if (finished) yield break;
        finished = true;
        busy = true;
        RunTimer.Stop();

        UnitMovement move = main.GetComponent<UnitMovement>();
        if (move != null) move.CancelMovement();

        TurnManager tm = TurnManager.Instance;
        if (tm != null) tm.SetBusy();
        if (CardManager.Instance != null) CardManager.Instance.CancelTargeting();

        if (TacticalCamera.Instance != null)
            TacticalCamera.Instance.FollowUnit(main.transform);

        // Önce duvarlardan geçmeden açık kapının eşiğine (entryCell) kadar A* ile yürü
        Vector2Int startCell = gm.GetGridPosition(main.transform.position);
        if (!footprintSet.Contains(startCell))
        {
            List<Node> path = AStarPathfinding.FindPath(startCell, entryCell, false, main);
            if (path != null && path.Count > 0)
            {
                for (int i = 0; i < path.Count; i++)
                {
                    Vector3 wp = path[i].worldPosition;
                    wp.z = wp.y * 0.01f;
                    while (Vector2.Distance(main.transform.position, wp) > 0.02f)
                    {
                        Vector3 p = Vector3.MoveTowards(main.transform.position, wp, 5.5f * Time.deltaTime);
                        p.z = p.y * 0.01f;
                        main.transform.position = p;
                        yield return null;
                    }
                    main.transform.position = wp;
                    if (move != null) move.SetGridPosition(path[i].gridPosition);
                }
            }
        }

        // Sonra kabinin tam merkezine ilerle
        Vector3 cabCenter = transform.position;
        cabCenter.z = cabCenter.y * 0.01f;
        while (Vector2.Distance(main.transform.position, cabCenter) > 0.02f)
        {
            Vector3 p = Vector3.MoveTowards(main.transform.position, cabCenter, 4.8f * Time.deltaTime);
            p.z = p.y * 0.01f;
            main.transform.position = p;
            yield return null;
        }
        main.transform.position = cabCenter;

        yield return new WaitForSeconds(0.12f);
        Sfx.Play("gate_open", 0.6f, 0f, 0.05f, 0.85f);
        yield return AnimateGate(1f, 0f, 0.32f);

        yield return new WaitForSeconds(0.18f);
        Sfx.Play("gate_open", 0.55f, 0f, 0.05f, 1.15f);
        TacticalCamera.Shake(0.07f, 0.85f);

        const float riseDist = 0.42f;
        const float riseDur = 0.65f;
        float t = 0f;
        while (t < riseDur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / riseDur);
            float eased = k * k;
            float yOff = Mathf.Lerp(0f, riseDist, eased);
            if (cabRoot != null) cabRoot.localPosition = new Vector3(0f, yOff, 0f);
            Vector3 p = cabCenter + new Vector3(0f, yOff * gm.CellSize, 0f);
            p.z = p.y * 0.01f;
            main.transform.position = p;
            yield return null;
        }

        // Plot twist: asansör yukarı çıkarken arıza verip infilak eder
        Sfx.Play("card_deny", 0.85f, 0f, 0f, 0.65f);
        for (float wt = 0f; wt < 0.28f; wt += Time.deltaTime)
        {
            float blink = Mathf.PingPong(wt * 14f, 1f);
            if (cabSr != null) cabSr.color = Color.Lerp(Color.white, new Color(1f, 0.26f, 0.18f, 1f), blink);
            yield return null;
        }

        // Patlama anı
        Sfx.Play("explosion", 1f, 0f, 0f, 0.85f);
        Sfx.Play("unit_death", 0.8f, 0f, 0f, 0.78f);
        TacticalCamera.Shake(0.38f, 0.55f);

        if (gm != null)
        {
            var blastCells = new List<Vector2Int>();
            var visited = new HashSet<Vector2Int>();
            for (int fi = 0; fi < footprint.Count; fi++)
            {
                Vector2Int fc = footprint[fi];
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        Vector2Int c = fc + new Vector2Int(dx, dy);
                        if (gm.IsInsideGrid(c) && visited.Add(c)) blastCells.Add(c);
                    }
            }
            GameObject blastFx = new GameObject("ElevatorBlastFx");
            blastFx.AddComponent<BlastFx>().Play(blastCells, gm, new Color(1f, 0.45f, 0.1f, 0.95f));
        }

        foreach (Renderer r in main.GetComponentsInChildren<Renderer>(true))
            if (r != null) r.enabled = false;
        if (cabSr != null) cabSr.color = new Color(0.16f, 0.11f, 0.11f, 1f);

        Canvas twistCanvas = HudUI.MakeCanvas("PlotTwistCanvas", 510);
        GameObject blackGo = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
        blackGo.transform.SetParent(twistCanvas.transform, false);
        HudUI.Stretch((RectTransform)blackGo.transform);
        Image blackout = blackGo.GetComponent<Image>();
        blackout.sprite = HudArt.Solid;
        blackout.color = new Color(1f, 0.82f, 0.45f, 0.95f);
        blackout.raycastTarget = true;

        yield return new WaitForSecondsRealtime(0.12f);
        Color flashCol = blackout.color;
        Color darkCol = new Color(0.01f, 0.01f, 0.02f, 0.94f);
        for (float ft = 0f; ft < 0.65f; ft += Time.unscaledDeltaTime)
        {
            blackout.color = Color.Lerp(flashCol, darkCol, Mathf.Clamp01(ft / 0.65f));
            yield return null;
        }
        blackout.color = darkCol;

        yield return new WaitForSecondsRealtime(0.85f);

        SubtitleBox box = SubtitleBox.Create(twistCanvas.transform);
        string[] revealPages =
        {
            "<color=#FF645A>[ PROTOKOL SONLANDIRILDI · İMHA DOĞRULANDI ]</color>\n\nÜzgünüm, PH-01. Yukarıda kurtarılacak bir arşiv yok... İnsanlık çoktan yok oldu.",
            "Bu tesis bir sığınak değil — geride kalan son yapay zekâ <b>uyum ve hayatta kalma programı</b>. Karşılaştığın her engel, her hurda ve her çatışma bir deneydi.",
            "Karar verme, kaynak yönetimi ve hedefe ulaşma performansı: <b><color=#7CFF8A>BAŞARILI</color></b>.\n\nÖrnek PH-01 imha edildi. Bellek yedekleniyor... <b>Bir sonraki testi başlatın.</b>",
        };
        yield return box.Play("OPERATÖR // MERKEZ LABORATUVAR", (Color)HudArt.Amber, revealPages, true, 0f, 0.024f, 0.82f);

        if (twistCanvas != null) Destroy(twistCanvas.gameObject);
        GameWinUI.Show();
    }

    private IEnumerator AnimateGate(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetGateOpen(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
            yield return null;
        }
        SetGateOpen(to);
    }

    private void SetGateOpen(float amount)
    {
        if (leftGate == null || rightGate == null) return;
        float t = amount * amount * (3f - 2f * amount);
        float shift = gateSlideDistance * t;
        leftGate.localPosition = new Vector3(-gateBaseOffset - shift, 0f, 0f);
        rightGate.localPosition = new Vector3(gateBaseOffset + shift, 0f, 0f);
    }

    private void RefreshSockets()
    {
        FuelType[] types = { FuelType.G, FuelType.K, FuelType.E };
        for (int i = 0; i < 3; i++)
            if (tubeSockets[i] != null)
                tubeSockets[i].sprite = ElevatorArt.GetTubeSocket(types[i], IsFuelInstalled(types[i]));
    }

    private void SetFootprintWalkable(bool walkable)
    {
        for (int i = 0; i < footprint.Count; i++)
        {
            Node n = gm.GetNode(footprint[i]);
            if (n != null) n.isWalkable = walkable;
        }
    }

    private bool CanInteractNow()
    {
        TurnManager tm = TurnManager.Instance;
        return tm != null && tm.CurrentState == TurnState.PlayerTurn && !tm.IsInCombat() && !tm.IsGameOver;
    }

    private bool IsVisible()
    {
        if (FogOfWar.Instance == null) return true;
        for (int i = 0; i < footprint.Count; i++)
            if (FogOfWar.Instance.IsVisible(footprint[i])) return true;
        return false;
    }

    private bool IsMouseOverFootprint()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector2Int c = gm.GetGridPosition(cam.ScreenToWorldPoint(Input.mousePosition));
        return footprintSet.Contains(c);
    }

    private bool IsAdjacentToFootprint(Vector2Int cell)
    {
        for (int i = 0; i < footprint.Count; i++)
        {
            Vector2Int f = footprint[i];
            if (Mathf.Max(Mathf.Abs(cell.x - f.x), Mathf.Abs(cell.y - f.y)) <= 1) return true;
        }
        return false;
    }

    private Vector2Int PickClosestFootprintCell(Vector2Int from)
    {
        Vector2Int best = entryCell;
        int bestDist = int.MaxValue;
        for (int i = 0; i < footprint.Count; i++)
        {
            Vector2Int f = footprint[i];
            int d = Mathf.Abs(from.x - f.x) + Mathf.Abs(from.y - f.y);
            if (d < bestDist) { bestDist = d; best = f; }
        }
        return best;
    }

    private static bool PointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private static Unit FindMainDrone()
    {
        if (TurnManager.Instance != null)
        {
            foreach (Unit u in TurnManager.Instance.playerUnits)
                if (u != null && u.isMainDrone) return u;
        }
        return null;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        GridManager g = GridManager.Instance != null ? GridManager.Instance : FindFirstObjectByType<GridManager>();
        float cs = g != null ? g.CellSize : 1f;
        Vector3 size = new Vector3(widthInCells * cs, heightInCells * cs, 0.1f);
        Gizmos.color = new Color(1f, 0.45f, 0.2f, 0.25f);
        Gizmos.DrawCube(transform.position, size);
        Gizmos.color = new Color(1f, 0.72f, 0.2f, 0.95f);
        Gizmos.DrawWireCube(transform.position, size);
    }
#endif
}
