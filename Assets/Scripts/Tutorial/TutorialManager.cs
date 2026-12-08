using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// PH-01 test protokolü: oyunun mekaniklerini küçük test aşamaları ve savaşlarla öğreten tutorial.
// Sahne "Level > Tutorial Kur" menüsüyle kurulur; bu bileşenin referanslarını kurucu doldurur.
public class TutorialManager : MonoBehaviour
{
    [System.Serializable]
    public class Gate
    {
        public List<Vector3Int> cells = new List<Vector3Int>();
    }

    [Header("Tilemap'ler")]
    public Tilemap floorMap;
    public Tilemap wallMap;
    [Tooltip("Geçit açılınca kapının yerine konacak zemin tile'ı.")]
    public TileBase openFloorTile;

    [Header("Test Bölmeleri")]
    [Tooltip("Sırasıyla: A-B, B-C, C-D, D-E, E-F, F-Çıkış geçitleri.")]
    public List<Gate> gates = new List<Gate>();
    public Vector3Int moveTargetCell;
    public Vector3Int exitTargetCell;
    public List<ScrapPile> scrapPiles = new List<ScrapPile>();
    public List<Unit> fight1 = new List<Unit>();
    public List<Unit> fight2 = new List<Unit>();
    public List<Unit> fight3 = new List<Unit>();
    public List<Unit> fight4 = new List<Unit>();

    [Header("Yakıt (Fuse) ve Tamir Bloğu")]
    [Tooltip("Oda B'deki dolu yeşil yakıt yuvası (oyuncu buradan yakıtı alır).")]
    public FuelFuseSocket tutorialSourceSocket;
    [Tooltip("B-C kapısının yanındaki boş yeşil yakıt yuvası (oyuncu yakıtı buraya takıp kapıyı açar).")]
    public FuelFuseSocket tutorialDoorSocket;
    [Tooltip("Oda D'deki tek kullanımlık Tamir Bloğu (can yenileme testi).")]
    public RepairTile tutorialRepairTile;

    [Header("Kartlar")]
    public CardData defenseCard;
    public CardData summonCard;

    [Header("Bitiş")]
    [Tooltip("Test bitince açılacak görev sahnesi.")]
    public string nextScene = "MainLevel";

    [Header("Yazı")]
    [SerializeField, Min(0f)] private float charDelay = 0.012f;
    [Tooltip("Test Kontrol Ünitesi'nin konuşma sesinin perdesi (1 = normal, düşük = daha kalın).")]
    [SerializeField, Range(0.5f, 2f)] private float voicePitch = 1f;

    private const string Speaker = "TEST KONTROL ÜNİTESİ";
    private static readonly Color Cyan = new Color(0.35f, 0.95f, 1f);
    private static readonly Color Green = new Color(0.45f, 1f, 0.55f);

    private Canvas canvas;
    private SubtitleBox subtitle;
    private GameObject objectiveRoot;
    private TextMeshProUGUI objectiveTitle;
    private TextMeshProUGUI objectiveText;

    private readonly List<SpriteRenderer> markers = new List<SpriteRenderer>();
    private readonly Dictionary<int, AutoDoor> gateDoors = new Dictionary<int, AutoDoor>();

    private void Start()
    {
        BuildUI();
        EnsureTutorialPropsExist();
        for (int i = 0; i < gates.Count; i++) SetupGateDoor(i);
        StartCoroutine(Run());
    }

    private void EnsureTutorialPropsExist()
    {
        if (tutorialSourceSocket == null || tutorialDoorSocket == null)
        {
            foreach (FuelFuseSocket s in FindObjectsByType<FuelFuseSocket>(FindObjectsSortMode.None))
            {
                if (s == null || s.IsElevatorSocket) continue;
                if (s.startsInstalled && tutorialSourceSocket == null) tutorialSourceSocket = s;
                else if (!s.startsInstalled && tutorialDoorSocket == null) tutorialDoorSocket = s;
            }
        }
        if (tutorialRepairTile == null)
            tutorialRepairTile = FindFirstObjectByType<RepairTile>();

        // Sahnede henüz yerleştirilmemişlerse (örn. eski kaydedilmiş Tutorial sahnesi), çalışma anında otomatik oluştur.
        Transform propRoot = null;
        Transform GetPropRoot()
        {
            if (propRoot != null) return propRoot;
            GameObject existing = GameObject.Find("Tutorial_FuseVeTamir");
            propRoot = (existing != null ? existing : new GameObject("Tutorial_FuseVeTamir")).transform;
            return propRoot;
        }

        if ((tutorialSourceSocket == null || tutorialDoorSocket == null) &&
            gates != null && gates.Count > 1 && gates[1].cells != null && gates[1].cells.Count > 0)
        {
            Vector3Int gate1Top = TopmostCell(gates[1].cells);

            if (tutorialSourceSocket == null)
            {
                Vector3Int srcCell = gate1Top + new Vector3Int(-8, 3, 0);
                GameObject srcGo = new GameObject("FuseYuvasi_Yesil_Dolu");
                srcGo.transform.SetParent(GetPropRoot(), false);
                srcGo.transform.position = CellWorld(srcCell);
                FuelFuseSocket s = srcGo.AddComponent<FuelFuseSocket>();
                s.fuelType = FuelType.G;
                s.startsInstalled = true;
                s.socketRole = FuseSocketRole.Door;
                tutorialSourceSocket = s;
            }

            if (tutorialDoorSocket == null)
            {
                Vector3Int dstCell = gate1Top + new Vector3Int(-1, 1, 0);
                GameObject dstGo = new GameObject("FuseYuvasi_Yesil_Bos");
                dstGo.transform.SetParent(GetPropRoot(), false);
                dstGo.transform.position = CellWorld(dstCell);
                FuelFuseSocket s = dstGo.AddComponent<FuelFuseSocket>();
                s.fuelType = FuelType.G;
                s.startsInstalled = false;
                s.socketRole = FuseSocketRole.Door;
                tutorialDoorSocket = s;
            }
        }

        if (tutorialRepairTile == null &&
            gates != null && gates.Count > 3 && gates[3].cells != null && gates[3].cells.Count > 0)
        {
            Vector3Int gate3Top = TopmostCell(gates[3].cells);
            Vector3Int repairCell = gate3Top + new Vector3Int(-6, 6, 0);
            GameObject repairGo = new GameObject("TamirTile");
            repairGo.transform.SetParent(GetPropRoot(), false);
            repairGo.transform.position = CellWorld(repairCell);
            RepairTile r = repairGo.AddComponent<RepairTile>();
            r.usePercent = true;
            r.healPercent = 0.25f;
            r.usableInCombat = true;
            tutorialRepairTile = r;
        }
    }

