#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// MainLevel (veya açık olan herhangi bir sahne) için otomatik kapı yerleştirme ve düzenleme araçları.
/// Menü: Protocol Human > Kapılar > ...
/// </summary>
public static class DoorSystemSetup
{
    private const string MainLevelPath = "Assets/Scenes/MainLevel.unity";
    private const string TutorialPath = "Assets/Scenes/Tutorial.unity";
    private const string DoorsRootName = "Doors";

    [MenuItem("Protocol Human/Kapılar/MainLevel'a Kapıları Kur")]
    public static void InstallOnMainLevel()
    {
        InstallOnScenePath(MainLevelPath, "MainLevel");
    }

    [MenuItem("Protocol Human/Kapılar/Tutorial'a Kapıları Kur")]
    public static void InstallOnTutorial()
    {
        InstallOnScenePath(TutorialPath, "Tutorial");
    }

    private static void InstallOnScenePath(string scenePath, string label)
    {
        if (!File.Exists(scenePath))
        {
            Debug.LogError("[Kapılar] Sahne bulunamadı: " + scenePath);
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        int count = InstallInScene(scene);
        if (count >= 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"<color=#7CFF8A>[Kapılar]</color> {label}'a {count} otomatik kapı yerleştirildi ve sahne kaydedildi. " +
                      "İstemediğin kapıları Hierarchy > Doors altından silebilir veya taşıyabilirsin.");
        }
    }

