using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana Menü'de OYNA'ya basıldığında sahne yüklenmeden önce oyuncunun drone adını soran kimlik kartı penceresi.
/// Girilen ad Leaderboard.LastName'e yazılır ve tüm PH-01 diyalog/HUD metinlerinde kullanılır.
/// </summary>
public static class PlayerNamePromptUI
{
    private static GameObject overlay;

    public static bool IsOpen => overlay != null;

    public static void Show(Action onConfirm)
    {
        if (overlay != null) return;
        HudUI.EnsureEventSystem();

        Canvas canvas = HudUI.MakeCanvas("PlayerNameCanvas", 850);
        overlay = canvas.gameObject;

        ScreenArt.AddDim(overlay.transform, 0.84f);

        const float W = 780f, H = 396f;
        Image frame = HudUI.Panel(overlay.transform, "Frame", HudArt.CyanMid, ScreenArt.BgDeep);
        frame.raycastTarget = true;
        HudUI.Place(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
        ScreenArt.AddScanlines(frame.transform, 0.04f);
        ScreenArt.AddTopBar(frame.transform, W, "PROTOKOL // BİRİM KAYDI", "DURUM: HAZIR", (Color)HudArt.Cyan);

        // Sol sütun: Birim kimlik kartı ve canlı önizleme
        Image idCard = ScreenArt.AddInsetCard(frame.transform, "IdCard", ScreenArt.BorderQuiet, ScreenArt.Surface, 28f, -60f, 244f, 308f);
        TMP_Text cardTag = HudUI.Text(idCard.transform, "CardTag", "BİRİM KARTI", 14, (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 11f);
        cardTag.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(cardTag.rectTransform, 16f, -12f, 212f, 22f);

        Image socket = ScreenArt.AddInsetCard(idCard.transform, "PortraitSocket", ScreenArt.BorderQuiet, new Color32(8, 16, 22, 255), 34f, -44f, 176f, 176f);
        ScreenArt.AddArt(socket.transform, "DronePortrait", ScreenArt.MainDroneSprite, 16f, -16f, 144f, 144f);

        string initial = Leaderboard.LastName;
        TMP_Text liveName = HudUI.Text(idCard.transform, "LiveName", initial, 24, (Color)HudArt.Cyan, TextAlignmentOptions.Center, 14f);
        liveName.fontStyle = FontStyles.Bold;
        liveName.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(liveName.rectTransform, 14f, -234f, 216f, 32f);

        TMP_Text roleSub = HudUI.Text(idCard.transform, "RoleSub", "OTONOM KURTARMA DRONU", 13, (Color)ScreenArt.TextMuted, TextAlignmentOptions.Center, 10f);
        roleSub.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(roleSub.rectTransform, 14f, -268f, 216f, 22f);

        // Sağ sütun: başlık, açıklama, ad kutusu ve eylemler
        const float rx = 296f, rw = 452f;
        TMP_Text title = HudUI.Text(frame.transform, "Title", "Drone Kimliği", 36, (Color)ScreenArt.TextPrimary, TextAlignmentOptions.MidlineLeft, 24f);
        title.fontStyle = FontStyles.Bold;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(title.rectTransform, rx, -62f, rw, 44f);

        TMP_Text sub = HudUI.Text(frame.transform, "Sub",
            "Göreve başlamadan önce birimine bir çağrı adı ver. Boş bırakırsan PH-01 kullanılır.",
            18, (Color)ScreenArt.TextSecondary, TextAlignmentOptions.TopLeft, 13f);
        ScreenArt.TopPlace(sub.rectTransform, rx, -112f, rw, 56f);

        TMP_Text fieldLabel = HudUI.Text(frame.transform, "FieldLabel", "ÇAĞRI ADI (EN FAZLA 16 KARAKTER)", 14,
            (Color)ScreenArt.TextMuted, TextAlignmentOptions.MidlineLeft, 11f);
        fieldLabel.textWrappingMode = TextWrappingModes.NoWrap;
        ScreenArt.TopPlace(fieldLabel.rectTransform, rx, -184f, rw, 22f);

        TMP_InputField input = Leaderboard.MakeInput(frame.transform, "NameInput", initial, 24f);
        ScreenArt.TopPlace((RectTransform)input.transform, rx, -210f, rw, 56f);
        input.onValueChanged.AddListener(val => liveName.text = Leaderboard.CleanName(val));

        void Confirm()
        {
            Leaderboard.LastName = input.text;
            Hide(false);
            Sfx.Play("ui_click", 0.75f);
            onConfirm?.Invoke();
        }

        input.onSubmit.AddListener(_ => Confirm());

        Button startBtn = HudUI.MakeButton(frame.transform, "StartButton", "GÖREVE BAŞLA", 22,
            HudArt.Green, new Color32(14, 62, 36, 255), (Color)HudArt.White, Confirm, out _);
        ScreenArt.TopPlace((RectTransform)startBtn.transform, rx, -304f, 248f, 60f);

        Button cancelBtn = HudUI.MakeButton(frame.transform, "CancelButton", "VAZGEÇ", 20,
            ScreenArt.BorderQuiet, ScreenArt.SurfaceHi, (Color)ScreenArt.TextSecondary, () => Hide(), out _);
        ScreenArt.TopPlace((RectTransform)cancelBtn.transform, rx + 264f, -304f, 188f, 60f);

        UiReveal.Attach(frame.rectTransform);
        input.ActivateInputField();
        input.Select();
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