    private static Vector3Int TopmostCell(List<Vector3Int> cells)
    {
        Vector3Int best = cells[0];
        for (int i = 1; i < cells.Count; i++)
        {
            if (cells[i].y > best.y || (cells[i].y == best.y && cells[i].x < best.x))
                best = cells[i];
        }
        return best;
    }

    // ------------------------------------------------------------------ akış

    private IEnumerator Run()
    {
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        yield return null;
        yield return null;

        yield return Dialog(
            "<color=#7FE9FF>[ SİSTEM BAŞLATILIYOR... ]</color>\n\nÇekirdek bellek: <color=#7CFF8A>ÇEVRİMİÇİ</color>\nHareket modülü: <color=#7CFF8A>ÇEVRİMİÇİ</color>\nSavaş protokolü: <color=#FF8A5C>DOĞRULANMADI</color>",
            "Merhaba PH-01. Ben bu tesisin Test Kontrol Ünitesi'yim.\n\nİnsanlıktan geriye kalan son veri arşivleri dışarıda, harabelerin arasında dağılmış durumda. Her biri insanlığın hafızasından bir parça.",
            "Senin görevin o verileri bulup kurtarmak. Ama dışarısı tehlikeli; bozulmuş drone'lar her yerde.\n\nGöreve çıkmadan önce bu tesisteki test aşamalarını geçmelisin. Başarısız bir drone'u dışarı gönderemeyiz.");

        // ---- TEST 1: HAREKET
        yield return Dialog("<b>TEST 1 · HAREKET</b>\n\nHareket modülünü sınayalım. Gitmek istediğin kareye <b>sol tıkla</b>; drone yolu kendisi bulur. Sol tıkı <b>basılı tutarsan</b> drone imleci takip ederek ilerlemeye devam eder.\n\nYeşil işaretli kareye git.");
        SetObjective("TEST 1/7 · HAREKET", "Yeşil işaretli kareye git");
        SpriteRenderer moveMarker = AddMarker(moveTargetCell, Green);
        yield return new WaitUntil(() => PlayerCell() == ToGrid(moveTargetCell));
        RemoveMarker(moveMarker);
        yield return Dialog("Hareket modülü: <color=#7CFF8A>DOĞRULANDI</color>.");

        // ---- KAMERA KONTROLÜ
        yield return CameraTutorial();
        yield return Dialog("Kamera kontrolü: <color=#7CFF8A>DOĞRULANDI</color>.\n\nBir sonraki bölmenin kapısını açıyorum.");
        OpenGate(0);

        // ---- TEST 2: HURDA
        yield return Dialog("<b>TEST 2 · HURDA TOPLAMA</b>\n\nDışarıda yedek parçaya ihtiyacın olacak. Yanıp sönen <b>hurda yığınına tıkla</b>; drone yığına gidip içini arar.\n\nYığınlardan hurda, bazen de kart ya da blueprint çıkar.");
        SetObjective("TEST 2/7 · HURDA TOPLAMA", "Hurda yığınına tıkla ve ara");
        int startScrap = ScrapInventory.Count;
        if (scrapPiles.Count == 0) ScrapInventory.Add(3);
        yield return new WaitUntil(() => ScrapInventory.Count > startScrap || AnyPileGone());
        yield return new WaitForSeconds(1.4f);
        yield return Dialog("Hurda toplama: <color=#7CFF8A>DOĞRULANDI</color>.\n\nBulduğun hurda envanterine eklendi. Blueprint'lerle yanına destek drone çağırırken yalnızca hurda harcarsın; topladıkça ekibini güçlendirebilirsin.");

        // ---- TEST 3: YAKIT (FUSE) & RENKLİ KAPI
        if (tutorialSourceSocket != null && tutorialDoorSocket != null)
        {
            // B-C kapısındaki manuel kilidi kaldır; artık kapıyı yalnızca bitişiğindeki yeşil yakıt yuvası kontrol ediyor.
            ReleaseManualLockOnly(1);

            if (!tutorialDoorSocket.IsInstalled)
            {
                yield return Dialog(
                    "<b>TEST 3 · YAKIT (FUSE) & RENKLİ KAPI</b>\n\nSıradaki <b>yeşil kapı</b> enerjisiz olduğu için açılmıyor. Bazı kapıların yanında renkli <b>yakıt (fuse) yuvaları</b> bulunur.",
                    "Yanında yakıt yuvası olan kapılar yalnızca o yuvaya uygun renkte yakıt takılıyken çalışır. Yanında yuva olmayan kapılar ise her zaman otomatik açılır.",
                    "Önce üst duvardaki <b>dolu yeşil yuvaya tıklayıp</b> yakıtı envanterine al, sonra kapının yanındaki <b>boş yeşil yuvaya tıklayarak</b> yerleştir.");

                if (!FuelInventory.Has(tutorialSourceSocket.fuelType) && tutorialSourceSocket.IsInstalled)
                {
                    SetObjective("TEST 3/7 · YAKIT & KAPI", "Üst duvardaki dolu yeşil yuvaya tıklayıp yakıtı al");
                    SpriteRenderer srcMarker = AddMarkerAtWorld(tutorialSourceSocket.transform.position, Green);
                    yield return new WaitUntil(() => FuelInventory.Has(tutorialSourceSocket.fuelType) || tutorialDoorSocket.IsInstalled);
                    RemoveMarker(srcMarker);
                }

                if (!tutorialDoorSocket.IsInstalled)
                {
                    SetObjective("TEST 3/7 · YAKIT & KAPI", "Yakıtı yeşil kapının yanındaki boş yuvaya tak");
                    SpriteRenderer dstMarker = AddMarkerAtWorld(tutorialDoorSocket.transform.position, Green);
                    yield return new WaitUntil(() => tutorialDoorSocket.IsInstalled);
                    RemoveMarker(dstMarker);
                }

                yield return new WaitForSeconds(0.5f);
                yield return Dialog("Yakıt aktarımı: <color=#7CFF8A>DOĞRULANDI</color>.\n\nKapı artık enerjili ve yaklaşınca otomatik açılır. Unutma: yakıtı istediğin zaman yuvaya tekrar tıklayıp <b>geri alabilirsin</b>; ama yakıt çıkarıldığında o kapının gücü tekrar kesilir.");
            }
            else
            {
                yield return Dialog("<b>TEST 3 · YAKIT (FUSE) & RENKLİ KAPI</b>\n\nYakıtı kapı yuvasına şimdiden takmışsın! Yakıt aktarımı: <color=#7CFF8A>DOĞRULANDI</color>.\n\nYeşil kapı artık enerjili ve yaklaşınca otomatik açılır. Unutma: yakıtı istediğin zaman yuvaya tekrar tıklayıp <b>geri alabilirsin</b>.");
            }
        }
        else
        {
            OpenGate(1);
        }

        // ---- TEST 4: İLK SAVAŞ
        yield return Dialog("<b>TEST 4 · SAVAŞ PROTOKOLÜ</b>\n\nSıradaki bölmede bir eğitim drone'u var. Seni gördüğü an <b>savaş modu</b> başlar.\n\nİçeri gir ve onu etkisiz hale getir.");
        SetObjective("TEST 4/7 · SAVAŞ", "Eğitim drone'unu bul ve yok et");
        yield return new WaitUntil(InCombat);
        yield return Dialog(
            "<b>SAVAŞ MODU AKTİF.</b>\n\nArtık sırayla hareket ediyoruz. Kendi turunda <b>mavi kareler</b> bu tur gidebileceğin yeri gösterir.",
            "Her tur eline havuzdan <b>2 kart</b> gelir (biri mutlaka saldırı kartıdır; önceki tur hiç kart oynamazsan yeni kart gelmez). Her kart <b>CPU</b> harcar (en fazla <b>5 CPU</b> birikir).\n\nKartı seç, sonra menzilde işaretlenen düşmana tıkla.",
            "Hamlelerin bitince <b>TURU BİTİR</b> butonuna bas. Sıra düşmana geçer, o da sana saldırır.\n\nSağ tıkla kart seçimini iptal edebilirsin.");
        SetObjective("TEST 4/7 · SAVAŞ", "Kart oyna, eğitim drone'unu yok et, işin bitince TURU BİTİR");
        yield return WaitFightOver(fight1);
        yield return Dialog("Hedef etkisiz. Savaş protokolü: <color=#7CFF8A>DOĞRULANDI</color>.\n\nYok ettiğin drone'lar yere <b>hurda, kart ya da blueprint</b> bırakabilir. Parlayan ganimetin üstüne yürüyerek topla.");
        OpenGate(2);

        // ---- TEST 5: SAVUNMA + TAMİR BLOĞU (HEAL)
        EnsureCard(defenseCard);
        yield return Dialog("<b>TEST 5 · SAVUNMA & TAMİR BLOĞU</b>\n\nBu bölmedeki hedef <b>uzaktan</b> ateş ediyor.\n\nKutular yürünemez; düşmanın yolunu keser ve seni görmesini engeller. Onları kendi lehine kullan.");
        SetObjective("TEST 5/7 · SAVUNMA", "Uzak menzilli hedefi yok et");
        yield return new WaitUntil(InCombat);
        yield return Dialog("<b>Kalkan</b> kartı sana kalkan verir. Kalkan, gelen hasarı canından önce emer.\n\nKalkan senin bir sonraki turunun başında sıfırlanır; bu yüzden düşmanın sırası gelmeden önce kullan.");
        SetObjective("TEST 5/7 · SAVUNMA", "Kalkan kartını kullan ve hedefi yok et");
        yield return WaitFightOver(fight2);
        yield return Dialog("Savunma protokolü: <color=#7CFF8A>DOĞRULANDI</color>.");

        // Aynı bölme (Oda D) içinde Tamir Bloğu (Heal) eğitimi
        if (tutorialRepairTile != null)
        {
            if (!tutorialRepairTile.IsUsed)
            {
                Unit main = MainUnit();
                if (main != null && !main.IsDead && main.currentHealth >= main.maxHealth)
                {
                    yield return Dialog("Şimdi gövde onarım sistemini test edelim. Tamir bloğunu deneyebilmen için küçük bir test hasarı uyguluyorum...");
                    main.TakeDamage(Mathf.Min(25, Mathf.Max(1, main.currentHealth - 10)), false, 0.25f);
                    yield return new WaitForSeconds(0.45f);
                }

                yield return Dialog(
                    "<b>ONARIM PROTOKOLÜ · TAMİR BLOĞU</b>\n\nÇatışmada hasar aldığında haritadaki parlak yeşil <b>Tamir Bloklarını</b> kullanabilirsin.",
                    "Üst duvardaki parlak yeşil <b>Tamir Bloğuna tıkla</b>; drone yanına gidip canının bir kısmını yeniler.\n\nDikkat: Tamir blokları <b>tek kullanımlıktır</b>; kullanıldığı anda ışığı söner ve bir daha çalışmaz.");
                SetObjective("TEST 5/7 · TAMİR BLOĞU", "Üst duvardaki parlak yeşil Tamir Bloğuna tıkla ve canını yenile");
                SpriteRenderer repairMarker = AddMarkerAtWorld(tutorialRepairTile.transform.position, Green);
                yield return new WaitUntil(() => tutorialRepairTile == null || tutorialRepairTile.IsUsed);
                RemoveMarker(repairMarker);
                yield return new WaitForSeconds(0.5f);
                yield return Dialog("Onarım sistemi: <color=#7CFF8A>DOĞRULANDI</color>.\n\nTamir bloğu söndü ve devre dışı kaldı. Görevde zorlu çatışmalardan sonra bunları akıllıca değerlendir.");
            }
            else
            {
                yield return Dialog("<b>ONARIM PROTOKOLÜ · TAMİR BLOĞU</b>\n\nTamir bloğunu şimdiden kullandın! Onarım sistemi: <color=#7CFF8A>DOĞRULANDI</color>.\n\nUnutma: tamir blokları <b>tek kullanımlıktır</b>; kullanılınca ışığı söner ve bir daha çalışmaz.");
            }
        }

        OpenGate(3);

        // ---- TEST 6: VARİL
        yield return Dialog("<b>TEST 6 · ÇEVRE KULLANIMI</b>\n\nKırmızı variller patlayıcı. Bir saldırı kartı seçince menzildeki varilleri de hedef alabilirsin.\n\nPatlama etrafındaki <b>herkese</b> hasar verir. Sıradaki iki hedef bir varilin yanında bekliyor.");
        SetObjective("TEST 6/7 · PATLAYICI VARİL", "Varili vurarak hedefleri yok et");
        yield return WaitFightOver(fight3);
        yield return Dialog("Çevre kullanımı: <color=#7CFF8A>DOĞRULANDI</color>.\n\nDikkat: patlama seni de yakabilir. Varile vurmadan önce mesafeni koru.");
        OpenGate(4);

        // ---- TEST 7: DESTEK DRONE
        bool gaveSummon = false;
        if (summonCard != null)
        {
            if (ScrapInventory.Count < summonCard.scrapCost) ScrapInventory.Add(summonCard.scrapCost - ScrapInventory.Count);
            gaveSummon = BlueprintInventory.GetCount(summonCard) > 0 || BlueprintInventory.Add(summonCard);
        }

        if (gaveSummon)
        {
            yield return Dialog(
                "<b>TEST 7 · SON TEST</b>\n\nSon bölmede birden fazla hedef var. Yalnız kalmayacaksın.\n\nEnvanterine <b>" + BlueprintInventory.ShortName(summonCard) + "</b> blueprint'i yükledim ve hurdanı tamamladım.",
                "Artık Blueprint'ler ekranın <b>sol ortasındaki</b> panelde görünür. Üstüne gelerek dost drone istatistiklerini görebilir, savaşta kendi sırasında tıklayarak <b>0 CPU</b> ve hurda karşılığında yanına çağırabilirsin.\n\nDost drone kendi sırasında kart oynar. <b>Şarjı</b> her tur azalır, bitince kapanır. <b>Şarj</b> kartı dost drone'ların şarjını yeniler ve bir sonraki tur <b>iki kez kart</b> oynamalarını sağlar.");
        }
        else
        {
            yield return Dialog("<b>TEST 7 · SON TEST</b>\n\nSon bölmede birden fazla hedef var. Öğrendiğin her şeyi kullan: kalkan, menzil, kutular ve variller.");
        }
        SetObjective("TEST 7/7 · SON TEST", gaveSummon ? "Dost drone çağır ve tüm hedefleri yok et" : "Tüm hedefleri yok et");
        yield return WaitFightOver(fight4);
        yield return Dialog("Tüm savaş protokolleri: <color=#7CFF8A>DOĞRULANDI</color>.\n\nÇıkış kapısını açıyorum. Terminale ilerle, PH-01.");
        OpenGate(5);

        // ---- ÇIKIŞ
        SetObjective("TEST TAMAMLANIYOR", "Çıkış terminaline ilerle");
        SpriteRenderer exitMarker = AddMarker(exitTargetCell, Cyan);
        yield return new WaitUntil(() => PlayerCell() == ToGrid(exitTargetCell) && !InCombat());
        RemoveMarker(exitMarker);
        objectiveRoot.SetActive(false);
        ShowFinalScreen();
    }

