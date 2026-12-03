using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Oyunun TÜM denge değerleri burada. Bir sayıyı değiştir, sonra menüden
/// "Protocol Human > Denge > Değerleri Uygula" de: kartlar, drone prefab'ları, varil/hurda prefab'ları
/// ve level sahnelerindeki örnekler bu tabloya göre güncellenir.
/// Ardından "Simülasyonu Çalıştır" ile sonucu test et (bkz. DengeSimulatoru.cs).
/// </summary>
public static class DengeTablosu
{
    public const string CardsFolder = "Assets/Cards";
    public const string DronePrefabs = "Assets/Prefabs/Dronlar";
    public const string BarrelPrefab = "Assets/Prefabs/Cevre/PatlayanVaril.prefab";
    public const string ScrapPrefab = "Assets/Prefabs/Cevre/HurdaYigini.prefab";
    public static readonly string[] LevelScenes = { "Assets/Scenes/MainLevel.unity", "Assets/Scenes/Tutorial.unity" };

    // ───────────────────────── ANA DRONE ─────────────────────────
    public const int MainHP = 200;
    public const int MainMove = 5;
    public const int MainMaxCPU = 5;
    public const int MainCpuPerTurn = 3;

    // ───────────────────────── KARTLAR ─────────────────────────
    // Yeni kart sistemi: Ana drone'un tüm 12 kartı ortak havuzdan her tur 2 kart olarak çekilir.
    // Taunt sadece Dost Boss Drone'un kitindedir (ana drone kullanamaz, düşmanlardan düşmez).
    public static readonly CardSpec[] Cards =
    {
        // Ana Drone Ortak Kart Havuzu (12 kart — sadece CPU harcar)
        Atk("YakinSaldiri",    "Yakın Saldırı",         cpu: 1, scrap: 0, dmg: R(15, 30), range: 1),
        Atk("UzakSaldiri",     "Uzak Saldırı",          cpu: 2, scrap: 0, dmg: R(15, 30), range: 6),
        Def("AnaKalkan",       "Kalkan",                cpu: 1, scrap: 0, shield: R(15, 30)),
        Atk("P_Guclu",         "Güçlü Yakın Saldırı",   cpu: 3, scrap: 0, dmg: R(45, 60), range: 1, strong: true),
        Atk("P_Stun",          "Sersemletme Saldırısı", cpu: 2, scrap: 0, dmg: R(15, 30), range: 1, stun: 1.0f),
        Atk("P_Uzak2x",        "Riskli Uzak Saldırı",   cpu: 1, scrap: 0, dmg: R(15, 30), range: 6, hit: 0.5f),
        Util("P_CPU",          "CPU Yenile",            cpu: 0, scrap: 0, c => c.cpuRestore = 2),
        Util("Sarj",           "Şarj",                  cpu: 2, scrap: 0, c => { c.chargeAll = 1; c.allyExtraCardsNextTurn = 1; }),
        Def("P_Sivisma",       "Sıvışma",               cpu: 2, scrap: 0, shield: R(20, 40), extra: c => c.bonusMovePercent = 0.5f),
        Util("P_Guclendirme",  "Güçlendirme",           cpu: 1, scrap: 0, c => c.bonusCritChanceThisTurn = 0.5f),
        Atk("P_Patlatma",      "Patlatma Saldırısı",    cpu: 3, scrap: 0, dmg: R(15, 30), range: 6, strong: true, aoe: 2),
        Util("P_YardimCagrisi","Yardım Çağrısı",        cpu: 5, scrap: 0, c =>
        {
            c.strongCard = true;
            c.summonPrefabs = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>($"{DronePrefabs}/Drone_Dost_Yakin.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{DronePrefabs}/Drone_Dost_Uzak.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>($"{DronePrefabs}/Drone_Dost_Boss.prefab"),
            };
        }),

        // Sadece Dost Boss Drone'un kullandığı Taunt (ana drone havuzunda ve loot'ta yok)
        Def("P_Taunt",         "Taunt",                 cpu: 1, scrap: 0, shield: R(22, 30), taunt: 2),

        // Sadece dost uzak drone'un kullandığı kendini imha kartı
        Util("A_Patlat",       "Kendini Patlat",        cpu: 0, scrap: 0, c => { c.selfDestruct = true; c.blastRadius = 2; c.blastDamage = R(40, 55); }),

        // Blueprint'ler (0 CPU + hurda; artık kart değil sol orta HUD'dan çağrılır)
        Summon("BP_Yakin", "Blueprint: Yakın Drone", cpu: 0, scrap: 6,  prefab: "Drone_Dost_Yakin"),
        Summon("BP_Uzak",  "Blueprint: Uzak Drone",  cpu: 0, scrap: 6,  prefab: "Drone_Dost_Uzak"),
        Summon("BP_Boss",  "Blueprint: Boss Drone",  cpu: 0, scrap: 12, prefab: "Drone_Dost_Boss"),
    };

