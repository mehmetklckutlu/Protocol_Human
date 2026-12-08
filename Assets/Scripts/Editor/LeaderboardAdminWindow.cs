using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Unity Editor içinde PlayerPrefs skor tablosu kayıtlarını tek tek düzenleme, silme veya temizleme aracı.
/// Menü: Protocol Human > Skor Tablosu Yönetimi
/// </summary>
public class LeaderboardAdminWindow : EditorWindow
{
    private Vector2 scroll;
    private readonly Dictionary<long, (string name, float time)> drafts = new Dictionary<long, (string, float)>();

    [MenuItem("Protocol Human/Skor Tablosu Yönetimi")]
    public static void Open()
    {
        LeaderboardAdminWindow w = GetWindow<LeaderboardAdminWindow>("Skor Tablosu Admin");
        w.minSize = new Vector2(560f, 340f);
        w.Reload();
    }

    private void OnEnable() => Reload();
    private void OnFocus() => Reload();

    private void Reload()
    {
        Leaderboard.ReloadFromPrefs();
        drafts.Clear();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Skor Tablosu Yönetimi (Admin)", EditorStyles.boldLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Yenile", EditorStyles.toolbarButton, GUILayout.Width(72)))
            Reload();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            "Kayıtları buradan tek tek düzenleyip silebilirsin. Oyun içindeyken Tüm Sıralama penceresinde " +
            "Ctrl + Shift + A tuşlarıyla da Admin Modunu açabilirsin.",
            MessageType.Info);

        IReadOnlyList<Leaderboard.Entry> entries = Leaderboard.Entries;

        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (entries.Count == 0)
        {
            EditorGUILayout.Space(16);
            EditorGUILayout.LabelField("Skor tablosunda henüz kayıt yok.", EditorStyles.centeredGreyMiniLabel);
        }
        else
        {
            // Tablo başlığı
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("#", EditorStyles.miniBoldLabel, GUILayout.Width(28));
            GUILayout.Label("İsim", EditorStyles.miniBoldLabel, GUILayout.Width(170));
            GUILayout.Label("Süre (sn)", EditorStyles.miniBoldLabel, GUILayout.Width(85));
            GUILayout.Label("Biçim", EditorStyles.miniBoldLabel, GUILayout.Width(65));
            GUILayout.Label("Tarih", EditorStyles.miniBoldLabel, GUILayout.Width(80));
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            for (int i = 0; i < entries.Count; i++)
            {
                Leaderboard.Entry e = entries[i];
                if (!drafts.TryGetValue(e.id, out var d))
                {
                    d = (e.name, e.time);
                    drafts[e.id] = d;
                }

                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                GUILayout.Label("#" + (i + 1), EditorStyles.boldLabel, GUILayout.Width(28));

                string newName = EditorGUILayout.TextField(d.name, GUILayout.Width(170));
                float newTime = EditorGUILayout.FloatField(d.time, GUILayout.Width(85));
                if (newName != d.name || !Mathf.Approximately(newTime, d.time))
                    drafts[e.id] = (newName, Mathf.Max(0.1f, newTime));

                GUILayout.Label(RunTimer.Format(newTime), GUILayout.Width(65));
                GUILayout.Label(e.date ?? "", GUILayout.Width(80));
                GUILayout.FlexibleSpace();

                bool dirty = newName != e.name || !Mathf.Approximately(newTime, e.time);
                EditorGUI.BeginDisabledGroup(!dirty);
                if (GUILayout.Button("Kaydet", GUILayout.Width(60)))
                {
                    Leaderboard.UpdateEntry(e.id, newName, newTime);
                    drafts.Remove(e.id);
                    GUI.FocusControl(null);
                    GUIUtility.ExitGUI();
                }
                EditorGUI.EndDisabledGroup();

                Color prevBg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(1f, 0.45f, 0.45f);
                if (GUILayout.Button("Sil", GUILayout.Width(46)))
                {
                    Leaderboard.Remove(e.id);
                    drafts.Remove(e.id);
                    GUI.backgroundColor = prevBg;
                    GUI.FocusControl(null);
                    GUIUtility.ExitGUI();
                }
                GUI.backgroundColor = prevBg;
                EditorGUILayout.EndHorizontal();
            }
        }
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label($"Toplam: {entries.Count} / {Leaderboard.MaxEntries} kayıt", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        EditorGUI.BeginDisabledGroup(entries.Count == 0);
        Color old = GUI.backgroundColor;
        GUI.backgroundColor = new Color(1f, 0.42f, 0.42f);
        if (GUILayout.Button("Tümünü Temizle", GUILayout.Width(140), GUILayout.Height(26)))
        {
            if (EditorUtility.DisplayDialog("Skor Tablosunu Temizle",
                "Tüm skor kayıtları kalıcı olarak silinecek. Emin misin?", "Evet, Sil", "Vazgeç"))
            {
                Leaderboard.Clear();
                drafts.Clear();
            }
        }
        GUI.backgroundColor = old;
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space(4);
    }
}
