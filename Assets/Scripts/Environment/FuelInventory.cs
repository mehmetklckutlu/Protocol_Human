using System;
using UnityEngine;

/// <summary>
/// Çıkış asansörünü çalıştırmak için gereken 3 özel yakıt türü.
/// Her birinin kendine özgü görseli, rengi ve ayrı bir takma mekanizması vardır.
/// </summary>
public enum FuelType { G = 0, K = 1, E = 2 }

/// <summary>
/// Oyuncunun çantasındaki özel yakıt tüplerini (G, K, E) takip eder.
/// </summary>
public static class FuelInventory
{
    public const int TotalTypes = 3;

    private static readonly bool[] owned = new bool[TotalTypes];
    public static event Action OnChanged;

    public static bool Has(FuelType type) => owned[(int)type];

    public static int Count
    {
        get
        {
            int c = 0;
            for (int i = 0; i < TotalTypes; i++) if (owned[i]) c++;
            return c;
        }
    }

    public static bool Add(FuelType type)
    {
        int i = (int)type;
        if (owned[i]) return false;
        owned[i] = true;
        OnChanged?.Invoke();
        return true;
    }

    public static bool TryConsume(FuelType type)
    {
        int i = (int)type;
        if (!owned[i]) return false;
        owned[i] = false;
        OnChanged?.Invoke();
        return true;
    }

    public static void Reset()
    {
        bool changed = false;
        for (int i = 0; i < TotalTypes; i++)
        {
            if (owned[i]) { owned[i] = false; changed = true; }
        }
        if (changed) OnChanged?.Invoke();
    }

    public static string DisplayName(FuelType type)
    {
        switch (type)
        {
            case FuelType.G: return "Yeşil Yakıt";
            case FuelType.K: return "Kırmızı Yakıt";
            default: return "Mavi Yakıt";
        }
    }

    public static string Code(FuelType type) => DisplayName(type);

    public static Color GetColor(FuelType type)
    {
        switch (type)
        {
            case FuelType.G: return new Color(0.32f, 1f, 0.56f, 1f);  // Zümrüt yeşili plazma
            case FuelType.K: return new Color(1f, 0.34f, 0.28f, 1f);  // Kızıl termal çekirdek
            default: return new Color(0.42f, 0.82f, 1f, 1f);          // Elektrik mavi/camgöbeği
        }
    }

    public static string GetHex(FuelType type)
    {
        switch (type)
        {
            case FuelType.G: return "#52FF8F";
            case FuelType.K: return "#FF5747";
            default: return "#6BD1FF";
        }
    }
}