    /// <summary>Saldırı kartlarının varsayılan kritik şansı (kritik = x1.5 hasar).</summary>
    public const float CritChance = 0.1f;

    // ───────────────────────── EL / DESTE / HAVUZ ─────────────────────────
    // Yeni sistemde sabit kart yok: her tur başında ortak havuzdan 2 kart çekilir (1'i kesin Saldırı).
    public static readonly string[] FixedCards = Array.Empty<string>();

    /// <summary>Ortak kart havuzu (12 kart): hem her tur çekilen hem de düşmandan düşen havuz. Yardım Çağrısı en nadir karttır.</summary>
    public static readonly (string card, int weight)[] RandomPool =
    {
        ("YakinSaldiri",    20),
        ("UzakSaldiri",     18),
        ("AnaKalkan",       26),
        ("P_Uzak2x",        16),
        ("P_Stun",          14),
        ("P_CPU",           18),
        ("P_Guclu",         12),
        ("Sarj",            20),
        ("P_Sivisma",       20),
        ("P_Guclendirme",   18),
        ("P_Patlatma",      10),
        ("P_YardimCagrisi",  3),
    };

    public static readonly string[] SharedDropPool =
    {
        "YakinSaldiri", "UzakSaldiri", "AnaKalkan", "P_Guclu", "P_Stun", "P_Uzak2x",
        "P_CPU", "Sarj", "P_Sivisma", "P_Guclendirme", "P_Patlatma", "P_YardimCagrisi"
    };

    public const int MaxHandSize = 9;

    // ───────────────────────── DRONE'LAR ─────────────────────────
    public const float EnemyMoveSpeed = 10f;
    public const int EnemyAlertAllyRange = 11;
    public static readonly DroneSpec[] Drones =
    {
        // Düşmanlar (tek kaynak kuralı: yalnızca Blueprint VEYA yalnızca Kart VEYA yalnızca Hurda; blueprint şansı azaltıldı)
        new DroneSpec("Drone_Dusman_Yakin") { hp = 70,  move = 4, damage = R(10, 20), range = 1, target = EnemyTargetMode.Nearest,
            scrap = R(3, 6), cardDrop = 0.35f, blueprintDrop = 0.15f, drops = SharedDropPool },
        new DroneSpec("Drone_Dusman_Uzak")  { hp = 50,  move = 4, damage = R(10, 15), range = 4, target = EnemyTargetMode.LowestHealth,
            scrap = R(3, 6), cardDrop = 0.38f, blueprintDrop = 0.16f, drops = SharedDropPool },
        new DroneSpec("Drone_Dusman_Boss")  { hp = 150, move = 3, damage = R(20, 30), range = 1, target = EnemyTargetMode.Nearest,
            scrap = R(8, 10), cardDrop = 0.40f, blueprintDrop = 0.32f, drops = SharedDropPool },

        // Dostlar (blueprint ile çağrılır, şarj = kaç tur yaşar; kitlerinde ortak kartları kullanırlar)
        new DroneSpec("Drone_Dost_Yakin") { hp = 90,  move = 4, charge = 3, kit = new[] { "YakinSaldiri", "A_Patlat", "AnaKalkan" } },
        new DroneSpec("Drone_Dost_Uzak")  { hp = 60,  move = 3, charge = 3, kit = new[] { "UzakSaldiri", "A_Patlat", "AnaKalkan" } },
        new DroneSpec("Drone_Dost_Boss")  { hp = 160, move = 3, charge = 4, kit = new[] { "P_Guclu", "A_Patlat", "P_Taunt" } },
    };

    // ───────────────────────── ÇEVRE ─────────────────────────
    public const int BarrelRadius = 2;
    public static readonly IntRange BarrelDamage = R(30, 40);

    public static readonly IntRange PileScrap = R(3, 6);
    public const float PileSearchDuration = 1.5f;
    public const float PileBlueprintChance = 0.25f;
    public const float PileCardChance = 0.25f;
    public const int ExitElevatorRequiredScrap = 250;

    // ═════════════════════════ Uygulama ═════════════════════════

