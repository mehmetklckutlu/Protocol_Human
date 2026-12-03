using System.Collections.Generic;
using UnityEngine;
using TMPro;

public enum DroneType { Melee, Ranged, Boss }

[RequireComponent(typeof(Unit))]
public class DroneUnit : MonoBehaviour
{
    [Header("Genel")]
    public DroneType droneType = DroneType.Melee;
    [Tooltip("Açık: bizim drone'umuz. Kapalı: düşman drone.")]
    public bool isAlly = false;

    [Header("Dost Drone")]
    [Tooltip("Kalan şarj (tur). Her tam tur sonunda 1 azalır, 0 olunca drone ölür.")]
    [Min(1)] public int charge = 3;
    [Tooltip("Bu drone'un elindeki kartlar. Her tur hepsi yeniden kullanılabilir, turda 1 tanesi oynanır.")]
    public List<CardData> kit = new List<CardData>();
    [Tooltip("Savaş bittiğinde hala ayaktaysa yere düşüreceği rastgele hurda aralığı (0 = drone türüne göre otomatik: Yakın/Uzak 2-4, Boss 4-7).")]
    public IntRange endCombatScrap = new IntRange(0, 0);

    [Header("Düşman Drone: Ölünce Düşenler")]
    [Tooltip("Ölünce düşen hurda (aralıktan rastgele).")]
    public IntRange scrap = new IntRange(2, 4);
    [Tooltip("Kart düşme ihtimali (0.35 = %35). Düşen kart aşağıdaki listeden rastgele seçilir.")]
    [Range(0f, 1f)] public float cardDropChance = 0.35f;
    [Tooltip("Düşebilecek kartlar (yerden bulunan, hurda bedelli sürümler).")]
    public List<CardData> dropCards = new List<CardData>();
    [Tooltip("Bu drone'un blueprint kartı.")]
    public CardData blueprint;
    [Tooltip("Blueprint düşme ihtimali (0.35 = %35).")]
    [Range(0f, 1f)] public float blueprintChance = 0.35f;

    private Unit unit;
    private TextMeshPro chargeLabel;

    private void Awake()
    {
        unit = GetComponent<Unit>();
        Animator[] anims = GetComponents<Animator>();
        if (anims != null && anims.Length > 1)
        {
            for (int i = 1; i < anims.Length; i++)
                Destroy(anims[i]);
        }
    }

    private void Start()
    {
        unit.OnDeath += HandleDeath;
        if (isAlly) CreateChargeLabel();
    }

    /// <summary>Savaş bittiğinde ayakta kalan dost drone'un yere düşüreceği rastgele hurda miktarı.</summary>
    public int RollEndCombatScrap()
    {
        if (endCombatScrap.max > 0) return Mathf.Max(1, endCombatScrap.Roll());
        return droneType == DroneType.Boss ? Random.Range(4, 8) : Random.Range(2, 5);
    }

    public void AddCharge(int amount)
    {
        charge += amount;
        UpdateLabel();
        FloatingText.Spawn(transform.position, "+" + amount + " SARJ", new Color(0.4f, 1f, 1f));
    }

    public void TickCharge()
    {
        if (!isAlly) return;
        charge--;
        UpdateLabel();
        if (charge <= 0)
        {
            Debug.Log(name + " şarjı bitti, devre dışı kaldı.");
            FloatingText.Spawn(transform.position, "SARJ BITTI", Color.gray);
            Sfx.Play("drone_shutdown", 0.7f);
            unit.Kill();
        }
    }

    private void CreateChargeLabel()
    {
        GameObject go = new GameObject("ChargeLabel");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, -0.62f, 0f);
        chargeLabel = go.AddComponent<TextMeshPro>();
        RuntimeArt.ApplyPixelFont(chargeLabel);
        chargeLabel.fontSize = 3f;
        chargeLabel.fontStyle = FontStyles.Bold;
        chargeLabel.alignment = TextAlignmentOptions.Center;
        chargeLabel.color = new Color(0.4f, 1f, 1f);
        chargeLabel.sortingOrder = 20;
        chargeLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        if (chargeLabel != null) chargeLabel.text = charge.ToString();
    }

    private void HandleDeath(Unit u)
    {
        if (isAlly) return;

        // Yeni ganimet kuralı: düşman en fazla 1 kaynak düşürür
        // (yalnızca Blueprint VEYA yalnızca Kart VEYA yalnızca Hurda — asla ikisi birden düşmez).
        dropCards.RemoveAll(c => c == null || c.tauntTurns > 0);
        float roll = Random.value;

        if (blueprint != null && roll < blueprintChance)
        {
            LootPickup.Spawn(transform.position, 0, new List<CardData> { blueprint }, blueprint);
            return;
        }

        if (dropCards.Count > 0 && roll < blueprintChance + cardDropChance)
        {
            CardData picked = CardManager.Instance != null
                ? CardManager.Instance.PickWeightedDropCard(dropCards)
                : PickFallbackDropCard();
            if (picked != null)
            {
                LootPickup.Spawn(transform.position, 0, new List<CardData> { picked }, null);
                return;
            }
        }

        int scrapAmount = scrap.Roll();
        if (scrapAmount > 0)
            LootPickup.Spawn(transform.position, scrapAmount, null, null);
    }

    private CardData PickFallbackDropCard()
    {
        bool hasAllies = CardManager.HasAllyDrones();
        var usable = new List<CardData>();
        foreach (CardData c in dropCards)
        {
            if (c == null || c.tauntTurns > 0) continue;
            if (c.chargeAll > 0 && !hasAllies) continue;
            usable.Add(c);
        }
        return usable.Count > 0 ? usable[Random.Range(0, usable.Count)] : null;
    }
}
