using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Tek kullanımlık Tamir Bloğu / Tamir Tile'ı.
/// - Tıklandığında ana drone yanına gelip canının ufak bir kısmını yeniler.
/// - Can zaten doluysa bloğu boşa harcamaz ("CAN ZATEN DOLU" uyarısı verir).
/// - Kullanıldığı anda ışıkları söner ve kalıcı olarak kullanılamaz hale gelir.
/// </summary>
[ExecuteAlways]
public class RepairTile : MonoBehaviour
{
    public static readonly List<RepairTile> All = new List<RepairTile>();

    private const string EditorPreviewName = "_RepairTileEditorPreview";

    [Header("Tamir Ayarları")]
    [Tooltip("Açık: maksimum canın yüzdesi kadar yeniler (örn. 0.25 = %25). Kapalı: sabit değer kullanır.")]
    public bool usePercent = true;
    [Tooltip("Maksimum canın yenilenecek oranı (0.25 = %25, 160 canda +40 can).")]
    [Range(0.05f, 1f)] public float healPercent = 0.25f;
    [Tooltip("usePercent kapalıyken yenilenecek sabit can miktarı.")]
    [Min(1)] public int flatHealAmount = 35;
    [Tooltip("Açık: savaş sırasında da (ana drone'un turunda menzil yetiyorsa) kullanılabilir.")]
    public bool usableInCombat = true;

    public Vector2Int Cell { get; private set; }
    public bool HasResolvedCell { get; private set; }
    public bool IsUsed { get; private set; }

    private GridManager gm;
    private SpriteRenderer tileSr;
    private SpriteRenderer glowSr;

    // Edit Mode canlı önizleme (kaydedilmez)
    private GameObject editorPreviewRoot;
    private bool editorPreviewDirty;

    public static RepairTile FindAt(Vector2Int cell)
    {
        for (int i = 0; i < All.Count; i++)
        {
            RepairTile r = All[i];
            if (r != null && r.HasResolvedCell && r.Cell == cell) return r;
        }
        return null;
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

        Cell = gm.GetGridPosition(transform.position);
        HasResolvedCell = true;
        transform.position = gm.GetWorldPosition(Cell);

        Node n = gm.GetNode(Cell);
        if (n != null) n.isWalkable = false;

        BuildVisuals();
        RefreshVisuals();
    }

    private void BuildVisuals()
    {
        float cs = gm.CellSize;
        Color col = RepairTileArt.ActiveGlowColor;

        GameObject panelGo = new GameObject("RepairTilePanel");
        panelGo.transform.SetParent(transform, false);
        panelGo.transform.localScale = new Vector3(cs, cs, 1f);
        tileSr = panelGo.AddComponent<SpriteRenderer>();
        tileSr.sprite = RepairTileArt.GetRepairTile(!IsUsed);
        tileSr.sortingOrder = 6;

        glowSr = RuntimeArt.MakeSquare(transform, "RepairGlow", new Color(col.r, col.g, col.b, 0.25f), cs * 0.96f, 5, transform.position);
        glowSr.sprite = RuntimeArt.Ring;
        glowSr.enabled = false;
    }

    public bool IsVisibleToPlayer()
    {
        if (FogOfWar.Instance == null) return true;
        if (!HasResolvedCell) return true;

        // Zemin veya duvar üzerine konmuş olsa da bitişik herhangi bir kare görülüyorsa etkileşime açılır
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (FogOfWar.Instance.IsVisible(Cell + new Vector2Int(dx, dy)))
                    return true;
        return false;
    }

