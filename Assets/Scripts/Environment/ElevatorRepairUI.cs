using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bozuk Çıkış Asansörü için HUD temalı Tamir Terminali.
/// G, K ve E yakıtlarının ayrı ayrı durumlarını ve gereken hurdayı gösterir.
/// </summary>
public class ElevatorRepairUI : MonoBehaviour
{
    private static ElevatorRepairUI instance;
    public static bool IsOpen => instance != null && instance.panelRoot != null && instance.panelRoot.activeSelf;

    private GameObject panelRoot;
    private ExitElevator currentElevator;

    private readonly Image[] fuelIcons = new Image[3];
    private readonly TMP_Text[] fuelStatusTexts = new TMP_Text[3];
    private TMP_Text scrapStatusText;
    private TMP_Text hintText;
    private Button repairButton;
    private TMP_Text repairButtonLabel;

    private static readonly FuelType[] Types = { FuelType.G, FuelType.K, FuelType.E };

    public static void Show(ExitElevator elevator)
    {
        if (elevator == null || elevator.IsRepaired) return;

        if (instance == null)
        {
            GameObject go = new GameObject("[ElevatorRepairUI]");
            instance = go.AddComponent<ElevatorRepairUI>();
            instance.Build();
        }

        instance.Open(elevator);
    }

    public static void Hide()
    {
        if (instance != null) instance.Close();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        ScrapInventory.OnChanged -= Refresh;
        FuelInventory.OnChanged -= Refresh;
        ExitElevator.OnStateChanged -= Refresh;
    }

    private void Open(ExitElevator elevator)
    {
        currentElevator = elevator;
        HudUI.EnsureEventSystem();
        panelRoot.SetActive(true);
        ScrapInventory.OnChanged -= Refresh;
        FuelInventory.OnChanged -= Refresh;
        ExitElevator.OnStateChanged -= Refresh;
        ScrapInventory.OnChanged += Refresh;
        FuelInventory.OnChanged += Refresh;
        ExitElevator.OnStateChanged += Refresh;
        Refresh();
        Sfx.Play("dialog_open", 0.55f);
    }

    private void Close()
    {
        if (panelRoot == null || !panelRoot.activeSelf) return;
        panelRoot.SetActive(false);
        currentElevator = null;
        ScrapInventory.OnChanged -= Refresh;
        FuelInventory.OnChanged -= Refresh;
        ExitElevator.OnStateChanged -= Refresh;
        Sfx.Play("ui_click", 0.55f);
    }

