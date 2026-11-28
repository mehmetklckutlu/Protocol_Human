using UnityEngine;

/// <summary>
/// Haritadan toplanabilen özel yakıt tüpü (G Yakıtı, K Yakıtı veya E Yakıtı).
/// Her türün kendi farklı piksel-art modeli ve parıltı rengi vardır.
/// </summary>
public class FuelTubePickup : MonoBehaviour
{
    [Tooltip("Bu yerden alınan tüpün hangi özel yakıt olduğu (G, K veya E).")]
    public FuelType fuelType = FuelType.G;

    private Vector2Int cell;
    private SpriteRenderer glow;
    private SpriteRenderer icon;
    private bool collected;

    private void Start()
    {
        GridManager gm = GridManager.Instance;
        if (gm == null) { enabled = false; return; }

        cell = gm.GetGridPosition(transform.position);
        Vector3 p = gm.GetWorldPosition(cell);
        transform.position = p;

        Color col = FuelInventory.GetColor(fuelType);
        Color glowCol = new Color(col.r, col.g, col.b, 0.32f);

        glow = RuntimeArt.MakeSquare(transform, "FuelGlow", glowCol, gm.CellSize * 0.88f, 2, p);
        glow.sprite = RuntimeArt.Ring;

        GameObject iconGo = new GameObject("FuelModel_" + fuelType);
        iconGo.transform.SetParent(transform, false);
        iconGo.transform.position = p;
        icon = iconGo.AddComponent<SpriteRenderer>();
        icon.sprite = ElevatorArt.GetFuelModel(fuelType);
        icon.sortingOrder = 4;
        icon.transform.localScale = Vector3.one * (gm.CellSize * 0.92f);
    }

    private void Update()
    {
        if (collected) return;

        GridManager gm = GridManager.Instance;
        if (gm == null) return;

        Vector3 basePos = gm.GetWorldPosition(cell);
        bool visible = FogOfWar.Instance == null || FogOfWar.Instance.IsVisible(cell);
        if (glow != null) glow.enabled = visible;
        if (icon != null)
        {
            icon.enabled = visible;
            float bob = Mathf.Sin(Time.time * 3.5f) * 0.06f;
            icon.transform.position = basePos + new Vector3(0f, bob, 0f);
        }

        TurnManager tm = TurnManager.Instance;
        if (tm == null || tm.CurrentState != TurnState.PlayerTurn) return;

        foreach (Unit u in tm.playerUnits)
        {
            if (u == null || u.IsDead) continue;
            if (Vector2.Distance(u.transform.position, basePos) < 0.25f)
            {
                Collect();
                return;
            }
        }
    }

    private void Collect()
    {
        collected = true;
        FuelInventory.Add(fuelType);

        string name = FuelInventory.DisplayName(fuelType);
        Color col = FuelInventory.GetColor(fuelType);
        Sfx.Play("loot_pickup", 0.78f, 0.03f, 0.05f, 1.15f);
        FloatingText.Spawn(transform.position, "+ " + name.ToUpper(), col, 1);
        ScrapUI.Instance.ShowResult("YAKIT BULUNDU", name.ToUpper(), col,
            "Çıkış asansörü yanındaki aynı renkli yuvaya tak");
        Destroy(gameObject);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = FuelInventory.GetColor(fuelType);
        Gizmos.DrawWireSphere(transform.position, 0.42f);
    }
#endif
}
