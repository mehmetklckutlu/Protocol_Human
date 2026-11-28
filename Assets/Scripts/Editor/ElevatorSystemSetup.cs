#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// MainLevel'ın başlangıç bölgesini kendi Tilemap'i üzerinde simetrik bir Asansör Holü olarak yeniden çizer:
///  - Alt girintide: Geliş Asansörü (aşağıdan gelip kuzeye açılır)
///  - Üst girintide: Bozuk Çıkış Asansörü (tamir edilip binilince oyun biter)
///  - Çıkış asansörünün hemen yanında: 3 ayrı fiziksel yakıt takma mekanizması (G, K, E)
///  - Doğuda mevcut ana koridora sorunsuz bağlanır, haritanın geri kalanına ve GridManager origin'ine dokunmaz.
/// Menü: Protocol Human > Asansör > ...
/// </summary>
public static class ElevatorSystemSetup
{
    private const string MainLevelPath = "Assets/Scenes/MainLevel.unity";
    private const string RootName = "Elevators";

    // BigLevelBuilder ile birebir aynı Tile GUID'leri (görsel dil %100 tutarlı)
    private const string G_CableA = "b019528b9f169a84cb7b049ab0ab7101";
    private const string G_CableB = "185cf50080b48a04c9e783386085688f";
    private const string G_CableC = "cb90cbbd743df5e40909bef5dfb078ef";
    private const string G_PipeA = "5056228780718a44d9a0a585f3cf7618";
    private const string G_PipeB = "ea2e60e31a8a37e419b0040cd29ca244";
    private const string G_PipeCorner = "b5555bddc09ebe24bb55ead636d953c9";
    private const string G_Filler = "3ca5e0acaa53b824ab9ad8b8a284b2b0";
    private static readonly string[] G_CableCorners =
    {
        "4e33f360a84df314287a4bc64d863e54", "0cdd2bdc276e29f4cb948c3253d40b55",
        "ff8ed6ebac57d214c9103b3bbdf06e78", "3e2911ade40f9d64e90dc47ec6333e38"
    };
    private const string W_Dark = "3ca5e0acaa53b824ab9ad8b8a284b2b0";
    private const string W_TopFace = "974aaf26325a25241af917607cc537fd";
    private const string W_BotFace = "75ff8f0ea5e80a34394f212480269272";
    private const string W_SideA = "1fab2a9d4c81eea4288a8a1c7b92bd49";
    private const string W_SideB = "9ba82ecf6b1d060438bb918ea9781761";
    private const string W_Accent = "bce6b2c92957ac6479a8735904e3b9aa";
    private const string W_Corner = "9d195ac509580a74ab34362c95d9b3f0";

    private const string BaseFloorGuid = "330ff212e9a36c643847a72b4878304b";
    private const string DecorGuid = "3b76384731045854394d3ec3e188c896";

