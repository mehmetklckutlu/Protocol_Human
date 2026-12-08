using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

[RequireComponent(typeof(Unit))]
public class UnitMovement : MonoBehaviour
{
    [Header("Hareket Ayarları")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private bool allowDiagonalMovement = false;

    public Vector2Int CurrentGridPosition { get; private set; }

    private bool isMoving = false;
    private List<Node> reachableNodes = new List<Node>();
    private bool rangeShown = false;
    private Vector2Int lastRangeOrigin = new Vector2Int(int.MinValue, int.MinValue);
    private int lastRangeSteps = -1;

    private List<Node> pendingRedirectPath = null;
    private System.Action pendingArrivalAction = null;
    private Coroutine moveCoroutine = null;

    private Unit myUnit;

    // Keşifte sol tık basılı tutulunca drone imleci takip eder
    [Header("Keşif: Basılı Tutarak Hareket")]
    [Tooltip("Basılıyken hedef kaç saniyede bir yenilenir.")]
    [SerializeField] private float holdRetargetInterval = 0.12f;
    [Tooltip("İmleç gidilemeyen/keşfedilmemiş bir kare üstündeyse, imleç yönünde en fazla bu kadar kare geriye bakılıp gidilebilir kare aranır.")]
    [SerializeField] private int holdSearchSteps = 40;
    private bool holdArmed;          // basış haritada başladı
    private bool holdDragging;       // imleç basılan kareden ayrıldı → takip modu
    private Vector2Int holdPressCell;
    private Vector2Int lastHoldTarget = new Vector2Int(int.MinValue, int.MinValue);
    private float nextHoldRetarget;

    private void Awake()
    {
        myUnit = GetComponent<Unit>();
    }

    private void Start()
    {
        // Oyuncu drone'ları uçuyor: hareket ederken kısık motor uğultusu.
        if (myUnit != null && myUnit.isPlayerOwned && GetComponent<DroneHoverSound>() == null)
            gameObject.AddComponent<DroneHoverSound>();
        CurrentGridPosition = GridManager.Instance.GetGridPosition(transform.position);
        transform.position = GridManager.Instance.GetWorldPosition(CurrentGridPosition);
    }

    private void Update()
    {
        if (TurnManager.Instance == null || GridManager.Instance == null || !myUnit.isPlayerOwned || myUnit.IsDead)
            return;
        if (SettingsMenu.IsOpen || ElevatorRepairUI.IsOpen) return; // Ayarlar/tamir ekranı açıkken haritaya tıklanmasın
        if (DialogState.Active) return; // Tutorial / ara sahne bilgi kutusu geçilmeden drone hareket edemez
        bool inCombat = TurnManager.Instance.IsInCombat();
        bool isCardTargeting = CardManager.Instance != null && CardManager.Instance.IsTargeting;
        bool blocksMapInput = CardManager.Instance != null && CardManager.Instance.BlocksMapInput;

        if (inCombat)
        {
            UpdateCombatMovement(isCardTargeting, blocksMapInput);
        }
        else
        {
            UpdateExplorationMovement(blocksMapInput);
        }
    }

    private void UpdateCombatMovement(bool isCardTargeting, bool blocksMapInput)
    {
        bool isMyTurn = TurnManager.Instance.CurrentState == TurnState.PlayerTurn
                        && TurnManager.Instance.CurrentPlayerUnit == myUnit;

        if (!isMyTurn || isMoving || isCardTargeting)
        {
            if (rangeShown)
            {
                if (!isCardTargeting && HighlightManager.Instance != null && isMyTurn)
                    HighlightManager.Instance.ClearHighlights();
                rangeShown = false;
            }
            return;
        }

        if (myUnit.currentMovement <= 0)
        {
            if (rangeShown)
            {
                if (HighlightManager.Instance != null) HighlightManager.Instance.ClearHighlights();
                rangeShown = false;
            }
            return;
        }

        if (!rangeShown || lastRangeOrigin != CurrentGridPosition || lastRangeSteps != myUnit.currentMovement)
        {
            RefreshCombatRange();
        }

        if (blocksMapInput) return;

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (Camera.main == null) return;

            Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2Int clickedGridPos = GridManager.Instance.GetGridPosition(mouseWorldPos);

            if (clickedGridPos == CurrentGridPosition || IsOccupiedByOtherUnit(clickedGridPos))
                return;

            Node clickedNode = GridManager.Instance.GetNode(clickedGridPos);
            if (clickedNode != null && reachableNodes.Contains(clickedNode))
            {
                List<Node> path = AStarPathfinding.FindPath(CurrentGridPosition, clickedGridPos, allowDiagonalMovement, myUnit);
                if (path != null && path.Count > 0 && path.Count <= myUnit.currentMovement)
                {
                    if (HighlightManager.Instance != null) HighlightManager.Instance.ClearHighlights();
                    rangeShown = false;
                    TurnManager.Instance.SetBusy();
                    moveCoroutine = StartCoroutine(MoveAlongPath(path, true, null));
                }
            }
        }
    }