    // ------------------------------------------------------------------ kamera eğitimi

    /// <summary>
    /// Kamerayı kaydırma, yakınlaştırma ve BOŞLUK ile drone'a geri dönme adımları.
    /// Kamera yalnızca keşfedilmiş alanda gezebildiği için gereken mesafe küçük tutuldu.
    /// </summary>
    private IEnumerator CameraTutorial()
    {
        yield return Dialog(
            "<b>KAMERA KONTROLÜ</b>\n\nEtrafı görmek için kamerayı kaydırabilirsin:\n" +
            "• <b>W A S D</b> / ok tuşları ya da fareyi ekranın kenarına götür\n" +
            "• <b>Orta tuşa</b> basılı tutup sürükle\n" +
            "• <b>Fare tekerleği</b> ile yakınlaş / uzaklaş\n\n" +
            "Kamera sadece keşfettiğin alanlarda gezebilir; sis açıldıkça daha uzağa bakabilirsin.");

        Camera cam = Camera.main;
        if (cam == null) yield break;

        SetObjective("KAMERA KONTROLÜ", "Kamerayı kaydır (WASD, ekran kenarı ya da orta tuşla sürükle)");
        Vector3 camStart = cam.transform.position;
        yield return new WaitUntil(() => cam == null || Vector2.Distance(cam.transform.position, camStart) > 1.2f);
        if (cam == null) yield break;
        Sfx.Play("ui_click", 0.6f);

        SetObjective("KAMERA KONTROLÜ", "Fare tekerleğiyle yakınlaş ya da uzaklaş");
        float zoomStart = cam.orthographicSize;
        yield return new WaitUntil(() => cam == null || Mathf.Abs(cam.orthographicSize - zoomStart) > 0.3f);
        if (cam == null) yield break;
        Sfx.Play("ui_click", 0.6f);

        // Drone'dan uzaktaysa BOŞLUK ile geri dönmesini iste
        Unit main = MainUnit();
        if (main != null && Vector2.Distance(cam.transform.position, main.transform.position) > 1f)
        {
            SetObjective("KAMERA KONTROLÜ", "BOŞLUK tuşuna basıp kamerayı drone'a geri getir");
            yield return new WaitUntil(() => cam == null || main == null ||
                Vector2.Distance(cam.transform.position, main.transform.position) < 0.6f);
        }
        yield return new WaitForSeconds(0.3f);
    }

