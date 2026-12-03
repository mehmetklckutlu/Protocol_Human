#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public class DebugKisayollari : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject("DebugKisayollari");
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<DebugKisayollari>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) GiveEverything();
        if (Input.GetKeyDown(KeyCode.F2)) WakeAllEnemies();
        if (Input.GetKeyDown(KeyCode.F3)) KillOneEnemy();
        if (Input.GetKeyDown(KeyCode.F4)) KillMain();
        if (Input.GetKeyDown(KeyCode.F5)) GiveFuelTube();
    }

    private void GiveFuelTube()
    {
        FuelType[] order = { FuelType.G, FuelType.K, FuelType.E };
        foreach (FuelType t in order)
        {
            bool installed = ExitElevator.Instance != null && ExitElevator.Instance.IsFuelInstalled(t);
            if (!installed && !FuelInventory.Has(t))
            {
                FuelInventory.Add(t);
                Debug.Log($"F5: {FuelInventory.DisplayName(t)} eklendi.");
                return;
            }
        }
        Debug.Log("F5: 3 renk yakıtın tamamı zaten elde veya takılı.");
    }

    private void GiveEverything()
    {
        if (CardManager.Instance == null) return;
        ScrapInventory.Add(100);
        FuelInventory.Add(FuelType.G);
        FuelInventory.Add(FuelType.K);
        FuelInventory.Add(FuelType.E);
        foreach (string guid in AssetDatabase.FindAssets("t:CardData"))
        {
            CardData c = AssetDatabase.LoadAssetAtPath<CardData>(AssetDatabase.GUIDToAssetPath(guid));
            if (c == null) continue;
            if (c.name.StartsWith("BP_") || c.cardType == CardType.Summon)
                BlueprintInventory.Add(c);
            else if (c.name.StartsWith("P_"))
                CardManager.Instance.AddCard(c);
        }
        Debug.Log("F1: +100 hurda, tüm blueprint ve yerden bulunan kartlar eklendi.");
    }

    private void KillOneEnemy()
    {
        if (TurnManager.Instance == null) return;
        foreach (Unit e in new System.Collections.Generic.List<Unit>(TurnManager.Instance.enemyUnits))
        {
            if (e == null) continue;
            e.Kill();
            Debug.Log("F3: " + e.name + " öldürüldü.");
            return;
        }
    }

    private void KillMain()
    {
        if (TurnManager.Instance == null) return;
        foreach (Unit u in new System.Collections.Generic.List<Unit>(TurnManager.Instance.playerUnits))
            if (u != null && u.isMainDrone) { u.Kill(); return; }
    }

    private void WakeAllEnemies()
    {
        if (TurnManager.Instance == null) return;
        foreach (EnemyAI ai in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)) ai.isAwake = true;
        TurnManager.Instance.UpdateCombatState();
        Debug.Log("F2: tüm düşmanlar uyandırıldı.");
    }
}
#endif
