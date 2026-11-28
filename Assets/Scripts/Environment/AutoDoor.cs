using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Otomatik sürgülü kapı: yaklaşınca iki yana kayarak açılır, uzaklaşınca kapanır.
/// - Kapının bitişiğinde bir FuelFuseSocket yoksa her zaman normal çalışır.
/// - Kapının bitişiğinde bir (veya daha fazla) FuelFuseSocket varsa, bitişik yuvada yakıt takılıyken
///   normal açılıp kapanır; yakıt yoksa (veya çıkarılırsa) kapalı ve geçilmez kalır.
/// </summary>
[ExecuteAlways]
public class AutoDoor : MonoBehaviour
{
    public static readonly List<AutoDoor> All = new List<AutoDoor>();

    private const string EditorPreviewName = "_DoorEditorPreview";

    [Header("Kapı Boyutu ve Yönü")]
    [Tooltip("Kapının kaç kare genişliğinde olduğu (MainLevel koridorları genelde 3 karedir).")]
    [Range(1, 6)] public int widthInCells = 3;
    [Tooltip("Kapalı = yatay kapı (kuzey-güney geçişi). Açık = dikey kapı (doğu-batı geçişi).")]
    public bool isVertical = false;
    [Tooltip("Kapının renk teması (Standart, Yeşil, Kırmızı veya Mavi).")]
    public DoorColorTheme colorTheme = DoorColorTheme.Standard;

    [Header("Otomatik Açılma / Kapanma")]
    [Tooltip("Bir birim kapıya bu mesafeye (dünya birimi) yaklaşınca kapı açılır.")]
    [Min(0.5f)] public float openDistance = 2.35f;
    [Tooltip("Tüm birimler bu mesafeden uzağa gidince kapı kapanır (openDistance'tan büyük olmalı).")]
    [Min(0.8f)] public float closeDistance = 3.0f;
    [Tooltip("Kanatların tam açılıp kapanma süresi (saniye).")]
    [Min(0.05f)] public float slideDuration = 0.24f;
    [Tooltip("Uzaklaştıktan sonra kapanmaya başlamadan önce kısa bekleme (saniye).")]
    [Min(0f)] public float closeDelay = 0.25f;

    [Header("Oynanış")]
    [Tooltip("Açık: kapalıyken görüş (Fog of War) ve ateş hattını keser.")]
    public bool blockSightWhenClosed = true;
    [Tooltip("Açık: uyanmış düşman drone'ları da yaklaşınca kapıyı açabilir.")]
    public bool enemiesCanOpen = true;
    [Tooltip("Açık: kapı kilitli başlar (yaklaşılınca açılmaz ve geçilemez; SetLocked(false) ile açılır).")]
    public bool startLocked = false;
    [Tooltip("Kapı karelerinden en fazla kaç kare uzaklıktaki (bitişik) FuelFuseSocket'ler bu kapıyı kontrol eder.")]
    [Range(1, 3)] public int fuseSearchRadius = 1;

    private readonly List<Vector2Int> cells = new List<Vector2Int>();
    private readonly List<Vector3> cellWorldPositions = new List<Vector3>();
    private readonly List<FuelFuseSocket> linkedSockets = new List<FuelFuseSocket>();

    public IReadOnlyList<Vector2Int> Cells => cells;
    public bool IsOpen => targetOpen;
    public bool IsLocked => manualLocked || fuseLocked;
    public bool IsFuseLocked => fuseLocked;
    public bool HasAdjacentFuseSocket => linkedSockets.Count > 0;

    private GridManager gm;
    private Transform visualRoot;
    private Transform leftLeaf;
    private Transform rightLeaf;
    private SpriteRenderer trackSr;
    private SpriteRenderer leftLeafSr;
    private SpriteRenderer rightLeafSr;
    private SpriteRenderer leftLed;
    private SpriteRenderer rightLed;

    private bool initialized;
    private bool manualLocked;
    private bool fuseLocked;
    private bool pendingCloseAfterClear;
    private bool targetOpen;
    private bool sightBlocked;
    private float openAmount;       // 0 = tam kapalı, 1 = tam açık
    private float closeTimer;
    private float leafBaseOffset;
    private float leafSlideDistance;

