using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyTargetMode { Nearest, LowestHealth }

[RequireComponent(typeof(Unit))]
public class EnemyAI : MonoBehaviour
{
    private Unit myUnit;

    [Header("Yapay Zeka Ayarları")]
    public float moveSpeed = 10f;
    [Tooltip("Her saldırıda bu aralıktan rastgele hasar atılır.")]
    public IntRange attackDamage = new IntRange(10, 16);
    [Tooltip("Kaç kare uzaktan saldırabilir (1 = yakın dövüş).")]
    [Min(1)] public int attackRange = 1;
    [Tooltip("Nearest: en yakın rakip. LowestHealth: canı en düşük rakip. (Taunt varsa her zaman taunt'layan hedeflenir.)")]
    public EnemyTargetMode targetMode = EnemyTargetMode.Nearest;

    [Header("Görüş (Vision) ve Uyanma")]
    public int visionRange = 15;
    [Tooltip("Bu düşman oyuncuyu fark ettiğinde, bu menzildeki (duvar arkası olmayan) diğer düşmanlar da uyanır.")]
    [Min(0)] public int alertAllyRange = 11;
    public bool isAwake = false;
    public LayerMask obstacleLayer;

    private void Awake()
    {
        myUnit = GetComponent<Unit>();
    }

    private void Start()
    {
        // Kontroller bütün düşmanlarda aynı karede yığılmasın.
        nextWakeCheck = Time.time + Random.value * WakeCheckInterval;
        SyncMovementLimit();
        if (GridManager.Instance != null)
        {
            Vector2Int startGridPos = GridManager.Instance.GetGridPosition(transform.position);
            Vector3 snappedPos = GridManager.Instance.GetWorldPosition(startGridPos);
            snappedPos.z = snappedPos.y * 0.01f;
            transform.position = snappedPos;
        }
    }

    /// <summary>
    /// Normal düşmanlar ana drone'un staminasının 1 eksiği, Boss drone ise 2 eksiği kadar hareket eder.
    /// </summary>
    public int GetTurnMovementLimit()
    {
        int mainMove = 5;
        if (TurnManager.Instance != null)
        {
            foreach (Unit p in TurnManager.Instance.playerUnits)
            {
                if (p != null && p.isMainDrone)
                {
                    mainMove = p.maxMovement;
                    break;
                }
            }
        }

        DroneUnit drone = GetComponent<DroneUnit>();
        int penalty = (drone != null && drone.droneType == DroneType.Boss) ? 2 : 1;
        return Mathf.Max(1, mainMove - penalty);
    }

    private void SyncMovementLimit()
    {
        if (myUnit == null) return;
        int limit = GetTurnMovementLimit();
        if (myUnit.maxMovement != limit)
        {
            myUnit.maxMovement = limit;
            myUnit.currentMovement = limit;
        }
    }

    // Uyuyan düşmanlar oyuncuyu her karede değil, saniyede ~10 kez kontrol eder (çok düşmanlı bölgelerde takılmayı önler).
    private const float WakeCheckInterval = 0.1f;
    private float nextWakeCheck;

    private void Update()
    {
        if (isAwake) return;

        if (TurnManager.Instance == null || GridManager.Instance == null) return;
        if (Time.time < nextWakeCheck) return;
        nextWakeCheck = Time.time + WakeCheckInterval;

        Vector2Int currentPos = GridManager.Instance.GetGridPosition(transform.position);
        if (FogOfWar.Instance != null && !FogOfWar.Instance.IsSeenByPlayer(currentPos)) return;

        foreach (Unit target in TurnManager.Instance.playerUnits)
        {
            if (target == null || target.IsDead) continue;

            Vector2Int targetPos = GridManager.Instance.GetGridPosition(target.transform.position);
            int distanceToTarget = Mathf.Abs(currentPos.x - targetPos.x) + Mathf.Abs(currentPos.y - targetPos.y);

            if (distanceToTarget > visionRange) continue;

            // Saldırı görüş hattıyla tutarlı: duvar arkası uyanmayı her zaman engeller.
            if (!GridManager.Instance.HasLineOfSight(currentPos, targetPos)) continue;

            if (obstacleLayer.value != 0)
            {
                RaycastHit2D hit = Physics2D.Linecast(transform.position, target.transform.position, obstacleLayer);
                if (hit.collider != null) continue;
            }

            WakeUp(propagateAlert: true);
            return;
        }
    }

