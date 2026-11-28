using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyunun başlangıcında PH-01'i MainLevel'a getiren Geliş Asansörü (alt girintide, kuzeye açılır).
/// Oyun açılınca kabin gelir, ön kapı açılır, PH-01 yukarı (odaya) çıkar ve kapı arkasından kapanır.
/// </summary>
public class ArrivalElevator : MonoBehaviour
{
    [Header("Boyut ve Yön")]
    [Range(2, 5)] public int widthInCells = 3;
    [Range(2, 4)] public int heightInCells = 2;
    [Tooltip("Açık = kapı kuzeyde (aşağıdan gelip yukarı çıkış). Kapalı = kapı güneyde.")]
    public bool exitNorth = true;

    [Header("Geliş Sekansı")]
    [Tooltip("Açılışta asansör geliş sekansı oynasın mı?")]
    public bool playArrivalSequence = true;
    [Tooltip("Kabin geliş süresi (saniye).")]
    [Min(0.1f)] public float arrivalDuration = 0.85f;
    [Tooltip("PH-01'in asansörden dışarı çıkış hızı (birim/sn).")]
    [Min(1f)] public float exitMoveSpeed = 4.5f;

    [Header("Operatör Açılış Konuşması")]
    [Tooltip("Açık: PH-01 asansörden indikten hemen sonra Operatör görev brifingini verir.")]
    public bool playOperatorBriefing = true;
    public string operatorSpeaker = "OPERATÖR";
    [TextArea(2, 4)]
    public string[] operatorLines =
    {
        "<color=#7FE9FF>[ BAĞLANTI KURULDU · PH-01 ]</color>\n\nTesise iniş tamamlandı. İnsanlıktan geriye kalan <b>son veri arşivi</b> üst katta, ama çıkış asansörü arızalı ve enerjisiz.",
        "Tesisin dört bir yanına dağılmış <b>3 farklı yakıtı (Yeşil, Kırmızı, Mavi)</b> bulup asansör yanındaki yuvalara tak, gerekli hurdayı topla ve <b>çıkış asansörünü tamir et</b>.",
        "Dikkatli ol; bozulmuş drone'lar hâlâ aktif. Asansörü çalıştır, <b>insanlığın son verisini ele geçir</b> ve çık, PH-01. Görev başladı."
    };
    [SerializeField, Min(0f)] private float briefingCharDelay = 0.015f;
    [SerializeField, Range(0.5f, 2f)] private float briefingVoicePitch = 0.92f;

    private static readonly Color OperatorCyan = new Color(0.35f, 0.95f, 1f);

    private GridManager gm;
    private readonly List<Vector2Int> footprint = new List<Vector2Int>();
    private Vector2Int bottomLeftCell;

    private Transform cabRoot;
    private Transform leftGate;
    private Transform rightGate;
    private SpriteRenderer beaconL;
    private SpriteRenderer beaconR;
    private float gateBaseOffset;
    private float gateSlideDistance;

    public void Configure(Vector3 worldCenter, int width = 3, int height = 2, bool northExit = true)
    {
        widthInCells = Mathf.Clamp(width, 2, 5);
        heightInCells = Mathf.Clamp(height, 2, 4);
        exitNorth = northExit;
        transform.position = new Vector3(worldCenter.x, worldCenter.y, 0f);
    }

    private void Start()
    {
        gm = GridManager.Instance;
        if (gm == null) { enabled = false; return; }

        ResolveFootprint();
        BuildVisuals();

        if (playArrivalSequence)
        {
            StartCoroutine(ArrivalRoutine());
        }
        else
        {
            SetGateOpen(0f);
            SetBeacons(ElevatorArt.BeaconStandby);
            SetFootprintWalkable(false);
            if (playOperatorBriefing) StartCoroutine(BriefingOnlyRoutine());
        }
    }

