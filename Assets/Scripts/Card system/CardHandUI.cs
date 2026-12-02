using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CardHandUI : MonoBehaviour
{
    [SerializeField] private GameObject handRoot;
    [SerializeField] private Transform container;
    [SerializeField] private CardView cardPrefab;

    [Header("Yerleşim")]
    [Tooltip("Elin ekranın iki yanında boş bırakacağı alan (CPU yazısı ve Turu Bitir butonu için).")]
    [SerializeField] private float sideMargin = 270f;
    [Tooltip("Kartların eldeki büyüklüğü (1 = prefab boyutu).")]
    [SerializeField, Range(0.8f, 1.8f)] private float cardScale = 1.3f;
    [Tooltip("Kart merkezleri arası mesafe, kart genişliğine oranla. 1'den küçükse kartlar iç içe geçer.")]
    [SerializeField, Range(0.5f, 1.1f)] private float overlap = 0.78f;
    [Tooltip("Savaşta kartın ne kadarı ekranın altında gizli dursun (0.5 = yarısı). Üstüne gelince kart tamamen yukarı kalkar.")]
    [SerializeField, Range(0.1f, 0.8f)] private float hiddenFraction = 0.5f;
    [Tooltip("Kartları elle yukarı (+) / aşağı (-) kaydırır. Oyun açıkken değiştirince anında görünür.")]
    [SerializeField, Range(-300f, 300f)] private float yukseklikAyari = 0f;
    [Tooltip("Seçili / üstüne gelinen kartın altında kalan boşluğun ne kadarı kalsın (0.5 = yarısı, 1 = hepsi).")]
    [SerializeField, Range(0f, 1f)] private float seciliAltBosluk = 0.5f;

    private int lastCount = -1;
    private bool wasInCombat = false;
    private readonly List<CardView> pool = new List<CardView>();
    private bool cleanedInitialChildren = false;
    private List<CardView> activeViews = new List<CardView>();
    private string lastLayoutKey;

    private void Start()
    {
        if (CardManager.Instance != null)
        {
            CardManager.Instance.OnHandChanged += Rebuild;
            Rebuild();
        }
    }

    private void OnDestroy()
    {
        if (CardManager.Instance != null)
            CardManager.Instance.OnHandChanged -= Rebuild;
    }

    /// <summary>
    /// Kartları elle dizer: büyütülmüş kartlar yan yana iç içe geçer (Slay the Spire gibi), el her zaman
    /// ekrana sığar (9 kart dahil). Kavis/eğim ve hover hareketleri CardView'da.
    /// </summary>
    private void LayoutCards(List<CardView> views)
    {
        var rt = container as RectTransform;
        int count = views.Count;
        if (rt == null || count <= 0) return;

        // Yerleşimi biz yapıyoruz; layout grubu kartları düz sıraya geri çekmesin.
        var layout = container.GetComponent<HorizontalLayoutGroup>();
        if (layout != null) layout.enabled = false;

        var canvasRt = rt.GetComponentInParent<Canvas>().rootCanvas.transform as RectTransform;
        // Solda CPU paneli, sağda Turu Bitir butonu var; büyütülmüş el bunların altına girmesin.
        float margin = Mathf.Max(sideMargin, 440f);
        float available = Mathf.Max(400f, canvasRt.rect.width - margin * 2f);
        float cardW = ((RectTransform)cardPrefab.transform).rect.width * cardScale;

        float cardH = ((RectTransform)cardPrefab.transform).rect.height * cardScale;

        // Kartlar ekranın altına yarı gömülü dursun: kart tabanını ekranın alt kenarının
        // (hiddenFraction * kart boyu) kadar altına yerleştir.
        Vector3[] canvasCorners = new Vector3[4];
        canvasRt.GetWorldCorners(canvasCorners);
        float screenBottomLocalY = rt.InverseTransformPoint(canvasCorners[0]).y;
        // Sahnede eski kayıt yüzünden 0 kalmışsa varsayılan yarıyı kullan.
        float hidden = hiddenFraction > 0.01f ? hiddenFraction : 0.5f;
        float cardY = screenBottomLocalY - rt.rect.yMin - cardH * hidden + yukseklikAyari;

        float step = cardW * overlap;
        if (count > 1 && cardW + (count - 1) * step > available)
            step = (available - cardW) / (count - 1);

        rt.sizeDelta = new Vector2(Mathf.Min(available, cardW + (count - 1) * step), rt.sizeDelta.y);

        for (int i = 0; i < count; i++)
        {
            RectTransform crt = (RectTransform)views[i].transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * step, cardY);
            crt.localScale = Vector3.one * cardScale;
            // Hover/seçimde kartın gizli kısmı kadar ekstra yükselsin (kendi yerel biriminde).
            // Seçilince kart; gizli kısmı kadar ve Yukseklik Ayari'nin (1 - seciliAltBosluk) kadarı eksiği ile kalkar,
            // böylece altındaki boşluğun sadece seciliAltBosluk oranı kalır.
            float scale = Mathf.Max(0.01f, cardScale);
            float lift = crt.rect.height * hidden - Mathf.Max(0f, yukseklikAyari) * (1f - seciliAltBosluk) / scale;
            views[i].SetRevealLift(lift);
        }
    }

    private void Rebuild()
    {
        CardManager cm = CardManager.Instance;
        if (cm == null || container == null || cardPrefab == null) return;

        bool inCombat = TurnManager.Instance != null && TurnManager.Instance.IsInCombat();
        if (handRoot != null) handRoot.SetActive(inCombat);
        if (!inCombat)
        {
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] != null) pool[i].gameObject.SetActive(false);
            wasInCombat = false;
            lastCount = -1;
            return;
        }

        if (!cleanedInitialChildren)
        {
            cleanedInitialChildren = true;
            var stray = new List<Transform>();
            foreach (Transform child in container) stray.Add(child);
            foreach (Transform child in stray) { child.SetParent(null, false); Destroy(child.gameObject); }
        }

        List<CardData> validCards = new List<CardData>();
        List<int> handIndices = new List<int>();
        List<CardData> hand = cm.CurrentHand;
        for (int h = 0; h < hand.Count; h++)
        {
            if (hand[h] == null) continue;
            validCards.Add(hand[h]);
            handIndices.Add(h);
        }

        bool enteringCombat = !wasInCombat;
        int prevCount = lastCount;
        wasInCombat = true;
        lastCount = validCards.Count;

        // Havuzdaki yok olmuş referansları temizle
        pool.RemoveAll(v => v == null);
        while (pool.Count < validCards.Count)
            pool.Add(Instantiate(cardPrefab, container));

        var views = new List<CardView>(validCards.Count);
        for (int i = 0; i < validCards.Count; i++)
        {
            CardData card = validCards[i];
            CardView view = pool[i];
            if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
            view.transform.SetSiblingIndex(i);
            bool playIntro = enteringCombat || (prevCount >= 0 && i >= prevCount);
            view.SetHandSlot(i, validCards.Count, playIntro);
            int handIndex = handIndices[i];
            // Sadece tıklanan kopya seçili görünsün; aynı türden diğer kart yerinde kalsın.
            bool selected = cm.PendingCard == card && cm.PendingIndex == handIndex;
            view.Setup(card, cm.CanPlay(card), selected, handIndex);
            views.Add(view);
        }

        for (int i = validCards.Count; i < pool.Count; i++)
            if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);

        activeViews = views;
        LayoutCards(views);
        lastLayoutKey = LayoutKey();
    }

    private string LayoutKey()
    {
        return hiddenFraction + "|" + yukseklikAyari + "|" + seciliAltBosluk + "|" + cardScale + "|" + overlap + "|" + sideMargin + "|" + Screen.width + "x" + Screen.height;
    }

    // Inspector'dan ayar değişince (veya ekran boyutu değişince) kartları anında yeniden diz.
    private void LateUpdate()
    {
        if (activeViews == null || activeViews.Count == 0) return;
        string key = LayoutKey();
        if (key == lastLayoutKey) return;
        lastLayoutKey = key;
        activeViews.RemoveAll(v => v == null || !v.gameObject.activeSelf);
        LayoutCards(activeViews);
    }
}
