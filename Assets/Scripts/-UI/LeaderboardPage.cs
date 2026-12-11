using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Leaderboard for the current level. The other players are a fixed, editable list (mock data); the player's row
// shows their real best score on this level (PlayerProgress), ranked among them and highlighted.
public class LeaderboardPage : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public string name;
        public int score;
    }

    [SerializeField] private GameMaster m_gameMaster;
    [SerializeField] private TMP_Text m_subtitle;
    [SerializeField] private string m_subtitleFormat = "{0} - best scores";
    [SerializeField] private RectTransform m_content;
    [Tooltip("Inactive row used as the template for every entry")]
    [SerializeField] private RectTransform m_rowTemplate;
    [SerializeField] private Sprite m_rowNormal;
    [SerializeField] private Sprite m_rowPlayer;
    [Tooltip("Medal sprites for rank 1, 2, 3")]
    [SerializeField] private Sprite[] m_medals;
    [SerializeField] private string m_playerName = "You";
    [SerializeField] private string m_noScoreText = "Play to set a score!";
    [SerializeField] private List<Entry> m_fakePlayers = new List<Entry>
    {
        new Entry { name = "Holly Berry", score = 48600 },
        new Entry { name = "Grandpa Joe", score = 41250 },
        new Entry { name = "Snowy Sue", score = 36900 },
        new Entry { name = "Carol K.", score = 31400 },
        new Entry { name = "Nick North", score = 27750 },
        new Entry { name = "Ivy Rose", score = 22800 },
        new Entry { name = "Jingle Jen", score = 18300 },
        new Entry { name = "Frosty Fred", score = 14100 },
        new Entry { name = "Merry Mae", score = 9600 },
        new Entry { name = "Rudy Reed", score = 6200 },
    };

    private readonly List<RectTransform> m_rows = new List<RectTransform>();

    public void Refresh()
    {
        if (m_content == null || m_rowTemplate == null)
            return;
        string levelKey = m_gameMaster != null ? m_gameMaster.LevelKey : "";
        string levelName = m_gameMaster != null ? m_gameMaster.LevelDisplayName : "";
        if (m_subtitle != null)
            m_subtitle.text = string.Format(m_subtitleFormat, levelName);
        int best = PlayerProgress.GetBestScore(levelKey);

        var list = new List<(string name, int score, bool player)>();
        foreach (var e in m_fakePlayers)
            list.Add((e.name, e.score, false));
        if (best > 0)
            list.Add((m_playerName, best, true));
        list.Sort((a, b) => b.score.CompareTo(a.score));
        if (best <= 0)
            list.Add((m_playerName, 0, true)); // not ranked yet: shown last

        // reuse rows (clear extras) so re-opening never duplicates
        while (m_rows.Count < list.Count)
        {
            RectTransform row = Instantiate(m_rowTemplate, m_content);
            m_rows.Add(row);
        }
        for (int i = 0; i < m_rows.Count; i++)
            m_rows[i].gameObject.SetActive(i < list.Count);

        for (int i = 0; i < list.Count; i++)
        {
            var (name, score, player) = list[i];
            bool ranked = !(player && best <= 0);
            RectTransform row = m_rows[i];
            row.SetSiblingIndex(i);
            Image bg = row.GetComponent<Image>();
            if (bg != null) bg.sprite = player ? m_rowPlayer : m_rowNormal;
            SetText(row, "Rank", ranked ? (i + 1).ToString() : "-");
            Image medal = Find<Image>(row, "Medal");
            if (medal != null)
            {
                bool hasMedal = ranked && i < 3 && m_medals != null && i < m_medals.Length;
                medal.gameObject.SetActive(hasMedal);
                if (hasMedal) medal.sprite = m_medals[i];
                TMP_Text rank = Find<TMP_Text>(row, "Rank");
                if (rank != null) rank.gameObject.SetActive(!hasMedal);
            }
            SetText(row, "Avatar/Initial", string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant());
            SetText(row, "Name", name);
            SetText(row, "Score", ranked ? score.ToString("N0") : m_noScoreText);

            // rows glide in one after another
            CanvasGroup cg = row.GetComponent<CanvasGroup>();
            if (cg == null) cg = row.gameObject.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 0f;
            cg.DOFade(1f, 0.25f).SetDelay(0.05f + i * 0.035f).SetEase(Ease.OutSine).SetUpdate(true);
        }
    }

    static T Find<T>(Transform root, string path) where T : Component
    {
        Transform t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    static void SetText(Transform root, string path, string value)
    {
        TMP_Text t = Find<TMP_Text>(root, path);
        if (t != null) t.text = value;
    }
}