    private void ResolveFootprint()
    {
        footprint.Clear();
        float cs = gm.CellSize;
        int wc = Mathf.Clamp(widthInCells, 2, 5);
        int hc = Mathf.Clamp(heightInCells, 2, 4);

        Vector3 blProbe = new Vector3(
            transform.position.x - (wc - 1) * 0.5f * cs,
            transform.position.y - (hc - 1) * 0.5f * cs,
            0f);

        bottomLeftCell = gm.GetGridPosition(blProbe);

        for (int dx = 0; dx < wc; dx++)
            for (int dy = 0; dy < hc; dy++)
            {
                Vector2Int c = bottomLeftCell + new Vector2Int(dx, dy);
                if (gm.IsInsideGrid(c)) footprint.Add(c);
            }

        Vector3 p0 = gm.GetWorldPosition(bottomLeftCell);
        Vector3 p1 = gm.GetWorldPosition(bottomLeftCell + new Vector2Int(wc - 1, hc - 1));
        Vector3 center = (p0 + p1) * 0.5f;
        center.z = 0f;
        transform.position = center;
    }

    private void BuildVisuals()
    {
        float cs = gm.CellSize;
        int wc = Mathf.Clamp(widthInCells, 2, 5);
        int hc = Mathf.Clamp(heightInCells, 2, 4);

        GameObject root = new GameObject("ArrivalVisuals");
        root.transform.SetParent(transform, false);
        root.transform.localScale = new Vector3(cs, cs, 1f);

        // 1) Şaft çerçevesi
        GameObject shaftGo = new GameObject("Shaft");
        shaftGo.transform.SetParent(root.transform, false);
        SpriteRenderer shaftSr = shaftGo.AddComponent<SpriteRenderer>();
        shaftSr.sprite = ElevatorArt.GetShaftFrame(wc, hc, exitNorth);
        shaftSr.sortingOrder = 1;

        // 2) Hareketli kabin platformu
        GameObject cabGo = new GameObject("Cab");
        cabRoot = cabGo.transform;
        cabRoot.SetParent(root.transform, false);
        SpriteRenderer cabSr = cabGo.AddComponent<SpriteRenderer>();
        cabSr.sprite = ElevatorArt.GetCabDeck(wc, hc, false, exitNorth);
        cabSr.sortingOrder = 2;

        // 3) Ön sürgülü kapı + maske (exitNorth = üst eşikte, değilse alt eşikte)
        float gateY = exitNorth ? (hc * 0.5f - 0.24f) : (-hc * 0.5f + 0.24f);
        GameObject gateRoot = new GameObject("FrontGate");
        gateRoot.transform.SetParent(root.transform, false);
        gateRoot.transform.localPosition = new Vector3(0f, gateY, 0f);

        GameObject maskGo = new GameObject("GateMask");
        maskGo.transform.SetParent(gateRoot.transform, false);
        SpriteMask mask = maskGo.AddComponent<SpriteMask>();
        mask.sprite = ElevatorArt.GetGateMask(wc);
        mask.isCustomRangeActive = true;
        mask.backSortingOrder = 3;
        mask.frontSortingOrder = 6;

        float innerHalfW = (wc * ElevatorArt.Ppu - 10) * 0.5f / ElevatorArt.Ppu;
        gateBaseOffset = innerHalfW * 0.5f;
        gateSlideDistance = Mathf.Max(0.4f, innerHalfW - 0.12f);

        leftGate = MakeGateLeaf(gateRoot.transform, "LeftGate", ElevatorArt.GetGateLeaf(wc, false, false), -gateBaseOffset);
        rightGate = MakeGateLeaf(gateRoot.transform, "RightGate", ElevatorArt.GetGateLeaf(wc, true, false), gateBaseOffset);

        // 4) Arka köşe durum LED'leri
        float bx = wc * 0.5f - 0.28f;
        float by = exitNorth ? (-hc * 0.5f + 0.22f) : (hc * 0.5f - 0.22f);
        beaconL = MakeBeacon(cabRoot, "BeaconL", new Vector3(-bx, by, 0f));
        beaconR = MakeBeacon(cabRoot, "BeaconR", new Vector3(bx, by, 0f));
    }

