using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Ekranın sol ortasında (Hurda/Yakıt ile Can/CPU panelleri arasında) oyuncunun sahip olduğu
/// Blueprint'leri ikon + adet + hurda bedeli olarak gösterir.
/// Üstüne gelince dost drone istatistikleri tooltip'i açılır; savaşta kendi sıramızda tıklanınca
/// 0 CPU ve hurda karşılığında dost drone'u yanımıza çağırır.
/// </summary>
public class BlueprintHudPanel : MonoBehaviour
{
    private const float SlotArtSize = 24f;     // 72 UI px
    private const float SlotArtGap = 4f;       // 12 UI px
    private const float PadArtX = 4f;          // 12 UI px
    private const float HeaderArtH = 9f;       // 27 UI px
    private const float PadArtBottom = 4f;     // 12 UI px
    private const float TooltipArtW = 112f;    // 336 UI px
    private const float TooltipArtH = 62f;     // 186 UI px

    private RectTransform panelRect;
    private GameObject panelObj;

    private readonly List<SlotView> slots = new List<SlotView>();
    private CardData hoveredBp;
    private RectTransform hoveredSlotRect;

    // Tooltip bileşenleri
    private RectTransform tooltipRect;
    private GameObject tooltipObj;
    private Image tooltipBg;
    private Image tooltipAccent;
    private Image tooltipIcon;
    private TMP_Text tooltipTitle;
    private TMP_Text tooltipCount;
    private TMP_Text tooltipStats;
    private TMP_Text tooltipKit;
    private TMP_Text tooltipCost;
    private TMP_Text tooltipStatus;

    private bool lastInCombat;
    private TurnState lastTurnState = (TurnState)(-1);
    private int lastScrapCount = -1;

    internal class SlotView
    {
        public CardData bp;
        public RectTransform root;
        public Image bg;
        public Image icon;
        public TMP_Text countText;
        public TMP_Text costText;
        public BlueprintSlotInteract interact;
        public bool hovered;
    }

    public static BlueprintHudPanel Build(Transform canvasTransform)
    {
        GameObject host = new GameObject("BlueprintHudPanel", typeof(RectTransform));
        host.transform.SetParent(canvasTransform, false);
        RectTransform hr = (RectTransform)host.transform;
        hr.anchorMin = hr.anchorMax = new Vector2(0f, 0.5f);
        hr.pivot = new Vector2(0f, 0.5f);
        hr.anchoredPosition = new Vector2(24f, 36f);
        hr.sizeDelta = Vector2.zero;

        BlueprintHudPanel bpHud = host.AddComponent<BlueprintHudPanel>();
        bpHud.CreateElements(hr);
        return bpHud;
    }

    private void OnEnable()
    {
        BlueprintInventory.OnChanged += Rebuild;
        ScrapInventory.OnChanged += RefreshStates;
    }

    private void OnDisable()
    {
        BlueprintInventory.OnChanged -= Rebuild;
        ScrapInventory.OnChanged -= RefreshStates;
    }

    private void Start()
    {
        Rebuild();
    }

    private void Update()
    {
        if (panelObj == null || !panelObj.activeSelf) return;

        TurnManager tm = TurnManager.Instance;
        bool inCombat = tm != null && tm.IsInCombat() && !tm.IsGameOver;
        TurnState state = tm != null ? tm.CurrentState : TurnState.PlayerTurn;
        int scrap = ScrapInventory.Count;

        if (inCombat != lastInCombat || state != lastTurnState || scrap != lastScrapCount)
        {
            lastInCombat = inCombat;
            lastTurnState = state;
            lastScrapCount = scrap;
            RefreshStates();
        }
    }