    // ------------------------------------------------------------------ yardımcılar

    private bool InCombat()
    {
        return TurnManager.Instance != null && TurnManager.Instance.IsInCombat();
    }

    private IEnumerator WaitFightOver(List<Unit> units)
    {
        yield return new WaitUntil(() => AllDead(units) && !InCombat());
        yield return new WaitForSeconds(1.2f);
    }

    private static bool AllDead(List<Unit> units)
    {
        foreach (Unit u in units)
            if (u != null && !u.IsDead) return false;
        return true;
    }

    private bool AnyPileGone()
    {
        foreach (ScrapPile p in scrapPiles)
            if (p == null) return true;
        return false;
    }

    private void EnsureCard(CardData card)
    {
        if (card == null || CardManager.Instance == null) return;
        if (!CardManager.Instance.Hand.Contains(card)) CardManager.Instance.AddCard(card);
    }

    private Unit MainUnit()
    {
        if (TurnManager.Instance == null) return null;
        foreach (Unit u in TurnManager.Instance.playerUnits)
            if (u != null && u.isMainDrone) return u;
        foreach (Unit u in TurnManager.Instance.playerUnits)
            if (u != null) return u;
        return null;
    }

    private Vector2Int PlayerCell()
    {
        Unit u = MainUnit();
        if (u == null || GridManager.Instance == null) return new Vector2Int(int.MinValue, int.MinValue);
        return GridManager.Instance.GetGridPosition(u.transform.position);
    }

