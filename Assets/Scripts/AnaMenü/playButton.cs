using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public enum MenuButtonType { Oyna, Cikis, Ayarlar, Protocol }

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class playButton : MonoBehaviour
{
    [Header("Buton")]
    public MenuButtonType buttonType = MenuButtonType.Oyna;
    [Tooltip("Oyna butonu bu sahneyi açar. Bulunamazsa Build Settings'teki 1 numaralı sahne açılır.")]
    public string sceneToLoad = "Tutorial";

    [Header("Fare Üstündeyken")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private Color hoverColor = new Color(0.75f, 1f, 1f, 1f);
    [SerializeField] private float pressedScale = 0.95f;

    private SpriteRenderer sr;
    private Camera cam;
    private Vector3 baseScale;
    private Color baseColor;
    private bool pressed;
    private bool wasHover;

    private void OnEnable()
    {
        ApplyUnifiedSprite();
    }

    private void Awake()
    {
        ApplyUnifiedSprite();
        baseScale = transform.localScale;
        if (sr != null) baseColor = sr.color;
    }

    public void ApplyUnifiedSprite()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;
        // OYNA, AYARLAR, PROTOCOL ve ÇIKIŞ butonlarının hepsi aynı piksel yazı tipi ve çerçeveyi kullanır.
        sr.sprite = MainMenuExtras.GetButtonSprite(buttonType);
        if (sr.sortingOrder < 1) sr.sortingOrder = 1;
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        bool blocked = SettingsMenu.IsOpen || PlayerNamePromptUI.IsOpen || Leaderboard.IsOverlayOpen || ProtocolInfoUI.IsOpen
                       || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
        bool hover = !blocked && IsMouseOver();
        if (hover && !wasHover) Sfx.Play("ui_hover", 0.5f);
        wasHover = hover;

        if (hover && Input.GetMouseButtonDown(0)) pressed = true;

        if (Input.GetMouseButtonUp(0))
        {
            if (pressed && hover) Click();
            pressed = false;
        }

        float s = hover ? (pressed ? pressedScale : hoverScale) : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * s, Time.unscaledDeltaTime * 15f);
        sr.color = hover ? hoverColor : baseColor;
    }

    private bool IsMouseOver()
    {
        Vector3 mp = Input.mousePosition;
        mp.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(mp);
        Bounds b = sr.bounds;
        world.z = b.center.z;
        return b.Contains(world);
    }

    private void Click()
    {
        Sfx.Play("ui_click", 0.7f);
        if (buttonType == MenuButtonType.Oyna) PlayerNamePromptUI.Show(PlayGame);
        else if (buttonType == MenuButtonType.Ayarlar) SettingsMenu.Toggle();
        else if (buttonType == MenuButtonType.Protocol) ProtocolInfoUI.Show();
        else ExitGame();
    }

    public void PlayGame()
    {
        if (!string.IsNullOrEmpty(sceneToLoad) && Application.CanStreamedLevelBeLoaded(sceneToLoad))
            SceneManager.LoadScene(sceneToLoad);
        else
            SceneManager.LoadScene(1);
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