    [MenuItem("Protocol Human/Denge/Değerleri Uygula")]
    public static void ApplyAll()
    {
        var cards = ApplyCards();
        ApplyDrones(cards);
        ApplyEnvironment(cards);
        ApplyScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("<color=#7CFF8A>[Denge]</color> Tüm değerler uygulandı.");
    }

    public static CardData LoadCard(string file) => AssetDatabase.LoadAssetAtPath<CardData>($"{CardsFolder}/{file}.asset");

    private static Dictionary<string, CardData> ApplyCards()
    {
        string[] obsolete =
        {
            "P_Tamir", "R_HizliTamir", "R_AgirDarbe", "R_SokAtisi", "R_DeliciAtis",
            "A_Yakin", "A_Uzak", "A_Kalkan", "A_Stun", "A_Uzak2x", "A_Guclu", "A_Taunt", "A_CPU",
            "P_Yakin", "P_Uzak", "P_Kalkan", "P_Patlat"
        };
        foreach (string old in obsolete) AssetDatabase.DeleteAsset($"{CardsFolder}/{old}.asset");

        var map = new Dictionary<string, CardData>();
        foreach (CardSpec s in Cards)
        {
            CardData c = LoadCard(s.file);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<CardData>();
                AssetDatabase.CreateAsset(c, $"{CardsFolder}/{s.file}.asset");
            }

            Undo.RecordObject(c, "Denge");
            c.cardName = s.name;
            c.cardType = s.type;
            c.cpuCost = s.cpu;
            c.scrapCost = s.scrap;
            c.strongCard = s.strong;

            // Kartın türü dışındaki alanları sıfırla: eski kartlarda kalan çöp değerler etki etmesin.
            c.damage = 0; c.range = 1; c.hitChance = 1f; c.critChance = 0f; c.stunChance = 0f; c.stunTurns = 1; c.aoeRadius = 0;
            c.shield = 0; c.tauntTurns = 0; c.bonusMovePercent = 0f;
            c.cpuRestore = 0; c.chargeAll = 0; c.allyExtraCardsNextTurn = 0; c.bonusCritChanceThisTurn = 0f; c.summonPrefabs = Array.Empty<GameObject>();
            c.selfDestruct = false; c.blastRadius = 2; c.blastDamage = 0;

            if (s.type == CardType.Attack)
            {
                c.damage = s.damage; c.range = s.range; c.hitChance = s.hit; c.stunChance = s.stun; c.critChance = CritChance; c.aoeRadius = s.aoe;
            }
            if (s.type == CardType.Defense) { c.shield = s.shield; c.tauntTurns = s.taunt; }
            if (s.type == CardType.Summon)
                c.summonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{DronePrefabs}/{s.prefab}.prefab");
            s.extra?.Invoke(c);

            EditorUtility.SetDirty(c);
            map[s.file] = c;
        }
        return map;
    }

    private static void ApplyDrones(Dictionary<string, CardData> cards)
    {
        foreach (DroneSpec s in Drones)
        {
            string path = $"{DronePrefabs}/{s.prefab}.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Unit u = root.GetComponent<Unit>();
                u.maxHealth = s.hp;
                u.currentHealth = s.hp;
                u.maxMovement = s.move;

                DroneUnit d = root.GetComponent<DroneUnit>();
                EnemyAI ai = root.GetComponent<EnemyAI>();
                if (ai != null)
                {
                    ai.moveSpeed = EnemyMoveSpeed;
                    ai.attackDamage = s.damage;
                    ai.attackRange = s.range;
                    ai.targetMode = s.target;
                    ai.alertAllyRange = EnemyAlertAllyRange;
                }
                if (d != null)
                {
                    if (d.isAlly)
                    {
                        d.charge = s.charge;
                        d.kit = new List<CardData>();
                        foreach (string k in s.kit) d.kit.Add(cards[k]);
                    }
                    else
                    {
                        d.scrap = s.scrap;
                        d.cardDropChance = s.cardDrop;
                        d.blueprintChance = s.blueprintDrop;
                        d.dropCards = new List<CardData>();
                        foreach (string k in s.drops) d.dropCards.Add(cards[k]);
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    private static void ApplyEnvironment(Dictionary<string, CardData> cards)
    {
        GameObject barrel = PrefabUtility.LoadPrefabContents(BarrelPrefab);
        try
        {
            var so = new SerializedObject(barrel.GetComponent<ExplosiveBarrel>());
            so.FindProperty("explosionRadius").intValue = BarrelRadius;
            SetRange(so.FindProperty("explosionDamage"), BarrelDamage);
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(barrel, BarrelPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(barrel); }

        GameObject pile = PrefabUtility.LoadPrefabContents(ScrapPrefab);
        try
        {
            ApplyPile(new SerializedObject(pile.GetComponent<ScrapPile>()));
            PrefabUtility.SaveAsPrefabAsset(pile, ScrapPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(pile); }
    }

    private static void ApplyPile(SerializedObject so)
    {
        so.FindProperty("searchDuration").floatValue = PileSearchDuration;
        SetRange(so.FindProperty("scrap"), PileScrap);
        so.FindProperty("blueprintChance").floatValue = PileBlueprintChance;
        SerializedProperty cardCh = so.FindProperty("cardChance");
        if (cardCh != null) cardCh.floatValue = PileCardChance;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Sahnelerdeki örneklerde, tabloda yönetilen alanlardaki override'ları geri alır (prefab değeri geçerli olsun).
    /// Prefab'a bağlı olmayan objelere değeri doğrudan yazar. Ana drone değerlerini de ayarlar.
    /// </summary>
    public static void ApplyScenes()
    {
        string[] unitProps = { "maxHealth", "currentHealth", "maxMovement" };
        string[] tutorialUnitProps = { "maxMovement" };
        string[] aiProps = { "moveSpeed", "attackDamage", "attackRange", "targetMode", "alertAllyRange" };
        string[] droneProps = { "charge", "scrap", "cardDropChance", "blueprintChance", "dropCards" };
        string[] barrelProps = { "explosionRadius", "explosionDamage" };
        string[] pileProps = { "searchDuration", "scrap", "blueprintChance", "cardChance" };

        var cards = new Dictionary<string, CardData>();
        foreach (CardSpec s in Cards) cards[s.file] = LoadCard(s.file);

        var open = new List<string>();
        for (int i = 0; i < EditorSceneManager.sceneCount; i++) open.Add(EditorSceneManager.GetSceneAt(i).path);

        foreach (string path in LevelScenes)
        {
            if (!System.IO.File.Exists(path))
            {
                Debug.LogWarning("[Denge] Sahne bulunamadı, atlandı: " + path);
                continue;
            }

            bool isTutorial = path.EndsWith("Tutorial.unity", StringComparison.OrdinalIgnoreCase);
            bool wasOpen = open.Contains(path);
            var scene = wasOpen ? EditorSceneManager.GetSceneByPath(path) : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Unit u in root.GetComponentsInChildren<Unit>(true))
                {
                    if (u.isMainDrone)
                    {
                        Undo.RecordObject(u, "Denge");
                        u.maxHealth = MainHP; u.currentHealth = MainHP; u.maxMovement = MainMove;
                        u.maxCPU = MainMaxCPU; u.cpuPerTurn = MainCpuPerTurn;
                        EditorUtility.SetDirty(u);
                        continue;
                    }
                    // Tutorial'daki ilk eğitim drone'u kasıtlı olarak yarı canlı; HP override'ını koru.
                    RevertOrNothing(u, isTutorial ? tutorialUnitProps : unitProps);
                    RevertOrNothing(u.GetComponent<EnemyAI>(), aiProps);
                    RevertOrNothing(u.GetComponent<DroneUnit>(), droneProps);
                }
                foreach (ExplosiveBarrel b in root.GetComponentsInChildren<ExplosiveBarrel>(true))
                {
                    if (!RevertOrNothing(b, barrelProps))
                    {
                        var so = new SerializedObject(b);
                        so.FindProperty("explosionRadius").intValue = BarrelRadius;
                        SetRange(so.FindProperty("explosionDamage"), BarrelDamage);
                        so.ApplyModifiedProperties();
                    }
                }
                foreach (ScrapPile p in root.GetComponentsInChildren<ScrapPile>(true))
                    if (!RevertOrNothing(p, pileProps)) ApplyPile(new SerializedObject(p));
                foreach (ExitElevator exit in root.GetComponentsInChildren<ExitElevator>(true))
                {
                    if (exit != null && exit.requiredScrap != ExitElevatorRequiredScrap)
                    {
                        Undo.RecordObject(exit, "Denge");
                        exit.requiredScrap = ExitElevatorRequiredScrap;
                        EditorUtility.SetDirty(exit);
                    }
                }
                foreach (CardManager cm in root.GetComponentsInChildren<CardManager>(true))
                    ApplyHand(new SerializedObject(cm), cards);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void ApplyHand(SerializedObject so, Dictionary<string, CardData> cards)
    {
        SerializedProperty fixedProp = so.FindProperty("fixedCards");
        fixedProp.arraySize = FixedCards.Length;
        for (int i = 0; i < FixedCards.Length; i++)
            fixedProp.GetArrayElementAtIndex(i).objectReferenceValue = cards[FixedCards[i]];

        SerializedProperty pool = so.FindProperty("randomPool");
        pool.arraySize = RandomPool.Length;
        for (int i = 0; i < RandomPool.Length; i++)
        {
            SerializedProperty e = pool.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("card").objectReferenceValue = cards[RandomPool[i].card];
            e.FindPropertyRelative("weight").intValue = RandomPool[i].weight;
        }

        so.FindProperty("maxHandSize").intValue = MaxHandSize;
        so.ApplyModifiedProperties();
    }

    /// <returns>Obje bir prefab örneğiyse true (override'lar geri alındı).</returns>
    private static bool RevertOrNothing(Component c, string[] props)
    {
        if (c == null || !PrefabUtility.IsPartOfPrefabInstance(c)) return false;
        var so = new SerializedObject(c);
        foreach (string p in props)
        {
            SerializedProperty sp = so.FindProperty(p);
            if (sp != null && sp.prefabOverride) PrefabUtility.RevertPropertyOverride(sp, InteractionMode.AutomatedAction);
        }
        return true;
    }

    private static void SetRange(SerializedProperty p, IntRange r)
    {
        p.FindPropertyRelative("min").intValue = r.min;
        p.FindPropertyRelative("max").intValue = r.max;
    }

    // ═════════════════════════ Tanım yardımcıları ═════════════════════════

    private static IntRange R(int min, int max) => new IntRange(min, max);

    private static CardSpec Atk(string file, string name, int cpu, int scrap, IntRange dmg, int range, float hit = 1f, float stun = 0f, bool strong = false, int aoe = 0)
        => new CardSpec { file = file, name = name, type = CardType.Attack, cpu = cpu, scrap = scrap, damage = dmg, range = range, hit = hit, stun = stun, strong = strong, aoe = aoe };

    private static CardSpec Def(string file, string name, int cpu, int scrap, IntRange shield, int taunt = 0, Action<CardData> extra = null)
        => new CardSpec { file = file, name = name, type = CardType.Defense, cpu = cpu, scrap = scrap, shield = shield, taunt = taunt, extra = extra };

    private static CardSpec Util(string file, string name, int cpu, int scrap, Action<CardData> set)
        => new CardSpec { file = file, name = name, type = CardType.Utility, cpu = cpu, scrap = scrap, extra = set };

    private static CardSpec Summon(string file, string name, int cpu, int scrap, string prefab)
        => new CardSpec { file = file, name = name, type = CardType.Summon, cpu = cpu, scrap = scrap, prefab = prefab };

    public class CardSpec
    {
        public string file, name, prefab;
        public CardType type;
        public int cpu, scrap, range = 1, taunt, aoe;
        public bool strong;
        public IntRange damage, shield;
        public float hit = 1f, stun;
        public Action<CardData> extra;
    }

    public class DroneSpec
    {
        public readonly string prefab;
        public int hp, move, range = 1, charge = 3;
        public IntRange damage, scrap;
        public EnemyTargetMode target;
        public float cardDrop, blueprintDrop;
        public string[] drops = Array.Empty<string>();
        public string[] kit = Array.Empty<string>();
        public DroneSpec(string prefab) { this.prefab = prefab; }
    }
}

/// <summary>
/// Derleme bittiğinde MainLevel ve Tutorial sahnelerindeki ana drone maxCPU=5 ve
/// prefab override'larını otomatik bir kez eşitler (menüden tıklama gerektirmez).
/// </summary>
[InitializeOnLoad]
internal static class DengeSceneAutoSync
{
    private const string DoneKey = "ProtocolHuman_DengeAutoSync_v8_BossAllyExplode";

    static DengeSceneAutoSync()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        EditorApplication.delayCall += TryRunOnce;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private static void TryRunOnce()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;

        DengeTablosu.ApplyAll();
        EditorPrefs.SetBool(DoneKey, true);
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        Debug.Log("<color=#7CFF8A>[Denge]</color> Yeni 12 kartlık havuz, tek kaynaklı ganimet ve sahneler otomatik eşitlendi.");
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode)
            EditorApplication.delayCall += TryRunOnce;
    }
}
