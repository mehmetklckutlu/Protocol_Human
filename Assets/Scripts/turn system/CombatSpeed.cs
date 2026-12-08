using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Savaş hızı yöneticisi (1x / 2x / 4x).
/// - Yalnızca savaş içindeki hareketleri (oyuncu + dost + düşman), hamle aralarını ve tur geçişlerini ölçekler.
/// - Keşif modundaki serbest yürüyüş hızını etkilemez.
/// - Seçim PlayerPrefs'te saklanır ve Ayarlar menüsünden anında değiştirilebilir.
/// </summary>
public static class CombatSpeed
{
    private const string PrefKey = "ProtocolHuman_CombatSpeed";

    public static readonly int[] AllowedLevels = { 1, 2, 4 };

    /// <summary>1x savaş hızındaki temel kare/saniye yürüyüş hızı.</summary>
    public const float BaseCombatMoveSpeed = 4.0f;

    /// <summary>Temel oyun hızı çarpanı (keşif yürüyüşü ve savaş bekleme süreleri biraz daha akıcı).</summary>
    public const float BaseTempoScale = 1.15f;
    public const float BaseExplorationMoveMultiplier = 1.15f;

    public static event Action<int> OnChanged;

    private static int cachedLevel = -1;

    public static int Level
    {
        get
        {
            if (cachedLevel < 0)
                cachedLevel = Normalize(PlayerPrefs.GetInt(PrefKey, 1));
            return cachedLevel;
        }
        set
        {
            int next = Normalize(value);
            if (cachedLevel == next) return;
            cachedLevel = next;
            PlayerPrefs.SetInt(PrefKey, cachedLevel);
            PlayerPrefs.Save();
            OnChanged?.Invoke(cachedLevel);
        }
    }

    public static float Multiplier => Level * BaseTempoScale;

    /// <summary>Seçili savaş hızına (1x / 2x / 4x) göre aktif savaş hareket hızı.</summary>
    public static float CombatMoveSpeed => BaseCombatMoveSpeed * Level;

    /// <summary>Savaş hızı 2x / 4x seçildiğinde süre sayacının paralel hızlanma çarpanı (tam 2x/4x olmadan hızlanır).</summary>
    public static float TimerMultiplier => Level >= 4 ? 1.85f : Level >= 2 ? 1.35f : 1f;

    public static float ScaleDuration(float baseSeconds)
    {
        return baseSeconds / Multiplier;
    }

    /// <summary>
    /// 1x hızındaki taban süreyi (baseSeconds) seçili savaş hızına göre bekler.
    /// Bekleme sürerken Ayarlar'dan hız değiştirilirse kalan süre anında yeni hıza uyum sağlar.
    /// </summary>
    public static IEnumerator Wait(float baseSeconds)
    {
        float remaining = baseSeconds;
        while (remaining > 0f)
        {
            remaining -= Time.deltaTime * Multiplier;
            yield return null;
        }
    }

    private static int Normalize(int raw)
    {
        if (raw >= 4) return 4;
        if (raw >= 2) return 2;
        return 1;
    }
}
