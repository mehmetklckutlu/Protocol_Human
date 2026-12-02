using System;
using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;

public class CardManager : MonoBehaviour
{
    public static CardManager Instance { get; private set; }

    [Header("Ana Drone: Sabit Kartlar")]
    [Tooltip("Her tur başında, elde yoksa yeniden verilir. Birikmez: elde zaten varsa ikinci kopya gelmez.")]
    [FormerlySerializedAs("turnCards")]
    [SerializeField] private List<CardData> fixedCards = new List<CardData>();

    [Header("Ana Drone: Rastgele Kart")]
    [Tooltip("Savaşta her tur başında bu havuzdan ağırlığa göre 1 kart çekilir. Oynanmayan rastgele kartlar elde birikir.")]
    [SerializeField] private List<WeightedCard> randomPool = new List<WeightedCard>();
    [Tooltip("Elde en fazla kaç kart olabilir (sabit kartlar dahil).")]
    [SerializeField, Min(1)] private int maxHandSize = 9;

    [Header("Ana Drone: Oyun Başında Elde Olan Kartlar (isteğe bağlı)")]
    [SerializeField] private List<CardData> startingCards = new List<CardData>();

    [Header("Dost Drone")]
    [Tooltip("Dost drone kartını oynadıktan sonra sıranın otomatik geçmesi için bekleme (animasyon/yazı görünsün diye).")]
    [SerializeField, Min(0f)] private float allyAutoEndDelay = 0.6f;

    public int MaxHandSize => maxHandSize;
    /// <summary>Elde yeni (sabit olmayan) bir kart için yer var mı? Sabit kartların yeri her zaman ayrılmıştır.</summary>
    public bool HasRoom => NonFixedCount() < maxHandSize - fixedCards.Count;

    public List<CardData> Hand { get; } = new List<CardData>();
    public event Action OnHandChanged;

    private Unit activeUnit;
    private CardData pendingCard;
    // Aynı karttan birden fazla varsa hangisinin seçildiğini ayırt etmek için eldeki sırası.
    private int pendingIndex = -1;
    private int clickConsumedFrame = -1;
    private ExplosiveBarrel hoveredBarrel;

    public bool IsTargeting => pendingCard != null;
    public CardData PendingCard => pendingCard;
    public int PendingIndex => pendingIndex;

    public bool BlocksMapInput => IsTargeting || clickConsumedFrame == Time.frameCount;

    private void Awake()
    {
        Instance = this;
        fixedCards.RemoveAll(c => c == null);
        startingCards.RemoveAll(c => c == null);
        randomPool.RemoveAll(w => w == null || w.card == null);
        Hand.AddRange(startingCards);
    }

    private void Start()
    {
        ScrapUI.Instance.enabled = true;
        ScrapInventory.OnChanged += NotifyHandChanged;
    }

    private void OnDestroy()
    {
        ScrapInventory.OnChanged -= NotifyHandChanged;
    }

    private Unit GetMainUnit()
    {
        if (TurnManager.Instance == null) return null;
        Unit first = null;
        foreach (Unit u in TurnManager.Instance.playerUnits)
        {
            if (u == null) continue;
            if (u.isMainDrone) return u;
            if (first == null && u.usesCpu) first = u;
        }
        return first;
    }

    public Unit GetActiveUnit()
    {
        TurnManager tm = TurnManager.Instance;
        if (tm != null && tm.IsInCombat() && tm.CurrentPlayerUnit != null) return tm.CurrentPlayerUnit;
        if (activeUnit != null && activeUnit.isPlayerOwned && !activeUnit.IsDead) return activeUnit;
        return GetMainUnit();
    }

    public void SetActiveUnit(Unit u)
    {
        if (u == activeUnit) return;
        CancelTargeting();
        activeUnit = u;
        NotifyHandChanged();
    }

    public List<CardData> CurrentHand
    {
        get
        {
            Unit u = GetActiveUnit();
            if (u != null)
            {
                DroneUnit d = u.GetComponent<DroneUnit>();
                if (d != null && d.isAlly) return d.kit;
            }
            return Hand;
        }
    }

