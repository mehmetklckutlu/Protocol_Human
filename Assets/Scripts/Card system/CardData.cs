using UnityEngine;

public enum CardType { Attack, Defense, Summon, Utility }

[CreateAssetMenu(fileName = "YeniKart", menuName = "Kartlar/Kart")]
public class CardData : ScriptableObject
{
    /// <summary>Kritik vuruşta hasar bu kadarla çarpılır.</summary>
    public const float CritMultiplier = 1.5f;

    [Header("Genel")]
    public string cardName = "Yeni Kart";
    public CardType cardType = CardType.Attack;
    public Sprite icon;
    [TextArea] public string description;
    [Tooltip("Kartı oynayan birimden harcanan CPU (dost drone'lar CPU kullanmaz, onlar için yok sayılır).")]
    [Min(0)] public int cpuCost = 1;
    [Tooltip("Her kullanımda harcanan hurda. 0 = bedelsiz.")]
    [Min(0)] public int scrapCost = 0;
    [Tooltip("Açık: kart altın çerçeveli 'güçlü kart' olarak görünür. 2+ CPU'luk saldırı kartları zaten otomatik güçlü sayılır.")]
    public bool strongCard = false;

    [Header("Saldırı Kartı")]
    [Tooltip("Her vuruşta bu aralıktan rastgele hasar atılır.")]
    public IntRange damage = new IntRange(18, 26);
    [Tooltip("Kaç kare uzaktaki hedefe vurulabilir (1 = yakın dövüş).")]
    [Min(1)] public int range = 1;
    [Tooltip("İsabet şansı (1 = her zaman, 0.5 = %50).")]
    [Range(0f, 1f)] public float hitChance = 1f;
    [Tooltip("Kritik vuruş şansı (0.1 = %10). Kritik hasar x1.5.")]
    [Range(0f, 1f)] public float critChance = 0.1f;
    [Tooltip("Vurunca hedefi stunlama şansı (0.7 = %70).")]
    [Range(0f, 1f)] public float stunChance = 0f;
    [Tooltip("Stun kaç tur sürer (hedef o kadar turunu kaçırır).")]
    [Min(1)] public int stunTurns = 1;
    [Tooltip("0'dan büyükse: vurulan hedefin bu kadar kare etrafındaki tüm düşman ve varillere de alan hasarı verir (dost ateşi kapalı).")]
    [Min(0)] public int aoeRadius = 0;

    [Header("Savunma Kartı")]
    [Tooltip("Oynanınca bu aralıktan rastgele kalkan kazanılır.")]
    public IntRange shield = new IntRange(12, 18);
    [Tooltip("0 değilse: kartı oynayan birim bu kadar tur düşmanların hedefi olur (taunt).")]
    [Min(0)] public int tauntTurns = 0;
    [Tooltip("0'dan büyükse: bu tur maksimum hareketin bu oranı kadar fazladan hareket kazanılır (0.5 = +%50).")]
    [Range(0f, 2f)] public float bonusMovePercent = 0f;

    [Header("Özel Kart (Utility)")]
    [Tooltip("Ana drone'un CPU'sunu bu kadar yeniler.")]
    [Min(0)] public int cpuRestore = 0;
    [Tooltip("Tüm dost drone'ların şarjını bu kadar tur uzatır.")]
    [Min(0)] public int chargeAll = 0;
    [Tooltip("Tüm dost drone'lara bir sonraki turda fazladan bu kadar kart oynama hakkı verir (1 = toplam 2 kart).")]
    [Min(0)] public int allyExtraCardsNextTurn = 0;
    [Tooltip("Bu tur saldırıların kritik vuruş ihtimalini bu kadar artırır (0.5 = +%50).")]
    [Range(0f, 1f)] public float bonusCritChanceThisTurn = 0f;
    [Tooltip("Doluysa: oynanınca listedeki tüm dost drone prefab'larını anında çağırır (Yardım Çağrısı).")]
    public GameObject[] summonPrefabs;
    [Tooltip("Açık: kartı oynayan birim kendini patlatır. Ana drone bu kartı oynayamaz.")]
    public bool selfDestruct = false;
    [Min(0)] public int blastRadius = 2;
    [Tooltip("Patlamada alandaki her birime bu aralıktan ayrı ayrı hasar atılır.")]
    public IntRange blastDamage = new IntRange(35, 50);

    [Header("Blueprint (Summon)")]
    [Tooltip("Çağrılacak dost drone prefab'ı.")]
    public GameObject summonPrefab;

    private void OnValidate()
    {
        damage = new IntRange(Mathf.Max(0, damage.min), damage.max);
        shield = new IntRange(Mathf.Max(0, shield.min), shield.max);
        blastDamage = new IntRange(Mathf.Max(0, blastDamage.min), blastDamage.max);
    }