    private Vector3 CellWorld(Vector3Int cell)
    {
        Vector3 p = wallMap != null ? wallMap.GetCellCenterWorld(cell) : (Vector3)cell;
        p.z = 0f;
        return p;
    }

    private Vector2Int ToGrid(Vector3Int cell)
    {
        return GridManager.Instance.GetGridPosition(CellWorld(cell));
    }

    private SpriteRenderer AddMarker(Vector3Int cell, Color color)
    {
        return AddMarkerAtWorld(CellWorld(cell), color);
    }

    private SpriteRenderer AddMarkerAtWorld(Vector3 worldPos, Color color)
    {
        float size = GridManager.Instance != null ? GridManager.Instance.CellSize : 1f;
        SpriteRenderer sr = RuntimeArt.MakeSquare(transform, "TestMarker", color, size * 0.95f, 8, worldPos);
        sr.sprite = RuntimeArt.Ring;
        markers.Add(sr);
        return sr;
    }

    private void RemoveMarker(SpriteRenderer sr)
    {
        markers.Remove(sr);
        if (sr != null) Destroy(sr.gameObject);
    }

    private void SetupGateDoor(int index)
    {
        List<Vector3Int> cells = gates[index].cells;
        if (cells == null || cells.Count == 0) return;

        Vector3 sum = Vector3.zero;
        int minX = int.MaxValue, maxX = int.MinValue;
        int minY = int.MaxValue, maxY = int.MinValue;

        foreach (Vector3Int c in cells)
        {
            if (wallMap != null) wallMap.SetTile(c, null);
            if (floorMap != null && openFloorTile != null)
            {
                floorMap.SetTile(c, openFloorTile);
                floorMap.SetTransformMatrix(c, Matrix4x4.identity);
            }
            if (GridManager.Instance != null)
            {
                Node node = GridManager.Instance.GetNode(ToGrid(c));
                if (node != null) node.isWall = false;
            }
            sum += CellWorld(c);
            if (c.x < minX) minX = c.x;
            if (c.x > maxX) maxX = c.x;
            if (c.y < minY) minY = c.y;
            if (c.y > maxY) maxY = c.y;
        }

        Vector3 center = sum / cells.Count;
        bool isVertical = (maxY - minY) >= (maxX - minX);
        int width = Mathf.Clamp(cells.Count, 1, 6);
        DoorColorTheme theme = (index == 1 && tutorialDoorSocket != null) ? DoorColorTheme.Green : DoorColorTheme.Standard;

        // Sahnede (Editor aracından) bu geçide yerleştirilmiş bir AutoDoor varsa onu kullan, yoksa oluştur.
        AutoDoor door = FindDoorNear(center, 0.8f);
        if (door == null)
        {
            GameObject root = GameObject.Find("Doors") ?? new GameObject("Doors");
            GameObject go = new GameObject($"TutorialDoor_{index + 1:00}");
            go.transform.SetParent(root.transform, false);
            door = go.AddComponent<AutoDoor>();
            door.Configure(center, width, isVertical, locked: true, theme: theme);
        }
        else
        {
            if (theme != DoorColorTheme.Standard) door.SetColorTheme(theme);
            door.SetLocked(true);
        }

        gateDoors[index] = door;
    }

