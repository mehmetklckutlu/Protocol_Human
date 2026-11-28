using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// MainLevel'da henüz "Protocol Human > Asansör > MainLevel Başlangıç Odasını Kur" çalıştırılmadıysa
/// yedek uyarı yazar; başlangıç odası Tilemap ile birlikte Editor menüsünden tek tıkla kurulur.
/// </summary>
public class StartAreaElevatorBootstrap : MonoBehaviour
{
    private const string TargetScene = "MainLevel";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CheckScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => CheckScene(scene);

    private static void CheckScene(Scene scene)
    {
        if (scene.name != TargetScene) return;
        if (FindFirstObjectByType<ArrivalElevator>() != null && FindFirstObjectByType<ExitElevator>() != null) return;
        Debug.LogWarning("[Asansör] Başlangıç odası henüz kurulmamış. Unity üst menüsünden 'Protocol Human > Asansör > MainLevel Başlangıç Odasını Kur' çalıştır.");
    }
}