    private static readonly Matrix4x4 MId = M(1, 0, 0, 1);
    private static readonly Matrix4x4 MRotL = M(0, -1, 1, 0);
    private static readonly Matrix4x4 MRotR = M(0, 1, -1, 0);
    private static readonly Vector2Int[] Diag = { new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1) };

    [MenuItem("Protocol Human/Asansör/MainLevel Başlangıç Odasını Kur")]
    public static void BuildStartRoomInMainLevel()
    {
        if (!File.Exists(MainLevelPath))
        {
            Debug.LogError("[Asansör] Sahne bulunamadı: " + MainLevelPath);
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(MainLevelPath, OpenSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        if (BuildInScene(scene))
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("<color=#7CFF8A>[Asansör]</color> MainLevel başlangıç odası Tilemap üzerine yeniden çizildi: " +
                      "Altta Geliş Asansörü, üstte Bozuk Çıkış Asansörü ve yanında 3 ayrı (G, K, E) yakıt mekanizması kuruldu.");
        }
    }

    [MenuItem("Protocol Human/Asansör/Aktif Sahneye Başlangıç Odasını Kur")]
    public static void BuildStartRoomInActiveScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (BuildInScene(scene))
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"<color=#7CFF8A>[Asansör]</color> '{scene.name}' sahnesinde başlangıç odası ve asansörler kuruldu. Kaydetmek için Ctrl+S.");
        }
    }

    [MenuItem("Protocol Human/Asansör/Yakıt Ekle/Yeşil Yakıt (Seçili Konuma)")]
    public static void AddFuelG() => AddFuelTube(FuelType.G);

    [MenuItem("Protocol Human/Asansör/Yakıt Ekle/Kırmızı Yakıt (Seçili Konuma)")]
    public static void AddFuelK() => AddFuelTube(FuelType.K);

    [MenuItem("Protocol Human/Asansör/Yakıt Ekle/Mavi Yakıt (Seçili Konuma)")]
    public static void AddFuelE() => AddFuelTube(FuelType.E);

    private static void AddFuelTube(FuelType type)
    {
        Scene scene = SceneManager.GetActiveScene();
        GridManager gm = FindInScene<GridManager>(scene);

        Vector3 pos = Vector3.zero;
        if (Selection.activeTransform != null) pos = Selection.activeTransform.position;
        else if (SceneView.lastActiveSceneView != null) pos = SceneView.lastActiveSceneView.pivot;
        pos.z = 0f;

        if (gm != null)
        {
            int cx = Mathf.Clamp(Mathf.FloorToInt((pos.x - gm.GridOrigin.x) / gm.CellSize), 0, gm.GridSize.x - 1);
            int cy = Mathf.Clamp(Mathf.FloorToInt((pos.y - gm.GridOrigin.y) / gm.CellSize), 0, gm.GridSize.y - 1);
            pos = gm.GridOrigin + new Vector3((cx + 0.5f) * gm.CellSize, (cy + 0.5f) * gm.CellSize, 0f);
        }

        GameObject go = new GameObject($"FuelPickup_{type}");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = pos;
        FuelTubePickup pickup = go.AddComponent<FuelTubePickup>();
        pickup.fuelType = type;
        Undo.RegisterCreatedObjectUndo(go, "Add FuelPickup_" + type);

        Selection.activeGameObject = go;
        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static bool BuildInScene(Scene scene)
    {
        GridManager gm = FindInScene<GridManager>(scene);
        if (gm == null) { Debug.LogError("[Asansör] Sahnede GridManager bulunamadı."); return false; }

        Unit mainDrone = FindMainDrone(scene);
        if (mainDrone == null) { Debug.LogError("[Asansör] Sahnede isMainDrone = true olan ana drone bulunamadı."); return false; }

        SerializedObject gso = new SerializedObject(gm);
        Vector2Int gridSize = gso.FindProperty("gridSize").vector2IntValue;
        float cellSize = gso.FindProperty("cellSize").floatValue;
        Vector3 gridOrigin = gso.FindProperty("gridOrigin").vector3Value;
        Tilemap floorMap = gso.FindProperty("floorTilemap").objectReferenceValue as Tilemap;
        Tilemap wallMap = gso.FindProperty("wallTilemap").objectReferenceValue as Tilemap;
        if (floorMap == null) floorMap = FindTilemap(scene, "Floor");
        if (wallMap == null) wallMap = FindTilemap(scene, "Walls");
        if (floorMap == null || wallMap == null) { Debug.LogError("[Asansör] Floor / Walls Tilemap bulunamadı."); return false; }

        // Tile asset'lerini yükle
        if (!LoadTileSets(out Dictionary<string, TileBase> ft, out Dictionary<string, TileBase> wt)) return false;

        // GridManager'ın kapsadığı Tilemap hücre sınırları (origin'i kaydırmadan içinde kalacağız ki MazeDarkness kaymasın!)
        Vector3Int gmMinCell = floorMap.WorldToCell(gridOrigin + new Vector3(cellSize * 0.5f, cellSize * 0.5f, 0f));
        Vector3Int gmMaxCell = new Vector3Int(gmMinCell.x + gridSize.x - 1, gmMinCell.y + gridSize.y - 1, 0);

        bool IsWalkableTile(int x, int y)
        {
            Vector3Int c = new Vector3Int(x, y, 0);
            return floorMap.HasTile(c) && !wallMap.HasTile(c);
        }

        // 1) Başlangıç odasını doğudaki 3 kare yüksekliğindeki koridora bağlayan tam birleşme noktasını bul.
        Vector3Int playerTile = floorMap.WorldToCell(mainDrone.transform.position);
        if (!FindEastCorridorJoin(IsWalkableTile, playerTile, gmMinCell, gmMaxCell, out int joinX, out int corridorMidY))
        {
            Debug.LogError("[Asansör] Başlangıç bölgesinden doğuya çıkan koridor tespit edilemedi.");
            return false;
        }

        // 2) Yeni simetrik Asansör Holü boyutları (mevcut GridManager sınırları içinde güvenli):
        //    - Ana hol: 11x7 kare (hallX0..hallX1, hallY0..hallY1)
        //    - Alt Geliş Asansörü girintisi: 3x2 (elevX0..elevX0+2, hallY0-2..hallY0-1)
        //    - Üst Bozuk Çıkış Asansörü girintisi: 3x2 (elevX0..elevX0+2, hallY1+1..hallY1+2)
        //    - Çıkış asansörünün sağında 3 ayrı yakıt mekanizması (G, K, E): y = hallY1
        int desiredWidth = 11;
        int hallX1 = joinX - 1;
        int hallX0 = hallX1 - (desiredWidth - 1);
        int minSafeX = gmMinCell.x + 3; // sol tarafta 2 kare duvar + 1 kare pay
        if (hallX0 < minSafeX) hallX0 = minSafeX;
        if (hallX1 - hallX0 + 1 < 9)
        {
            Debug.LogWarning("[Asansör] Sol kenar dar; hol genişliği " + (hallX1 - hallX0 + 1) + " kare olarak ayarlandı.");
        }

        int hallY0 = corridorMidY - 3;
        int hallY1 = corridorMidY + 3;
        int minSafeY = gmMinCell.y + 5; // alt girinti (2) + alt duvar (2) + pay (1)
        int maxSafeY = gmMaxCell.y - 5; // üst girinti (2) + üst duvar (2) + pay (1)
        if (hallY0 < minSafeY) hallY0 = minSafeY;
        if (hallY1 > maxSafeY) hallY1 = maxSafeY;

        int elevX0 = hallX0 + 1; // 3 kare genişliğinde: elevX0, elevX0+1, elevX0+2
        int elevCenterX = elevX0 + 1;

        // 3) Eski başlangıç bölgesini temizle (sadece joinX'in solunu ve bu odanın Y aralığını — haritanın geri kalanı güvende!)
        Undo.RegisterCompleteObjectUndo(floorMap, "Build Start Room Floor");
        Undo.RegisterCompleteObjectUndo(wallMap, "Build Start Room Walls");

        int clearMinX = Mathf.Min(gmMinCell.x, hallX0 - 4);
        int clearMaxX = joinX - 1;
        int clearMinY = Mathf.Max(gmMinCell.y, corridorMidY - 9);
        int clearMaxY = Mathf.Min(gmMaxCell.y, corridorMidY + 9);

        // Mevcut haritanın korunan yürünebilir zemin karelerini kaydet (joinX ve doğusu, duvar dikişi için gerekli!)
        HashSet<Vector2Int> existingFloor = new HashSet<Vector2Int>();
        for (int x = joinX; x <= Mathf.Min(gmMaxCell.x, joinX + 5); x++)
            for (int y = clearMinY - 4; y <= clearMaxY + 4; y++)
                if (IsWalkableTile(x, y)) existingFloor.Add(new Vector2Int(x, y));

        // Eski başlangıç odasındaki tüm tile'ları sil (joinX sütunundaki duvar kenarları da aşağıda yeniden dikilecek)
        for (int x = clearMinX; x <= clearMaxX; x++)
            for (int y = clearMinY; y <= clearMaxY; y++)
            {
                Vector3Int c = new Vector3Int(x, y, 0);
                floorMap.SetTile(c, null);
                floorMap.SetTransformMatrix(c, MId);
                wallMap.SetTile(c, null);
                wallMap.SetTransformMatrix(c, MId);
            }

        // 4) Yeni başlangıç holünün zemin kümesini oluştur
        HashSet<Vector2Int> newFloor = new HashSet<Vector2Int>();
        // Ana hol (11x7)
        for (int x = hallX0; x <= hallX1; x++)
            for (int y = hallY0; y <= hallY1; y++)
                newFloor.Add(new Vector2Int(x, y));

        // Alt Geliş Asansörü girintisi (3x2)
        for (int x = elevX0; x <= elevX0 + 2; x++)
            for (int y = hallY0 - 2; y <= hallY0 - 1; y++)
                newFloor.Add(new Vector2Int(x, y));

        // Üst Bozuk Çıkış Asansörü girintisi (3x2)
        for (int x = elevX0; x <= elevX0 + 2; x++)
            for (int y = hallY1 + 1; y <= hallY1 + 2; y++)
                newFloor.Add(new Vector2Int(x, y));

        // Duvar hesabında doğudaki mevcut koridor zeminiyle birleştir ki dikiş kusursuz olsun
        HashSet<Vector2Int> combinedFloor = new HashSet<Vector2Int>(newFloor);
        combinedFloor.UnionWith(existingFloor);

        // 5) 2 kare kalınlığında kablo + boru duvarlarını oluştur (sadece yeni odanın çevresi, mevcut koridor zeminine dokunmadan)
        HashSet<Vector2Int> newWalls = new HashSet<Vector2Int>();
        foreach (Vector2Int f in newFloor)
            for (int dx = -2; dx <= 2; dx++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    Vector2Int wc = new Vector2Int(f.x + dx, f.y + dy);
                    if (!combinedFloor.Contains(wc)) newWalls.Add(wc);
                }

        System.Random rng = new System.Random(101);
        foreach (Vector2Int wc in newWalls)
        {
            // Mevcut doğu koridorunun derinliğindeki (x >= joinX + 2) duvarlara dokunma
            if (wc.x >= joinX + 2) continue;

            Vector3Int cell = new Vector3Int(wc.x, wc.y, 0);
            WallCell(wc, combinedFloor, rng, out string ug, out int um, out string wg);
            floorMap.SetTile(cell, wt[ug]);
            floorMap.SetTransformMatrix(cell, um == 1 ? MRotL : (um == 2 ? MRotR : MId));
            wallMap.SetTile(cell, wt[wg]);
            wallMap.SetTransformMatrix(cell, MId);
        }

        // 6) Temiz endüstriyel zemin panelleri (sarı şerit yok — MainLevel'ın geri kalanıyla birebir uyumlu)
        //    Kuzey duvarın içine gömülecek 3 ayrı yakıt mekanizmasının X sütunları (Çıkış Asansörünün hemen sağı)
        int fuseE_X = Mathf.Min(hallX1, elevX0 + 6);
        int fuseK_X = Mathf.Max(elevX0 + 3, fuseE_X - 1);
        int fuseG_X = Mathf.Max(elevX0 + 3, fuseE_X - 2);
        // Eğer 3 yuva yan yana sığıyorsa (elevX0 + 4..6) arada 1 karelik duvar sütunu bırak
        if (elevX0 + 6 <= hallX1)
        {
            fuseG_X = elevX0 + 4;
            fuseK_X = elevX0 + 5;
            fuseE_X = elevX0 + 6;
        }
        int fuseWallY = hallY1 + 1;

        // Simetrik hafif paslı/panel zemin vurguları (MainLevel odalarındaki DecorGuid ile aynı dil)
        HashSet<Vector2Int> decorCells = new HashSet<Vector2Int>
        {
            new Vector2Int(elevX0, corridorMidY),
            new Vector2Int(elevX0 + 2, corridorMidY),
            new Vector2Int(hallX1 - 1, hallY1 - 1),
            new Vector2Int(hallX1 - 1, hallY0 + 1)
        };

        foreach (Vector2Int f in newFloor)
        {
            Vector3Int cell = new Vector3Int(f.x, f.y, 0);
            wallMap.SetTile(cell, null);
            bool useDecor = decorCells.Contains(f) && ft.ContainsKey(DecorGuid);
            floorMap.SetTile(cell, useDecor ? ft[DecorGuid] : ft[BaseFloorGuid]);
            floorMap.SetTransformMatrix(cell, MId);
        }

        floorMap.CompressBounds();
        wallMap.CompressBounds();
        floorMap.RefreshAllTiles();
        wallMap.RefreshAllTiles();

        // 7) Geliş Asansörü (Alt), Bozuk Çıkış Asansörü (Üst) ve duvarın içine gömülü 3 Ayrı Yakıt Mekanizması (G, K, E)
        GameObject oldRoot = FindRoot(scene, RootName);
        if (oldRoot != null) Undo.DestroyObjectImmediate(oldRoot);

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Build Start Elevators");

        Vector3 CellWorld(int x, int y)
        {
            Vector3 p = floorMap.GetCellCenterWorld(new Vector3Int(x, y, 0));
            p.z = 0f;
            return p;
        }

        Vector3 RectWorldCenter(int x0, int y0, int w, int h)
        {
            return (CellWorld(x0, y0) + CellWorld(x0 + w - 1, y0 + h - 1)) * 0.5f;
        }

        // Alt Geliş Asansörü (kuzeye açılır — aşağıdan gelip yukarı çıkıyoruz)
        GameObject arrivalGo = new GameObject("ArrivalElevator");
        arrivalGo.transform.SetParent(root.transform, false);
        ArrivalElevator arrival = arrivalGo.AddComponent<ArrivalElevator>();
        arrival.Configure(RectWorldCenter(elevX0, hallY0 - 2, 3, 2), 3, 2, northExit: true);

        // Üst Bozuk Çıkış Asansörü (güneye açılır)
        GameObject exitGo = new GameObject("ExitElevator");
        exitGo.transform.SetParent(root.transform, false);
        ExitElevator exit = exitGo.AddComponent<ExitElevator>();
        exit.Configure(RectWorldCenter(elevX0, hallY1 + 1, 3, 2), 3, 2, scrap: 300);

        // Kuzey duvarın içine gömülü 3 ayrı fiziksel yakıt takma mekanizması (G, K, E)
        CreateSocket(root.transform, "FuseSocket_G", FuelType.G, CellWorld(fuseG_X, fuseWallY));
        CreateSocket(root.transform, "FuseSocket_K", FuelType.K, CellWorld(fuseK_X, fuseWallY));
        CreateSocket(root.transform, "FuseSocket_E", FuelType.E, CellWorld(fuseE_X, fuseWallY));

        // 8) Ana drone'u başlangıç iniş noktasına, eski odada kalmış hurda yığınını güvenli alt-sağ köşeye koy
        Undo.RecordObject(mainDrone.transform, "Move Main Drone");
        Vector3 startLanding = CellWorld(elevCenterX, hallY0);
        mainDrone.transform.position = new Vector3(startLanding.x, startLanding.y, startLanding.y * 0.01f);
        EditorUtility.SetDirty(mainDrone.transform);

        RelocateOldRoomScrap(scene, floorMap, clearMinX, clearMaxX, clearMinY, clearMaxY, CellWorld(hallX1 - 1, hallY0 + 1));

        // Kamera da yeni başlangıç odasına baksın
        Camera cam = Camera.main != null ? Camera.main : FindInScene<Camera>(scene);
        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "Center Camera");
            Vector3 hallCenter = RectWorldCenter(hallX0, hallY0, hallX1 - hallX0 + 1, hallY1 - hallY0 + 1);
            cam.transform.position = new Vector3(hallCenter.x, hallCenter.y, -10f);
            EditorUtility.SetDirty(cam.transform);
        }

        Selection.activeGameObject = root;
        return true;
    }

    private static void CreateSocket(Transform parent, string name, FuelType type, Vector3 worldPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        FuelFuseSocket sock = go.AddComponent<FuelFuseSocket>();
        sock.Configure(worldPos, type, FuseSocketRole.Elevator, false);
    }

    private static void RelocateOldRoomScrap(Scene scene, Tilemap floorMap, int x0, int x1, int y0, int y1, Vector3 safePos)
    {
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            foreach (ScrapPile pile in r.GetComponentsInChildren<ScrapPile>(true))
            {
                Vector3Int c = floorMap.WorldToCell(pile.transform.position);
                if (c.x >= x0 && c.x <= x1 && c.y >= y0 && c.y <= y1)
                {
                    Undo.RecordObject(pile.transform, "Relocate Start ScrapPile");
                    pile.transform.position = safePos;
                    EditorUtility.SetDirty(pile.transform);
                }
            }
        }
    }

    /// <summary>Başlangıç odasının doğuya açılan 3 kare yüksekliğindeki koridor ağzını bulur (tekrar çalıştırmada aynı yeri verir).</summary>
    private static bool FindEastCorridorJoin(
        System.Func<int, int, bool> isWalkable,
        Vector3Int seed,
        Vector3Int gmMin,
        Vector3Int gmMax,
        out int joinX,
        out int corridorMidY)
    {
        // Başlangıç sütununu odanın sol tarafına çek (drone koridor ağzında olsa bile yakalasın)
        int startX = Mathf.Max(gmMin.x, seed.x - 10);
        int endX = Mathf.Min(gmMax.x - 4, seed.x + 18);

        for (int x = startX; x <= endX; x++)
        {
            // Bu sütunda seed.y civarındaki yürünebilir dikey aralığı ölç
            if (!TryGetVerticalSpan(isWalkable, x, seed.y, 10, out int minY, out int maxY)) continue;
            int height = maxY - minY + 1;
            if (height < 2 || height > 4) continue;

            // Arka arkaya en az 4 sütun aynı koridor yüksekliğinde devam ediyorsa bu doğu koridorudur!
            bool steady = true;
            for (int dx = 1; dx <= 3; dx++)
            {
                if (!TryGetVerticalSpan(isWalkable, x + dx, (minY + maxY) / 2, 4, out int y0, out int y1) ||
                    y0 != minY || y1 != maxY)
                {
                    steady = false;
                    break;
                }
            }

            if (steady)
            {
                joinX = x;
                corridorMidY = (minY + maxY) / 2;
                return true;
            }
        }

        joinX = 0;
        corridorMidY = 0;
        return false;
    }

    private static bool TryGetVerticalSpan(System.Func<int, int, bool> isWalkable, int x, int approxY, int searchRadius, out int minY, out int maxY)
    {
        int hitY = int.MinValue;
        for (int d = 0; d <= searchRadius; d++)
        {
            if (isWalkable(x, approxY + d)) { hitY = approxY + d; break; }
            if (d > 0 && isWalkable(x, approxY - d)) { hitY = approxY - d; break; }
        }
        if (hitY == int.MinValue) { minY = maxY = 0; return false; }

        minY = hitY;
        maxY = hitY;
        while (isWalkable(x, minY - 1)) minY--;
        while (isWalkable(x, maxY + 1)) maxY++;
        return true;
    }

    // ------------------------------------------------------------------ Tilemap yardımcıları (BigLevelBuilder uyumlu)

    private static bool LoadTileSets(out Dictionary<string, TileBase> ft, out Dictionary<string, TileBase> wt)
    {
        ft = new Dictionary<string, TileBase>();
        wt = new Dictionary<string, TileBase>();

        foreach (string g in new[] { BaseFloorGuid, DecorGuid })
        {
            TileBase tb = AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(g));
            if (tb == null)
            {
                if (g == DecorGuid) continue; // opsiyonel zemin vurgusu
                Debug.LogError("[Asansör] Zemin tile bulunamadı: " + g);
                return false;
            }
            ft[g] = tb;
        }

        string[] wallGuids =
        {
            G_CableA, G_CableB, G_CableC, G_PipeA, G_PipeB, G_PipeCorner, G_Filler,
            W_Dark, W_TopFace, W_BotFace, W_SideA, W_SideB, W_Accent, W_Corner
        };
        foreach (string g in wallGuids)
        {
            if (wt.ContainsKey(g)) continue;
            TileBase tb = AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(g));
            if (tb == null) { Debug.LogError("[Asansör] Duvar tile bulunamadı: " + g); return false; }
            wt[g] = tb;
        }
        foreach (string g in G_CableCorners)
        {
            TileBase tb = AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(g));
            if (tb == null) { Debug.LogError("[Asansör] Köşe tile bulunamadı: " + g); return false; }
            wt[g] = tb;
        }
        return true;
    }

    private static void WallCell(Vector2Int c, HashSet<Vector2Int> floor, System.Random rng,
                                 out string under, out int matrix, out string wall)
    {
        bool n1 = floor.Contains(c + Vector2Int.up), s1 = floor.Contains(c + Vector2Int.down);
        bool e1 = floor.Contains(c + Vector2Int.right), w1 = floor.Contains(c + Vector2Int.left);
        bool d1 = false;
        foreach (Vector2Int d in Diag) if (floor.Contains(c + d)) d1 = true;
        bool vert1 = n1 || s1, horz1 = e1 || w1;
        matrix = 0;

        if (vert1 || horz1 || d1)
        {
            if ((vert1 && horz1) || (!vert1 && !horz1))
            {
                under = G_CableCorners[rng.Next(G_CableCorners.Length)];
                wall = rng.Next(100) < 60 ? W_Corner : W_Dark;
            }
            else if (vert1)
            {
                int r = rng.Next(100);
                under = r < 45 ? G_CableA : (r < 90 ? G_CableB : G_CableC);
                int q = rng.Next(100);
                if (s1) wall = q < 60 ? W_TopFace : (q < 90 ? W_Dark : W_Accent);
                else wall = q < 50 ? W_BotFace : (q < 90 ? W_Dark : W_Accent);
            }
            else
            {
                int r = rng.Next(100);
                under = r < 45 ? G_CableA : (r < 85 ? G_CableB : G_CableC);
                matrix = rng.Next(2) == 0 ? 1 : 2;
                int q = rng.Next(100);
                wall = q < 40 ? W_SideA : (q < 80 ? W_SideB : (q < 95 ? W_Accent : W_Dark));
            }
            return;
        }

        wall = W_Dark;
        bool n2 = floor.Contains(c + Vector2Int.up * 2), s2 = floor.Contains(c + Vector2Int.down * 2);
        bool e2 = floor.Contains(c + Vector2Int.right * 2), w2 = floor.Contains(c + Vector2Int.left * 2);
        bool d2 = false;
        foreach (Vector2Int d in Diag) if (floor.Contains(c + d * 2)) d2 = true;
        bool vert2 = n2 || s2, horz2 = e2 || w2;

        if (vert2 && !horz2) under = rng.Next(100) < 78 ? G_PipeA : G_PipeB;
        else if (horz2 && !vert2) { under = rng.Next(100) < 60 ? G_PipeA : G_PipeB; matrix = rng.Next(2) == 0 ? 1 : 2; }
        else if (vert2 || horz2 || d2) under = G_PipeCorner;
        else under = G_Filler;
    }

    private static Matrix4x4 M(float e00, float e01, float e10, float e11)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = e00; m.m01 = e01; m.m10 = e10; m.m11 = e11;
        return m;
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
            T c = go.GetComponentInChildren<T>(true);
            if (c != null) return c;
        }
        return null;
    }

    private static Tilemap FindTilemap(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Tilemap t in go.GetComponentsInChildren<Tilemap>(true))
                if (t.name == name) return t;
        return null;
    }

    private static Unit FindMainDrone(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Unit u in go.GetComponentsInChildren<Unit>(true))
                if (u.isMainDrone) return u;
        return null;
    }
}
#endif
