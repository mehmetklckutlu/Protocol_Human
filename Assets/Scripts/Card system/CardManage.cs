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
    [Tooltip("Savaşta her tur başında bu havuzdan kurallara uygun 2 kart çekilir (1'i kesin Saldırı, aynı kart ve aynı CPU bedeli olamaz).")]
    [SerializeField] private List<WeightedCard> randomPool = new List<WeightedCard>();
    [Tooltip("Savaşta her tur başında çekilen kart sayısı.")]
    [SerializeField, Min(1)] private int cardsDrawnPerTurn = 2;
    [Tooltip("Elde zaten bulunan bir kartın tekrar gelme ağırlık çarpanı (kopya başına).")]
    [SerializeField, Range(0.05f, 1f)] private float duplicateWeightFactor = 0.30f;
    [Tooltip("Elde en fazla kaç kart olabilir.")]
    [SerializeField, Min(1)] private int maxHandSize = 9;

    public IReadOnlyList<WeightedCard> RandomPool => randomPool;

    [Header("Ana Drone: Oyun Başında Elde Olan Kartlar (isteğe bağlı)")]
    [SerializeField] private List<CardData> startingCards = new List<CardData>();
    [Tooltip("Oyun başında rastgele havuzdan (randomPool) ele verilecek ekstra kart sayısı.")]
    [SerializeField, Min(0)] private int startingRandomCards = 1;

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
    private readonly List<SpriteRenderer> aoePreviewTiles = new List<SpriteRenderer>();
    private Vector2Int lastAoePreviewCenter = new Vector2Int(int.MinValue, int.MinValue);
    // "Önceki tur kart oynamadıysan yeni turda kart kazanamazsın" takibi
    private bool hasCompletedCombatTurn;
    private bool playedCardThisMainTurn;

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
        foreach (CardData c in startingCards)
        {
            if (c.cardType == CardType.Summon) BlueprintInventory.Add(c);
            else Hand.Add(c);
        }
        if (startingRandomCards > 0 && randomPool.Count > 0)
        {
            var starterDrawn = new List<CardData>(startingRandomCards);
            for (int i = 0; i < startingRandomCards; i++)
            {
                if (!HasRoom) break;
                CardData picked = PickWeightedFromPool(false, starterDrawn);
                if (picked == null) picked = PickWeightedFromPool(false, starterDrawn, ignoreCpuConstraint: true);
                if (picked == null) break;
                if (picked.cardType == CardType.Summon) BlueprintInventory.Add(picked);
                else Hand.Add(picked);
                starterDrawn.Add(picked);
            }
        }
    }

    private void Start()
    {
        ScrapUI.Instance.enabled = true;
        ScrapInventory.OnChanged += NotifyHandChanged;
    }

    private void OnDestroy()
    {
        ScrapInventory.OnChanged -= NotifyHandChanged;
        for (int i = 0; i < aoePreviewTiles.Count; i++)
            if (aoePreviewTiles[i] != null) Destroy(aoePreviewTiles[i].gameObject);
        aoePreviewTiles.Clear();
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

    /// <summary>Ele kart ekler. Blueprintler artık kart eline değil BlueprintInventory'e gider. El doluysa eklemez ve false döner.</summary>
    public bool AddCard(CardData card)
    {
        if (card == null) return false;
        if (card.cardType == CardType.Summon)
            return BlueprintInventory.Add(card);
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

    /// <summary>Savaş bittiğinde kart çekme geçmişini sıfırlar (bir sonraki savaşın 1. turu normal 2 kart çeker).</summary>
    public void OnCombatEnded()
    {
        hasCompletedCombatTurn = false;
        playedCardThisMainTurn = false;
    }

    /// <summary>
    /// Ana drone'un tur başı:
    /// - Savaşta önceki tur hiç kart oynamadıysa (ve elinde kart varsa) yeni kart kazanamaz.
    /// - Aksi halde havuzdan toplam 2 kart çeker:
    ///   1. kart mutlaka Saldırı kartıdır;
    ///   2. kart tüm havuzdan çekilir ama 1. kartla aynı kart olamaz ve aynı CPU bedelinde olamaz;
    ///   elde zaten olan kartların gelme ihtimali azalır; Şarj sadece sahada dost drone varsa gelebilir.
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
        if (inCombat)
        {
            // Önceki tur ana drone hiç kart oynamadıysa yeni kart gelmez (el tamamen boşsa kilitlenmeyi önlemek için izin verilir).
            if (hasCompletedCombatTurn && !playedCardThisMainTurn && Hand.Count > 0)
            {
                Unit main = GetMainUnit();
                if (main != null)
                    FloatingText.Spawn(main.transform.position, "KART YOK (ÖNCEKİ TUR BOŞ)", new Color(1f, 0.58f, 0.35f), 1);
            }
            else
            {
                DrawTurnCards();
            }

            hasCompletedCombatTurn = true;
            playedCardThisMainTurn = false;
        }

        NotifyHandChanged();
    }

    private void DrawTurnCards()
    {
        Unit main = GetMainUnit();
        if (!HasRoom)
        {
            if (main != null) FloatingText.Spawn(main.transform.position, "EL DOLU", new Color(1f, 0.55f, 0.3f), 1);
            return;
        }

        int drawCount = Mathf.Max(1, cardsDrawnPerTurn);
        var drawnThisTurn = new List<CardData>(drawCount);

        for (int slot = 0; slot < drawCount; slot++)
        {
            if (!HasRoom) break;

            bool mustBeAttack = (slot == 0);
            CardData picked = PickWeightedFromPool(mustBeAttack, drawnThisTurn);
            // Çok dar özel havuzda CPU kısıtı yüzünden 2. kart bulunamazsa yalnızca aynı kart yasağıyla yedek dene.
            if (picked == null && slot > 0)
                picked = PickWeightedFromPool(false, drawnThisTurn, ignoreCpuConstraint: true);
            if (picked == null) break;

            Hand.Add(picked);
            drawnThisTurn.Add(picked);
        }

        if (main != null && drawnThisTurn.Count > 0)
        {
            string label = drawnThisTurn.Count == 1
                ? "+ " + drawnThisTurn[0].cardName
                : "+ " + drawnThisTurn[0].cardName + " / " + drawnThisTurn[1].cardName;
            FloatingText.Spawn(main.transform.position, label, new Color(0.75f, 0.92f, 1f), 1);
        }
    }

    private CardData PickWeightedFromPool(bool attackOnly, List<CardData> alreadyDrawn, bool ignoreCpuConstraint = false)
    {
        bool hasAllies = HasAllyDrones();
        var candidates = new List<(CardData card, float weight)>();
        float total = 0f;

        foreach (WeightedCard w in randomPool)
        {
            if (w == null || w.card == null || w.weight <= 0) continue;
            CardData c = w.card;

            // Taunt ana drone'a gelemez (yalnızca Boss dost drone kullanır).
            if (c.tauntTurns > 0) continue;
            // Şarj kartı yalnızca sahada dost drone varsa gelebilir.
            if (c.chargeAll > 0 && !hasAllies) continue;
            if (attackOnly && c.cardType != CardType.Attack) continue;

            if (alreadyDrawn != null && alreadyDrawn.Count > 0)
            {
                bool blocked = false;
                for (int i = 0; i < alreadyDrawn.Count; i++)
                {
                    CardData prev = alreadyDrawn[i];
                    if (prev == c) { blocked = true; break; }
                    if (!ignoreCpuConstraint && prev.cpuCost == c.cpuCost) { blocked = true; break; }
                }
                if (blocked) continue;
            }

            // Zaten elde olan kartın gelme ihtimali daha azdır.
            // Ayrıca elde herhangi bir savunma/kalkan kartı (Kalkan/Sıvışma) varsa yeni kalkan kartı birikmesin diye ek sönümleme uygulanır.
            int ownedCopies = CountInHand(c);
            float factor = ownedCopies <= 0 ? 1f : Mathf.Pow(duplicateWeightFactor, ownedCopies);
            if (c.cardType == CardType.Defense)
            {
                int defenseInHand = CountDefenseInHand();
                if (defenseInHand > 0) factor *= Mathf.Pow(0.45f, defenseInHand);
            }
            float effWeight = Mathf.Max(0.25f, w.weight * factor);

            candidates.Add((c, effWeight));
            total += effWeight;
        }

        if (total <= 0f || candidates.Count == 0) return null;

        float roll = UnityEngine.Random.Range(0f, total);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (roll < candidates[i].weight) return candidates[i].card;
            roll -= candidates[i].weight;
        }
        return candidates[candidates.Count - 1].card;
    }

    private int CountInHand(CardData card)
    {
        int count = 0;
        for (int i = 0; i < Hand.Count; i++)
            if (Hand[i] == card) count++;
        return count;
    }

    private int CountDefenseInHand()
    {
        int count = 0;
        for (int i = 0; i < Hand.Count; i++)
            if (Hand[i] != null && Hand[i].cardType == CardType.Defense) count++;
        return count;
    }

    /// <summary>Düşman ganimetleri için ana drone kart havuzundan ağırlıklı tek kart seçer (Yardım Çağrısı en nadir).</summary>
    public CardData PickWeightedDropCard(List<CardData> allowedCards)
    {
        bool hasAllies = HasAllyDrones();
        var candidates = new List<(CardData card, float weight)>();
        float total = 0f;

        if (allowedCards != null && allowedCards.Count > 0)
        {
            for (int i = 0; i < allowedCards.Count; i++)
            {
                CardData c = allowedCards[i];
                if (c == null || c.tauntTurns > 0) continue;
                if (c.chargeAll > 0 && !hasAllies) continue;

                float baseWeight = GetPoolWeight(c);
                int owned = CountInHand(c);
                float factor = owned <= 0 ? 1f : Mathf.Pow(duplicateWeightFactor, owned);
                if (c.cardType == CardType.Defense)
                {
                    int defenseInHand = CountDefenseInHand();
                    if (defenseInHand > 0) factor *= Mathf.Pow(0.45f, defenseInHand);
                }
                float eff = Mathf.Max(0.25f, baseWeight * factor);
                candidates.Add((c, eff));
                total += eff;
            }
        }

        if (total <= 0f || candidates.Count == 0) return null;

        float roll = UnityEngine.Random.Range(0f, total);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (roll < candidates[i].weight) return candidates[i].card;
            roll -= candidates[i].weight;
        }
        return candidates[candidates.Count - 1].card;
    }

    private float GetPoolWeight(CardData card)
    {
        for (int i = 0; i < randomPool.Count; i++)
        {
            WeightedCard w = randomPool[i];
            if (w != null && w.card == card && w.weight > 0) return w.weight;
        }
        return 10f;
    }

    /// <summary>Şarj gibi sadece dost drone'larla işe yarayan kartlar, sahada dost drone yokken çekilmez.</summary>
    public static bool HasAllyDrones()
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
        // Ana drone kendini patlatamaz ve Taunt oynayamaz (Taunt yalnızca Boss dost drone'a aittir).
        if (card.selfDestruct && unit.isMainDrone) return false;
        if (card.tauntTurns > 0 && unit.isMainDrone) return false;
        // Şarj kartı sahada dost drone yoksa boşa harcanmasın.
        if (card.chargeAll > 0 && !HasAllyDrones()) return false;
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
        if (!CanPlay(card))
        {
            Sfx.Play("card_deny", 0.6f);
            if (card != null && card.chargeAll > 0 && !HasAllyDrones())
            {
                Unit main = GetMainUnit() ?? GetActiveUnit();
                if (main != null) FloatingText.Spawn(main.transform.position, "DOST DRONE YOK", new Color(1f, 0.52f, 0.35f), 1);
            }
            NotifyHandChanged();
            return;
        }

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
            playedCardThisMainTurn = true;
            // Oynanan kopyayı kaldır (aynı karttan birden fazla varsa doğru olanı).
            if (handIndex >= 0 && handIndex < Hand.Count && Hand[handIndex] == card) Hand.RemoveAt(handIndex);
            else Hand.Remove(card);
        }
    }

    private void PlayImmediate(CardData card, int handIndex = -1)
    {
        Unit unit = GetActiveUnit();
        if (unit == null) return;

        // Yardım Çağrısı: boş kare yoksa CPU harcamadan reddet.
        List<Vector2Int> multiSpots = null;
        if (card.summonPrefabs != null && card.summonPrefabs.Length > 0)
        {
            multiSpots = FindOpenSpawnSpots(unit, card.summonPrefabs.Length);
            if (multiSpots.Count == 0)
            {
                Sfx.Play("card_deny", 0.6f);
                FloatingText.Spawn(unit.transform.position, "BOŞ KARE YOK", new Color(1f, 0.45f, 0.35f), 1);
                NotifyHandChanged();
                return;
            }
        }

        Pay(card, unit, handIndex);
        Sfx.Play("card_play", 0.6f);
        Vector3 pos = unit.transform.position;

        if (card.cardType == CardType.Defense && !card.shield.IsZero) unit.AddShield(card.RollShield());

        if (card.bonusMovePercent > 0f)
        {
            int bonusMove = Mathf.Max(1, Mathf.CeilToInt(unit.maxMovement * card.bonusMovePercent));
            unit.AddBonusMovement(bonusMove);
            FloatingText.Spawn(pos, "+" + bonusMove + " HAREKET", new Color(0.45f, 1f, 0.72f), 1);
        }

        if (card.bonusCritChanceThisTurn > 0f)
        {
            unit.AddBonusCritChance(card.bonusCritChanceThisTurn);
            FloatingText.Spawn(pos, "+%" + Mathf.RoundToInt(card.bonusCritChanceThisTurn * 100) + " KRİTİK!", new Color(1f, 0.86f, 0.28f), 1);
        }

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

        if (multiSpots != null && card.summonPrefabs != null)
        {
            int count = Mathf.Min(multiSpots.Count, card.summonPrefabs.Length);
            for (int i = 0; i < count; i++)
            {
                if (card.summonPrefabs[i] != null)
                    SpawnAllyPrefab(card.summonPrefabs[i], multiSpots[i]);
            }
            FloatingText.Spawn(pos, "YARDIM GELDİ!", new Color(1f, 0.88f, 0.35f), 1);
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
        UpdateAoePreview();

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
            Vector2Int targetCell = GridManager.Instance.GetGridPosition(target.transform.position);
            float effectiveCrit = Mathf.Clamp01(card.critChance + attacker.bonusCritChanceThisTurn);

            if (card.stunChance > 0f && UnityEngine.Random.value <= card.stunChance)
            {
                target.stunTurns = Mathf.Max(target.stunTurns, card.stunTurns);
                FloatingText.Spawn(target.transform.position, "STUN!", new Color(1f, 0.9f, 0.3f), 1);
                Sfx.Play("stun", 0.7f);
            }
            int dmg = card.RollDamage(out bool crit, out float roll01, attacker.bonusCritChanceThisTurn);
            target.TakeDamage(dmg, crit, roll01);

            if (card.aoeRadius > 0)
                BlastUtil.ExplodeEnemiesOnly(targetCell, card.aoeRadius, card.damage, effectiveCrit, target);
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
        Vector2Int barrelCell = barrel.Cell;
        if (RollHit(card, barrel.transform.position))
        {
            barrel.Explode();
            if (card.aoeRadius > 0)
            {
                float effectiveCrit = Mathf.Clamp01(card.critChance + attacker.bonusCritChanceThisTurn);
                BlastUtil.ExplodeEnemiesOnly(barrelCell, card.aoeRadius, card.damage, effectiveCrit, null);
            }
        }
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

    /// <summary>
    /// Sol ortadaki Blueprint HUD'ından bir dost drone çağrılabilir mi kontrol eder.
    /// CPU harcamaz, sadece savaşta kendi sıramızdayken ve yeterli hurda varsa çağrılabilir.
    /// </summary>
    public bool CanSummonBlueprint(CardData bp, out string failReason)
    {
        failReason = null;
        if (bp == null || bp.summonPrefab == null) { failReason = "GEÇERSİZ BLUEPRINT"; return false; }
        if (BlueprintInventory.GetCount(bp) <= 0) { failReason = "BLUEPRINT YOK"; return false; }

        TurnManager tm = TurnManager.Instance;
        if (tm == null || !tm.IsInCombat()) { failReason = "SADECE SAVAŞTA ÇAĞRILIR"; return false; }
        if (tm.IsGameOver || tm.CurrentState != TurnState.PlayerTurn) { failReason = "SENİN SIRAN DEĞİL"; return false; }
        if (SettingsMenu.IsOpen || DialogState.Active) { failReason = ""; return false; }

        if (bp.scrapCost > ScrapInventory.Count)
        {
            failReason = $"YETERSİZ HURDA ({ScrapInventory.Count}/{bp.scrapCost})";
            return false;
        }

        Unit caster = GetMainUnit() ?? GetActiveUnit();
        if (caster == null || caster.IsDead) { failReason = "DRONE YOK"; return false; }
        if (FindAdjacentSpawnSpot(caster) == null) { failReason = "BOŞ KARE YOK"; return false; }

        return true;
    }

    public bool TrySummonBlueprint(CardData bp)
    {
        if (!CanSummonBlueprint(bp, out string reason))
        {
            Sfx.Play("card_deny", 0.6f);
            Unit main = GetMainUnit() ?? GetActiveUnit();
            if (main != null && !string.IsNullOrEmpty(reason))
                FloatingText.Spawn(main.transform.position, reason, new Color(1f, 0.45f, 0.35f), 1);
            return false;
        }

        Unit caster = GetMainUnit() ?? GetActiveUnit();
        Vector2Int? spot = FindAdjacentSpawnSpot(caster);
        if (spot == null)
        {
            Sfx.Play("card_deny", 0.6f);
            return false;
        }

        CancelTargeting();

        if (bp.scrapCost > 0 && !ScrapInventory.TrySpend(bp.scrapCost))
        {
            Sfx.Play("card_deny", 0.6f);
            return false;
        }
        if (!BlueprintInventory.TryConsume(bp))
        {
            if (bp.scrapCost > 0) ScrapInventory.Add(bp.scrapCost);
            return false;
        }

        SpawnAllyDrone(bp, spot.Value);
        NotifyHandChanged();
        return true;
    }

    private Vector2Int? FindAdjacentSpawnSpot(Unit caster)
    {
        if (caster == null || GridManager.Instance == null) return null;
        Vector2Int from = GridManager.Instance.GetGridPosition(caster.transform.position);
        Vector2Int[] dirs =
        {
            Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        foreach (Vector2Int d in dirs)
        {
            Vector2Int c = from + d;
            Node n = GridManager.Instance.GetNode(c);
            if (n == null || !n.isWalkable || IsOccupied(c)) continue;
            return c;
        }
        return null;
    }

    private void SpawnAllyDrone(CardData card, Vector2Int spot)
    {
        if (card == null || card.summonPrefab == null) return;
        SpawnAllyPrefab(card.summonPrefab, spot);
    }

    private void SpawnAllyPrefab(GameObject prefab, Vector2Int spot)
    {
        if (prefab == null || GridManager.Instance == null) return;
        Sfx.Play("summon", 0.75f);
        GameObject go = Instantiate(prefab, GridManager.Instance.GetWorldPosition(spot), Quaternion.identity);
        Unit ally = go.GetComponent<Unit>();
        if (ally != null)
        {
            ally.isPlayerOwned = true;
            TurnManager.Instance.RegisterUnit(ally);
            TurnManager.Instance.AddToPlayerQueue(ally);
            if (TurnOrderUI.Instance != null) TurnOrderUI.Instance.AddUnitToQueue(ally);
        }
    }

    /// <summary>Yardım Çağrısı için ana drone'un etrafındaki en yakın boş ve yürünür kareleri (BFS) bulur.</summary>
    private List<Vector2Int> FindOpenSpawnSpots(Unit caster, int needed)
    {
        var spots = new List<Vector2Int>(needed);
        if (caster == null || GridManager.Instance == null || needed <= 0) return spots;

        GridManager gm = GridManager.Instance;
        Vector2Int origin = gm.GetGridPosition(caster.transform.position);
        var visited = new HashSet<Vector2Int> { origin };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(origin);

        Vector2Int[] dirs =
        {
            Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        while (queue.Count > 0 && spots.Count < needed)
        {
            Vector2Int cur = queue.Dequeue();
            if (Mathf.Max(Mathf.Abs(cur.x - origin.x), Mathf.Abs(cur.y - origin.y)) >= 3) continue;

            for (int i = 0; i < dirs.Length && spots.Count < needed; i++)
            {
                Vector2Int next = cur + dirs[i];
                if (!visited.Add(next)) continue;

                Node n = gm.GetNode(next);
                if (n == null || !n.isWalkable) continue;
                queue.Enqueue(next);

                if (!IsOccupied(next))
                    spots.Add(next);
            }
        }

        return spots;
    }

    private void PlaySummon(CardData card, int handIndex = -1)
    {
        Unit caster = GetActiveUnit();
        if (caster == null) return;

        Vector2Int? spot = FindAdjacentSpawnSpot(caster);
        if (spot == null)
        {
            Debug.Log("Drone çağıracak boş kare yok!");
            Sfx.Play("card_deny", 0.6f);
            NotifyHandChanged();
            return;
        }

        Pay(card, caster, handIndex);
        SpawnAllyDrone(card, spot.Value);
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
        ClearAoePreview();
    }

    /// <summary>Patlatma Saldırısı gibi alan hasarlı saldırı kartları seçiliyken, fare hedef üstündeyse 2 karelik patlama alanını gösterir.</summary>
    private void UpdateAoePreview()
    {
        if (pendingCard == null || pendingCard.aoeRadius <= 0 || Camera.main == null || GridManager.Instance == null ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            ClearAoePreview();
            return;
        }

        Vector2Int mouseCell = GridManager.Instance.GetGridPosition(Camera.main.ScreenToWorldPoint(Input.mousePosition));
        bool validTarget = false;
        foreach (Unit enemy in GetTargetsInRange(pendingCard))
        {
            if (GridManager.Instance.GetGridPosition(enemy.transform.position) == mouseCell)
            {
                validTarget = true;
                break;
            }
        }
        if (!validTarget)
        {
            foreach (ExplosiveBarrel b in GetBarrelsInRange(pendingCard))
                if (b.Cell == mouseCell) { validTarget = true; break; }
        }

        if (!validTarget)
        {
            ClearAoePreview();
            return;
        }

        if (mouseCell == lastAoePreviewCenter) return;
        lastAoePreviewCenter = mouseCell;

        GridManager gm = GridManager.Instance;
        int r = pendingCard.aoeRadius;
        List<Vector2Int> cells = new List<Vector2Int>();
        for (int dx = -r; dx <= r; dx++)
            for (int dy = -r; dy <= r; dy++)
            {
                Vector2Int c = mouseCell + new Vector2Int(dx, dy);
                if (!gm.IsInsideGrid(c)) continue;
                if (c != mouseCell && (gm.IsWall(c) || !gm.HasLineOfSight(mouseCell, c))) continue;
                cells.Add(c);
            }

        Color col = new Color(1f, 0.32f, 0.10f, 0.36f);
        while (aoePreviewTiles.Count < cells.Count)
            aoePreviewTiles.Add(RuntimeArt.MakeSquare(null, "AoePreview", col, gm.CellSize * 0.94f, 6, Vector3.zero));

        for (int i = 0; i < aoePreviewTiles.Count; i++)
        {
            bool on = i < cells.Count;
            aoePreviewTiles[i].gameObject.SetActive(on);
            if (on) aoePreviewTiles[i].transform.position = gm.GetWorldPosition(cells[i]);
        }
    }

    private void ClearAoePreview()
    {
        if (lastAoePreviewCenter.x == int.MinValue) return;
        lastAoePreviewCenter = new Vector2Int(int.MinValue, int.MinValue);
        for (int i = 0; i < aoePreviewTiles.Count; i++)
            if (aoePreviewTiles[i] != null) aoePreviewTiles[i].gameObject.SetActive(false);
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
