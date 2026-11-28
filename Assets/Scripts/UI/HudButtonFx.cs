using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// HUD butonlarının fare tepkisi: üstüne gelince ses + parlayan çerçeve + hafif büyüme, basınca içe çökme.
/// (Button'ın renk geçişi 1'in üstündeki renkleri kırptığı için parlama görünmüyordu; bu bileşen panel
/// sprite'ını açık renkli sürümle değiştirir ve üstüne yarı saydam bir parlama katmanı koyar.)
/// Oyun duraklatılmışken de (Ayarlar menüsü) çalışır: zamanı ölçeksiz kullanır.
/// </summary>
[DisallowMultipleComponent]
public class HudButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private Image bg;
    private Sprite normalSprite, hoverSprite;
    private Image glow;
    private Selectable selectable;
    private bool hover, down;
    private float glowA;
    private Color glowRgb = Color.white; // parlama butonun kendi renginde (beyaz griye çeviriyordu)
    private Vector3 baseScale = Vector3.one;

    /// <summary>Butona efekti ekler. border/fill: normal panel renkleri (hover sürümü bunlardan türetilir).</summary>
    public static HudButtonFx Attach(GameObject go, Color32 border, Color32 fill)
    {
        HudButtonFx fx = go.GetComponent<HudButtonFx>();
        if (fx == null) fx = go.AddComponent<HudButtonFx>();
        fx.Setup(border, fill);
        return fx;
    }

    private void Setup(Color32 border, Color32 fill)
    {
        bg = GetComponent<Image>();
        selectable = GetComponent<Selectable>();
        if (selectable != null) selectable.transition = Selectable.Transition.None;
        baseScale = transform.localScale;

        normalSprite = HudArt.Panel(border, fill);
        hoverSprite = HudArt.Panel(Lighten(border, 0.5f), Lighten(fill, 0.06f));
        Color32 gc = Lighten(border, 0.25f);
        glowRgb = new Color(gc.r / 255f, gc.g / 255f, gc.b / 255f);
        if (bg != null)
        {
            bg.sprite = normalSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
        }

        if (glow == null)
        {
            GameObject g = new GameObject("HoverGlow", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(transform, false);
            g.transform.SetAsFirstSibling(); // yazının/ikonun altında, arka planın üstünde
            RectTransform rt = (RectTransform)g.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);
            glow = g.GetComponent<Image>();
            glow.sprite = HudArt.Solid;
            glow.raycastTarget = false;
        }
        glow.color = new Color(1f, 1f, 1f, 0f);
    }

    private bool Interactable => selectable == null || selectable.IsInteractable();

    public void OnPointerEnter(PointerEventData e)
    {
        hover = true;
        if (!Interactable) return;
        Sfx.Play("ui_hover", 0.4f, 0.05f, 0.04f);
        if (bg != null) bg.sprite = hoverSprite;
    }

    public void OnPointerExit(PointerEventData e)
    {
        hover = false;
        down = false;
        if (bg != null) bg.sprite = normalSprite;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && Interactable) down = true;
    }

    public void OnPointerUp(PointerEventData e) { down = false; }

    private void OnDisable()
    {
        hover = down = false;
        glowA = 0f;
        if (glow != null) glow.color = new Color(1f, 1f, 1f, 0f);
        if (bg != null && normalSprite != null) bg.sprite = normalSprite;
        transform.localScale = baseScale;
    }

    private void Update()
    {
        bool on = hover && Interactable;
        float targetA = !on ? 0f : (down ? 0.3f : 0.16f);
        // Pivotu ortada olmayan butonlar büyüyünce yana kayar; onlarda sadece parlama kullanılır.
        RectTransform rt = (RectTransform)transform;
        bool canScale = Mathf.Abs(rt.pivot.x - 0.5f) < 0.01f && Mathf.Abs(rt.pivot.y - 0.5f) < 0.01f;
        float targetS = !on || !canScale ? 1f : (down ? 0.96f : 1.03f);
        float k = Mathf.Clamp01(Time.unscaledDeltaTime * 18f);

        glowA = Mathf.Lerp(glowA, targetA, k);
        if (glow != null) glow.color = new Color(glowRgb.r, glowRgb.g, glowRgb.b, glowA);
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * targetS, k);
    }

    private static Color32 Lighten(Color32 c, float t)
    {
        return new Color32((byte)Mathf.Lerp(c.r, 255, t), (byte)Mathf.Lerp(c.g, 255, t), (byte)Mathf.Lerp(c.b, 255, t), c.a);
    }
}