    public bool CanUseRightNow()
    {
        if (IsUsed) return false;
        TurnManager tm = TurnManager.Instance;
        if (tm == null || tm.CurrentState != TurnState.PlayerTurn || tm.IsGameOver) return false;
        if (tm.IsInCombat())
        {
            if (!usableInCombat) return false;
            Unit main = FindMainDrone();
            if (main == null || main.IsDead || tm.CurrentPlayerUnit != main) return false;
        }
        return true;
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
        Color col = RepairTileArt.ActiveGlowColor;

        if (glowSr != null)
        {
            bool showGlow = visible && !IsUsed;
            glowSr.enabled = showGlow;
            if (showGlow)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.4f);
                glowSr.color = new Color(col.r, col.g, col.b, Mathf.Lerp(0.16f, 0.42f, pulse));
            }
        }

        if (IsUsed || SettingsMenu.IsOpen || ElevatorRepairUI.IsOpen)
        {
            if (tileSr != null) tileSr.color = Color.white;
            return;
        }

        bool usable = visible && CanUseRightNow();
        bool hover = usable && IsMouseOverCell() && !PointerOverUI();

        if (tileSr != null)
        {
            if (hover) tileSr.color = Color.Lerp(Color.white, col, 0.35f);
            else if (usable)
            {
                float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f);
                tileSr.color = Color.Lerp(Color.white, col, p * 0.16f);
            }
            else tileSr.color = Color.white;
        }

        if (hover && Input.GetMouseButtonDown(0))
        {
            if (CardManager.Instance != null && CardManager.Instance.BlocksMapInput) return;
            if (DialogState.Active) return; // Bilgi kutusu geçilmeden tamire gidilmesin
            OnClicked();
        }
    }

    private void OnClicked()
    {
        if (IsUsed) return;
        Unit main = FindMainDrone();
        if (main == null || main.IsDead) return;

        if (main.currentHealth >= main.maxHealth)
        {
            Sfx.Play("card_deny", 0.55f);
            FloatingText.Spawn(transform.position, "CAN ZATEN DOLU", RepairTileArt.ActiveGlowColor, 1);
            return;
        }

        Vector2Int pCell = gm.GetGridPosition(main.transform.position);
        if (Mathf.Max(Mathf.Abs(pCell.x - Cell.x), Mathf.Abs(pCell.y - Cell.y)) <= 1)
        {
            TryRepair();
            return;
        }

        UnitMovement move = main.GetComponent<UnitMovement>();
        if (move == null || !move.TryMoveNextTo(Cell, TryRepair))
        {
            bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat();
            Sfx.Play("card_deny", 0.5f);
            FloatingText.Spawn(transform.position, inCombat ? "MENZİL DIŞINDA" : "ULAŞILAMIYOR", new Color(1f, 0.6f, 0.3f));
        }
    }

    private void TryRepair()
    {
        if (IsUsed) return;
        Unit main = FindMainDrone();
        if (main == null || main.IsDead) return;

        if (main.currentHealth >= main.maxHealth)
        {
            Sfx.Play("card_deny", 0.55f);
            FloatingText.Spawn(transform.position, "CAN ZATEN DOLU", RepairTileArt.ActiveGlowColor, 1);
            return;
        }

        int healAmt = usePercent
            ? Mathf.Max(1, Mathf.RoundToInt(main.maxHealth * healPercent))
            : Mathf.Max(1, flatHealAmount);

        int gained = main.Heal(healAmt);
        if (gained <= 0) return;

        // Tamir tile'ı söner ve bir daha kullanılamaz hale gelir
        IsUsed = true;
        RefreshVisuals();
        TacticalCamera.Shake(0.06f, 0.12f);
        FloatingText.Spawn(transform.position, "TAMİR TAMAMLANDI", RepairTileArt.ActiveGlowColor, 1);
    }

    private void RefreshVisuals()
    {
        if (tileSr != null)
        {
            tileSr.sprite = RepairTileArt.GetRepairTile(!IsUsed);
            tileSr.color = Color.white;
        }
        if (glowSr != null && IsUsed)
            glowSr.enabled = false;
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

        GameObject panelGo = new GameObject("PreviewRepairPanel");
        panelGo.hideFlags = HideFlags.DontSave;
        panelGo.transform.SetParent(editorPreviewRoot.transform, false);
        panelGo.transform.localScale = new Vector3(cs, cs, 1f);
        SpriteRenderer sr = panelGo.AddComponent<SpriteRenderer>();
        sr.sprite = RepairTileArt.GetRepairTile(true);
        sr.sortingOrder = 6;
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
        Color col = IsUsed ? new Color(0.35f, 0.4f, 0.45f, 1f) : RepairTileArt.ActiveGlowColor;
        Gizmos.color = new Color(col.r, col.g, col.b, IsUsed ? 0.12f : 0.24f);
        Gizmos.DrawCube(transform.position, new Vector3(0.76f, 0.76f, 0.1f));
        Gizmos.color = col;
        Gizmos.DrawWireCube(transform.position, new Vector3(0.84f, 0.84f, 0.1f));
    }
#endif
}