    public void WakeUp(bool propagateAlert = true)
    {
        if (isAwake) return;
        isAwake = true;

        if (propagateAlert)
        {
            Sfx.Play("enemy_alert", 0.6f, 0.03f, 0.6f);
            Debug.Log($"<color=red>{gameObject.name} oyuncuyu FARK ETTİ!</color>");
        }
        else
        {
            Debug.Log($"<color=orange>{gameObject.name} yakındaki alarm üzerine UYANDI!</color>");
        }

        if (TurnOrderUI.Instance != null)
            TurnOrderUI.Instance.AddUnitToQueue(myUnit);

        // Bizi fark eden drone, kendi 20 menzilindeki duvar arkası olmayan tüm diğer düşmanları da uyandırır.
        if (propagateAlert && alertAllyRange > 0 && TurnManager.Instance != null && GridManager.Instance != null)
        {
            Vector2Int myCell = GridManager.Instance.GetGridPosition(transform.position);
            List<Unit> enemies = TurnManager.Instance.enemyUnits;
            for (int i = 0; i < enemies.Count; i++)
            {
                Unit other = enemies[i];
                if (other == null || other == myUnit || other.IsDead) continue;

                EnemyAI otherAI = other.GetComponent<EnemyAI>();
                if (otherAI == null || otherAI.isAwake) continue;

                Vector2Int otherCell = GridManager.Instance.GetGridPosition(other.transform.position);
                if (Dist(myCell, otherCell) > alertAllyRange) continue;
                if (!GridManager.Instance.HasLineOfSight(myCell, otherCell)) continue;

                if (obstacleLayer.value != 0)
                {
                    RaycastHit2D hit = Physics2D.Linecast(transform.position, other.transform.position, obstacleLayer);
                    if (hit.collider != null) continue;
                }

                otherAI.WakeUp(propagateAlert: false);
            }
        }

        if (propagateAlert && TurnManager.Instance != null)
        {
            TurnManager.Instance.UpdateCombatState();
            StartCoroutine(TurnManager.Instance.ShowEnemyAlert());
        }
    }