    /// <summary>Ele kart ekler. El doluysa eklemez ve false döner (kart çağıranda kalır).</summary>
    public bool AddCard(CardData card)
    {
        if (card == null) return false;
        if (!HasRoom) return false;
        Hand.Add(card);
        NotifyHandChanged();
        return true;
    }

    private int NonFixedCount()
    {
        int n = 0;
        var seenFixed = new HashSet<CardData>();
        foreach (CardData c in Hand)
        {
            if (c == null) continue;
            if (fixedCards.Contains(c) && seenFixed.Add(c)) continue;
            n++;
        }
        return n;
    }

    /// <summary>
    /// Ana drone'un tur başı: sabit kartlar elde yoksa geri gelir (birikmez, hep en başta durur),
    /// savaştaysa havuzdan 1 rastgele kart çekilir (el doluysa çekilmez).
    /// </summary>
    public void OnPlayerTurnStart()
    {
        CancelTargeting();
        activeUnit = null;

        for (int i = 0; i < fixedCards.Count; i++)
        {
            CardData c = fixedCards[i];
            if (c != null && !Hand.Contains(c)) Hand.Insert(Mathf.Min(i, Hand.Count), c);
        }

        bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat();
        if (inCombat) DrawRandom();

        NotifyHandChanged();
    }

    private void DrawRandom()
    {
        CardData drawn = PickRandom();
        if (drawn == null) return;

        Unit main = GetMainUnit();
        if (!HasRoom)
        {
            if (main != null) FloatingText.Spawn(main.transform.position, "EL DOLU", new Color(1f, 0.55f, 0.3f), 1);
            return;
        }
        Hand.Add(drawn);
        if (main != null) FloatingText.Spawn(main.transform.position, "+ " + drawn.cardName, new Color(0.75f, 0.9f, 1f), 1);
    }

    private CardData PickRandom()
    {
        bool hasAllies = HasAllyDrones();
        bool Usable(WeightedCard w) => w != null && w.card != null && w.weight > 0 && (hasAllies || w.card.chargeAll <= 0);

        int total = 0;
        foreach (WeightedCard w in randomPool) if (Usable(w)) total += w.weight;
        if (total <= 0) return null;

        int roll = UnityEngine.Random.Range(0, total);
        foreach (WeightedCard w in randomPool)
        {
            if (!Usable(w)) continue;
            if (roll < w.weight) return w.card;
            roll -= w.weight;
        }
        return null;
    }

    /// <summary>Şarj gibi sadece dost drone'larla işe yarayan kartlar, sahada dost drone yokken çekilmez.</summary>
    private static bool HasAllyDrones()
    {
        if (TurnManager.Instance == null) return false;
        foreach (Unit u in TurnManager.Instance.playerUnits)
        {
            if (u == null || u.IsDead) continue;
            DroneUnit d = u.GetComponent<DroneUnit>();
            if (d != null && d.isAlly) return true;
        }
        return false;
    }

    public void RefreshUI() { NotifyHandChanged(); }

    public bool CanPlay(CardData card)
    {
        if (card == null) return false;

        TurnManager tm = TurnManager.Instance;
        if (tm == null || tm.CurrentState != TurnState.PlayerTurn || !tm.IsInCombat()) return false;

        Unit unit = GetActiveUnit();
        if (unit == null) return false;

        if (unit.usesCpu)
        {
            if (unit.currentCPU < card.cpuCost) return false;
            if (card.scrapCost > ScrapInventory.Count) return false;
        }
        else if (unit.cardsPlayedThisTurn >= unit.EffectiveCardsPerTurn) return false;

        if (card.cardType == CardType.Summon && card.summonPrefab == null) return false;
        // Ana drone kendini patlatırsa oyun biter; bu kart sadece dost drone'lar içindir.
        if (card.selfDestruct && unit.isMainDrone) return false;
        return true;
    }

    public void OnCardClicked(CardData card)
    {
        OnCardClicked(card, CurrentHand.IndexOf(card));
    }