    private void ReleaseManualLockOnly(int index)
    {
        if (!gateDoors.TryGetValue(index, out AutoDoor door) || door == null) return;
        door.SetLocked(false);
        door.RefreshFuseLinks(false);
        if (FogOfWar.Instance != null) FogOfWar.Instance.RebuildBlockers();
    }

    private static AutoDoor FindDoorNear(Vector3 center, float maxDist)
    {
        AutoDoor[] existing = FindObjectsByType<AutoDoor>(FindObjectsSortMode.None);
        for (int i = 0; i < existing.Length; i++)
        {
            AutoDoor d = existing[i];
            if (d != null && Vector2.Distance(d.transform.position, center) <= maxDist) return d;
        }
        return null;
    }

    private void OpenGate(int index)
    {
        if (index < 0 || index >= gates.Count) return;

        Vector3 center = Vector3.zero;
        int n = 0;
        foreach (Vector3Int c in gates[index].cells)
        {
            if (wallMap != null) wallMap.SetTile(c, null);
            if (floorMap != null && openFloorTile != null)
            {
                floorMap.SetTile(c, openFloorTile);
                floorMap.SetTransformMatrix(c, Matrix4x4.identity);
            }
            if (GridManager.Instance != null)
            {
                Node node = GridManager.Instance.GetNode(ToGrid(c));
                if (node != null) { node.isWalkable = true; node.isWall = false; }
            }
            center += CellWorld(c);
            n++;
        }

        if (gateDoors.TryGetValue(index, out AutoDoor door) && door != null)
        {
            door.SetLocked(false);
            center = door.transform.position;
            n = 1;
        }

        if (FogOfWar.Instance != null) FogOfWar.Instance.RebuildBlockers();
        if (n > 0) FloatingText.Spawn(center / n, "KAPI KİLİDİ AÇILDI", Cyan, 1);
        Sfx.Play("gate_open", 0.8f, 0.02f, 0.3f);
    }