    private void Build()
    {
        Canvas canvas = HudUI.MakeCanvas("ElevatorRepairCanvas", 480, transform, true);

        panelRoot = new GameObject("Root", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvas.transform, false);
        HudUI.Stretch((RectTransform)panelRoot.transform);
        panelRoot.GetComponent<Image>().color = new Color(0f, 0.015f, 0.025f, 0.72f);

        Image frame = HudUI.Panel(panelRoot.transform, "Frame", HudArt.AmberDark);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 520f));
        HudUI.Accent(frame.transform, (Color)HudArt.Amber, 120f);

        TMP_Text title = HudUI.Text(frame.transform, "Title", "ÇIKIŞ ASANSÖRÜ · TAMİR TERMİNALİ", 30, (Color)HudArt.Amber,
            TextAlignmentOptions.Center, 18f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        HudUI.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(700f, 44f));

        // 3 Özel Yakıt Kartı (G, K, E)
        for (int i = 0; i < 3; i++)
        {
            FuelType ft = Types[i];
            Color fCol = FuelInventory.GetColor(ft);
            Color32 border = new Color32((byte)(fCol.r * 170), (byte)(fCol.g * 170), (byte)(fCol.b * 170), 255);
            float cardX = (i - 1) * 224f;

            Image card = HudUI.Panel(frame.transform, "FuelCard_" + ft, border, new Color32(10, 24, 34, 240));
            HudUI.Place(card.rectTransform, new Vector2(0.5f, 1f), new Vector2(cardX, -86f), new Vector2(208f, 152f));

            TMP_Text hdr = HudUI.Text(card.transform, "Header", FuelInventory.DisplayName(ft).ToUpper(), 19, fCol,
                TextAlignmentOptions.Center, 14f);
            hdr.fontStyle = FontStyles.Bold;
            HudUI.Place(hdr.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(188f, 26f));

            RectTransform ir = HudUI.Rect(card.transform, "Icon");
            HudUI.Place(ir, new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(64f, 64f));
            Image img = ir.gameObject.AddComponent<Image>();
            img.sprite = ElevatorArt.GetFuelModel(ft);
            img.preserveAspect = true;
            img.raycastTarget = false;
            fuelIcons[i] = img;

            fuelStatusTexts[i] = HudUI.Text(card.transform, "Status", "", 17, (Color)HudArt.Dim,
                TextAlignmentOptions.Center, 12f);
            fuelStatusTexts[i].fontStyle = FontStyles.Bold;
            HudUI.Place(fuelStatusTexts[i].rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(190f, 28f));
        }

        // Hurda kutusu
        Image scrapBox = HudUI.Panel(frame.transform, "ScrapBox", HudArt.AmberDark, new Color32(18, 22, 28, 235));
        HudUI.Place(scrapBox.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -256f), new Vector2(656f, 76f));

        RectTransform iconRt = HudUI.Rect(scrapBox.transform, "ScrapIcon");
        HudUI.Place(iconRt, new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(40f, 40f));
        Image scImg = iconRt.gameObject.AddComponent<Image>();
        scImg.sprite = HudArt.ScrapIcon;
        scImg.preserveAspect = true;
        scImg.raycastTarget = false;

        scrapStatusText = HudUI.Text(scrapBox.transform, "ScrapStatus", "", 24, (Color)HudArt.Amber,
            TextAlignmentOptions.MidlineLeft, 16f);
        HudUI.Place(scrapStatusText.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 0f), new Vector2(560f, 44f));

        // İpucu
        hintText = HudUI.Text(frame.transform, "Hint", "", 18, (Color)HudArt.Dim, TextAlignmentOptions.Center, 13f);
        HudUI.Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 118f), new Vector2(680f, 52f));

        // Alt butonlar
        repairButton = HudUI.MakeButton(frame.transform, "RepairBtn", "ASANSÖRÜ TAMİR ET", 24,
            HudArt.Green, new Color32(14, 58, 34, 255), (Color)HudArt.White, OnRepairClicked, out repairButtonLabel);
        HudUI.Place((RectTransform)repairButton.transform, new Vector2(0f, 0f), new Vector2(52f, 34f), new Vector2(460f, 66f));

        Button closeBtn = HudUI.MakeButton(frame.transform, "CloseBtn", "KAPAT", 22,
            new Color32(100, 120, 130, 255), new Color32(20, 32, 40, 255), (Color)HudArt.White, Close, out _);
        HudUI.Place((RectTransform)closeBtn.transform, new Vector2(1f, 0f), new Vector2(-52f, 34f), new Vector2(170f, 66f));

        panelRoot.SetActive(false);
    }

    private void Refresh()
    {
        if (currentElevator == null || panelRoot == null || !panelRoot.activeSelf) return;
        if (currentElevator.IsRepaired) { Close(); return; }

        bool anyInBag = false;
        int installedCount = 0;

        for (int i = 0; i < 3; i++)
        {
            FuelType ft = Types[i];
            bool installed = currentElevator.IsFuelInstalled(ft);
            bool inBag = FuelInventory.Has(ft);

            if (installed)
            {
                installedCount++;
                fuelIcons[i].color = Color.white;
                fuelStatusTexts[i].text = "<color=#78FF96>YUVADA TAKILI</color>";
            }
            else if (inBag)
            {
                anyInBag = true;
                fuelIcons[i].color = new Color(1f, 1f, 1f, 0.9f);
                fuelStatusTexts[i].text = "<color=#FFB833>ÇANTADA (YUVAYA TAK)</color>";
            }
            else
            {
                fuelIcons[i].color = new Color(0.28f, 0.32f, 0.36f, 0.7f);
                fuelStatusTexts[i].text = "<color=#FF645A>EKSİK</color>";
            }
        }

        int curScrap = ScrapInventory.Count;
        int reqScrap = currentElevator.requiredScrap;
        bool enoughScrap = curScrap >= reqScrap;
        string scrapCol = enoughScrap ? "#78FF96" : "#FF645A";
        scrapStatusText.text = $"Tamir Bedeli: <color={scrapCol}><b>{curScrap} / {reqScrap} Hurda</b></color>";

        bool canRepair = currentElevator.CanRepairNow;
        repairButton.interactable = canRepair;
        CanvasGroup rcg = repairButton.GetComponent<CanvasGroup>();
        if (rcg == null) rcg = repairButton.gameObject.AddComponent<CanvasGroup>();
        rcg.alpha = canRepair ? 1f : 0.45f;
        repairButtonLabel.text = $"ASANSÖRÜ TAMİR ET (-{reqScrap} HURDA)";

        if (canRepair)
            hintText.text = Leaderboard.FormatPlayerText("<color=#78FF96>Tüm yakıtlar yuvalarında! Tamir ettiğinde PH-01 otomatik olarak asansöre binip üst kata çıkacak.</color>");
        else if (anyInBag)
            hintText.text = "<color=#FFB833>Çantandaki yakıtları önce asansörün yanındaki aynı renkli yuvalara tak.</color>";
        else if (installedCount < 3)
            hintText.text = "Tesis içinden eksik yakıtları bulup asansör yanındaki renkli yuvalara tak.";
        else
            hintText.text = $"Tüm yakıtlar takılı! Tamir için <b>{reqScrap - curScrap} hurda</b> daha gerekiyor.";
    }

    private void OnRepairClicked()
    {
        if (currentElevator == null) return;
        ExitElevator target = currentElevator;
        if (!target.CanRepairNow) { Sfx.Play("card_deny", 0.6f); return; }
        Close();
        target.TryStartRepair();
    }
}
