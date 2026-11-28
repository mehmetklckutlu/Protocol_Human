using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// MainLevel sahnesinde henüz Editor üzerinden kapı kurulmadıysa ("Doors" kök objesi yoksa),
/// oyun açıldığında girişlere kapıları otomatik yerleştirir.
/// "Protocol Human > Kapılar > MainLevel'a Kapıları Kur" çalıştırıldıktan sonra sahnedeki
/// "Doors" objesi kullanılır (sahneden elle sildiğin/eklediğin kapılara saygı duyulur).
/// </summary>
public class AutoDoorBootstrap : MonoBehaviour
{
    private const string TargetScene = "MainLevel";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryInstall(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryInstall(scene);
    }

    private static void TryInstall(Scene scene)
    {
        if (scene.name != TargetScene) return;
        if (GameObject.Find("Doors") != null) return;
        if (FindFirstObjectByType<AutoDoor>() != null) return;
        if (FindFirstObjectByType<AutoDoorBootstrap>() != null) return;

        new GameObject("[AutoDoorBootstrap]").AddComponent<AutoDoorBootstrap>();
    }

    private IEnumerator Start()
    {
        // GridManager, ScrapPile, ExplosiveBarrel ve FogOfWar başlangıç yerleşimini tamamlasın.
        yield return null;

        GridManager gm = GridManager.Instance;
        if (gm == null || GameObject.Find("Doors") != null || FindFirstObjectByType<AutoDoor>() != null)
        {
            Destroy(gameObject);
            yield break;
        }

        int w = gm.GridSize.x;
        int h = gm.GridSize.y;
        bool[,] walkable = new bool[w, h];
        bool[,] wall = new bool[w, h];
        bool[,] blockedProps = new bool[w, h];

        MarkProps(gm, blockedProps, w, h);

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                Node n = gm.GetNode(new Vector2Int(x, y));
                if (n == null) continue;
                // Varil/hurda Start()'ta isWalkable'ı kapatır; koridor geometrisini bozmaması için prop karelerini zemin say.
                walkable[x, y] = n.isWalkable || (blockedProps[x, y] && !n.isWall);
                wall[x, y] = n.isWall;
            }
        }

        List<DoorwayDetector.DoorSpec> doors = DoorwayDetector.Detect(walkable, wall, blockedProps, gm.GridOrigin, gm.CellSize);
        GameObject root = new GameObject("Doors");

        for (int i = 0; i < doors.Count; i++)
        {
            DoorwayDetector.DoorSpec spec = doors[i];
            GameObject go = new GameObject($"AutoDoor_{i + 1:00}");
            go.transform.SetParent(root.transform, false);
            AutoDoor door = go.AddComponent<AutoDoor>();
            door.Configure(spec.worldCenter, spec.width, spec.isVertical);
        }

        Debug.Log($"[AutoDoor] {TargetScene} için {doors.Count} otomatik kapı kuruldu.");
        Destroy(gameObject);
    }

    private static void MarkProps(GridManager gm, bool[,] blockedProps, int w, int h)
    {
        void Mark(Vector3 pos)
        {
            Vector2Int c = gm.GetGridPosition(pos);
            if (c.x >= 0 && c.y >= 0 && c.x < w && c.y < h) blockedProps[c.x, c.y] = true;
        }

        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null) Mark(u.transform.position);
        foreach (ExplosiveBarrel b in ExplosiveBarrel.All)
            if (b != null) Mark(b.transform.position);
        foreach (ScrapPile p in FindObjectsByType<ScrapPile>(FindObjectsSortMode.None))
            if (p != null) Mark(p.transform.position);
    }
}
