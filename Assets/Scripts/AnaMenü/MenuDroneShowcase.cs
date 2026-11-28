using UnityEngine;

/// <summary>
/// Ana Menü'nün solunda büyük halde bekleyen Ana Drone vitrini.
/// Sağa sola eğilme veya alt halka olmadan kendi normal Idle animasyonunu oynatır;
/// üstüne tıklanınca kısa bir robot sesiyle selam verir.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class MenuDroneShowcase : MonoBehaviour
{
    private Vector3 basePos;
    private Vector3 baseScale;
    private SpriteRenderer sr;
    private Camera cam;
    private float clickPulse;

    private void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        basePos = transform.position;
        baseScale = transform.localScale;
        transform.rotation = Quaternion.identity;
    }

    private void Update()
    {
        if (clickPulse > 0f)
        {
            clickPulse = Mathf.MoveTowards(clickPulse, 0f, Time.unscaledDeltaTime * 3.5f);
            float scaleBoost = 1f + Mathf.Sin(clickPulse * Mathf.PI) * 0.05f;
            transform.localScale = baseScale * scaleBoost;
        }
        else if (transform.localScale != baseScale)
        {
            transform.localScale = baseScale;
        }

        if (!SettingsMenu.IsOpen && Input.GetMouseButtonDown(0) && IsMouseOver())
        {
            clickPulse = 1f;
            Sfx.Voice(1.08f);
        }
    }

    private bool IsMouseOver()
    {
        if (sr == null) return false;
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;

        Vector3 mp = Input.mousePosition;
        mp.z = Mathf.Abs(cam.transform.position.z - transform.position.z);
        Vector3 world = cam.ScreenToWorldPoint(mp);
        Bounds b = sr.bounds;
        world.z = b.center.z;
        return b.Contains(world);
    }
}