    private int Dist(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    /// <summary>Hedef menzilde mi ve araya duvar girmiyor mu?</summary>
    private bool CanHit(Vector2Int from, Vector2Int to)
    {
        return Dist(from, to) <= attackRange && GridManager.Instance.HasLineOfSight(from, to);
    }

    private Unit PickTarget()
    {
        TurnManager tm = TurnManager.Instance;
        Vector2Int me = GridManager.Instance.GetGridPosition(transform.position);

        Unit best = null;
        int bestDist = int.MaxValue;

        foreach (Unit p in tm.playerUnits)
        {
            if (p == null || p.tauntTurns <= 0) continue;
            int d = Dist(me, GridManager.Instance.GetGridPosition(p.transform.position));
            if (d < bestDist) { bestDist = d; best = p; }
        }
        if (best != null) return best;

        if (targetMode == EnemyTargetMode.LowestHealth)
        {
            int bestHp = int.MaxValue;
            foreach (Unit p in tm.playerUnits)
            {
                if (p == null) continue;
                int d = Dist(me, GridManager.Instance.GetGridPosition(p.transform.position));
                if (p.currentHealth < bestHp || (p.currentHealth == bestHp && d < bestDist))
                {
                    bestHp = p.currentHealth;
                    bestDist = d;
                    best = p;
                }
            }
            return best;
        }

        return tm.GetClosestPlayer(transform.position);
    }

    private List<Node> FindPathToTarget(Vector2Int currentPos, Vector2Int targetPos)
    {
        List<Node> path = AStarPathfinding.FindPath(currentPos, targetPos, false, myUnit, allowOccupiedTarget: true);
        if (path != null && path.Count > 0)
        {
            if (path[path.Count - 1].gridPosition == targetPos)
                path.RemoveAt(path.Count - 1);
            if (path.Count > 0)
                return path;
        }

        // Hedefin etrafı başka dronlarla/duvarlarla tamamen kapandıysa ulaşılabilir en yakın boş kareye yürü
        int currentDist = Dist(currentPos, targetPos);
        List<Node> reachable = GridManager.Instance.GetNodesInRange(currentPos, 40, false, myUnit);
        Node bestNode = null;
        int bestTargetDist = currentDist;
        int bestStepDist = int.MaxValue;

        foreach (Node n in reachable)
        {
            if (n == null || n.gridPosition == currentPos) continue;
            if (GridManager.Instance.IsCellOccupied(n.gridPosition, myUnit)) continue;

            int td = Dist(n.gridPosition, targetPos);
            int sd = Dist(currentPos, n.gridPosition);
            if (td < bestTargetDist || (td == bestTargetDist && td < currentDist && sd < bestStepDist))
            {
                bestTargetDist = td;
                bestStepDist = sd;
                bestNode = n;
            }
        }

        if (bestNode != null)
            return AStarPathfinding.FindPath(currentPos, bestNode.gridPosition, false, myUnit, allowOccupiedTarget: false);

        return null;
    }

    public IEnumerator TakeTurnRoutine()
    {
        if (!isAwake) yield break;

        if (myUnit.stunTurns > 0)
        {
            myUnit.stunTurns--;
            FloatingText.Spawn(transform.position, "STUN", new Color(1f, 0.9f, 0.3f));
            yield return CombatSpeed.Wait(1.25f);
            yield break;
        }

        // Her turda ana drone'un staminasına göre hareket bütçesini yenile (normal: -1, boss: -2).
        int moveLimit = GetTurnMovementLimit();
        myUnit.maxMovement = moveLimit;
        myUnit.currentMovement = moveLimit;
        myUnit.UseMovement(0);

        Unit target = PickTarget();
        if (target == null)
        {
            yield return CombatSpeed.Wait(0.5f);
            yield break;
        }

        Vector2Int currentPos = GridManager.Instance.GetGridPosition(transform.position);
        Vector2Int targetPos = GridManager.Instance.GetGridPosition(target.transform.position);
        bool canHit = CanHit(currentPos, targetPos);

        // 1) Menzilde değilse (veya arada duvar varsa) hareket hakkı kadar hedefe yaklaş.
        if (!canHit && myUnit.currentMovement > 0)
        {
            List<Node> path = FindPathToTarget(currentPos, targetPos);
            if (path != null && path.Count > 0)
            {
                if (path.Count > myUnit.currentMovement)
                    path = path.GetRange(0, myUnit.currentMovement);

                int stepsMoved = 0;
                float budget = 0f;

                foreach (Node node in path)
                {
                    if (GridManager.Instance.IsCellOccupied(node.gridPosition, myUnit))
                        break;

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
                        budget += CombatSpeed.CombatMoveSpeed * Time.deltaTime;
                    }

                    currentPos = node.gridPosition;
                    myUnit.UseMovement(1);
                    stepsMoved++;

                    if (target != null && CanHit(currentPos, targetPos))
                        break;
                }

                if (stepsMoved > 0 && target != null && CanHit(currentPos, targetPos))
                    yield return CombatSpeed.Wait(0.45f);
            }
        }

        // 2) Saldırabiliyorsa (menzilde ve görüş hattı açıksa) her zaman 1 kez saldır.
        if (target == null || target.IsDead) target = PickTarget();
        if (target != null && !target.IsDead)
        {
            currentPos = GridManager.Instance.GetGridPosition(transform.position);
            targetPos = GridManager.Instance.GetGridPosition(target.transform.position);
            if (CanHit(currentPos, targetPos))
            {
                Debug.Log($"<color=orange>{gameObject.name} SALDIRDI!</color>");
                myUnit.PlayAttack(attackRange > 1);
                int dmg = attackDamage.Roll();
                target.TakeDamage(dmg, false, attackDamage.Normalize(dmg));
                yield return CombatSpeed.Wait(1.25f);
            }
        }

        yield return CombatSpeed.Wait(0.75f);
    }
}