    /// <summary>handIndex: kartın eldeki sırası. Aynı karttan iki tane varken sadece tıklanan oynanır/seçilir.</summary>
    public void OnCardClicked(CardData card, int handIndex)
    {
        List<CardData> hand = CurrentHand;
        if (handIndex < 0 || handIndex >= hand.Count || hand[handIndex] != card) handIndex = hand.IndexOf(card);
        if (handIndex < 0) return;

        if (pendingCard == card && pendingIndex == handIndex)
        {
            Sfx.Play("ui_click", 0.5f);
            CancelTargeting();
            NotifyHandChanged();
            return;
        }

        CancelTargeting();
        if (!CanPlay(card)) { Sfx.Play("card_deny", 0.6f); NotifyHandChanged(); return; }

        switch (card.cardType)
        {
            case CardType.Attack: BeginTargeting(card, handIndex); break;
            case CardType.Summon: PlaySummon(card, handIndex); break;
            default: PlayImmediate(card, handIndex); break;
        }
    }

    public void CancelTargeting()
    {
        if (pendingCard == null) return;
        pendingCard = null;
        pendingIndex = -1;
        ClearBarrelPreview();
        if (HighlightManager.Instance != null) HighlightManager.Instance.ClearHighlights();
        NotifyHandChanged();
    }

    private void Pay(CardData card, Unit unit, int handIndex = -1)
    {
        bool fromMainHand = ReferenceEquals(CurrentHand, Hand);

        if (unit.usesCpu)
        {
            if (card.scrapCost > 0) ScrapInventory.TrySpend(card.scrapCost);
            unit.UseCPU(card.cpuCost);
        }
        else
        {
            unit.cardsPlayedThisTurn++;
        }

        if (fromMainHand)
        {
            // Oynanan kopyayı kaldır (aynı karttan birden fazla varsa doğru olanı).
            if (handIndex >= 0 && handIndex < Hand.Count && Hand[handIndex] == card) Hand.RemoveAt(handIndex);
            else Hand.Remove(card);
        }
    }

    private void PlayImmediate(CardData card, int handIndex = -1)
    {
        Unit unit = GetActiveUnit();
        if (unit == null) return;

        Pay(card, unit, handIndex);
        Sfx.Play("card_play", 0.6f);
        Vector3 pos = unit.transform.position;

        if (card.cardType == CardType.Defense && !card.shield.IsZero) unit.AddShield(card.RollShield());

        if (card.tauntTurns > 0)
        {
            unit.tauntTurns = Mathf.Max(unit.tauntTurns, card.tauntTurns);
            FloatingText.Spawn(pos, "TAUNT", new Color(1f, 0.6f, 0.2f), 1);
        }

        if (card.cpuRestore > 0)
        {
            foreach (Unit u in new List<Unit>(TurnManager.Instance.playerUnits))
            {
                if (u == null || !u.usesCpu) continue;
                u.RestoreCPU(card.cpuRestore);
                FloatingText.Spawn(u.transform.position, "+" + card.cpuRestore + " CPU", new Color(0.4f, 1f, 1f), 1);
            }
        }

        if (card.chargeAll > 0 || card.allyExtraCardsNextTurn > 0)
        {
            foreach (Unit u in new List<Unit>(TurnManager.Instance.playerUnits))
            {
                if (u == null || u.IsDead) continue;
                DroneUnit d = u.GetComponent<DroneUnit>();
                if (d != null && d.isAlly)
                {
                    if (card.chargeAll > 0) d.AddCharge(card.chargeAll);
                    if (card.allyExtraCardsNextTurn > 0)
                    {
                        u.bonusCardsNextTurn = Mathf.Max(u.bonusCardsNextTurn, card.allyExtraCardsNextTurn);
                        FloatingText.Spawn(u.transform.position, "SONRAKİ TUR 2x KART!", new Color(0.45f, 1f, 0.85f), 1);
                    }
                }
            }
        }

        if (card.selfDestruct)
        {
            Vector2Int c = GridManager.Instance.GetGridPosition(unit.transform.position);
            BlastUtil.Explode(c, card.blastRadius, card.blastDamage, unit);
            unit.Kill();
        }

        NotifyHandChanged();
        AfterCardPlayed(unit);
    }