    private void CreateElements(RectTransform host)
    {
        panelRect = HudUI.Rect(host, "BlueprintBox");
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0f, 0.5f);
        panelRect.pivot = new Vector2(0f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelObj = panelRect.gameObject;

        Image bg = panelObj.AddComponent<Image>();
        bg.sprite = HudArt.Panel(HudArt.AmberDark, HudArt.Fill);
        bg.type = Image.Type.Sliced;
        bg.raycastTarget = false;

        HudUI.Accent(panelRect, (Color)HudArt.Orange, 16f * HudArt.Px);

        TMP_Text hdr = HudUI.Text(panelRect, "Header", "BP", 15f, (Color)HudArt.Orange, TextAlignmentOptions.Center);
        hdr.fontStyle = FontStyles.Bold;
        RectTransform hrt = hdr.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 1f);
        hrt.pivot = new Vector2(0f, 1f);
        hrt.anchoredPosition = new Vector2(0f, -2f * HudArt.Px);
        hrt.sizeDelta = new Vector2((SlotArtSize + PadArtX * 2f) * HudArt.Px, (HeaderArtH - 2f) * HudArt.Px);

        BuildTooltip(host);
        panelObj.SetActive(false);
    }

    private void BuildTooltip(RectTransform host)
    {
        tooltipRect = HudUI.Rect(host, "BlueprintTooltip");
        tooltipRect.anchorMin = tooltipRect.anchorMax = new Vector2(0f, 0.5f);
        tooltipRect.pivot = new Vector2(0f, 0.5f);
        tooltipRect.sizeDelta = new Vector2(TooltipArtW * HudArt.Px, TooltipArtH * HudArt.Px);
        tooltipObj = tooltipRect.gameObject;

        tooltipBg = tooltipObj.AddComponent<Image>();
        tooltipBg.sprite = HudArt.Panel(HudArt.Orange, new Color32(10, 24, 34, 246));
        tooltipBg.type = Image.Type.Sliced;
        tooltipBg.raycastTarget = false;

        tooltipAccent = HudUI.Accent(tooltipRect, (Color)HudArt.Orange, 24f * HudArt.Px);

        // Sol üst küçük drone önizleme yuvası
        RectTransform iconFrame = ArtRect(tooltipRect, "IconSocket", 4f, 4f, 16f, 16f);
        Image ifBg = iconFrame.gameObject.AddComponent<Image>();
        ifBg.sprite = HudArt.Panel(HudArt.AmberDark, HudArt.Socket);
        ifBg.type = Image.Type.Sliced;
        ifBg.raycastTarget = false;

        RectTransform icRt = ArtRect(iconFrame, "Icon", 2f, 2f, 12f, 12f);
        tooltipIcon = icRt.gameObject.AddComponent<Image>();
        tooltipIcon.preserveAspect = true;
        tooltipIcon.raycastTarget = false;

        // Başlık + adet
        tooltipTitle = ArtText(tooltipRect, "Title", 20f, (Color)HudArt.Amber, TextAlignmentOptions.MidlineLeft, 23f, 4f, 66f, 9f);
        tooltipTitle.fontStyle = FontStyles.Bold;

        tooltipCount = ArtText(tooltipRect, "Count", 18f, (Color)HudArt.Cyan, TextAlignmentOptions.MidlineRight, 86f, 4f, 21f, 9f);
        tooltipCount.fontStyle = FontStyles.Bold;

        // İstatistik satırı (Can / Hareket / Şarj)
        tooltipStats = ArtText(tooltipRect, "Stats", 15.5f, (Color)HudArt.White, TextAlignmentOptions.MidlineLeft, 23f, 13f, 84f, 8f);

        // Ayırıcı çizgi
        RectTransform div = ArtRect(tooltipRect, "Divider", 5f, 22f, TooltipArtW - 10f, 1f);
        Image divImg = div.gameObject.AddComponent<Image>();
        divImg.sprite = HudArt.Solid;
        divImg.color = new Color(1f, 0.55f, 0.14f, 0.35f);
        divImg.raycastTarget = false;

        // Yetenek / Kit kartları
        tooltipKit = ArtText(tooltipRect, "Kit", 15f, (Color)HudArt.Dim, TextAlignmentOptions.TopLeft, 5f, 25f, TooltipArtW - 10f, 15f);
        tooltipKit.textWrappingMode = TextWrappingModes.Normal;

        // Bedel (0 CPU + X Hurda)
        tooltipCost = ArtText(tooltipRect, "Cost", 16f, (Color)HudArt.Amber, TextAlignmentOptions.MidlineLeft, 5f, 42f, TooltipArtW - 10f, 8f);
        tooltipCost.fontStyle = FontStyles.Bold;

        // Durum ipucu
        tooltipStatus = ArtText(tooltipRect, "Status", 14.5f, (Color)HudArt.Green, TextAlignmentOptions.MidlineLeft, 5f, 51f, TooltipArtW - 10f, 8f);
        tooltipStatus.fontStyle = FontStyles.Bold;

        tooltipObj.SetActive(false);
    }

    public void Rebuild()
    {
        if (panelObj == null) return;

        List<BlueprintInventory.Entry> owned = BlueprintInventory.GetOwnedEntries();
        if (owned.Count == 0)
        {
            HideTooltip();
            for (int i = 0; i < slots.Count; i++) slots[i].root.gameObject.SetActive(false);
            panelObj.SetActive(false);
            return;
        }

        panelObj.SetActive(true);
        float panelArtW = SlotArtSize + PadArtX * 2f;
        float panelArtH = HeaderArtH + owned.Count * SlotArtSize + Mathf.Max(0, owned.Count - 1) * SlotArtGap + PadArtBottom;
        panelRect.sizeDelta = new Vector2(panelArtW * HudArt.Px, panelArtH * HudArt.Px);

        while (slots.Count < owned.Count)
            slots.Add(CreateSlot(slots.Count));

        bool stillHasHovered = false;
        for (int i = 0; i < slots.Count; i++)
        {
            SlotView sv = slots[i];
            if (i >= owned.Count)
            {
                sv.bp = null;
                sv.hovered = false;
                sv.root.gameObject.SetActive(false);
                continue;
            }

            BlueprintInventory.Entry entry = owned[i];
            sv.bp = entry.blueprint;
            sv.root.gameObject.SetActive(true);

            float yArt = HeaderArtH + i * (SlotArtSize + SlotArtGap);
            sv.root.anchoredPosition = new Vector2(PadArtX * HudArt.Px, -yArt * HudArt.Px);

            Sprite iconSp = BlueprintInventory.GetIcon(entry.blueprint);
            sv.icon.sprite = iconSp;
            sv.icon.enabled = iconSp != null;
            sv.countText.text = "x" + entry.count;
            sv.costText.text = entry.blueprint.scrapCost.ToString();

            if (hoveredBp == entry.blueprint)
            {
                stillHasHovered = true;
                hoveredSlotRect = sv.root;
            }
        }

        RefreshStates();

        if (stillHasHovered && hoveredBp != null)
            ShowTooltip(hoveredBp, hoveredSlotRect);
        else
            HideTooltip();
    }

    private SlotView CreateSlot(int index)
    {
        RectTransform rt = ArtRect(panelRect, "BpSlot_" + index, PadArtX, HeaderArtH, SlotArtSize, SlotArtSize);
        Image bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = HudArt.Panel(HudArt.AmberDark, HudArt.Socket);
        bg.type = Image.Type.Sliced;
        bg.raycastTarget = true;

        // Drone sprite ikonu
        RectTransform icRt = ArtRect(rt, "Icon", 3f, 3f, 18f, 16f);
        Image icon = icRt.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        // Sağ üst adet etiketi (xN)
        RectTransform countBg = ArtRect(rt, "CountBg", 13f, 1f, 10f, 7f);
        Image cbg = countBg.gameObject.AddComponent<Image>();
        cbg.sprite = HudArt.Solid;
        cbg.color = new Color(0.03f, 0.08f, 0.12f, 0.9f);
        cbg.raycastTarget = false;

        TMP_Text countTxt = ArtText(rt, "Count", 15f, (Color)HudArt.Cyan, TextAlignmentOptions.Center, 13f, 1f, 10f, 7f);
        countTxt.fontStyle = FontStyles.Bold;

        // Alt şerit: Hurda ikonu + hurda bedeli
        RectTransform costBar = ArtRect(rt, "CostBar", 1f, 17f, 22f, 6f);
        Image cbImg = costBar.gameObject.AddComponent<Image>();
        cbImg.sprite = HudArt.Solid;
        cbImg.color = new Color(0.04f, 0.09f, 0.13f, 0.88f);
        cbImg.raycastTarget = false;

        RectTransform scIcRt = ArtRect(costBar, "ScrapMini", 2f, 0.5f, 5f, 5f);
        Image scIc = scIcRt.gameObject.AddComponent<Image>();
        scIc.sprite = HudArt.ScrapIcon;
        scIc.preserveAspect = true;
        scIc.raycastTarget = false;

        TMP_Text costTxt = ArtText(costBar, "ScrapCost", 14f, (Color)HudArt.Amber, TextAlignmentOptions.MidlineRight, 7f, 0f, 13f, 6f);
        costTxt.fontStyle = FontStyles.Bold;

        BlueprintSlotInteract interact = rt.gameObject.AddComponent<BlueprintSlotInteract>();

        SlotView sv = new SlotView
        {
            root = rt,
            bg = bg,
            icon = icon,
            countText = countTxt,
            costText = costTxt,
            interact = interact
        };
        interact.Init(this, sv);
        return sv;
    }

    private void RefreshStates()
    {
        CardManager cm = CardManager.Instance;
        for (int i = 0; i < slots.Count; i++)
        {
            SlotView sv = slots[i];
            if (sv.bp == null || !sv.root.gameObject.activeSelf) continue;

            bool enoughScrap = ScrapInventory.Count >= sv.bp.scrapCost;
            bool canSummon = cm != null && cm.CanSummonBlueprint(sv.bp, out _);

            Color32 border;
            if (sv.hovered) border = canSummon ? HudArt.Amber : HudArt.Orange;
            else border = canSummon ? HudArt.Orange : HudArt.AmberDark;

            Color32 fill = sv.hovered ? new Color32(28, 56, 70, 255) : HudArt.Socket;
            sv.bg.sprite = HudArt.Panel(border, fill);
            sv.icon.color = canSummon ? Color.white : new Color(0.75f, 0.78f, 0.82f, 0.78f);
            sv.costText.color = enoughScrap ? (Color)HudArt.Amber : (Color)HudArt.Red;
        }

        if (tooltipObj != null && tooltipObj.activeSelf && hoveredBp != null)
            PopulateTooltip(hoveredBp);
    }

    internal void OnSlotEnter(SlotView sv)
    {
        if (sv == null || sv.bp == null) return;
        sv.hovered = true;
        hoveredBp = sv.bp;
        hoveredSlotRect = sv.root;
        Sfx.Play("ui_hover", 0.35f, 0.05f, 0.04f);
        RefreshStates();
        ShowTooltip(sv.bp, sv.root);
    }

    internal void OnSlotExit(SlotView sv)
    {
        if (sv == null) return;
        sv.hovered = false;
        if (hoveredBp == sv.bp)
            HideTooltip();
        RefreshStates();
    }

    internal void OnSlotClick(SlotView sv)
    {
        if (sv == null || sv.bp == null) return;
        if (CardManager.Instance != null)
            CardManager.Instance.TrySummonBlueprint(sv.bp);
        RefreshStates();
    }

    private void ShowTooltip(CardData bp, RectTransform slotRect)
    {
        if (tooltipObj == null || bp == null) return;

        PopulateTooltip(bp);
        tooltipObj.SetActive(true);
        tooltipRect.SetAsLastSibling();

        float panelW = panelRect.sizeDelta.x;
        float yLocal = 0f;
        if (slotRect != null)
        {
            Vector3 slotWorld = slotRect.TransformPoint(slotRect.rect.center);
            Vector3 hostLocal = tooltipRect.parent.InverseTransformPoint(slotWorld);
            yLocal = hostLocal.y;
        }
        tooltipRect.anchoredPosition = new Vector2(panelW + 10f, yLocal);
    }

    private void PopulateTooltip(CardData bp)
    {
        int count = BlueprintInventory.GetCount(bp);
        tooltipTitle.text = BlueprintInventory.ShortName(bp);
        tooltipCount.text = "x" + count;

        Sprite sp = BlueprintInventory.GetIcon(bp);
        tooltipIcon.sprite = sp;
        tooltipIcon.enabled = sp != null;

        if (bp.summonPrefab != null)
        {
            Unit u = bp.summonPrefab.GetComponent<Unit>();
            DroneUnit d = bp.summonPrefab.GetComponent<DroneUnit>();
            int hp = u != null ? u.maxHealth : 0;
            int mv = u != null ? u.maxMovement : 0;
            int ch = d != null ? d.charge : 0;
            tooltipStats.text = $"CAN: <color=#78FF96>{hp}</color>  ·  HAREKET: <color=#59F2FF>{mv}</color>  ·  ŞARJ: <color=#FFB833>{ch}</color>";

            if (d != null && d.kit != null && d.kit.Count > 0)
            {
                List<string> names = new List<string>();
                for (int i = 0; i < d.kit.Count; i++)
                    if (d.kit[i] != null) names.Add(d.kit[i].cardName);
                tooltipKit.text = "YETENEKLER: <color=#E1FFFF>" + string.Join(" · ", names) + "</color>";
            }
            else
            {
                tooltipKit.text = "Dost destek birimi";
            }
        }
        else
        {
            tooltipStats.text = "Dost destek birimi";
            tooltipKit.text = "";
        }

        bool enoughScrap = ScrapInventory.Count >= bp.scrapCost;
        string scrapCol = enoughScrap ? "#FFB833" : "#FF463C";
        tooltipCost.text = $"BEDEL: <color={scrapCol}>{bp.scrapCost} HURDA</color>   ·   <color=#59F2FF>0 CPU</color>";

        CardManager cm = CardManager.Instance;
        string reason = null;
        if (cm != null && cm.CanSummonBlueprint(bp, out reason))
        {
            tooltipStatus.text = "▶ TIKLA: YANINA ÇAĞIR";
            tooltipStatus.color = (Color)HudArt.Green;
            tooltipBg.sprite = HudArt.Panel(HudArt.Orange, new Color32(10, 24, 34, 246));
            tooltipAccent.color = (Color)HudArt.Green;
        }
        else
        {
            tooltipStatus.text = string.IsNullOrEmpty(reason) ? "ÇAĞRILAMIYOR" : reason;
            tooltipStatus.color = enoughScrap ? (Color)HudArt.Dim : (Color)HudArt.Red;
            tooltipBg.sprite = HudArt.Panel(HudArt.AmberDark, new Color32(10, 24, 34, 246));
            tooltipAccent.color = enoughScrap ? (Color)HudArt.Amber : (Color)HudArt.Red;
        }
    }

    private void HideTooltip()
    {
        hoveredBp = null;
        hoveredSlotRect = null;
        if (tooltipObj != null) tooltipObj.SetActive(false);
    }

    private static RectTransform ArtRect(Transform parent, string name, float x, float y, float w, float h)
    {
        RectTransform rt = HudUI.Rect(parent, name);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * HudArt.Px, -y * HudArt.Px);
        rt.sizeDelta = new Vector2(w * HudArt.Px, h * HudArt.Px);
        return rt;
    }

    private static TMP_Text ArtText(Transform parent, string name, float size, Color color, TextAlignmentOptions align,
                                    float x, float y, float w, float h)
    {
        TMP_Text t = HudUI.Text(parent, name, "", size, color, align);
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * HudArt.Px, -y * HudArt.Px);
        rt.sizeDelta = new Vector2(w * HudArt.Px, h * HudArt.Px);
        return t;
    }

    internal class BlueprintSlotInteract : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        private BlueprintHudPanel owner;
        private SlotView slot;

        public void Init(BlueprintHudPanel ownerPanel, SlotView slotView)
        {
            owner = ownerPanel;
            slot = slotView;
        }

        public void OnPointerEnter(PointerEventData eventData) => owner?.OnSlotEnter(slot);
        public void OnPointerExit(PointerEventData eventData) => owner?.OnSlotExit(slot);
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                owner?.OnSlotClick(slot);
        }
    }
}
