using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana Menü'deki PROTOCOL butonundan açılan hikaye, Chipotle ekip imzası ve geliştirici kadrosu penceresi.
/// </summary>
public static class ProtocolInfoUI
{
    private static GameObject overlay;

    public static bool IsOpen => overlay != null;

    public static void Show()
    {
        if (overlay != null) return;
        HudUI.EnsureEventSystem();

        Canvas canvas = HudUI.MakeCanvas("ProtocolInfoCanvas", 860);
        overlay = canvas.gameObject;
        ScreenArt.AddDim(overlay.transform, 0.85f);

        const float W = 860f, H = 640f;
        Image frame = HudUI.Panel(overlay.transform, "Frame", HudArt.CyanMid, ScreenArt.BgDeep);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        ScreenArt.AddScanlines(frame.transform, 0.04f);
        ScreenArt.AddTopBar(frame.transform, W, "ARŞİV DOSYASI // PROTOCOL: HUMAN", "SINIFLANDIRMA: AÇIK", (Color)HudArt.Cyan);

        // Üst bölüm: hikaye + arşiv mührü
        Image crestCard = ScreenArt.AddInsetCard(frame.transform, "CrestCard", ScreenArt.BorderQuiet, ScreenArt.Surface, 32f, -64f, 184f, 236f);
        ScreenArt.AddArt(crestCard.transform, "CrestArt", ScreenArt.ProtocolCrest, 32f, -24f, 120f, 120f);

        TMP_Text crestTitle = HudUI.Text(crestCard.transform, "CrestTitle", "PROTOCOL: HUMAN", 16, (Color)HudArt.Cyan, TextAlignmentOptions.Center, 12f);
        crestTitle.fontStyle = FontStyles.Bold;
        crestTitle.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(crestTitle.rectTransform, 10f, -162f, 164f, 26f);

        TMP_Text crestSub = HudUI.Text(crestCard.transform, "CrestSub", "YERALTI BELLEK ARŞİVİ", 13, (Color)ScreenArt.TextMuted, TextAlignmentOptions.Center, 10f);
        crestSub.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(crestSub.rectTransform, 10f, -190f, 164f, 22f);

        const float lx = 240f, lw = 588f;
        TMP_Text loreTitle = HudUI.Text(frame.transform, "LoreTitle", "İnsanlığın Son İzleri", 34, (Color)ScreenArt.TextPrimary, TextAlignmentOptions.MidlineLeft, 22f);
        loreTitle.fontStyle = FontStyles.Bold;
        loreTitle.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(loreTitle.rectTransform, lx, -64f, lw, 44f);

        TMP_Text loreBody = HudUI.Text(frame.transform, "LoreBody",
            "Yüzeydeki medeniyet sustuğunda, insanlığa dair bütün bilgi ve anılar yeraltındaki bu mühürlü tesise aktarıldı. " +
            "Yıllar içinde savunma sistemleri bozuldu; koridorlar kontrolünü kaybeden otonom dronların eline geçti.\n\n" +
            "Sen, arşivi yüzeye çıkarmak üzere uyandırılan son kurtarma birimisin. Karanlık koridorlarda hurda topla, " +
            "üç yakıt çekirdeğini çıkış asansörüne yerleştir ve insanlığın hafızasını yeniden ışığa taşı.",
            19, (Color)ScreenArt.TextSecondary, TextAlignmentOptions.TopLeft, 14f);
        ScreenArt.TopPlace(loreBody.rectTransform, lx, -118f, lw, 184f);

        // Alt bölüm: Chipotle + geliştirici kadrosu
        Image creditsCard = ScreenArt.AddInsetCard(frame.transform, "CreditsCard", new Color32(160, 84, 42, 255), ScreenArt.Surface, 32f, -324f, W - 64f, 206f);
        float cw = W - 64f;

        // Chipotle başlık grubu (ikon + isim yan yana ortalanmış)
        RectTransform studioRow = HudUI.Rect(creditsCard.transform, "StudioRow");
        ScreenArt.TopPlace(studioRow, 0f, -14f, cw, 44f);
        ScreenArt.AddArt(studioRow, "ChipotleMark", ScreenArt.ChipotleMark, cw * 0.5f - 104f, -6f, 32f, 32f);

        TMP_Text studioName = HudUI.Text(studioRow, "StudioName", "CHIPOTLE", 30, (Color)ScreenArt.ChipotleAccent, TextAlignmentOptions.MidlineLeft, 20f);
        studioName.fontStyle = FontStyles.Bold;
        studioName.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(studioName.rectTransform, cw * 0.5f - 62f, 0f, 180f, 44f);

        TMP_Text devTag = HudUI.Text(creditsCard.transform, "DevTag", "GELİŞTİRİCİ EKİP", 14, (Color)ScreenArt.TextMuted, TextAlignmentOptions.Center, 11f);
        devTag.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(devTag.rectTransform, 24f, -62f, cw - 48f, 22f);

        ScreenArt.AddDivider(creditsCard.transform, 24f, -92f, cw - 48f, (Color)ScreenArt.BorderQuiet, 2f);

        string[] devs =
        {
            "Göktuğ Görmün",
            "Emir Furkan Çalışkan",
            "Mehmet Kutlu Kılıç",
        };
        const float boxW = 236f, boxH = 74f, boxGap = 16f;
        float startX = (cw - (devs.Length * boxW + (devs.Length - 1) * boxGap)) * 0.5f;
        for (int i = 0; i < devs.Length; i++)
        {
            Image card = ScreenArt.AddInsetCard(creditsCard.transform, "Dev_" + i, ScreenArt.BorderQuiet, ScreenArt.SurfaceHi,
                startX + i * (boxW + boxGap), -110f, boxW, boxH);
            TMP_Text nameTxt = HudUI.Text(card.transform, "Name", devs[i], 21, (Color)ScreenArt.TextPrimary, TextAlignmentOptions.Center, 14f);
            nameTxt.fontStyle = FontStyles.Bold;
            HudUI.Stretch(nameTxt.rectTransform, 10f, 10f, 8f, 8f);
        }

        Button closeBtn = HudUI.MakeButton(frame.transform, "CloseButton", "KAPAT", 22,
            HudArt.CyanMid, ScreenArt.SurfaceHi, (Color)ScreenArt.TextPrimary, () => Hide(), out _);
        HudUI.Place((RectTransform)closeBtn.transform, new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(260f, 56f));

        UiReveal.Attach(frame.rectTransform);
        Sfx.Play("dialog_open", 0.6f);
    }

    public static void Hide(bool playSfx = true)
    {
        if (overlay == null) return;
        UnityEngine.Object.Destroy(overlay);
        overlay = null;
        if (playSfx) Sfx.Play("ui_click", 0.7f);
    }
}