    /// <summary>
    /// Saldırı hasarı atar. Kritik gelirse hasar x1.5 olur.
    /// roll01: atılan değerin aralıktaki yeri (0 = en düşük, 1 = en yüksek), hasar yazısının boyutu için.
    /// </summary>
    public int RollDamage(out bool crit, out float roll01, float bonusCritChance = 0f)
    {
        int dmg = damage.Roll();
        roll01 = damage.Normalize(dmg);
        float effectiveCrit = Mathf.Clamp01(critChance + bonusCritChance);
        crit = effectiveCrit > 0f && Random.value < effectiveCrit;
        if (crit) dmg = Mathf.RoundToInt(dmg * CritMultiplier);
        return dmg;
    }

    public int RollShield() => shield.Roll();

    /// <summary>El doluyken (maks. kart sayısı) alınamayan kartın hurda karşılığı: CPU bedeli kadar, en az 2 hurda.</summary>
    public int RollSalvageScrap()
    {
        return Mathf.Max(2, cpuCost);
    }

    /// <summary>Kartın ortasında büyük yazan değer ("18-26" gibi). Boşsa gösterilmez.</summary>
    public string MainValueText
    {
        get
        {
            switch (cardType)
            {
                case CardType.Attack: return damage.IsZero ? "" : damage.ToString();
                case CardType.Defense: return shield.IsZero ? "" : shield.ToString();
                case CardType.Utility:
                    if (selfDestruct) return blastDamage.ToString();
                    if (cpuRestore > 0) return "+" + cpuRestore;
                    if (chargeAll > 0) return "+" + chargeAll;
                    if (bonusCritChanceThisTurn > 0f) return "+%" + Mathf.RoundToInt(bonusCritChanceThisTurn * 100);
                    if (summonPrefabs != null && summonPrefabs.Length > 0) return summonPrefabs.Length + "x";
                    return "";
                default: return "";
            }
        }
    }

    public string GetDescription()
    {
        if (!string.IsNullOrEmpty(description)) return description;

        string text = "";
        switch (cardType)
        {
            case CardType.Attack:
                text = $"<b>{damage} Hasar</b> · Menzil {range}";
                if (aoeRadius > 0) text += $"\nAlan {aoeRadius} Kare (Düşman & Varil)";
                if (hitChance < 1f) text += $"\n%{Mathf.RoundToInt(hitChance * 100)} İsabet";
                if (stunChance > 0f) text += $"\n%{Mathf.RoundToInt(stunChance * 100)} Stun ({stunTurns} Tur)";
                if (critChance > 0f) text += $"\n%{Mathf.RoundToInt(critChance * 100)} Kritik";
                break;
            case CardType.Defense:
                text = $"<b>{shield} Kalkan</b>";
                if (bonusMovePercent > 0f) text += $"\nBu tur <b>+%{Mathf.RoundToInt(bonusMovePercent * 100)} Hareket</b>";
                else if (tauntTurns > 0) text += $"\n{tauntTurns} Tur Taunt (Hedef Çeker)";
                else text += "\nHasarı canından önce emer";
                break;
            case CardType.Utility:
                if (selfDestruct) text = $"Kendini imha eder\nAlan {blastRadius} · <b>{blastDamage} Hasar</b>";
                else if (cpuRestore > 0) text = $"Ana drone'a\n<b>+{cpuRestore} CPU</b> kazandırır";
                else if (bonusCritChanceThisTurn > 0f) text = $"Bu tur saldırıların\n<b>+%{Mathf.RoundToInt(bonusCritChanceThisTurn * 100)} Kritik</b> kazanır";
                else if (summonPrefabs != null && summonPrefabs.Length > 0) text = "Anında <b>Yakın, Uzak ve Boss</b>\ndost drone çağırır";
                else if (chargeAll > 0)
                {
                    text = $"Dost dronelara\n<b>+{chargeAll} Tur Şarj</b> verir";
                    if (allyExtraCardsNextTurn > 0)
                        text += $"\nBir sonraki tur <b>{1 + allyExtraCardsNextTurn} kez</b> kart oynarlar";
                }
                break;
            case CardType.Summon:
                if (summonPrefab != null)
                {
                    Unit u = summonPrefab.GetComponent<Unit>();
                    DroneUnit d = summonPrefab.GetComponent<DroneUnit>();
                    if (u != null && d != null)
                        return $"Dost drone çağırır\n<b>{u.maxHealth} Can · {d.charge} Tur Şarj</b>";
                }
                text = "Dost drone çağırır";
                break;
        }
        return text;
    }
}
