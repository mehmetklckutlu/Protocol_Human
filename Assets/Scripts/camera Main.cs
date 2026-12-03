using UnityEngine;
using UnityEngine.Tilemaps;

public class TacticalCamera : MonoBehaviour
{
    [Header("Karaktere Odaklanma (Focus)")]
    [SerializeField] private Transform targetToFocus;
    [SerializeField] private KeyCode focusKey = KeyCode.Space;
    [SerializeField] private float focusSmoothTime = 0.25f;

    [Header("Kamera Kaydırma Hızı")]
    [SerializeField] private float panSpeed = 15f;
    [SerializeField] private float edgeBorderThickness = 20f;
    [SerializeField] private bool useEdgeScrolling = true;

    [Header("Zoom (Yakınlaşma) Ayarları")]
    [SerializeField] private float zoomSpeed = 5f;
    [SerializeField] private float minZoom = 3f;
    [SerializeField] private float maxZoom = 15f;

    [Header("Harita Sınırları (Tilemap)")]
    [Tooltip("Zemin Tilemap'i. Kamera merkezi sadece boyalı tile'ların üzerinde gezebilir.")]
    [SerializeField] private Tilemap boundsTilemap;
    [Tooltip("Tile'ların dışına ne kadar taşılabileceği (dünya birimi). 0 = tam tile üzerinde kalır.")]
    [SerializeField] private float edgeMargin = 0f;

    [Header("Fog of War Sınırı")]
    [Tooltip("Açık: kamera elle kaydırılırken hiç keşfedilmemiş (fog'u açılmamış) karelere giremez.")]
    [SerializeField] private bool limitToExplored = true;

    private Vector3 lastExploredPos;
    private bool hasLastExploredPos;

    public static TacticalCamera Instance { get; private set; }
    private bool keepFollowing = false;

    private Camera cam;
    private Vector3 dragOrigin;
    private bool isDragging = false;
    private bool isFocusing = false;
    private Vector3 currentVelocity = Vector3.zero;
    private float shakeTimer = 0f;
    private float shakeDuration = 0.1f;
    private float shakeIntensity = 0f;
    private Vector3 shakeOffset = Vector3.zero;

    private readonly System.Collections.Generic.List<Rect> tileRects = new System.Collections.Generic.List<Rect>();

    public static void Shake(float intensity = 0.12f, float duration = 0.16f)
    {
        if (Instance == null) return;
        if (intensity >= Instance.shakeIntensity || Instance.shakeTimer <= 0f)
        {
            Instance.shakeIntensity = intensity;
            Instance.shakeDuration = Mathf.Max(0.01f, duration);
            Instance.shakeTimer = Instance.shakeDuration;
        }
    }