    private void BeginTargeting(CardData card, int handIndex = -1)
    {
        List<Unit> targets = GetTargetsInRange(card);
        List<ExplosiveBarrel> barrels = GetBarrelsInRange(card);

        // Menzilde hedef olmasa da kart seçilir ve menzil gösterilir; oyuncu nereye kadar vurabildiğini görür.
        // Boş bir yere ya da sağ tıklayınca seçim iptal olur.
        pendingCard = card;
        pendingIndex = handIndex;
        if (targets.Count == 0 && barrels.Count == 0)
        {
            Sfx.Play("card_deny", 0.6f);
            Unit attacker = GetActiveUnit();
            if (attacker != null)
                FloatingText.Spawn(attacker.transform.position, "MENZİLDE HEDEF YOK", new Color(1f, 0.6f, 0.3f), 1);
        }
        else
        {
            Sfx.Play("card_select", 0.6f);
        }

        List<Node> nodes = new List<Node>();
        foreach (Unit t in targets)
        {
            Node n = GridManager.Instance.GetNode(GridManager.Instance.GetGridPosition(t.transform.position));
            if (n != null) nodes.Add(n);
        }
        foreach (ExplosiveBarrel b in barrels)
        {
            Node n = GridManager.Instance.GetNode(b.Cell);
            if (n != null) nodes.Add(n);
        }
        HighlightManager.Instance.ShowTargets(nodes, GetAttackRangeCells(card, nodes));
        NotifyHandChanged();
    }

    /// <summary>
    /// Kartın vurabileceği bütün kareler (hedeflemeyle aynı kural: InCardRange ve görüş hattı).
    /// Duvar kareleri ve duvar arkası çizilmez; hedeflerin durduğu kareler her zaman dahildir.
    /// </summary>
    private HashSet<Vector2Int> GetAttackRangeCells(CardData card, List<Node> targetNodes)
    {
        HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        Unit attacker = GetActiveUnit();
        if (attacker == null || card == null) return cells;

        GridManager gm = GridManager.Instance;
        Vector2Int from = gm.GetGridPosition(attacker.transform.position);
        int r = Mathf.Max(0, card.range);

        for (int dx = -r; dx <= r; dx++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                Vector2Int c = new Vector2Int(from.x + dx, from.y + dy);
                if (!InCardRange(from, c, r)) continue;
                Node n = gm.GetNode(c);
                if (n == null || !n.isWalkable) continue;
                if (!gm.HasLineOfSight(from, c)) continue; // duvarın arkası menzile girmez
                cells.Add(c);
            }
        }

