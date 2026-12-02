using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Yakıt yuvasının sahnedeki görevini belirler.
/// Auto: "Elevators" objesinin altındaysa Asansör yuvası, değilse Kapı/Harita yuvası olarak çalışır.
/// </summary>
public enum FuseSocketRole
{
    Auto = 0,
    Elevator = 1,
    Door = 2
}

/// <summary>
/// Duvarın içine gömülü fiziksel yakıt (fuse) takma/alma mekanizması.
/// - Asansör yanında: Çıkış asansörünün 3 yakıtından birini tutar.
/// - Kapı yanında: Bitişiğindeki kapıya güç verir (yakıt takılıysa kapı çalışır, değilse kapalı kalır).
/// - Dolu başlayan yuvalar (startsInstalled = true): Oyuncu yakıtı bu yuvadan tıklayıp eline alabilir.
/// </summary>
[ExecuteAlways]
public class FuelFuseSocket : MonoBehaviour
{
    public static readonly List<FuelFuseSocket> All = new List<FuelFuseSocket>();
    public static event Action<FuelFuseSocket> OnAnyChanged;

    private const string EditorPreviewName = "_SocketEditorPreview";

    [Header("Yakıt Yuvası Ayarları")]
    [Tooltip("Bu mekanizmanın kabul ettiği (veya içinde hazır bulunan) yakıt rengi.")]
    public FuelType fuelType = FuelType.G;

    [Tooltip("Açık: yuva oyun başında içinde yakıt takılı olarak başlar (oyuncu tıklayıp alabilir).")]
    public bool startsInstalled = false;

    [Tooltip("Auto: Elevators altındaysa asansör yuvası, diğer yerlerde kapı/harita yuvası olur.")]
    public FuseSocketRole socketRole = FuseSocketRole.Auto;

    [Header("Takılıyken Yanıp Sönme")]
    [Tooltip("Yakıt takılıyken yuva kendi renginde yanıp söner.")]
    public bool installedBlink = true;
    [Tooltip("Saniyedeki yanıp sönme sayısı.")]
    [Range(0.2f, 6f)] public float blinkSpeed = 1.5f;
    [Tooltip("Yanıkken yuvanın ne kadar renge boyanacağı (0 = hiç, 1 = tamamen yakıt rengi).")]
    [Range(0f, 1f)] public float blinkStrength = 0.6f;
    [Tooltip("Yakıt takıldığı an yapılan hızlı parlama süresi (saniye).")]
    [Range(0f, 3f)] public float insertFlashTime = 1.0f;

    public Vector2Int Cell { get; private set; }
    public bool IsInstalled { get; private set; }
    public bool HasResolvedCell { get; private set; }

    public bool IsElevatorSocket
    {
        get
        {
            if (socketRole == FuseSocketRole.Elevator) return true;
            if (socketRole == FuseSocketRole.Door) return false;
            return transform.parent != null && transform.parent.name == "Elevators";
        }
    }

    public bool IsLocked => IsElevatorSocket && ExitElevator.Instance != null &&
                            (ExitElevator.Instance.IsRepaired || ExitElevator.Instance.IsBusy);
    public bool CanToggleNow => !IsLocked;

    private GridManager gm;
    private SpriteRenderer pedestalSr;
    private SpriteRenderer fuelModelSr;
    private SpriteRenderer glowSr;
    private SpriteRenderer conduitSr;

    // Edit Mode görsel önizleme (kaydedilmez)
    private GameObject editorPreviewRoot;
    private bool editorPreviewDirty;
    private float insertFlashUntil;

    public static bool HasAnyElevatorSocket()
    {
        for (int i = 0; i < All.Count; i++)
        {
            FuelFuseSocket s = All[i];
            if (s != null && s.IsElevatorSocket) return true;
        }
        return false;
    }

    public static bool IsElevatorTypeInstalled(FuelType type)
    {
        for (int i = 0; i < All.Count; i++)
        {
            FuelFuseSocket s = All[i];
            if (s != null && s.IsElevatorSocket && s.fuelType == type && s.IsInstalled) return true;
        }
        return false;
    }

    public static bool IsTypeInstalled(FuelType type) => IsElevatorTypeInstalled(type);