    private void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        RecalculateBounds();
    }

    public void RecalculateBounds()
    {
        tileRects.Clear();
        if (boundsTilemap == null) return;

        boundsTilemap.CompressBounds();
        BoundsInt cells = boundsTilemap.cellBounds;

        foreach (Vector3Int cell in cells.allPositionsWithin)
        {
            if (!boundsTilemap.HasTile(cell)) continue;

            Vector3 min = boundsTilemap.CellToWorld(cell);
            Vector3 max = boundsTilemap.CellToWorld(cell + new Vector3Int(1, 1, 0));
            Vector2 lo = new Vector2(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y));
            Vector2 hi = new Vector2(Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            tileRects.Add(new Rect(lo.x - edgeMargin, lo.y - edgeMargin,
                                   hi.x - lo.x + edgeMargin * 2f, hi.y - lo.y + edgeMargin * 2f));
        }
    }

    // LateUpdate: birimler Update/coroutine içinde hareket ettikten sonra kamera takip etsin.
    // Update'te kalınca kamera bir kare geriden geliyor ve takip ederken görüntü titriyordu.
    private void LateUpdate()
    {
        if (shakeOffset != Vector3.zero)
        {
            transform.position -= shakeOffset;
            shakeOffset = Vector3.zero;
        }

        // Ayarlar menüsü, tamir terminali, oyun sonu veya duraklatma sırasında kamera kontrolü kilitli kalsın.
        bool blockedByPause = SettingsMenu.IsOpen
                              || ElevatorRepairUI.IsOpen
                              || Time.timeScale <= 0f
                              || (TurnManager.Instance != null && TurnManager.Instance.IsGameOver);
        if (blockedByPause)
        {
            isDragging = false;
            return;
        }

        if (Input.GetKeyDown(focusKey) && targetToFocus != null)
        {
            keepFollowing = false;
            isFocusing = true;
        }

        HandleMouseDrag();

        if (isFocusing)
        {
            SmoothFollowTarget();
        }
        else if (!isDragging)
        {
            HandleEdgeAndKeyMovement();
        }

        HandleZoom();
        ClampCameraPosition();
        ClampToExplored();

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.deltaTime;
            float factor = Mathf.Clamp01(shakeTimer / shakeDuration);
            Vector2 rnd = Random.insideUnitCircle * (shakeIntensity * factor);
            shakeOffset = new Vector3(rnd.x, rnd.y, 0f);
            transform.position += shakeOffset;
        }
        else
        {
            shakeIntensity = 0f;
        }
    }

    private void SmoothFollowTarget()
    {
        if (targetToFocus == null)
        {
            isFocusing = false;
            return;
        }

        Vector3 targetPos = new Vector3(targetToFocus.position.x, targetToFocus.position.y, transform.position.z);
        transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref currentVelocity, focusSmoothTime);

        if (!keepFollowing && Vector2.Distance(transform.position, targetPos) < 0.05f)
        {
            isFocusing = false;
        }
    }

    private void HandleMouseDrag()
    {
        if (Input.GetMouseButtonDown(2))
        {
            dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);
            isDragging = true;
            isFocusing = false;
            keepFollowing = false;
        }

        if (Input.GetMouseButton(2))
        {
            Vector3 difference = dragOrigin - cam.ScreenToWorldPoint(Input.mousePosition);
            transform.position += difference;
        }

        if (Input.GetMouseButtonUp(2))
        {
            isDragging = false;
        }
    }

    private void HandleEdgeAndKeyMovement()
    {
        Vector3 direction = Vector3.zero;

        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) direction.y += 1;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) direction.y -= 1;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) direction.x -= 1;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) direction.x += 1;

        if (useEdgeScrolling)
        {
            if (Input.mousePosition.y >= Screen.height - edgeBorderThickness) direction.y += 1;
            if (Input.mousePosition.y <= edgeBorderThickness) direction.y -= 1;
            if (Input.mousePosition.x <= edgeBorderThickness) direction.x -= 1;
            if (Input.mousePosition.x >= Screen.width - edgeBorderThickness) direction.x += 1;
        }

        if (direction != Vector3.zero)
        {
            isFocusing = false;
            keepFollowing = false;
            transform.position += direction.normalized * (panSpeed * Time.deltaTime);
        }
    }

    private void HandleZoom()
    {
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.01f)
        {
            cam.orthographicSize -= scroll * zoomSpeed;
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
        }
    }

    private void ClampCameraPosition()
    {
        Vector3 pos = transform.position;

        // Kamera zaten boyalı bir tile'ın üstündeyse binlerce dikdörtgeni taramaya gerek yok.
        bool onTile = boundsTilemap != null && boundsTilemap.HasTile(boundsTilemap.WorldToCell(new Vector3(pos.x, pos.y, 0f)));

        if (tileRects.Count > 0 && !onTile)
        {
            Vector2 p = new Vector2(pos.x, pos.y);
            float bestSqr = float.MaxValue;
            Vector2 best = p;

            for (int i = 0; i < tileRects.Count; i++)
            {
                Rect r = tileRects[i];
                Vector2 q = new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));
                float sqr = (q - p).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = q;
                    if (sqr == 0f) break;
                }
            }

            pos.x = best.x;
            pos.y = best.y;
        }

        pos.z = -10f;
        transform.position = pos;
    }

    /// <summary>
    /// Kamera merkezi hiç keşfedilmemiş bir kareye girmeye çalışırsa, keşfedilmiş alanın kenarı boyunca kayar
    /// (önce sadece x, sonra sadece y denenir), ikisi de olmazsa son geçerli konumda kalır.
    /// Drone'a odaklanırken/takip ederken sınır uygulanmaz; drone her zaman açık alandadır.
    /// </summary>
    private void ClampToExplored()
    {
        if (!limitToExplored || FogOfWar.Instance == null || GridManager.Instance == null) return;

        Vector3 pos = transform.position;
        if (isFocusing)
        {
            if (IsExploredAt(pos)) { lastExploredPos = pos; hasLastExploredPos = true; }
            return;
        }

        // Son geçerli konum yoksa ya da o da artık açık değilse (ör. sahne yeni yüklendi) serbest bırak.
        if (!hasLastExploredPos || !IsExploredAt(lastExploredPos))
        {
            if (IsExploredAt(pos)) { lastExploredPos = pos; hasLastExploredPos = true; }
            return;
        }

        if (!IsExploredAt(pos))
        {
            Vector3 slideX = new Vector3(pos.x, lastExploredPos.y, pos.z);
            Vector3 slideY = new Vector3(lastExploredPos.x, pos.y, pos.z);
            if (IsExploredAt(slideX)) pos = slideX;
            else if (IsExploredAt(slideY)) pos = slideY;
            else pos = new Vector3(lastExploredPos.x, lastExploredPos.y, pos.z);

            // Sürükleme orijini kaymasın diye sürüklemeyi bu konumdan sürdür
            if (isDragging) dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition) + (pos - transform.position);
            transform.position = pos;
        }
        lastExploredPos = pos;
    }

    private static bool IsExploredAt(Vector3 worldPos)
    {
        Vector2Int cell = GridManager.Instance.GetGridPosition(worldPos);
        return FogOfWar.Instance.IsExplored(cell) || FogOfWar.Instance.IsVisible(cell);
    }

    public void FollowUnit(Transform t)
    {
        if (t == null) return;
        targetToFocus = t;
        isFocusing = true;
        keepFollowing = true;
    }

    public void SetTarget(Transform newTarget)
    {
        targetToFocus = newTarget;
        isFocusing = true;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        foreach (Rect r in tileRects)
            Gizmos.DrawWireCube(r.center, new Vector3(r.width, r.height, 0f));
    }
#endif
}