        if (targetNodes != null)
            foreach (Node n in targetNodes)
                if (n != null) cells.Add(n.gridPosition);
        return cells;
    }

    private void Update()
    {
        if (!IsTargeting) return;

        TurnManager tm = TurnManager.Instance;
        if (tm == null || tm.CurrentState != TurnState.PlayerTurn || !tm.IsInCombat())
        {
            CancelTargeting();
            return;
        }

        UpdateBarrelPreview();

        if (SettingsMenu.IsOpen) return; // Ayarlar açıkken haritaya tıklanmasın

        if (Input.GetMouseButtonDown(1))
        {
            clickConsumedFrame = Time.frameCount;
            CancelTargeting();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            clickConsumedFrame = Time.frameCount;

            Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            Vector2Int clickedPos = GridManager.Instance.GetGridPosition(mouseWorldPos);

            foreach (Unit enemy in GetTargetsInRange(pendingCard))
            {
                if (GridManager.Instance.GetGridPosition(enemy.transform.position) == clickedPos)
                {
                    ExecuteAttack(pendingCard, enemy);
                    return;
                }
            }

            foreach (ExplosiveBarrel barrel in GetBarrelsInRange(pendingCard))
            {
                if (barrel.Cell == clickedPos)
                {
                    ExecuteBarrelAttack(pendingCard, barrel);
                    return;
                }
            }

            CancelTargeting();
        }
    }

    private bool RollHit(CardData card, Vector3 pos)
    {
        if (UnityEngine.Random.value > card.hitChance)
        {
            FloatingText.Spawn(pos, "ISKA", new Color(0.8f, 0.8f, 0.8f));
            Sfx.Play("miss", 0.6f);
            return false;
        }
        return true;
    }

    private void ExecuteAttack(CardData card, Unit target)
    {
        Unit attacker = GetActiveUnit();
        if (attacker == null || target == null) { CancelTargeting(); return; }

        Pay(card, attacker, pendingIndex);
        pendingCard = null;
        pendingIndex = -1;
        ClearBarrelPreview();
        HighlightManager.Instance.ClearHighlights();

        attacker.PlayAttack(card != null && card.range > 1);

        if (RollHit(card, target.transform.position))
        {
            if (card.stunChance > 0f && UnityEngine.Random.value <= card.stunChance)
            {
                target.stunTurns = Mathf.Max(target.stunTurns, card.stunTurns);
                FloatingText.Spawn(target.transform.position, "STUN!", new Color(1f, 0.9f, 0.3f), 1);
                Sfx.Play("stun", 0.7f);
            }
            int dmg = card.RollDamage(out bool crit, out float roll01);
            target.TakeDamage(dmg, crit, roll01);
        }

        NotifyHandChanged();
        AfterCardPlayed(attacker);
    }

    private void ExecuteBarrelAttack(CardData card, ExplosiveBarrel barrel)
    {
        Unit attacker = GetActiveUnit();
        if (attacker == null || barrel == null) { CancelTargeting(); return; }

        Pay(card, attacker, pendingIndex);
        pendingCard = null;
        pendingIndex = -1;
        ClearBarrelPreview();
        HighlightManager.Instance.ClearHighlights();

        attacker.PlayAttack(card != null && card.range > 1);
        if (RollHit(card, barrel.transform.position)) barrel.Explode();
        NotifyHandChanged();
        AfterCardPlayed(attacker);
    }

    /// <summary>
    /// Kart oynandıktan sonraki savaş temposu:
    /// - Dost drone'un kart hakkı bittiyse kısa beklemeden sonra sıra otomatik geçer.
    /// - Diğer durumlarda saldırı/etki animasyonunun okunması için savaş hızına ölçekli kısa hamle beklemesi uygulanır.
    /// </summary>
    private void AfterCardPlayed(Unit unit)
    {
        TurnManager tm = TurnManager.Instance;
        if (unit == null || unit.IsDead || tm == null || !tm.IsInCombat() || tm.IsGameOver) return;

        if (!unit.usesCpu && unit.cardsPlayedThisTurn >= unit.EffectiveCardsPerTurn && tm.CurrentPlayerUnit == unit)
        {
            StartCoroutine(AutoEndAllyTurn(unit));
            return;
        }

        StartCoroutine(CombatActionBeat(0.55f));
    }

    private IEnumerator CombatActionBeat(float baseSeconds)
    {
        TurnManager tm = TurnManager.Instance;
        if (tm == null || !tm.IsInCombat() || tm.IsGameOver) yield break;
        tm.SetBusy();
        yield return CombatSpeed.Wait(baseSeconds);
        tm.ClearBusy();
    }

    private IEnumerator AutoEndAllyTurn(Unit unit)
    {
        TurnManager tm = TurnManager.Instance;
        tm.SetBusy();
        yield return CombatSpeed.Wait(Mathf.Max(0.2f, allyAutoEndDelay) * 1.9f);
        tm.ClearBusy();

        if (tm.IsGameOver) yield break;
        if (unit != null && !unit.IsDead && tm.CurrentPlayerUnit == unit && tm.CurrentState == TurnState.PlayerTurn)
            tm.EndPlayerTurn();
    }

    private void PlaySummon(CardData card, int handIndex = -1)
    {
        Unit caster = GetActiveUnit();
        if (caster == null) return;

        Vector2Int from = GridManager.Instance.GetGridPosition(caster.transform.position);
        Vector2Int[] dirs =
        {
            Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        Vector2Int? spot = null;
        foreach (Vector2Int d in dirs)
        {
            Vector2Int c = from + d;
            Node n = GridManager.Instance.GetNode(c);
            if (n == null || !n.isWalkable || IsOccupied(c)) continue;
            spot = c;
            break;
        }

        if (spot == null)
        {
            Debug.Log("Drone çağıracak boş kare yok!");
            Sfx.Play("card_deny", 0.6f);
            NotifyHandChanged();
            return;
        }

        Pay(card, caster, handIndex);

        Sfx.Play("summon", 0.75f);
        GameObject go = Instantiate(card.summonPrefab, GridManager.Instance.GetWorldPosition(spot.Value), Quaternion.identity);
        Unit ally = go.GetComponent<Unit>();
        if (ally != null)
        {
            ally.isPlayerOwned = true;
            TurnManager.Instance.RegisterUnit(ally);
            TurnManager.Instance.AddToPlayerQueue(ally);
            if (TurnOrderUI.Instance != null) TurnOrderUI.Instance.AddUnitToQueue(ally);
        }

        NotifyHandChanged();
        AfterCardPlayed(caster);
    }

    private bool IsOccupied(Vector2Int cell)
    {
        return GridManager.Instance != null && GridManager.Instance.IsCellOccupied(cell);
    }

    private List<ExplosiveBarrel> GetBarrelsInRange(CardData card)
    {
        List<ExplosiveBarrel> result = new List<ExplosiveBarrel>();
        Unit attacker = GetActiveUnit();
        if (attacker == null) return result;

        Vector2Int from = GridManager.Instance.GetGridPosition(attacker.transform.position);
        foreach (ExplosiveBarrel b in ExplosiveBarrel.All)
        {
            if (b == null) continue;
            if (FogOfWar.Instance != null && !FogOfWar.Instance.IsVisible(b.Cell)) continue;
            if (InCardRange(from, b.Cell, card.range) && GridManager.Instance.HasLineOfSight(from, b.Cell)) result.Add(b);
        }
        return result;
    }

    private void UpdateBarrelPreview()
    {
        ExplosiveBarrel target = null;
        if (pendingCard != null && Camera.main != null &&
            !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            Vector2Int cell = GridManager.Instance.GetGridPosition(Camera.main.ScreenToWorldPoint(Input.mousePosition));
            foreach (ExplosiveBarrel b in GetBarrelsInRange(pendingCard))
                if (b.Cell == cell) { target = b; break; }
        }

        if (target == hoveredBarrel) return;
        if (hoveredBarrel != null) hoveredBarrel.HidePreview();
        hoveredBarrel = target;
        if (hoveredBarrel != null) hoveredBarrel.ShowPreview();
    }

    private void ClearBarrelPreview()
    {
        if (hoveredBarrel != null) hoveredBarrel.HidePreview();
        hoveredBarrel = null;
    }

    private List<Unit> GetTargetsInRange(CardData card)
    {
        List<Unit> result = new List<Unit>();
        Unit attacker = GetActiveUnit();
        if (attacker == null) return result;

        Vector2Int from = GridManager.Instance.GetGridPosition(attacker.transform.position);

        foreach (Unit enemy in TurnManager.Instance.enemyUnits)
        {
            if (enemy == null) continue;

            EnemyAI ai = enemy.GetComponent<EnemyAI>();
            if (ai == null || !ai.isAwake) continue;

            Vector2Int to = GridManager.Instance.GetGridPosition(enemy.transform.position);

            if (FogOfWar.Instance != null && !FogOfWar.Instance.IsVisible(to)) continue;
            // Duvar arkasındaki düşman vurulamaz.
            if (InCardRange(from, to, card.range) && GridManager.Instance.HasLineOfSight(from, to)) result.Add(enemy);
        }
        return result;
    }

    /// <summary>
    /// Kart menzili kuralı: menzil 1 (yakın saldırı) komşu 8 kareyi kapsar (çaprazlar dahil);
    /// daha uzun menzillerde Manhattan mesafesi kullanılır.
    /// </summary>
    private static bool InCardRange(Vector2Int from, Vector2Int to, int range)
    {
        int dx = Mathf.Abs(from.x - to.x), dy = Mathf.Abs(from.y - to.y);
        if (range <= 1) return Mathf.Max(dx, dy) <= range;
        return dx + dy <= range;
    }

    private void NotifyHandChanged() { OnHandChanged?.Invoke(); }
}