    public static FuelFuseSocket FindAt(Vector2Int cell)
    {
        for (int i = 0; i < All.Count; i++)
        {
            FuelFuseSocket s = All[i];
            if (s != null && s.HasResolvedCell && s.Cell == cell) return s;
        }
        return null;
    }

    public Vector2Int GetResolvedCell(GridManager grid)
    {
        if (HasResolvedCell) return Cell;
        if (grid != null) return grid.GetGridPosition(transform.position);
        return new Vector2Int(Mathf.FloorToInt(transform.position.x), Mathf.FloorToInt(transform.position.y));
    }

    public void Configure(Vector3 worldPos, FuelType type, FuseSocketRole role = FuseSocketRole.Auto, bool installedAtStart = false)
    {
        fuelType = type;
        socketRole = role;
        startsInstalled = installedAtStart;
        transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
        editorPreviewDirty = true;
    }

    private void Awake()
    {
        if (Application.isPlaying)
        {
            IsInstalled = startsInstalled;
        }
    }

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            DestroyEditorPreview();
            if (!All.Contains(this)) All.Add(this);
        }
        else
        {
            editorPreviewDirty = true;
        }
    }

    private void OnDisable()
    {
        if (Application.isPlaying)
        {
            All.Remove(this);
        }
        else
        {
            DestroyEditorPreview();
        }
    }

    private void OnDestroy()
    {
        All.Remove(this);
        DestroyEditorPreview();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
            editorPreviewDirty = true;
    }

    private void Start()
    {
        if (!Application.isPlaying)
        {
            RefreshEditorPreview();
            return;
        }

        DestroyEditorPreview();
        gm = GridManager.Instance;
        if (gm == null) { enabled = false; return; }

        IsInstalled = startsInstalled;
        Cell = gm.GetGridPosition(transform.position);
        HasResolvedCell = true;
        transform.position = gm.GetWorldPosition(Cell);

        Node n = gm.GetNode(Cell);
        if (n != null) n.isWalkable = false;

        BuildVisuals();
        RefreshVisuals();

        if (!IsElevatorSocket)
            StartCoroutine(ConnectDoorConduitDeferred());

        OnAnyChanged?.Invoke(this);
    }

    private void BuildVisuals()
    {
        float cs = gm.CellSize;
        Color col = FuelInventory.GetColor(fuelType);

        // 1) Duvar içine gömülü zırhlı yakıt yuvası
        GameObject pedGo = new GameObject("WallSocketPanel");
        pedGo.transform.SetParent(transform, false);
        pedGo.transform.localScale = new Vector3(cs, cs, 1f);
        pedestalSr = pedGo.AddComponent<SpriteRenderer>();
        pedestalSr.sprite = ElevatorArt.GetFusePedestal(fuelType, IsInstalled);
        pedestalSr.sortingOrder = 6;

        // 2) Takılınca hazne içinde parlayan özel yakıt modeli
        GameObject fuelGo = new GameObject("InstalledFuel");
        fuelGo.transform.SetParent(transform, false);
        fuelGo.transform.localScale = new Vector3(cs * 0.62f, cs * 0.62f, 1f);
        fuelModelSr = fuelGo.AddComponent<SpriteRenderer>();
        fuelModelSr.sprite = ElevatorArt.GetFuelModel(fuelType);
        fuelModelSr.sortingOrder = 7;
        fuelModelSr.enabled = IsInstalled;

        // 3) Enerji halkası (elimizde bu yakıt varsa veya takılıysa parlar)
        glowSr = RuntimeArt.MakeSquare(transform, "SocketGlow", new Color(col.r, col.g, col.b, 0.25f), cs * 0.96f, 5, transform.position);
        glowSr.sprite = RuntimeArt.Ring;
        glowSr.enabled = false;

        // 4) Asansör yuvaları için duvar içinden sola (komşu yuvaya / çıkış asansörüne) giden güç hattı
        if (IsElevatorSocket)
        {
            bool hasLeftSocket = HasNeighborElevatorSocketLeft(cs);
            bool leftIsWallPillar = !hasLeftSocket && gm.IsWall(Cell + Vector2Int.left);
            float conduitSpan = leftIsWallPillar ? 1.55f : 0.55f;
            GameObject condGo = new GameObject("WallPowerConduit");
            condGo.transform.SetParent(transform, false);
            condGo.transform.localPosition = new Vector3(-cs * (leftIsWallPillar ? 1.0f : 0.5f), 0f, 0f);
            condGo.transform.localScale = new Vector3(cs * conduitSpan, cs * 0.12f, 1f);
            conduitSr = condGo.AddComponent<SpriteRenderer>();
            conduitSr.sprite = RuntimeArt.Square;
            conduitSr.color = new Color(0.14f, 0.2f, 0.25f, 0.85f);
            conduitSr.sortingOrder = 5;
        }
    }

    private IEnumerator ConnectDoorConduitDeferred()
    {
        yield return null;
        if (gm == null || conduitSr != null) yield break;

        // Bitişiğimizde bir AutoDoor varsa ona doğru kısa bir güç kablosu çiz
        Vector3 bestDoorCellPos = Vector3.zero;
        float bestDist = float.MaxValue;
        bool found = false;

        for (int i = 0; i < AutoDoor.All.Count; i++)
        {
            AutoDoor door = AutoDoor.All[i];
            if (door == null || !door.IsLinkedToSocket(this)) continue;

            for (int c = 0; c < door.Cells.Count; c++)
            {
                Vector3 wp = gm.GetWorldPosition(door.Cells[c]);
                float d = Vector2.Distance(transform.position, wp);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestDoorCellPos = wp;
                    found = true;
                }
            }
        }

        if (!found) yield break;

        float cs = gm.CellSize;
        Vector2 delta = (Vector2)(bestDoorCellPos - transform.position);
        float len = Mathf.Max(0.2f, delta.magnitude * 0.6f);
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        GameObject condGo = new GameObject("DoorPowerConduit");
        condGo.transform.SetParent(transform, false);
        condGo.transform.localPosition = (Vector3)(delta.normalized * (len * 0.5f));
        condGo.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        condGo.transform.localScale = new Vector3(len, cs * 0.12f, 1f);
        conduitSr = condGo.AddComponent<SpriteRenderer>();
        conduitSr.sprite = RuntimeArt.Square;
        conduitSr.sortingOrder = 5;
        RefreshVisuals();
    }

    private bool HasNeighborElevatorSocketLeft(float cs)
    {
        Vector3 leftPos = transform.position + Vector3.left * cs;
        for (int i = 0; i < All.Count; i++)
        {
            FuelFuseSocket s = All[i];
            if (s != null && s != this && s.IsElevatorSocket && Vector2.Distance(s.transform.position, leftPos) < cs * 0.45f)
                return true;
        }
        return false;
    }

    public bool IsVisibleToPlayer()
    {
        if (FogOfWar.Instance == null) return true;
        if (!HasResolvedCell) return true;

        // Duvar hangi yönde olursa olsun (kuzey/güney/doğu/batı/köşe), bitişik zemin görülüyorsa yuva da görünür
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (FogOfWar.Instance.IsVisible(Cell + new Vector2Int(dx, dy)))
                    return true;
        return false;
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            if (editorPreviewDirty) RefreshEditorPreview();
            return;
        }

        if (gm == null) return;

        bool visible = IsVisibleToPlayer();
        Color col = FuelInventory.GetColor(fuelType);
        bool hasInBag = !IsInstalled && FuelInventory.Has(fuelType);

        if (glowSr != null)
        {
            bool showGlow = visible && (IsInstalled || hasInBag);
            glowSr.enabled = showGlow;
            if (showGlow)
            {
                float alpha;
                if (IsInstalled && installedBlink)
                    alpha = Mathf.Lerp(0.05f, 0.75f, InstalledBlink01());
                else
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * (hasInBag ? 5.5f : 2.5f));
                    alpha = IsInstalled ? Mathf.Lerp(0.16f, 0.30f, pulse) : Mathf.Lerp(0.22f, 0.55f, pulse);
                }
                glowSr.color = new Color(col.r, col.g, col.b, alpha);
            }
        }

        if (SettingsMenu.IsOpen || ElevatorRepairUI.IsOpen) return;

        bool usable = visible && CanInteractNow() && CanToggleNow;
        bool hover = usable && IsMouseOverCell() && !PointerOverUI();

        if (pedestalSr != null)
        {
            if (hover) pedestalSr.color = Color.Lerp(Color.white, col, 0.35f);
            else if (IsInstalled && installedBlink && visible)
                pedestalSr.color = Color.Lerp(Color.white, col, InstalledBlink01() * blinkStrength);
            else if (hasInBag)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f);
                pedestalSr.color = Color.Lerp(Color.white, col, p * 0.25f);
            }
            else pedestalSr.color = Color.white;
        }

        if (hover && Input.GetMouseButtonDown(0))
        {
            if (CardManager.Instance != null && CardManager.Instance.BlocksMapInput) return;
            if (DialogState.Active) return; // Bilgi kutusu geçilmeden etkileşim/hareket yok
            OnClicked();
        }
    }

    private void OnClicked()
    {
        Unit main = FindMainDrone();
        if (main == null || main.IsDead) return;

        Vector2Int pCell = gm.GetGridPosition(main.transform.position);
        if (Mathf.Max(Mathf.Abs(pCell.x - Cell.x), Mathf.Abs(pCell.y - Cell.y)) <= 1)
        {
            TryInteract();
            return;
        }

        UnitMovement move = main.GetComponent<UnitMovement>();
        if (move == null || !move.TryMoveNextTo(Cell, TryInteract))
            FloatingText.Spawn(transform.position, "ULAŞILAMIYOR", new Color(1f, 0.6f, 0.3f));
    }

    private void TryInteract()
    {
        Color col = FuelInventory.GetColor(fuelType);
        string label = FuelInventory.DisplayName(fuelType).ToUpper();

        if (IsLocked)
        {
            Sfx.Play("ui_click", 0.45f);
            FloatingText.Spawn(transform.position, "KİLİTLİ", col, 1);
            return;
        }

        // Takılı yakıta tıklayınca çıkarıp envantere al
        if (IsInstalled)
        {
            if (FuelInventory.Has(fuelType))
            {
                Sfx.Play("card_deny", 0.6f);
                FloatingText.Spawn(transform.position, "ÇANTADA ZATEN VAR", col, 1);
                return;
            }

            IsInstalled = false;
            FuelInventory.Add(fuelType);
            RefreshVisuals();
            Sfx.Play("gate_open", 0.42f, 0.02f, 0.05f, 0.85f);
            Sfx.Play("ui_click", 0.55f);
            FloatingText.Spawn(transform.position, label + " ALINDI", col, 1);

            OnAnyChanged?.Invoke(this);
            if (IsElevatorSocket && ExitElevator.Instance != null) ExitElevator.Instance.NotifySocketUpdated();
            return;
        }

        if (!FuelInventory.Has(fuelType))
        {
            Sfx.Play("card_deny", 0.6f);
            FloatingText.Spawn(transform.position, label + " GEREKLİ", col, 1);
            return;
        }

        if (!FuelInventory.TryConsume(fuelType)) return;

        IsInstalled = true;
        insertFlashUntil = Time.time + insertFlashTime;
        RefreshVisuals();
        Sfx.Play("cpu_restore", 0.8f, 0.02f, 0.05f, 1.05f);
        Sfx.Play("gate_open", 0.4f, 0.02f, 0.05f, 1.35f);
        TacticalCamera.Shake(0.08f, 0.14f);
        FloatingText.Spawn(transform.position, label + " TAKILDI!", col, 1);

        OnAnyChanged?.Invoke(this);
        if (IsElevatorSocket && ExitElevator.Instance != null) ExitElevator.Instance.NotifySocketUpdated();
    }

    /// <summary>Takılı yuvanın yanıp sönme değeri (0 = sönük, 1 = tam yanık). Takıldığı an kısa süre hızlı çakar.</summary>
    private float InstalledBlink01()
    {
        bool flashing = Time.time < insertFlashUntil;
        float speed = flashing ? Mathf.Max(blinkSpeed, 1f) * 4f : blinkSpeed;
        float s = Mathf.Sin(Time.time * speed * Mathf.PI * 2f);
        // Yumuşak sinüs yerine belirgin "yan-sön": değeri kenarlara doğru sıkıştır.
        return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(s * 1.6f * 0.5f + 0.5f));
    }

    private void RefreshVisuals()
    {
        Color col = FuelInventory.GetColor(fuelType);
        if (pedestalSr != null) pedestalSr.sprite = ElevatorArt.GetFusePedestal(fuelType, IsInstalled);
        if (fuelModelSr != null) fuelModelSr.enabled = IsInstalled;
        if (conduitSr != null)
            conduitSr.color = IsInstalled ? col : new Color(0.14f, 0.2f, 0.25f, 0.85f);
    }

    // ------------------------------------------------------------------ Edit Mode Canlı Önizleme

    private void RefreshEditorPreview()
    {
        editorPreviewDirty = false;
        if (Application.isPlaying) return;
        if (!gameObject.scene.IsValid()) return;

        DestroyEditorPreview();

        GridManager g = GridManager.Instance != null ? GridManager.Instance : FindFirstObjectByType<GridManager>();
        float cs = g != null ? g.CellSize : 1f;

        editorPreviewRoot = new GameObject(EditorPreviewName);
        editorPreviewRoot.hideFlags = HideFlags.DontSave;
        editorPreviewRoot.transform.SetParent(transform, false);
        editorPreviewRoot.transform.localPosition = Vector3.zero;

        GameObject pedGo = new GameObject("PreviewPanel");
        pedGo.hideFlags = HideFlags.DontSave;
        pedGo.transform.SetParent(editorPreviewRoot.transform, false);
        pedGo.transform.localScale = new Vector3(cs, cs, 1f);
        SpriteRenderer ped = pedGo.AddComponent<SpriteRenderer>();
        ped.sprite = ElevatorArt.GetFusePedestal(fuelType, startsInstalled);
        ped.sortingOrder = 6;

        if (startsInstalled)
        {
            GameObject fuelGo = new GameObject("PreviewFuel");
            fuelGo.hideFlags = HideFlags.DontSave;
            fuelGo.transform.SetParent(editorPreviewRoot.transform, false);
            fuelGo.transform.localScale = new Vector3(cs * 0.62f, cs * 0.62f, 1f);
            SpriteRenderer fuel = fuelGo.AddComponent<SpriteRenderer>();
            fuel.sprite = ElevatorArt.GetFuelModel(fuelType);
            fuel.sortingOrder = 7;
        }
    }

    private void DestroyEditorPreview()
    {
        if (editorPreviewRoot != null)
        {
            if (Application.isPlaying) Destroy(editorPreviewRoot);
            else DestroyImmediate(editorPreviewRoot);
            editorPreviewRoot = null;
        }

        // Eski kalıntı önizleme objelerini de temizle
        Transform leftover = transform.Find(EditorPreviewName);
        if (leftover != null)
        {
            if (Application.isPlaying) Destroy(leftover.gameObject);
            else DestroyImmediate(leftover.gameObject);
        }
    }

    private bool CanInteractNow()
    {
        TurnManager tm = TurnManager.Instance;
        return tm != null && tm.CurrentState == TurnState.PlayerTurn && !tm.IsInCombat() && !tm.IsGameOver;
    }

    private bool IsMouseOverCell()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        Vector2Int c = gm.GetGridPosition(cam.ScreenToWorldPoint(Input.mousePosition));
        return c == Cell;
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
        Color col = FuelInventory.GetColor(fuelType);
        bool filled = Application.isPlaying ? IsInstalled : startsInstalled;
        Gizmos.color = new Color(col.r, col.g, col.b, filled ? 0.32f : 0.14f);
        Gizmos.DrawCube(transform.position, new Vector3(0.76f, 0.76f, 0.1f));
        Gizmos.color = col;
        Gizmos.DrawWireCube(transform.position, new Vector3(0.84f, 0.84f, 0.1f));
        if (filled)
        {
            Gizmos.color = Color.Lerp(col, Color.white, 0.45f);
            Gizmos.DrawCube(transform.position, new Vector3(0.32f, 0.32f, 0.1f));
        }
    }
#endif
}
