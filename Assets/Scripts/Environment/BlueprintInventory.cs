using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun elindeki dost drone Blueprint envanteri.
/// Blueprintler artık kart eline girmez; sol ortadaki HUD'da türlerine göre sayılarıyla görünür.
/// </summary>
public static class BlueprintInventory
{
    public struct Entry
    {
        public CardData blueprint;
        public int count;
    }

    private static readonly List<Entry> entries = new List<Entry>();
    public static event Action OnChanged;

    public static int TotalCount
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < entries.Count; i++) sum += entries[i].count;
            return sum;
        }
    }

    public static int GetCount(CardData bp)
    {
        if (bp == null) return 0;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].blueprint == bp) return entries[i].count;
        return 0;
    }

    public static List<Entry> GetOwnedEntries()
    {
        List<Entry> result = new List<Entry>();
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].blueprint != null && entries[i].count > 0)
                result.Add(entries[i]);
        result.Sort((a, b) => SortOrder(a.blueprint).CompareTo(SortOrder(b.blueprint)));
        return result;
    }

    public static bool Add(CardData bp, int amount = 1)
    {
        if (bp == null || amount <= 0) return false;

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].blueprint == bp)
            {
                Entry e = entries[i];
                e.count += amount;
                entries[i] = e;
                OnChanged?.Invoke();
                return true;
            }
        }

        entries.Add(new Entry { blueprint = bp, count = amount });
        OnChanged?.Invoke();
        return true;
    }

    public static bool TryConsume(CardData bp)
    {
        if (bp == null) return false;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].blueprint == bp && entries[i].count > 0)
            {
                Entry e = entries[i];
                e.count--;
                if (e.count <= 0) entries.RemoveAt(i);
                else entries[i] = e;
                OnChanged?.Invoke();
                return true;
            }
        }
        return false;
    }

    public static void Reset()
    {
        if (entries.Count == 0) return;
        entries.Clear();
        OnChanged?.Invoke();
    }

    private static int SortOrder(CardData bp)
    {
        if (bp == null) return 99;
        if (bp.summonPrefab != null)
        {
            DroneUnit d = bp.summonPrefab.GetComponent<DroneUnit>();
            if (d != null) return (int)d.droneType;
        }
        return 50;
    }

    public static string ShortName(CardData bp)
    {
        if (bp == null) return "DRONE";
        if (bp.summonPrefab != null)
        {
            DroneUnit d = bp.summonPrefab.GetComponent<DroneUnit>();
            if (d != null)
            {
                switch (d.droneType)
                {
                    case DroneType.Melee: return "YAKIN DRONE";
                    case DroneType.Ranged: return "UZAK DRONE";
                    case DroneType.Boss: return "BOSS DRONE";
                }
            }
        }
        return bp.cardName.Replace("Blueprint:", "").Trim().ToUpperInvariant();
    }

    public static Sprite GetIcon(CardData bp)
    {
        if (bp == null) return null;
        if (bp.summonPrefab != null)
        {
            SpriteRenderer sr = bp.summonPrefab.GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null) return sr.sprite;
        }
        return bp.icon;
    }
}