    [MenuItem("Protocol Human/Kapılar/Aktif Sahneye Kapıları Kur")]
    public static void InstallOnActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        int count = InstallInScene(scene);
        if (count >= 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"<color=#7CFF8A>[Kapılar]</color> '{scene.name}' sahnesine {count} otomatik kapı yerleştirildi. Kaydetmek için Ctrl+S.");
        }
    }

    [MenuItem("Protocol Human/Kapılar/Yeni Kapı Ekle (3 Kare Yatay)")]
    public static void AddSingleHorizontalDoor() => AddSingleDoor(false);

    [MenuItem("Protocol Human/Kapılar/Yeni Kapı Ekle (3 Kare Dikey)")]
    public static void AddSingleVerticalDoor() => AddSingleDoor(true);

    [MenuItem("Protocol Human/Kapılar/MainLevel Kapılarını Otomatik Hizala")]
    public static void AutoFitMainLevelDoorsMenu()
    {
        AutoFitMainLevelDoors(true);
    }

    public static bool AutoFitMainLevelDoors(bool saveScene)
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.IsValid() && active.name == "MainLevel")
        {
            int changed = AutoFitDoorsInScene(active);
            if (changed >= 0)
            {
                EditorSceneManager.MarkSceneDirty(active);
                if (saveScene) EditorSceneManager.SaveScene(active);
                return true;
            }
            return false;
        }

        if (!File.Exists(MainLevelPath)) return false;
        if (active.isDirty) return false;

        string prevPath = active.path;
        Scene mainScene = EditorSceneManager.OpenScene(MainLevelPath, OpenSceneMode.Single);
        int count = AutoFitDoorsInScene(mainScene);
        if (count >= 0)
        {
            EditorSceneManager.MarkSceneDirty(mainScene);
            if (saveScene) EditorSceneManager.SaveScene(mainScene);
        }

        if (!string.IsNullOrEmpty(prevPath) && File.Exists(prevPath))
            EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);

        return count >= 0;
    }

    private struct FitCandidate
    {
        public Vector2Int startCell;
        public int width;
        public bool isVertical;
        public Vector3 worldCenter;
        public float score;
    }

    /// <summary>
    /// Sahnedeki TÜM AutoDoor'ları (renkli kapı prefabları dahil) bulundukları geçide göre
    /// otomatik olarak doğru yöne (yatay/dikey), doğru genişliğe (1..6 kare) ve tam merkezine oturtur.
    /// Aynı geçitte üst üste binmiş eski standart kapı varsa (renkli kapıyla değiştirildiyse) temizler.
    /// </summary>
    public static int AutoFitDoorsInScene(Scene scene)
    {
        GridManager gm = FindInScene<GridManager>(scene);
        if (gm == null)
        {
            Debug.LogError("[Kapılar] Sahnede GridManager bulunamadı.");
            return -1;
        }

        SerializedObject gso = new SerializedObject(gm);
        Vector2Int gridSize = gso.FindProperty("gridSize").vector2IntValue;
        float cellSize = gso.FindProperty("cellSize").floatValue;
        Vector3 gridOrigin = gso.FindProperty("gridOrigin").vector3Value;
        Tilemap floorMap = gso.FindProperty("floorTilemap").objectReferenceValue as Tilemap;
        Tilemap wallMap = gso.FindProperty("wallTilemap").objectReferenceValue as Tilemap;
        Tilemap coverMap = gso.FindProperty("coverTilemap").objectReferenceValue as Tilemap;

        Tilemap reference = floorMap != null ? floorMap : wallMap;
        if (reference != null)
        {
            Vector3Int originCell = reference.WorldToCell(gridOrigin + new Vector3(cellSize * 0.5f, cellSize * 0.5f, 0f));
            Vector3 snapped = reference.CellToWorld(originCell);
            snapped.z = gridOrigin.z;
            gridOrigin = snapped;
        }

        int w = gridSize.x;
        int h = gridSize.y;
        bool[,] walkable = new bool[w, h];
        bool[,] wall = new bool[w, h];

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                Vector3 worldPos = gridOrigin + new Vector3(x * cellSize + cellSize * 0.5f, y * cellSize + cellSize * 0.5f, 0f);
                bool isWalkable = true;
                bool isWall = false;

                if (floorMap != null)
                    isWalkable = floorMap.HasTile(floorMap.WorldToCell(worldPos));
                if (wallMap != null && wallMap.HasTile(wallMap.WorldToCell(worldPos)))
                {
                    isWalkable = false;
                    isWall = true;
                }
                if (isWalkable && coverMap != null)
                    isWalkable = !coverMap.HasTile(coverMap.WorldToCell(worldPos));
                if (wallMap == null && !isWalkable) isWall = true;

                walkable[x, y] = isWalkable;
                wall[x, y] = isWall;
            }
        }

        bool[,] structuralWall = ComputeStructuralWalls(wall, w, h, 20);

        List<AutoDoor> doors = new List<AutoDoor>();
        List<Vector2Int> doorSocketCells = new List<Vector2Int>();
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            doors.AddRange(r.GetComponentsInChildren<AutoDoor>(true));
            foreach (FuelFuseSocket sock in r.GetComponentsInChildren<FuelFuseSocket>(true))
            {
                if (sock == null || sock.IsElevatorSocket) continue;
                int sx = Mathf.Clamp(Mathf.FloorToInt((sock.transform.position.x - gridOrigin.x) / cellSize), 0, w - 1);
                int sy = Mathf.Clamp(Mathf.FloorToInt((sock.transform.position.y - gridOrigin.y) / cellSize), 0, h - 1);
                doorSocketCells.Add(new Vector2Int(sx, sy));
            }
        }

        if (doors.Count == 0) return 0;

        bool IsOpen(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && walkable[x, y];
        bool IsWall(int x, int y) => x < 0 || y < 0 || x >= w || y >= h || wall[x, y];
        bool IsStruct(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && structuralWall[x, y];
        Vector3 CellWorld(int x, int y) => gridOrigin + new Vector3((x + 0.5f) * cellSize, (y + 0.5f) * cellSize, 0f);

        int fittedCount = 0;
        Dictionary<AutoDoor, List<Vector2Int>> doorCellsMap = new Dictionary<AutoDoor, List<Vector2Int>>();

        for (int d = 0; d < doors.Count; d++)
        {
            AutoDoor door = doors[d];
            if (door == null) continue;

            Vector3 curPos = door.transform.position;
            int baseX = Mathf.Clamp(Mathf.FloorToInt((curPos.x - gridOrigin.x) / cellSize), 0, w - 1);
            int baseY = Mathf.Clamp(Mathf.FloorToInt((curPos.y - gridOrigin.y) / cellSize), 0, h - 1);

            FitCandidate best = default;
            bool found = false;
            best.score = float.NegativeInfinity;

            // Kapının bulunduğu kareden başlayıp 2 kare yarıçapta en uygun duvarlar-arası geçidi bul
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int cx = baseX + dx;
                    int cy = baseY + dy;
                    if (!IsOpen(cx, cy)) continue;

                    // 1) Yatay kapı adayı (sol ve sağda duvar, kuzey-güney geçişi)
                    if (TryMeasureSpan(cx, cy, 1, 0, IsOpen, IsWall, out int hx0, out int hx1))
                    {
                        int span = hx1 - hx0 + 1;
                        Vector3 center = (CellWorld(hx0, cy) + CellWorld(hx1, cy)) * 0.5f;
                        float dist = Vector2.Distance(curPos, center) / Mathf.Max(0.01f, cellSize);

                        float score = 100f - dist * 18f;
                        if (dy == 0) score += 10f; // Kullanıcının koyduğu satırı koru
                        if (IsStruct(hx0 - 1, cy) && IsStruct(hx1 + 1, cy)) score += 28f;

                        int openSides = 0;
                        for (int k = 0; k < span; k++)
                            if (IsOpen(hx0 + k, cy - 1) && IsOpen(hx0 + k, cy + 1)) openSides++;
                        if (openSides == span) score += 32f;
                        else if (openSides > 0) score += 10f;
                        else score -= 40f;

                        // Dar geçitleri geniş odalara tercih et
                        score += (7 - span) * 4f;

                        // Bitişiğinde kapı fuse yuvası varsa ekstra puan
                        int fuseRadius = Mathf.Clamp(door.fuseSearchRadius, 1, 3);
                        if (TouchesAnySocket(new Vector2Int(hx0, cy), Vector2Int.right, span, doorSocketCells, fuseRadius))
                            score += 42f;

                        if (!found || score > best.score)
                        {
                            found = true;
                            best = new FitCandidate
                            {
                                startCell = new Vector2Int(hx0, cy),
                                width = span,
                                isVertical = false,
                                worldCenter = center,
                                score = score
                            };
                        }
                    }

                    // 2) Dikey kapı adayı (alt ve üstte duvar, doğu-batı geçişi)
                    if (TryMeasureSpan(cx, cy, 0, 1, IsOpen, IsWall, out int vy0, out int vy1))
                    {
                        int span = vy1 - vy0 + 1;
                        Vector3 center = (CellWorld(cx, vy0) + CellWorld(cx, vy1)) * 0.5f;
                        float dist = Vector2.Distance(curPos, center) / Mathf.Max(0.01f, cellSize);

                        float score = 100f - dist * 18f;
                        if (dx == 0) score += 10f; // Kullanıcının koyduğu sütunu koru
                        if (IsStruct(cx, vy0 - 1) && IsStruct(cx, vy1 + 1)) score += 28f;

                        int openSides = 0;
                        for (int k = 0; k < span; k++)
                            if (IsOpen(cx - 1, vy0 + k) && IsOpen(cx + 1, vy0 + k)) openSides++;
                        if (openSides == span) score += 32f;
                        else if (openSides > 0) score += 10f;
                        else score -= 40f;

                        score += (7 - span) * 4f;

                        int fuseRadius = Mathf.Clamp(door.fuseSearchRadius, 1, 3);
                        if (TouchesAnySocket(new Vector2Int(cx, vy0), Vector2Int.up, span, doorSocketCells, fuseRadius))
                            score += 42f;

                        if (!found || score > best.score)
                        {
                            found = true;
                            best = new FitCandidate
                            {
                                startCell = new Vector2Int(cx, vy0),
                                width = span,
                                isVertical = true,
                                worldCenter = center,
                                score = score
                            };
                        }
                    }
                }
            }

            if (!found) continue;

            bool needsChange = door.widthInCells != best.width ||
                               door.isVertical != best.isVertical ||
                               Vector2.Distance(door.transform.position, best.worldCenter) > 0.02f ||
                               Quaternion.Angle(door.transform.localRotation, Quaternion.identity) > 0.1f;

            if (needsChange)
            {
                Undo.RecordObject(door, "Auto Fit Door");
                Undo.RecordObject(door.transform, "Auto Fit Door");

                door.widthInCells = best.width;
                door.isVertical = best.isVertical;
                door.transform.position = new Vector3(best.worldCenter.x, best.worldCenter.y, 0f);
                door.transform.localRotation = Quaternion.identity;

                PrefabUtility.RecordPrefabInstancePropertyModifications(door);
                PrefabUtility.RecordPrefabInstancePropertyModifications(door.transform);
                EditorUtility.SetDirty(door);
                EditorUtility.SetDirty(door.transform);
                fittedCount++;
            }

            door.RefreshPreviewNow();

            List<Vector2Int> occupied = new List<Vector2Int>(best.width);
            Vector2Int step = best.isVertical ? Vector2Int.up : Vector2Int.right;
            for (int i = 0; i < best.width; i++)
                occupied.Add(best.startCell + step * i);
            doorCellsMap[door] = occupied;
        }

        // Aynı geçide hem eski standart kapı hem yeni renkli kapı konduysa, eski standart kapıyı temizle
        int removedDuplicates = 0;
        List<AutoDoor> toRemove = new List<AutoDoor>();
        foreach (KeyValuePair<AutoDoor, List<Vector2Int>> kvColored in doorCellsMap)
        {
            AutoDoor colored = kvColored.Key;
            if (colored == null || colored.colorTheme == DoorColorTheme.Standard) continue;

            foreach (KeyValuePair<AutoDoor, List<Vector2Int>> kvOther in doorCellsMap)
            {
                AutoDoor other = kvOther.Key;
                if (other == null || other == colored || other.colorTheme != DoorColorTheme.Standard) continue;
                if (toRemove.Contains(other)) continue;

                if (SharesAnyCell(kvColored.Value, kvOther.Value))
                    toRemove.Add(other);
            }
        }

        for (int i = 0; i < toRemove.Count; i++)
        {
            Undo.DestroyObjectImmediate(toRemove[i].gameObject);
            removedDuplicates++;
        }

        // Çıkış asansörü tamir bedelini 250 hurda olarak güncelle
        int elevatorUpdated = 0;
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            foreach (ExitElevator exit in r.GetComponentsInChildren<ExitElevator>(true))
            {
                if (exit != null && exit.requiredScrap != 250)
                {
                    Undo.RecordObject(exit, "Set ExitElevator Scrap 250");
                    exit.requiredScrap = 250;
                    EditorUtility.SetDirty(exit);
                    elevatorUpdated++;
                }
            }
        }

        Debug.Log($"<color=#7CFF8A>[Kapılar]</color> '{scene.name}' içindeki {doors.Count} kapı kontrol edildi: " +
                  $"{fittedCount} kapının yön/boyut/konumu düzeltildi" +
                  (removedDuplicates > 0 ? $", üst üste binen {removedDuplicates} eski standart kapı kaldırıldı" : "") +
                  (elevatorUpdated > 0 ? ", Çıkış Asansörü tamir bedeli 250 Hurda yapıldı." : "."));

        return fittedCount + removedDuplicates + elevatorUpdated;
    }

    private static bool TryMeasureSpan(
        int cx, int cy, int dx, int dy,
        System.Func<int, int, bool> isOpen,
        System.Func<int, int, bool> isWall,
        out int minCoord, out int maxCoord)
    {
        const int maxDoorWidth = 6;
        int neg = 0;
        while (neg < maxDoorWidth && isOpen(cx - dx * (neg + 1), cy - dy * (neg + 1))) neg++;
        int pos = 0;
        while (pos < maxDoorWidth && isOpen(cx + dx * (pos + 1), cy + dy * (pos + 1))) pos++;

        int span = neg + pos + 1;
        if (span < 1 || span > maxDoorWidth)
        {
            minCoord = maxCoord = 0;
            return false;
        }

        bool wallNeg = isWall(cx - dx * (neg + 1), cy - dy * (neg + 1));
        bool wallPos = isWall(cx + dx * (pos + 1), cy + dy * (pos + 1));
        if (!wallNeg || !wallPos)
        {
            minCoord = maxCoord = 0;
            return false;
        }

        int centerAxis = dx != 0 ? cx : cy;
        minCoord = centerAxis - neg;
        maxCoord = centerAxis + pos;
        return true;
    }

    private static bool TouchesAnySocket(Vector2Int start, Vector2Int step, int width, List<Vector2Int> sockets, int radius)
    {
        for (int s = 0; s < sockets.Count; s++)
        {
            Vector2Int sc = sockets[s];
            for (int i = 0; i < width; i++)
            {
                Vector2Int c = start + step * i;
                if (Mathf.Max(Mathf.Abs(sc.x - c.x), Mathf.Abs(sc.y - c.y)) <= radius)
                    return true;
            }
        }
        return false;
    }

    private static bool SharesAnyCell(List<Vector2Int> a, List<Vector2Int> b)
    {
        for (int i = 0; i < a.Count; i++)
            if (b.Contains(a[i])) return true;
        return false;
    }

    private static bool[,] ComputeStructuralWalls(bool[,] wall, int w, int h, int minSize)
    {
        bool[,] visited = new bool[w, h];
        bool[,] structural = new bool[w, h];
        Queue<Vector2Int> q = new Queue<Vector2Int>();
        List<Vector2Int> comp = new List<Vector2Int>();
        int[] ox = { 1, -1, 0, 0 };
        int[] oy = { 0, 0, 1, -1 };

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                if (!wall[x, y] || visited[x, y]) continue;
                comp.Clear();
                visited[x, y] = true;
                q.Enqueue(new Vector2Int(x, y));

                while (q.Count > 0)
                {
                    Vector2Int cur = q.Dequeue();
                    comp.Add(cur);
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cur.x + ox[d];
                        int ny = cur.y + oy[d];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        if (!wall[nx, ny] || visited[nx, ny]) continue;
                        visited[nx, ny] = true;
                        q.Enqueue(new Vector2Int(nx, ny));
                    }
                }

                if (comp.Count >= minSize)
                {
                    for (int i = 0; i < comp.Count; i++)
                        structural[comp[i].x, comp[i].y] = true;
                }
            }
        }
        return structural;
    }

    [MenuItem("Protocol Human/Kapılar/Kapıları Temizle")]
    public static void ClearDoors()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject root = FindRoot(scene, DoorsRootName);
        if (root != null)
        {
            Undo.DestroyObjectImmediate(root);
        }
        else
        {
            foreach (AutoDoor d in Object.FindObjectsByType<AutoDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (d != null && d.gameObject.scene == scene) Undo.DestroyObjectImmediate(d.gameObject);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Kapılar] Sahnedeki kapılar temizlendi.");
    }

    private static void AddSingleDoor(bool vertical)
    {
        Scene scene = SceneManager.GetActiveScene();
        GridManager gm = FindInScene<GridManager>(scene);

        GameObject root = FindRoot(scene, DoorsRootName);
        if (root == null)
        {
            root = new GameObject(DoorsRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Doors Root");
        }

        Vector3 pos = Vector3.zero;
        if (Selection.activeTransform != null)
            pos = Selection.activeTransform.position;
        else if (SceneView.lastActiveSceneView != null)
            pos = SceneView.lastActiveSceneView.pivot;
        pos.z = 0f;

        if (gm != null)
        {
            Vector2Int cell = SnapToGrid(gm, pos);
            pos = gm.GridOrigin + new Vector3((cell.x + 0.5f) * gm.CellSize, (cell.y + 0.5f) * gm.CellSize, 0f);
        }

        GameObject go = new GameObject(GameObjectUtility.GetUniqueNameForSibling(root.transform, "AutoDoor"));
        go.transform.SetParent(root.transform, false);
        AutoDoor door = go.AddComponent<AutoDoor>();
        door.Configure(pos, 3, vertical);
        Undo.RegisterCreatedObjectUndo(go, "Add AutoDoor");

        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static int InstallInScene(Scene scene)
    {
        TutorialManager tm = FindInScene<TutorialManager>(scene);
        if (tm != null && tm.gates != null && tm.gates.Count > 0)
            return InstallForTutorial(scene, tm);

        GridManager gm = FindInScene<GridManager>(scene);
        if (gm == null)
        {
            Debug.LogError("[Kapılar] Sahnede GridManager bulunamadı.");
            return -1;
        }

        SerializedObject gso = new SerializedObject(gm);
        Vector2Int gridSize = gso.FindProperty("gridSize").vector2IntValue;
        float cellSize = gso.FindProperty("cellSize").floatValue;
        Vector3 gridOrigin = gso.FindProperty("gridOrigin").vector3Value;
        Tilemap floorMap = gso.FindProperty("floorTilemap").objectReferenceValue as Tilemap;
        Tilemap wallMap = gso.FindProperty("wallTilemap").objectReferenceValue as Tilemap;
        Tilemap coverMap = gso.FindProperty("coverTilemap").objectReferenceValue as Tilemap;

        // GridManager.SnapOriginToTilemap ile birebir aynı hizalama
        Tilemap reference = floorMap != null ? floorMap : wallMap;
        if (reference != null)
        {
            Vector3Int originCell = reference.WorldToCell(gridOrigin + new Vector3(cellSize * 0.5f, cellSize * 0.5f, 0f));
            Vector3 snapped = reference.CellToWorld(originCell);
            snapped.z = gridOrigin.z;
            gridOrigin = snapped;
        }

        int w = gridSize.x;
        int h = gridSize.y;
        bool[,] walkable = new bool[w, h];
        bool[,] wall = new bool[w, h];
        bool[,] blockedProps = new bool[w, h];

        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                Vector3 worldPos = gridOrigin + new Vector3(x * cellSize + cellSize * 0.5f, y * cellSize + cellSize * 0.5f, 0f);
                bool isWalkable = true;
                bool isWall = false;

                if (floorMap != null)
                    isWalkable = floorMap.HasTile(floorMap.WorldToCell(worldPos));
                if (wallMap != null && wallMap.HasTile(wallMap.WorldToCell(worldPos)))
                {
                    isWalkable = false;
                    isWall = true;
                }
                if (isWalkable && coverMap != null)
                    isWalkable = !coverMap.HasTile(coverMap.WorldToCell(worldPos));
                if (wallMap == null && !isWalkable) isWall = true;

                walkable[x, y] = isWalkable;
                wall[x, y] = isWall;
            }
        }

        // Üzerinde birim, varil veya hurda yığını olan karelere kapı koyma
        void MarkProp(Vector3 pos)
        {
            int cx = Mathf.FloorToInt((pos.x - gridOrigin.x) / cellSize);
            int cy = Mathf.FloorToInt((pos.y - gridOrigin.y) / cellSize);
            if (cx >= 0 && cy >= 0 && cx < w && cy < h) blockedProps[cx, cy] = true;
        }

        foreach (GameObject rootObj in scene.GetRootGameObjects())
        {
            foreach (Unit u in rootObj.GetComponentsInChildren<Unit>(true)) MarkProp(u.transform.position);
            foreach (ExplosiveBarrel b in rootObj.GetComponentsInChildren<ExplosiveBarrel>(true)) MarkProp(b.transform.position);
            foreach (ScrapPile p in rootObj.GetComponentsInChildren<ScrapPile>(true)) MarkProp(p.transform.position);
        }

        List<DoorwayDetector.DoorSpec> specs = DoorwayDetector.Detect(walkable, wall, blockedProps, gridOrigin, cellSize);

        // Eski kapıları temizle ve yenilerini kur
        GameObject oldRoot = FindRoot(scene, DoorsRootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        GameObject root = new GameObject(DoorsRootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Install AutoDoors");

        for (int i = 0; i < specs.Count; i++)
        {
            DoorwayDetector.DoorSpec spec = specs[i];
            string dirTag = spec.isVertical ? "V" : "H";
            GameObject go = new GameObject($"AutoDoor_{i + 1:00}_{dirTag}({spec.startCell.x},{spec.startCell.y})");
            go.transform.SetParent(root.transform, false);
            AutoDoor door = go.AddComponent<AutoDoor>();
            door.Configure(spec.worldCenter, spec.width, spec.isVertical);
        }

        Selection.activeGameObject = root;
        return specs.Count;
    }

    /// <summary>Tutorial sahnesindeki kilitli geçit karelerini (crate duvarları) temizleyip yerlerine gerçek kilitli AutoDoor yerleştirir.</summary>
    private static int InstallForTutorial(Scene scene, TutorialManager tm)
    {
        Tilemap floorMap = tm.floorMap;
        Tilemap wallMap = tm.wallMap;

        if (floorMap != null) Undo.RegisterCompleteObjectUndo(floorMap, "Tutorial Door Floor");
        if (wallMap != null) Undo.RegisterCompleteObjectUndo(wallMap, "Tutorial Door Walls");

        GameObject oldRoot = FindRoot(scene, DoorsRootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        GameObject root = new GameObject(DoorsRootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Install Tutorial Doors");

        int count = 0;
        for (int i = 0; i < tm.gates.Count; i++)
        {
            List<Vector3Int> cells = tm.gates[i].cells;
            if (cells == null || cells.Count == 0) continue;

            Vector3 sum = Vector3.zero;
            int minX = int.MaxValue, maxX = int.MinValue;
            int minY = int.MaxValue, maxY = int.MinValue;

            foreach (Vector3Int c in cells)
            {
                if (wallMap != null) wallMap.SetTile(c, null);
                if (floorMap != null && tm.openFloorTile != null)
                {
                    floorMap.SetTile(c, tm.openFloorTile);
                    floorMap.SetTransformMatrix(c, Matrix4x4.identity);
                }

                Vector3 world = wallMap != null ? wallMap.GetCellCenterWorld(c)
                              : (floorMap != null ? floorMap.GetCellCenterWorld(c) : (Vector3)c);
                world.z = 0f;
                sum += world;

                if (c.x < minX) minX = c.x;
                if (c.x > maxX) maxX = c.x;
                if (c.y < minY) minY = c.y;
                if (c.y > maxY) maxY = c.y;
            }

            Vector3 center = sum / cells.Count;
            bool isVertical = (maxY - minY) >= (maxX - minX);
            int width = Mathf.Clamp(cells.Count, 1, 6);

            GameObject go = new GameObject($"TutorialDoor_{i + 1:00}");
            go.transform.SetParent(root.transform, false);
            AutoDoor door = go.AddComponent<AutoDoor>();
            door.Configure(center, width, isVertical, locked: true);
            count++;
        }

        if (floorMap != null) floorMap.RefreshAllTiles();
        if (wallMap != null) wallMap.RefreshAllTiles();

        Selection.activeGameObject = root;
        return count;
    }

    private static Vector2Int SnapToGrid(GridManager gm, Vector3 worldPos)
    {
        int x = Mathf.Clamp(Mathf.FloorToInt((worldPos.x - gm.GridOrigin.x) / gm.CellSize), 0, gm.GridSize.x - 1);
        int y = Mathf.Clamp(Mathf.FloorToInt((worldPos.y - gm.GridOrigin.y) / gm.CellSize), 0, gm.GridSize.y - 1);
        return new Vector2Int(x, y);
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == name) return go;
        return null;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            T comp = go.GetComponentInChildren<T>(true);
            if (comp != null) return comp;
        }
        return null;
    }
}

/// <summary>
/// Unity derleme bittiğinde MainLevel'daki kapıların yön/boyut/konumunu otomatik olarak bir kez düzeltir
/// (kullanıcının menüden kısayol tıklamasına gerek kalmaz).
/// </summary>
[InitializeOnLoad]
internal static class MainLevelDoorAutoFitter
{
    private const string DoneKey = "ProtocolHuman_AutoFitMainLevelDoors_v2_Scrap300";

    static MainLevelDoorAutoFitter()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += TryRunOnce;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void TryRunOnce()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;

        if (DoorSystemSetup.AutoFitMainLevelDoors(true))
        {
            EditorPrefs.SetBool(DoneKey, true);
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.delayCall += TryRunOnce;
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        if (scene.name != "MainLevel") return;
        EditorApplication.delayCall += TryRunOnce;
    }
}
#endif