    private void Update()
    {
        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f);
        foreach (SpriteRenderer sr in markers)
        {
            if (sr == null) continue;
            Color c = sr.color;
            c.a = pulse;
            sr.color = c;
        }
    }

    // ------------------------------------------------------------------ diyalog

    // Konuşma ekranın altında alt yazı olarak akar; drone bu sırada hareket edebilir.
    // Ekrana tıklamak (ya da Boşluk/Enter) yazıyı tamamlar / sonraki sayfaya geçer.
    private IEnumerator Dialog(params string[] pages)
    {
        if (CardManager.Instance != null) CardManager.Instance.CancelTargeting();
        yield return subtitle.Play(Speaker, Cyan, pages, true, 0f, charDelay, voicePitch, page =>
        {
            if (page.Contains("DOĞRULANDI")) Sfx.Play("test_passed", 0.7f, 0f, 0.3f);
        });
        yield return null;
    }

    private void SetObjective(string title, string text)
    {
        objectiveRoot.SetActive(true);
        objectiveTitle.text = title;
        objectiveText.text = "> " + text;
    }

    private void ShowFinalScreen()
    {
        Sfx.Play("mission_ready", 0.8f, 0f, 1f);

        ScreenArt.AddDim(canvas.transform, 0.86f);

        const float W = 960f, H = 604f;
        Image frame = HudUI.Panel(canvas.transform, "Frame", new Color32(46, 152, 88, 255), ScreenArt.BgDeep);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        ScreenArt.AddScanlines(frame.transform, 0.04f);
        ScreenArt.AddTopBar(frame.transform, W, "TESİS TEST PROTOKOLÜ // ONAYLANDI", "YETKİ: SINIF-A", (Color)HudArt.Green);

        // Üst bant: birim rozeti + başlık
        Image badge = ScreenArt.AddInsetCard(frame.transform, "Badge", new Color32(46, 152, 88, 255), ScreenArt.Surface, 32f, -60f, 88f, 88f);
        ScreenArt.AddArt(badge.transform, "DroneIcon", ScreenArt.MainDroneSprite, 10f, -10f, 68f, 68f);

        TMP_Text title = HudUI.Text(frame.transform, "Title", "Test Protokolü Tamamlandı", 42, (Color)HudArt.Green,
                                    TextAlignmentOptions.MidlineLeft, 26f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(title.rectTransform, 140f, -60f, 780f, 48f);

        TMP_Text subtitle = HudUI.Text(frame.transform, "Subtitle",
            Leaderboard.FormatPlayerText("PH-01 tüm saha testlerini başarıyla geçti ve aktif görev için onaylandı."),
            20, (Color)ScreenArt.TextSecondary, TextAlignmentOptions.TopLeft, 14f);
        ScreenArt.TopPlace(subtitle.rectTransform, 140f, -112f, 780f, 40f);

        // Orta alan: 2 sütunlu doğrulama listesi
        Image listCard = ScreenArt.AddInsetCard(frame.transform, "ChecklistCard", ScreenArt.BorderQuiet, ScreenArt.Surface, 32f, -168f, 896f, 232f);
        TMP_Text listHeader = HudUI.Text(listCard.transform, "ListHead", "DOĞRULANAN SİSTEM MODÜLLERİ", 14,
                                         (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 11f);
        listHeader.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(listHeader.rectTransform, 20f, -12f, 420f, 24f);
        ScreenArt.AddDivider(listCard.transform, 20f, -40f, 856f, (Color)ScreenArt.BorderQuiet, 2f);

        string[] checks =
        {
            "Hareket ve Keşif",
            "Hurda Toplama",
            "Yakıt ve Kapı Sistemi",
            "Taktik Savaş",
            "Savunma ve Onarım",
            "Patlayıcı Varil",
            "Destek Drone Çağrısı",
        };
        for (int i = 0; i < checks.Length; i++)
        {
            int col = i < 4 ? 0 : 1;
            int row = i < 4 ? i : i - 4;
            float cx = 24f + col * 438f;
            float cy = -54f - row * 40f;

            ScreenArt.AddArt(listCard.transform, "CheckIcon_" + i, HudArt.CheckIcon, cx, cy + 0f - 6f, 20f, 20f);
            TMP_Text item = HudUI.Text(listCard.transform, "Check_" + i, checks[i], 20, (Color)ScreenArt.TextPrimary,
                                       TextAlignmentOptions.MidlineLeft, 14f);
            item.textWrappingMode = TextWrappingModes.NoWrap;
            ScreenArt.TopPlace(item.rectTransform, cx + 32f, cy, 380f, 32f);
        }

        // Sağ sütun 4. satır: Genel durum rozeti
        Image readyPill = ScreenArt.AddInsetCard(listCard.transform, "ReadyBadge", new Color32(46, 152, 88, 255),
                                                 new Color32(14, 48, 30, 255), 462f, -174f, 410f, 36f);
        TMP_Text readyText = HudUI.Text(readyPill.transform, "ReadyText", "DURUM · GÖREVE HAZIR", 18,
                                        (Color)HudArt.Green, TextAlignmentOptions.Center, 13f);
        readyText.fontStyle = FontStyles.Bold;
        readyText.textWrappingMode = TextWrappingModes.NoWrap;

        // Görev emri bandı
        Image brief = ScreenArt.AddInsetCard(frame.transform, "BriefingBand", HudArt.CyanMid, ScreenArt.SurfaceHi, 32f, -416f, 896f, 76f);
        ScreenArt.AddSolid(brief.transform, "LeftBar", (Color)HudArt.Cyan, 10f, -12f, 4f, 52f);
        TMP_Text directive = HudUI.Text(brief.transform, "Directive",
            Leaderboard.FormatPlayerText("Görev Emri: Alt tesis koridorlarından 3 yakıt hücresini topla, çıkış asansörünü onar ve insanlığın son veri arşivini yüzeye çıkar. İyi şanslar, PH-01."),
            18, (Color)ScreenArt.TextPrimary, TextAlignmentOptions.MidlineLeft, 13f);
        ScreenArt.TopPlace(directive.rectTransform, 28f, -10f, 846f, 56f);

        Button b = HudUI.MakeButton(frame.transform, "StartMission", "GÖREVE BAŞLA", 26,
            HudArt.Green, new Color32(14, 62, 36, 255), (Color)HudArt.White, StartMission, out _);
        HudUI.Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(360f, 64f));

        UiReveal.Attach(frame.rectTransform);
    }

    private void StartMission()
    {
        Sfx.Play("ui_click", 0.6f);
        ScrapInventory.Reset();
        FuelInventory.Reset();
        BlueprintInventory.Reset();
        Time.timeScale = 1f;
        if (!string.IsNullOrEmpty(nextScene) && Application.CanStreamedLevelBeLoaded(nextScene))
            SceneManager.LoadScene(nextScene);
        else if (Application.CanStreamedLevelBeLoaded("MainLevel"))
        {
            Debug.LogWarning("Tutorial: '" + nextScene + "' sahnesi Build Settings'te yok, MainLevel açılıyor.");
            SceneManager.LoadScene("MainLevel");
        }
        else
        {
            int next = SceneManager.GetActiveScene().buildIndex + 1;
            if (next < SceneManager.sceneCountInBuildSettings) SceneManager.LoadScene(next);
            else Debug.LogWarning("Tutorial: '" + nextScene + "' sahnesi Build Settings'te yok.");
        }
    }

    // ------------------------------------------------------------------ arayüz

    private void BuildUI()
    {
        HudUI.EnsureEventSystem();
        canvas = HudUI.MakeCanvas("TutorialCanvas", 450);
        Transform ct = canvas.transform;

        // Görev kutusu (sağ üst, HUD temasında): başlık + hedef, ikisi de kutunun içinde hizalı
        Image obj = HudUI.Panel(ct, "Objective", HudArt.CyanMid);
        HudUI.Place(obj.rectTransform, new Vector2(1f, 1f), new Vector2(-24f, -20f), new Vector2(480f, 96f));
        HudUI.Accent(obj.transform, (Color)HudArt.Cyan, 70f);
        objectiveRoot = obj.gameObject;

        objectiveTitle = (TextMeshProUGUI)HudUI.Text(obj.transform, "Title", "", 18, (Color)HudArt.Cyan,
                                                     TextAlignmentOptions.MidlineLeft, 12f);
        objectiveTitle.fontStyle = FontStyles.Bold;
        objectiveTitle.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Stretch(objectiveTitle.rectTransform, 22f, 18f, 12f, 58f);

        objectiveText = (TextMeshProUGUI)HudUI.Text(obj.transform, "Text", "", 22, (Color)HudArt.White,
                                                    TextAlignmentOptions.MidlineLeft, 14f);
        HudUI.Stretch(objectiveText.rectTransform, 22f, 18f, 40f, 12f);
        objectiveRoot.SetActive(false);

        // Görev kutusunun altında her zaman erişilebilir "Eğitimi Geç" butonu
        Button skip = HudUI.MakeButton(ct, "SkipTutorial", "EĞİTİMİ GEÇ >>", 20,
            new Color32(150, 92, 18, 255), new Color32(40, 26, 8, 235), (Color)HudArt.Amber, StartMission, out _);
        HudUI.Place((RectTransform)skip.transform, new Vector2(1f, 1f), new Vector2(-24f, -126f), new Vector2(220f, 50f));

        // Diyalog: ekranın altında alt yazı kutusu (HUD temasında). Tıklamaları engellemez.
        subtitle = SubtitleBox.Create(ct);
    }
}