    // Edit Mode canlı önizleme (kaydedilmez)
    private GameObject editorPreviewRoot;
    private bool editorPreviewDirty;

    public bool IsLinkedToSocket(FuelFuseSocket socket) => socket != null && linkedSockets.Contains(socket);

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            DestroyEditorPreview();
            if (!All.Contains(this)) All.Add(this);
            FuelFuseSocket.OnAnyChanged -= OnAnySocketChanged;
            FuelFuseSocket.OnAnyChanged += OnAnySocketChanged;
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
            FuelFuseSocket.OnAnyChanged -= OnAnySocketChanged;
        }
        else
        {
            DestroyEditorPreview();
        }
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
        if (gm == null)
        {
            enabled = false;
            return;
        }

        ResolveCells();
        manualLocked = startLocked;
        RefreshFuseLinks(false);
        BuildVisuals();

        // Başlangıçta kilitli değilse ve yanında birim varsa açık, yoksa kapalı başla.
        bool startOpen = !IsLocked && HasUnitWithin(openDistance);
        targetOpen = startOpen;
        openAmount = startOpen ? 1f : 0f;
        ApplySlideVisuals();
        SetCellsWalkable(!IsLocked);
        SetSightBlocked(!startOpen);
        initialized = true;

        // Tüm FuelFuseSocket'lerin Start()'ı tamamlandıktan sonra bağlantıları bir kez daha eşitle
        StartCoroutine(DeferredFuseSync());
    }

    private IEnumerator DeferredFuseSync()
    {
        yield return null;
        if (!initialized) yield break;
        RefreshFuseLinks(false);
    }

    private void OnDestroy()
    {
        All.Remove(this);
        FuelFuseSocket.OnAnyChanged -= OnAnySocketChanged;
        DestroyEditorPreview();
        if (initialized && IsLocked) SetCellsWalkable(true);
        if (initialized && sightBlocked) SetSightBlocked(false);
    }

    /// <summary>Editor aracı veya runtime kurucu tarafından kapıyı konumlandırır.</summary>
    public void Configure(Vector3 worldCenter, int width, bool vertical, bool locked = false, DoorColorTheme theme = DoorColorTheme.Standard)
    {
        widthInCells = Mathf.Clamp(width, 1, 6);
        isVertical = vertical;
        startLocked = locked;
        manualLocked = locked;
        colorTheme = theme;
        transform.position = new Vector3(worldCenter.x, worldCenter.y, 0f);
        editorPreviewDirty = true;
    }

    /// <summary>Kapının renk temasını çalışma anında veya editörde değiştirip görsellerini anında yeniler.</summary>
    public void SetColorTheme(DoorColorTheme theme)
    {
        colorTheme = theme;
        if (!Application.isPlaying)
        {
            editorPreviewDirty = true;
            RefreshEditorPreview();
            return;
        }
        if (!initialized) return;
        int w = Mathf.Max(1, cells.Count);
        if (trackSr != null) trackSr.sprite = DoorArt.GetTrack(w, colorTheme);
        RefreshLeafPowerArt();
        ApplySlideVisuals();
    }

    /// <summary>Kapıyı manuel kilitler (geçilmez + kırmızı LED) veya kilidini açar (Tutorial vb. için).</summary>
    public void SetLocked(bool locked)
    {
        startLocked = locked;
        if (manualLocked == locked && initialized) return;
        manualLocked = locked;
        ApplyLockState(false);
    }

    private void OnAnySocketChanged(FuelFuseSocket changed)
    {
        if (!initialized) return;
        RefreshFuseLinks(true);
    }

    /// <summary>Bitişik yakıt yuvalarını tarar: yuva yoksa her zaman çalışır, yuva varsa hepsi takılıyken çalışır.</summary>
    public void RefreshFuseLinks(bool fromRuntimeToggle)
    {
        if (gm == null) return;

        linkedSockets.Clear();
        int radius = Mathf.Clamp(fuseSearchRadius, 1, 3);

        for (int i = 0; i < FuelFuseSocket.All.Count; i++)
        {
            FuelFuseSocket sock = FuelFuseSocket.All[i];
            if (sock == null || sock.IsElevatorSocket) continue;

            Vector2Int sc = sock.GetResolvedCell(gm);
            if (IsCellAdjacentToDoor(sc, radius))
                linkedSockets.Add(sock);
        }

        bool newFuseLocked = false;
        if (linkedSockets.Count > 0)
        {
            bool allInstalled = true;
            for (int i = 0; i < linkedSockets.Count; i++)
            {
                if (!linkedSockets[i].IsInstalled)
                {
                    allInstalled = false;
                    break;
                }
            }
            newFuseLocked = !allInstalled;
        }

        bool changed = fuseLocked != newFuseLocked;
        fuseLocked = newFuseLocked;

        if (!initialized) return;

        if (changed)
        {
            RefreshLeafPowerArt();
            ApplyLockState(fromRuntimeToggle);
        }
        else
        {
            ApplySlideVisuals();
        }
    }

    private bool IsCellAdjacentToDoor(Vector2Int cell, int radius)
    {
        for (int i = 0; i < cells.Count; i++)
        {
            Vector2Int c = cells[i];
            if (Mathf.Max(Mathf.Abs(cell.x - c.x), Mathf.Abs(cell.y - c.y)) <= radius)
                return true;
        }
        return false;
    }

    private void ApplyLockState(bool announcePowerChange)
    {
        if (!initialized) return;

        if (IsLocked)
        {
            // Bir birim tam kapı karesinin üstündeyse üstüne kapanma — çıkmasını bekle
            if (HasUnitOnDoorCells())
            {
                pendingCloseAfterClear = true;
            }
            else
            {
                pendingCloseAfterClear = false;
                SetCellsWalkable(false);
                closeTimer = 0f;
                SetTargetOpen(false);
                if (openAmount <= 0.15f) SetSightBlocked(true);
            }

            if (announcePowerChange && fuseLocked && IsVisibleToPlayer())
                FloatingText.Spawn(transform.position, "KAPI GÜCÜ KESİLDİ", new Color(1f, 0.55f, 0.35f), 1);
        }
        else
        {
            pendingCloseAfterClear = false;
            SetCellsWalkable(true);
            if (HasUnitWithin(openDistance))
            {
                closeTimer = 0f;
                SetTargetOpen(true);
            }

            if (announcePowerChange && HasAdjacentFuseSocket && IsVisibleToPlayer())
                FloatingText.Spawn(transform.position, "KAPI AKTİF", DoorArt.GetThemeAccentColor(colorTheme), 1);
        }

        ApplySlideVisuals();
    }

    private void ResolveCells()
    {
        cells.Clear();
        cellWorldPositions.Clear();

        float cs = gm.CellSize;
        int w = Mathf.Clamp(widthInCells, 1, 6);
        float halfSpan = (w - 1) * 0.5f * cs;

        Vector3 startProbe = isVertical
            ? new Vector3(transform.position.x, transform.position.y - halfSpan, 0f)
            : new Vector3(transform.position.x - halfSpan, transform.position.y, 0f);

        Vector2Int origin = gm.GetGridPosition(startProbe);
        Vector2Int step = isVertical ? Vector2Int.up : Vector2Int.right;

        for (int i = 0; i < w; i++)
        {
            Vector2Int c = origin + step * i;
            if (!gm.IsInsideGrid(c)) continue;
            cells.Add(c);
            cellWorldPositions.Add(gm.GetWorldPosition(c));
        }

        if (cells.Count > 0)
        {
            Vector3 center = (cellWorldPositions[0] + cellWorldPositions[cellWorldPositions.Count - 1]) * 0.5f;
            center.z = 0f;
            transform.position = center;
        }
    }

    private void BuildVisuals()
    {
        float cs = gm.CellSize;
        int w = Mathf.Max(1, cells.Count);
        bool powered = !fuseLocked;

        GameObject rootGo = new GameObject("DoorVisuals");
        visualRoot = rootGo.transform;
        visualRoot.SetParent(transform, false);
        visualRoot.localPosition = Vector3.zero;
        visualRoot.localRotation = Quaternion.Euler(0f, 0f, isVertical ? 90f : 0f);
        visualRoot.localScale = new Vector3(cs, cs, 1f);

        // 1) Zemin rayı ve iki yandaki söve cepleri (birimlerin altında)
        GameObject trackGo = new GameObject("Track");
        trackGo.transform.SetParent(visualRoot, false);
        trackSr = trackGo.AddComponent<SpriteRenderer>();
        trackSr.sprite = DoorArt.GetTrack(w, colorTheme);
        trackSr.sortingOrder = 1;

        // 2) Maske: kanatlar açılırken söve ceplerinin dışına taşmasın
        GameObject maskGo = new GameObject("Mask");
        maskGo.transform.SetParent(visualRoot, false);
        SpriteMask mask = maskGo.AddComponent<SpriteMask>();
        mask.sprite = DoorArt.GetMask(w);
        mask.isCustomRangeActive = true;
        mask.backSortingOrder = 2;
        mask.frontSortingOrder = 6;

        // 3) Sol ve sağ sürgülü kanatlar
        leafBaseOffset = w * 0.25f;
        leafSlideDistance = Mathf.Max(0.40f, w * 0.5f - 0.22f);

        leftLeaf = CreateLeaf("LeftLeaf", DoorArt.GetLeaf(w, false, colorTheme, powered), -leafBaseOffset,
            out leftLeafSr, out leftLed, w * 0.25f - 0.05f);
        rightLeaf = CreateLeaf("RightLeaf", DoorArt.GetLeaf(w, true, colorTheme, powered), leafBaseOffset,
            out rightLeafSr, out rightLed, -w * 0.25f + 0.05f);
    }

    private void RefreshLeafPowerArt()
    {
        int w = Mathf.Max(1, cells.Count);
        bool powered = !fuseLocked;
        if (leftLeafSr != null) leftLeafSr.sprite = DoorArt.GetLeaf(w, false, colorTheme, powered);
        if (rightLeafSr != null) rightLeafSr.sprite = DoorArt.GetLeaf(w, true, colorTheme, powered);
    }

    private Transform CreateLeaf(string name, Sprite sprite, float xPos, out SpriteRenderer leafSr, out SpriteRenderer led, float ledLocalX)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(visualRoot, false);
        go.transform.localPosition = new Vector3(xPos, 0f, 0f);
        leafSr = go.AddComponent<SpriteRenderer>();
        leafSr.sprite = sprite;
        leafSr.sortingOrder = 4;
        leafSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        GameObject ledGo = new GameObject("Led");
        ledGo.transform.SetParent(go.transform, false);
        ledGo.transform.localPosition = new Vector3(ledLocalX, 0f, 0f);
        led = ledGo.AddComponent<SpriteRenderer>();
        led.sprite = DoorArt.GetLedStrip();
        led.sortingOrder = 5;
        led.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        return go.transform;
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            if (editorPreviewDirty) RefreshEditorPreview();
            return;
        }

        if (!initialized) return;

        // Kapı kilitlendiğinde içinde birim varsa, birim çıkar çıkmaz kilitleyip kapat
        if (pendingCloseAfterClear)
        {
            if (!IsLocked)
            {
                pendingCloseAfterClear = false;
            }
            else if (!HasUnitOnDoorCells())
            {
                pendingCloseAfterClear = false;
                SetCellsWalkable(false);
                closeTimer = 0f;
                SetTargetOpen(false);
                if (openAmount <= 0.15f) SetSightBlocked(true);
            }
        }

        float effCloseDist = Mathf.Max(closeDistance, openDistance + 0.3f);

        if (IsLocked)
        {
            if (!pendingCloseAfterClear && targetOpen) SetTargetOpen(false);
        }
        else if (!targetOpen)
        {
            if (HasUnitWithin(openDistance))
            {
                closeTimer = 0f;
                SetTargetOpen(true);
            }
        }
        else
        {
            if (HasUnitWithin(effCloseDist))
            {
                closeTimer = 0f;
            }
            else
            {
                closeTimer += Time.deltaTime;
                if (closeTimer >= closeDelay)
                {
                    closeTimer = 0f;
                    SetTargetOpen(false);
                }
            }
        }

        // Yakıt eksikliği yüzünden kapalı kapıya tıklanırsa oyuncuya kısa ipucu ver
        if (fuseLocked && Input.GetMouseButtonDown(0))
            TryShowLockedHintOnClick();

        float goal = targetOpen ? 1f : 0f;
        if (!Mathf.Approximately(openAmount, goal))
        {
            float speed = 1f / Mathf.Max(0.05f, slideDuration);
            openAmount = Mathf.MoveTowards(openAmount, goal, Time.deltaTime * speed);
            ApplySlideVisuals();

            // Kapanırken kanatlar birleşmeye yaklaşınca görüşü kes (ani kararma olmasın).
            if (!targetOpen && !sightBlocked && openAmount <= 0.15f)
                SetSightBlocked(true);
        }
    }

    private void TryShowLockedHintOnClick()
    {
        if (SettingsMenu.IsOpen || ElevatorRepairUI.IsOpen) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        if (CardManager.Instance != null && CardManager.Instance.BlocksMapInput) return;
        if (!IsVisibleToPlayer()) return;

        Camera cam = Camera.main;
        if (cam == null) return;
        Vector2Int clicked = gm.GetGridPosition(cam.ScreenToWorldPoint(Input.mousePosition));
        if (!cells.Contains(clicked)) return;

        // Eksik yakıtın rengini bul
        Color hintCol = DoorArt.GetThemeAccentColor(colorTheme);
        string msg = "YAKIT GEREKLİ";
        for (int i = 0; i < linkedSockets.Count; i++)
        {
            if (!linkedSockets[i].IsInstalled)
            {
                hintCol = FuelInventory.GetColor(linkedSockets[i].fuelType);
                msg = FuelInventory.DisplayName(linkedSockets[i].fuelType).ToUpper() + " GEREKLİ";
                break;
            }
        }

        Sfx.Play("card_deny", 0.55f);
        FloatingText.Spawn(transform.position, msg, hintCol, 1);
    }

    private void SetTargetOpen(bool open)
    {
        if (targetOpen == open) return;
        targetOpen = open;

        // Açılırken görüşü hemen aç: Fog of War kapıyla birlikte yumuşakça aralanır.
        if (open) SetSightBlocked(false);

        if (IsVisibleToPlayer())
        {
            Sfx.Play("gate_open", open ? 0.55f : 0.42f, 0.04f, 0.15f, open ? 1.05f : 0.8f);
        }
    }

    private void SetSightBlocked(bool blocked)
    {
        if (!blockSightWhenClosed) blocked = false;
        if (sightBlocked == blocked && initialized) return;
        sightBlocked = blocked;

        if (gm == null) return;
        for (int i = 0; i < cells.Count; i++)
        {
            Node n = gm.GetNode(cells[i]);
            if (n != null) n.blocksSight = blocked;
            if (FogOfWar.Instance != null) FogOfWar.Instance.UpdateBlocker(cells[i]);
        }
    }

    private void SetCellsWalkable(bool walkable)
    {
        if (gm == null) return;
        for (int i = 0; i < cells.Count; i++)
        {
            Node n = gm.GetNode(cells[i]);
            if (n != null) n.isWalkable = walkable;
            if (FogOfWar.Instance != null) FogOfWar.Instance.UpdateBlocker(cells[i]);
        }
    }

    private void ApplySlideVisuals()
    {
        if (leftLeaf == null || rightLeaf == null) return;

        // Smoothstep easing: mekanik hızlanma/yavaşlama hissi
        float t = openAmount * openAmount * (3f - 2f * openAmount);
        float shift = leafSlideDistance * t;

        leftLeaf.localPosition = new Vector3(-leafBaseOffset - shift, 0f, 0f);
        rightLeaf.localPosition = new Vector3(leafBaseOffset + shift, 0f, 0f);

        Color ledCol = DoorArt.GetLedColor(colorTheme, IsLocked, fuseLocked, t);
        if (leftLed != null) leftLed.color = ledCol;
        if (rightLed != null) rightLed.color = ledCol;
    }

    private bool HasUnitOnDoorCells()
    {
        TurnManager tm = TurnManager.Instance;
        if (tm == null || gm == null || cells.Count == 0) return false;

        for (int u = 0; u < tm.playerUnits.Count; u++)
        {
            Unit unit = tm.playerUnits[u];
            if (unit == null || unit.IsDead) continue;
            if (cells.Contains(gm.GetGridPosition(unit.transform.position))) return true;
        }
        for (int u = 0; u < tm.enemyUnits.Count; u++)
        {
            Unit unit = tm.enemyUnits[u];
            if (unit == null || unit.IsDead) continue;
            if (cells.Contains(gm.GetGridPosition(unit.transform.position))) return true;
        }
        return false;
    }

    private bool HasUnitWithin(float maxDist)
    {
        TurnManager tm = TurnManager.Instance;
        if (tm == null || cellWorldPositions.Count == 0) return false;

        float maxSqr = maxDist * maxDist;

        for (int u = 0; u < tm.playerUnits.Count; u++)
        {
            Unit unit = tm.playerUnits[u];
            if (unit == null || unit.IsDead) continue;
            if (IsCloseToDoor(unit.transform.position, maxSqr)) return true;
        }

        if (enemiesCanOpen)
        {
            for (int u = 0; u < tm.enemyUnits.Count; u++)
            {
                Unit unit = tm.enemyUnits[u];
                if (unit == null || unit.IsDead) continue;
                EnemyAI ai = unit.GetComponent<EnemyAI>();
                if (ai == null || !ai.isAwake) continue;
                if (IsCloseToDoor(unit.transform.position, maxSqr)) return true;
            }
        }

        return false;
    }

    private bool IsCloseToDoor(Vector3 worldPos, float maxSqr)
    {
        Vector2 p = new Vector2(worldPos.x, worldPos.y);
        for (int i = 0; i < cellWorldPositions.Count; i++)
        {
            Vector3 c = cellWorldPositions[i];
            float dx = p.x - c.x;
            float dy = p.y - c.y;
            if (dx * dx + dy * dy <= maxSqr) return true;
        }
        return false;
    }

    private bool IsVisibleToPlayer()
    {
        if (FogOfWar.Instance == null) return true;
        for (int i = 0; i < cells.Count; i++)
            if (FogOfWar.Instance.IsVisible(cells[i])) return true;
        return false;
    }

    // ------------------------------------------------------------------ Edit Mode Canlı Önizleme

    public void RefreshPreviewNow()
    {
        if (!Application.isPlaying) RefreshEditorPreview();
    }

    private void RefreshEditorPreview()
    {
        editorPreviewDirty = false;
        if (Application.isPlaying) return;
        if (!gameObject.scene.IsValid()) return;

        DestroyEditorPreview();

        GridManager g = GridManager.Instance != null ? GridManager.Instance : FindFirstObjectByType<GridManager>();
        float cs = g != null ? g.CellSize : 1f;
        int w = Mathf.Clamp(widthInCells, 1, 6);

        editorPreviewRoot = new GameObject(EditorPreviewName);
        editorPreviewRoot.hideFlags = HideFlags.DontSave;
        editorPreviewRoot.transform.SetParent(transform, false);
        editorPreviewRoot.transform.localPosition = Vector3.zero;
        editorPreviewRoot.transform.localRotation = Quaternion.Euler(0f, 0f, isVertical ? 90f : 0f);
        editorPreviewRoot.transform.localScale = new Vector3(cs, cs, 1f);

        GameObject trackGo = new GameObject("PreviewTrack");
        trackGo.hideFlags = HideFlags.DontSave;
        trackGo.transform.SetParent(editorPreviewRoot.transform, false);
        SpriteRenderer trackSr = trackGo.AddComponent<SpriteRenderer>();
        trackSr.sprite = DoorArt.GetTrack(w, colorTheme);
        trackSr.sortingOrder = 1;

        float baseOff = w * 0.25f;
        MakePreviewLeaf("PreviewLeft", DoorArt.GetLeaf(w, false, colorTheme, true), -baseOff, w * 0.25f - 0.05f);
        MakePreviewLeaf("PreviewRight", DoorArt.GetLeaf(w, true, colorTheme, true), baseOff, -w * 0.25f + 0.05f);
    }

    private void MakePreviewLeaf(string name, Sprite sprite, float xPos, float ledLocalX)
    {
        GameObject go = new GameObject(name);
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetParent(editorPreviewRoot.transform, false);
        go.transform.localPosition = new Vector3(xPos, 0f, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 4;

        GameObject ledGo = new GameObject("PreviewLed");
        ledGo.hideFlags = HideFlags.DontSave;
        ledGo.transform.SetParent(go.transform, false);
        ledGo.transform.localPosition = new Vector3(ledLocalX, 0f, 0f);
        SpriteRenderer led = ledGo.AddComponent<SpriteRenderer>();
        led.sprite = DoorArt.GetLedStrip();
        led.color = DoorArt.GetLedColor(colorTheme, startLocked, false, 0f);
        led.sortingOrder = 5;
    }

    private void DestroyEditorPreview()
    {
        if (editorPreviewRoot != null)
        {
            if (Application.isPlaying) Destroy(editorPreviewRoot);
            else DestroyImmediate(editorPreviewRoot);
            editorPreviewRoot = null;
        }

        Transform leftover = transform.Find(EditorPreviewName);
        if (leftover != null)
        {
            if (Application.isPlaying) Destroy(leftover.gameObject);
            else DestroyImmediate(leftover.gameObject);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        GridManager g = GridManager.Instance != null ? GridManager.Instance : FindFirstObjectByType<GridManager>();
        float cs = g != null ? g.CellSize : 1f;
        int w = Mathf.Clamp(widthInCells, 1, 6);
        Vector3 size = isVertical
            ? new Vector3(cs * 0.72f, w * cs, 0.1f)
            : new Vector3(w * cs, cs * 0.72f, 0.1f);

        Color accent = DoorArt.GetThemeAccentColor(colorTheme);
        Gizmos.color = new Color(accent.r, accent.g, accent.b, 0.22f);
        Gizmos.DrawCube(transform.position, size);
        Gizmos.color = colorTheme == DoorColorTheme.Standard ? new Color(0.35f, 0.95f, 1f, 0.9f) : accent;
        Gizmos.DrawWireCube(transform.position, size);

        // Edit Mode'da bitişik FuelFuseSocket bağlantısını anında görsel çizgiyle göster
        if (!Application.isPlaying && g != null)
        {
            float halfSpan = (w - 1) * 0.5f * cs;
            Vector3 startProbe = isVertical
                ? new Vector3(transform.position.x, transform.position.y - halfSpan, 0f)
                : new Vector3(transform.position.x - halfSpan, transform.position.y, 0f);
            Vector2Int origin = g.GetGridPosition(startProbe);
            Vector2Int step = isVertical ? Vector2Int.up : Vector2Int.right;
            int radius = Mathf.Clamp(fuseSearchRadius, 1, 3);

            FuelFuseSocket[] sockets = FindObjectsByType<FuelFuseSocket>(FindObjectsSortMode.None);
            for (int s = 0; s < sockets.Length; s++)
            {
                FuelFuseSocket sock = sockets[s];
                if (sock == null || sock.IsElevatorSocket) continue;
                Vector2Int sc = g.GetGridPosition(sock.transform.position);
                bool linked = false;
                for (int i = 0; i < w; i++)
                {
                    Vector2Int c = origin + step * i;
                    if (Mathf.Max(Mathf.Abs(sc.x - c.x), Mathf.Abs(sc.y - c.y)) <= radius)
                    {
                        linked = true;
                        break;
                    }
                }
                if (linked)
                {
                    Gizmos.color = FuelInventory.GetColor(sock.fuelType);
                    Gizmos.DrawLine(transform.position, sock.transform.position);
                }
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.35f, 0.95f, 1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, openDistance);
        Gizmos.color = new Color(1f, 0.72f, 0.2f, 0.35f);
        Gizmos.DrawWireSphere(transform.position, closeDistance);
    }
#endif
}
