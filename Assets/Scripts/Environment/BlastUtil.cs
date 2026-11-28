using System.Collections.Generic;
using UnityEngine;

public static class BlastUtil
{
    public static void Explode(Vector2Int center, int radius, IntRange damage, Unit exclude)
    {
        GridManager gm = GridManager.Instance;
        if (gm == null) return;

        TacticalCamera.Shake(0.28f, 0.32f);
        Sfx.Play("explosion", 1f, 0.08f, 0.08f);

        List<Vector2Int> cells = new List<Vector2Int>();
        HashSet<Vector2Int> set = new HashSet<Vector2Int>();
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
            {
                Vector2Int c = center + new Vector2Int(dx, dy);
                if (!gm.IsInsideGrid(c)) continue;
                if (c != center && (gm.IsWall(c) || !gm.HasLineOfSight(center, c))) continue;
                cells.Add(c);
                set.Add(c);
            }

        GameObject fx = new GameObject("BlastFx");
        fx.AddComponent<BlastFx>().Play(cells, gm, new Color(1f, 0.65f, 0.1f, 0.85f));

        TurnManager tm = TurnManager.Instance;
        if (tm != null)
        {
            Damage(new List<Unit>(tm.playerUnits), set, damage, exclude);
            Damage(new List<Unit>(tm.enemyUnits), set, damage, exclude);
        }

        foreach (ExplosiveBarrel b in new List<ExplosiveBarrel>(ExplosiveBarrel.All))
            if (b != null && set.Contains(b.Cell)) b.ExplodeDelayed();
    }

    private static void Damage(List<Unit> units, HashSet<Vector2Int> area, IntRange damage, Unit exclude)
    {
        foreach (Unit u in units)
        {
            if (u == null || u == exclude) continue;
            if (area.Contains(GridManager.Instance.GetGridPosition(u.transform.position)))
                u.TakeDamage(damage.Roll(), false, 0.8f);
        }
    }
}