    private static Transform MakeGateLeaf(Transform parent, string name, Sprite sprite, float x)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, 0f, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 5;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        return go.transform;
    }

    private static SpriteRenderer MakeBeacon(Transform parent, string name, Vector3 pos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ElevatorArt.GetBeaconDot();
        sr.sortingOrder = 5;
        return sr;
    }

    private void SetGateOpen(float amount)
    {
        if (leftGate == null || rightGate == null) return;
        float t = amount * amount * (3f - 2f * amount);
        float shift = gateSlideDistance * t;
        leftGate.localPosition = new Vector3(-gateBaseOffset - shift, 0f, 0f);
        rightGate.localPosition = new Vector3(gateBaseOffset + shift, 0f, 0f);
    }

    private void SetBeacons(Color c)
    {
        if (beaconL != null) beaconL.color = c;
        if (beaconR != null) beaconR.color = c;
    }

    private void SetFootprintWalkable(bool walkable)
    {
        for (int i = 0; i < footprint.Count; i++)
        {
            Node n = gm.GetNode(footprint[i]);
            if (n != null) n.isWalkable = walkable;
        }
    }

    private IEnumerator ArrivalRoutine()
    {
        yield return null;

        Unit main = FindMainDrone();
        if (main == null)
        {
            SetGateOpen(0f);
            SetBeacons(ElevatorArt.BeaconStandby);
            SetFootprintWalkable(false);
            yield break;
        }

        UnitMovement move = main.GetComponent<UnitMovement>();
        TurnManager tm = TurnManager.Instance;
        if (tm != null) tm.SetBusy();

        int wc = Mathf.Clamp(widthInCells, 2, 5);
        int hc = Mathf.Clamp(heightInCells, 2, 4);
        Vector2Int cabCenterCell = bottomLeftCell + new Vector2Int(wc / 2, exitNorth ? hc - 1 : 0);
        Vector2Int landingCell = FindLandingCell(wc, hc);

        Vector3 cabTargetPos = transform.position;
        cabTargetPos.z = cabTargetPos.y * 0.01f;

        if (TacticalCamera.Instance != null)
        {
            Vector3 camPos = TacticalCamera.Instance.transform.position;
            TacticalCamera.Instance.transform.position = new Vector3(transform.position.x, transform.position.y, camPos.z);
            TacticalCamera.Instance.FollowUnit(main.transform);
        }

        SetGateOpen(0f);
        SetBeacons(ElevatorArt.BeaconStandby);

        // 1) Aşağıdan gelen kabin yerine oturur (exitNorth ise aşağıdan yukarıya yükselir)
        float startOffset = exitNorth ? -0.55f : 0.55f;
        cabRoot.localPosition = new Vector3(0f, startOffset, 0f);
        main.transform.position = cabTargetPos + new Vector3(0f, startOffset * gm.CellSize, 0f);
        if (move != null) move.SetGridPosition(cabCenterCell);
        if (FogOfWar.Instance != null) FogOfWar.Instance.Refresh();

        yield return new WaitForSeconds(0.18f);

        Sfx.Play("gate_open", 0.45f, 0f, 0.05f, 0.72f);
        TacticalCamera.Shake(0.045f, arrivalDuration * 0.85f);

        float elapsed = 0f;
        while (elapsed < arrivalDuration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / arrivalDuration);
            float eased = 1f - (1f - k) * (1f - k) * (1f - k);
            float yOff = Mathf.Lerp(startOffset, 0f, eased);
            cabRoot.localPosition = new Vector3(0f, yOff, 0f);
            Vector3 p = cabTargetPos + new Vector3(0f, yOff * gm.CellSize, 0f);
            p.z = p.y * 0.01f;
            main.transform.position = p;
            yield return null;
        }

        cabRoot.localPosition = Vector3.zero;
        main.transform.position = cabTargetPos;
        TacticalCamera.Shake(0.08f, 0.12f);
        SetBeacons(ElevatorArt.BeaconReady);

        yield return new WaitForSeconds(0.15f);

        // 2) Ön kapı açılır
        Sfx.Play("gate_open", 0.65f, 0f, 0.05f, 1.05f);
        yield return AnimateGate(0f, 1f, 0.28f);

        // 3) PH-01 asansörden odaya çıkar
        Vector3 exitWorld = gm.GetWorldPosition(landingCell);
        exitWorld.z = exitWorld.y * 0.01f;
        while (Vector2.Distance(main.transform.position, exitWorld) > 0.02f)
        {
            Vector3 p = Vector3.MoveTowards(main.transform.position, exitWorld, exitMoveSpeed * Time.deltaTime);
            p.z = p.y * 0.01f;
            main.transform.position = p;
            yield return null;
        }
        main.transform.position = exitWorld;
        if (move != null) move.SetGridPosition(landingCell);
        if (FogOfWar.Instance != null) FogOfWar.Instance.Refresh();

        // 4) Kapı kapanır ve şaft kilitlenir
        yield return new WaitForSeconds(0.1f);
        Sfx.Play("gate_open", 0.42f, 0f, 0.05f, 0.8f);
        yield return AnimateGate(1f, 0f, 0.28f);
        SetBeacons(ElevatorArt.BeaconStandby);
        SetFootprintWalkable(false);

        // 5) Operatör açılış brifingi (bitince kontrol oyuncuya geçer ve oyun başlar)
        if (playOperatorBriefing)
            yield return PlayOperatorBriefing();

        if (tm != null) tm.ClearBusy();
    }

    private IEnumerator BriefingOnlyRoutine()
    {
        yield return null;
        TurnManager tm = TurnManager.Instance;
        if (tm != null) tm.SetBusy();
        yield return PlayOperatorBriefing();
        if (tm != null) tm.ClearBusy();
    }

    private IEnumerator PlayOperatorBriefing()
    {
        if (operatorLines == null || operatorLines.Length == 0) yield break;

        yield return new WaitForSeconds(0.2f);
        Canvas canvas = HudUI.MakeCanvas("OperatorBriefingCanvas", 460, transform, false);
        SubtitleBox subtitle = SubtitleBox.Create(canvas.transform);
        yield return subtitle.Play(operatorSpeaker, OperatorCyan, operatorLines, true, 0f, briefingCharDelay, briefingVoicePitch);
        // Son tıklamanın aynı karede harita hareketi başlatmasını engelle
        yield return null;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private IEnumerator AnimateGate(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetGateOpen(Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
            yield return null;
        }
        SetGateOpen(to);
    }

    private Vector2Int FindLandingCell(int wc, int hc)
    {
        int centerX = bottomLeftCell.x + wc / 2;
        int outY = exitNorth ? (bottomLeftCell.y + hc) : (bottomLeftCell.y - 1);
        int outY2 = exitNorth ? (bottomLeftCell.y + hc + 1) : (bottomLeftCell.y - 2);

        Vector2Int[] candidates =
        {
            new Vector2Int(centerX, outY),
            new Vector2Int(centerX - 1, outY),
            new Vector2Int(centerX + 1, outY),
            new Vector2Int(centerX, outY2)
        };

        foreach (Vector2Int c in candidates)
        {
            Node n = gm.GetNode(c);
            if (n != null && n.isWalkable && !gm.IsCellOccupied(c)) return c;
        }
        return new Vector2Int(centerX, Mathf.Clamp(outY, 0, gm.GridSize.y - 1));
    }

    private static Unit FindMainDrone()
    {
        if (TurnManager.Instance != null)
        {
            foreach (Unit u in TurnManager.Instance.playerUnits)
                if (u != null && u.isMainDrone) return u;
            foreach (Unit u in TurnManager.Instance.playerUnits)
                if (u != null) return u;
        }
        foreach (Unit u in FindObjectsByType<Unit>(FindObjectsSortMode.None))
            if (u != null && u.isMainDrone) return u;
        return null;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        GridManager g = GridManager.Instance != null ? GridManager.Instance : FindFirstObjectByType<GridManager>();
        float cs = g != null ? g.CellSize : 1f;
        Vector3 size = new Vector3(widthInCells * cs, heightInCells * cs, 0.1f);
        Gizmos.color = new Color(0.35f, 0.95f, 1f, 0.25f);
        Gizmos.DrawCube(transform.position, size);
        Gizmos.color = new Color(0.35f, 0.95f, 1f, 0.95f);
        Gizmos.DrawWireCube(transform.position, size);
    }
#endif
}
