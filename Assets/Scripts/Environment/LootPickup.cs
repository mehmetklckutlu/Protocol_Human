using System.Collections.Generic;
using UnityEngine;

public class LootPickup : MonoBehaviour
{
    private static readonly List<LootPickup> All = new List<LootPickup>();

    private int scrap;
    private List<CardData> cards = new List<CardData>();
    private CardData blueprint;

    private Vector2Int cell;
    private SpriteRenderer glow;
    private SpriteRenderer icon;
    private bool collected;

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    public static void Spawn(Vector3 worldPos, int scrap, List<CardData> cards, CardData blueprint)
    {
        if (scrap <= 0 && (cards == null || cards.Count == 0)) return;
        if (GridManager.Instance == null) return;

        Vector2Int targetCell = GridManager.Instance.GetGridPosition(worldPos);

        // Aynı karede zaten toplanmamış bir ganimet varsa üst üste binmesin, içine birleştir.
        for (int i = 0; i < All.Count; i++)
        {
            LootPickup existing = All[i];
            if (existing != null && !existing.collected && existing.cell == targetCell)
            {
                existing.scrap += scrap;
                if (cards != null) existing.cards.AddRange(cards);
                if (blueprint != null && existing.blueprint == null) existing.blueprint = blueprint;
                return;
            }
        }

        GameObject go = new GameObject("Ganimet");
        LootPickup l = go.AddComponent<LootPickup>();
        l.scrap = scrap;
        if (cards != null) l.cards.AddRange(cards);
        l.blueprint = blueprint;
        l.cell = targetCell;
        go.transform.position = GridManager.Instance.GetWorldPosition(l.cell);
    }

    private void Start()
    {
        GridManager gm = GridManager.Instance;
        Vector3 p = gm.GetWorldPosition(cell);
        bool hasBp = blueprint != null;
        bool pureCard = !hasBp && scrap <= 0 && cards.Count > 0;

        Color glowColor = hasBp
            ? new Color(1f, 0.58f, 0.18f, 0.34f)
            : (pureCard ? new Color(0.30f, 0.90f, 1f, 0.32f) : new Color(1f, 0.78f, 0.2f, 0.22f));

        glow = RuntimeArt.MakeSquare(null, "LootGlow", glowColor, gm.CellSize * 0.75f, 2, p);
        glow.sprite = RuntimeArt.Ring;

        Sprite lootSprite = hasBp
            ? BlueprintInventory.GetIcon(blueprint)
            : (pureCard ? HudArt.CardIcon : RuntimeArt.ScrapIcon);
        if (lootSprite == null) lootSprite = RuntimeArt.ScrapIcon != null ? RuntimeArt.ScrapIcon : RuntimeArt.Star;

        Color iconColor = hasBp
            ? new Color(1f, 0.88f, 0.72f, 1f)
            : (pureCard ? new Color(0.75f, 0.96f, 1f, 1f) : Color.white);

        icon = RuntimeArt.MakeSquare(null, "LootIcon", iconColor, gm.CellSize * 0.6f, 4, p);
        icon.sprite = lootSprite;
        glow.transform.SetParent(transform, true);
        icon.transform.SetParent(transform, true);
    }

    private void Update()
    {
        if (collected) return;

        GridManager gm = GridManager.Instance;
        Vector3 basePos = gm.GetWorldPosition(cell);
        bool visible = FogOfWar.Instance == null || FogOfWar.Instance.IsVisible(cell);
        if (glow != null) glow.enabled = visible;
        if (icon != null)
        {
            icon.enabled = visible;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            icon.transform.localScale = Vector3.one * gm.CellSize * Mathf.Lerp(0.55f, 0.68f, pulse);
            icon.transform.position = basePos + new Vector3(0f, Mathf.Sin(Time.time * 3.5f) * 0.05f, 0f);
        }

        TurnManager tm = TurnManager.Instance;
        if (tm == null || tm.CurrentState != TurnState.PlayerTurn) return;

        Unit standing = null;
        foreach (Unit u in tm.playerUnits)
        {
            if (u == null) continue;
            if (Vector2.Distance(u.transform.position, basePos) < 0.1f) { standing = u; break; }
        }

        if (standing == null) return;
        Collect(standing);
    }

    private void Collect(Unit by)
    {
        Sfx.Play("loot_pickup", 0.65f);
        // Toplanan her şey, hurda arama sonucuyla aynı HUD panelinde gösterilir.
        int gotScrap = 0, gotCards = 0;
        string extra = "";

        if (scrap > 0)
        {
            ScrapInventory.Add(scrap);
            gotScrap = scrap;
            scrap = 0;
        }

        foreach (CardData c in cards)
        {
            if (c == null) continue;
            bool isBp = c == blueprint || c.cardType == CardType.Summon;
            if (isBp)
            {
                BlueprintInventory.Add(c);
                extra += "\n<color=#FF9E3D>Blueprint: " + BlueprintInventory.ShortName(c) + "</color>";
                gotCards++;
                continue;
            }
            if (CardManager.Instance != null && CardManager.Instance.AddCard(c))
            {
                extra += "\n<color=#7CFF8A>Kart: " + c.cardName + "</color>";
                gotCards++;
            }
            else
            {
                // El doluysa (9 kart): kart değerine yakın hurdaya çevir.
                int salvage = c.RollSalvageScrap();
                ScrapInventory.Add(salvage);
                gotScrap += salvage;
                extra += "\n<color=#FFC857>" + c.cardName + " → +" + salvage + " Hurda (El dolu)</color>";
            }
        }

        if (gotScrap > 0 || gotCards > 0)
            ScrapUI.Instance.ShowLoot(gotScrap, gotCards, extra);

        collected = true;
        Destroy(gameObject);
    }
}