    private void RefreshCombatRange()
    {
        List<Node> raw = GridManager.Instance.GetNodesInRange(CurrentGridPosition, myUnit.currentMovement, allowDiagonalMovement, myUnit);
        reachableNodes.Clear();
        foreach (Node n in raw)
        {
            if (n == null) continue;
            if (n.gridPosition != CurrentGridPosition && IsOccupiedByOtherUnit(n.gridPosition)) continue;
            reachableNodes.Add(n);
        }

        if (HighlightManager.Instance != null)
            HighlightManager.Instance.ShowRange(reachableNodes);

        rangeShown = true;
        lastRangeOrigin = CurrentGridPosition;
        lastRangeSteps = myUnit.currentMovement;
    }

    private void UpdateExplorationMovement(bool blocksMapInput)
    {
        if (rangeShown)
        {
            if (HighlightManager.Instance != null) HighlightManager.Instance.ClearHighlights();
            rangeShown = false;
        }

        if (TurnManager.Instance.CurrentState != TurnState.PlayerTurn || blocksMapInput)
        {
            holdArmed = holdDragging = false;
            return;
        }

        UpdateHoldToMove();

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (Camera.main == null) return;

            Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2Int clickedGridPos = GridManager.Instance.GetGridPosition(mouseWorldPos);

            // Basılı tutma takibi bu karede başlar; imleç başka kareye geçince devreye girer.
            holdArmed = true;
            holdDragging = false;
            holdPressCell = clickedGridPos;
            lastHoldTarget = new Vector2Int(int.MinValue, int.MinValue);

            if (clickedGridPos == CurrentGridPosition)
            {
                if (CardManager.Instance != null) CardManager.Instance.SetActiveUnit(myUnit);
                return;
            }

            Unit active = CardManager.Instance != null ? CardManager.Instance.GetActiveUnit() : null;
            if (active != null && active != myUnit) return;
            if (active == null && !myUnit.isMainDrone) return;

            if (FogOfWar.Instance != null && !FogOfWar.Instance.IsVisible(clickedGridPos) && !FogOfWar.Instance.IsExplored(clickedGridPos)
                && !FogOfWar.Instance.IsHiddenEntrance(clickedGridPos))
                return;

            Node clickedNode = GridManager.Instance.GetNode(clickedGridPos);
            if (clickedNode == null || !clickedNode.isWalkable || IsOccupiedByOtherUnit(clickedGridPos))
                return;

            myUnit.currentMovement = myUnit.maxMovement;

            if (isMoving)
            {
                List<Node> redirect = AStarPathfinding.FindPath(CurrentGridPosition, clickedGridPos, allowDiagonalMovement, myUnit);
                if (redirect != null && redirect.Count > 0)
                {
                    pendingRedirectPath = redirect;
                    pendingArrivalAction = null;
                }
                return;
            }

            List<Node> path = AStarPathfinding.FindPath(CurrentGridPosition, clickedGridPos, allowDiagonalMovement, myUnit);
            if (path != null && path.Count > 0)
            {
                moveCoroutine = StartCoroutine(MoveAlongPath(path, false, null));
            }
        }
    }

    /// <summary>
    /// Keşif modunda sol tık basılı tutulurken drone imleci takip eder: imleç basılan kareden ayrılınca
    /// hedef sürekli imlecin altındaki kareye yenilenir. İmleç gidilemeyen ya da hiç keşfedilmemiş bir yerdeyse
    /// imleçten drone'a doğru geri gelinip ilk gidilebilir kare hedeflenir; böylece sisin kenarına doğru
    /// basılı tutunca drone ilerlemeye devam eder, sis açıldıkça hedef de ileri kayar.
    /// Tek tıklama eskisi gibi çalışır (hurda yığınına tıklama gibi eylemler bozulmaz).
    /// </summary>
    private void UpdateHoldToMove()
    {
        if (!Input.GetMouseButton(0)) { holdArmed = holdDragging = false; return; }
        if (!holdArmed || Input.GetMouseButtonDown(0) || Camera.main == null) return;

        Unit active = CardManager.Instance != null ? CardManager.Instance.GetActiveUnit() : null;
        if (active != null && active != myUnit) return;
        if (active == null && !myUnit.isMainDrone) return;

        Vector2Int cursorCell = GridManager.Instance.GetGridPosition(Camera.main.ScreenToWorldPoint(Input.mousePosition));
        if (!holdDragging)
        {
            if (cursorCell == holdPressCell) return;
            holdDragging = true;
            nextHoldRetarget = 0f;
        }
        if (Time.unscaledTime < nextHoldRetarget) return;
        nextHoldRetarget = Time.unscaledTime + holdRetargetInterval;

        Vector2Int target = FindHoldTarget(cursorCell);
        if (target == CurrentGridPosition || target == lastHoldTarget) return;
        if (target.x == int.MinValue) return;

        List<Node> path = AStarPathfinding.FindPath(CurrentGridPosition, target, allowDiagonalMovement, myUnit);
        if (path == null || path.Count == 0) return;
        lastHoldTarget = target;
        myUnit.currentMovement = myUnit.maxMovement;

        if (isMoving)
        {
            pendingRedirectPath = path;
            pendingArrivalAction = null;
        }
        else
        {
            moveCoroutine = StartCoroutine(MoveAlongPath(path, false, null));
        }
    }

    /// <summary>İmleç karesi gidilebilirse onu, değilse imleçten drone'a doğru ilk gidilebilir kareyi döndürür.</summary>
    private Vector2Int FindHoldTarget(Vector2Int cursorCell)
    {
        if (IsHoldWalkable(cursorCell)) return cursorCell;

        Vector2 from = cursorCell;
        Vector2 to = CurrentGridPosition;
        float dist = Vector2.Distance(from, to);
        int steps = Mathf.Min(holdSearchSteps, Mathf.CeilToInt(dist));
        for (int i = 1; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(from, to, i / Mathf.Max(dist, 1f));
            Vector2Int c = new Vector2Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y));
            if (c == CurrentGridPosition) break;
            if (IsHoldWalkable(c)) return c;
        }
        return new Vector2Int(int.MinValue, int.MinValue);
    }

    private bool IsHoldWalkable(Vector2Int cell)
    {
        if (FogOfWar.Instance != null && !FogOfWar.Instance.IsVisible(cell) && !FogOfWar.Instance.IsExplored(cell)
            && !FogOfWar.Instance.IsHiddenEntrance(cell))
            return false;
        Node n = GridManager.Instance.GetNode(cell);
        return n != null && n.isWalkable && !IsOccupiedByOtherUnit(cell);
    }

    public bool IsMoving => isMoving;

    /// <summary>Asansör inişi/ışınlama gibi durumlarda birimin grid konumunu doğrudan günceller.</summary>
    public void SetGridPosition(Vector2Int cell)
    {
        CurrentGridPosition = cell;
    }

    /// <summary>Devam eden keşif yürüyüşünü temizce durdurur (ör. tamirli çıkış asansörüne binerken).</summary>
    public void CancelMovement()
    {
        if (moveCoroutine != null)
        {
            StopCoroutine(moveCoroutine);
            moveCoroutine = null;
        }
        pendingRedirectPath = null;
        pendingArrivalAction = null;
        isMoving = false;
    }

    public bool TryMoveNextTo(Vector2Int target, System.Action onArrive)
    {
        if (!enabled) return false;
        if (DialogState.Active) return false; // Bilgi kutusu açıkken (hurda, yakıt vb. tıklamalarıyla da) hareket yok
        bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat();
        if (inCombat && isMoving) return false;
        if (!inCombat) myUnit.currentMovement = myUnit.maxMovement;

        List<Node> best = null;
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector2Int c = target + new Vector2Int(dx, dy);
                if (c == CurrentGridPosition && !isMoving)
                {
                    onArrive?.Invoke();
                    return true;
                }

                Node node = GridManager.Instance.GetNode(c);
                if (node == null || !node.isWalkable || IsOccupiedByOtherUnit(c)) continue;

                List<Node> path = AStarPathfinding.FindPath(CurrentGridPosition, c, allowDiagonalMovement, myUnit);
                if (path == null || path.Count == 0) continue;
                if (inCombat && path.Count > myUnit.currentMovement) continue;
                if (best == null || path.Count < best.Count) best = path;
            }
        }

        if (best == null) return false;

        if (rangeShown && HighlightManager.Instance != null)
        {
            HighlightManager.Instance.ClearHighlights();
            rangeShown = false;
        }

        if (isMoving && !inCombat)
        {
            pendingRedirectPath = best;
            pendingArrivalAction = onArrive;
            return true;
        }

        if (inCombat) TurnManager.Instance.SetBusy();
        moveCoroutine = StartCoroutine(MoveAlongPath(best, inCombat, onArrive));
        return true;
    }

    private bool IsOccupiedByOtherUnit(Vector2Int cell)
    {
        return GridManager.Instance != null && GridManager.Instance.IsCellOccupied(cell, myUnit);
    }

    private IEnumerator MoveAlongPath(List<Node> path, bool combatMove, System.Action onArrive)
    {
        isMoving = true;
        // Ana drone yürürken kamera onu takip etsin (oyuncu kamerayı elle kaydırınca takip bırakılır).
        if (myUnit != null && myUnit.isPlayerOwned && myUnit.isMainDrone && TacticalCamera.Instance != null)
            TacticalCamera.Instance.FollowUnit(transform);
        pendingRedirectPath = null;
        pendingArrivalAction = onArrive;

        int i = 0;
        int stepsTaken = 0;
        // Bu karede yürünebilecek mesafe. Bir kareye varınca artan mesafe bir sonraki kareye aktarılır;
        // böylece her karede duraksama olmaz ve hız kare hızından bağımsız olarak sabit kalır.
        float budget = 0f;

        while (i < path.Count)
        {
            Node node = path[i];
            if (GridManager.Instance.IsCellOccupied(node.gridPosition, myUnit))
            {
                pendingArrivalAction = null;
                break;
            }

            CurrentGridPosition = node.gridPosition;
            Vector3 targetWorldPos = node.worldPosition;
            targetWorldPos.z = targetWorldPos.y * 0.01f;

            while (true)
            {
                Vector3 pos = transform.position;
                float dist = Vector2.Distance(new Vector2(pos.x, pos.y), new Vector2(targetWorldPos.x, targetWorldPos.y));
                if (budget >= dist)
                {
                    budget -= dist;
                    transform.position = targetWorldPos;
                    break;
                }
                if (budget > 0f)
                {
                    Vector2 p2 = Vector2.MoveTowards(new Vector2(pos.x, pos.y), new Vector2(targetWorldPos.x, targetWorldPos.y), budget);
                    transform.position = new Vector3(p2.x, p2.y, p2.y * 0.01f);
                    budget = 0f;
                }
                yield return null;
                float stepSpeed = combatMove ? CombatSpeed.CombatMoveSpeed : moveSpeed * CombatSpeed.BaseExplorationMoveMultiplier;
                budget += stepSpeed * Time.deltaTime;
            }

            CurrentGridPosition = node.gridPosition;
            stepsTaken++;
            i++;

            if (!combatMove)
            {
                // Sis, birimin karesi değişince kendi Update'inde zaten güncelleniyor. Burada Refresh() çağırmak
                // her adımda bütün haritayı baştan hesaplatıp takılmaya yol açıyordu.
                if (TurnManager.Instance != null && TurnManager.Instance.IsInCombat())
                {
                    pendingArrivalAction = null;
                    myUnit.currentMovement = myUnit.maxMovement;
                    break;
                }
                if (pendingRedirectPath != null)
                {
                    List<Node> nextPath = pendingRedirectPath;
                    pendingRedirectPath = null;
                    if (nextPath.Count > 0 && nextPath[0].gridPosition == CurrentGridPosition)
                        nextPath.RemoveAt(0);
                    path = nextPath;
                    i = 0;
                }
            }
        }

        if (combatMove)
        {
            myUnit.UseMovement(stepsTaken);
            isMoving = false;
            moveCoroutine = null;
            TurnManager.Instance.ClearBusy();
        }
        else
        {
            myUnit.currentMovement = myUnit.maxMovement;
            isMoving = false;
            moveCoroutine = null;
        }

        System.Action callback = pendingArrivalAction;
        pendingArrivalAction = null;
        if (callback != null && (combatMove || TurnManager.Instance == null || !TurnManager.Instance.IsInCombat()))
        {
            callback.Invoke();
        }
    }
}
