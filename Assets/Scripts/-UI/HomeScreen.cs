using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Home screen (main menu) controller: bottom tab bar + sliding pages over a fixed background, top bar shortcuts,
// settings button and locked tabs. Page i sits at anchors (i,0)-(i+1,1) inside the content, so sliding is just
// moving the content by -i * viewport width. Everything is eased, nothing snaps.
public class HomeScreen : MonoBehaviour
{
    [Header("--- Pager")]
    [SerializeField] private RectTransform m_viewport;
    [SerializeField] private RectTransform m_content;
    [Tooltip("In order: Achievement, Shop, Home, Leaderboard, Challenge")]
    [SerializeField] private TabButton[] m_tabs;
    [SerializeField] private int m_homeIndex = 2;
    [SerializeField] private int m_shopIndex = 1;
    [SerializeField] private int m_leaderboardIndex = 3;
    [SerializeField] private float m_slideDuration = 0.45f;
    [Tooltip("Raised tile that glides under the selected tab")]
    [SerializeField] private RectTransform m_selectedHighlight;

    [Header("--- Top bar")]
    [SerializeField] private Button m_coinButton;
    [SerializeField] private Button m_heartButton;
    [SerializeField] private Button m_settingsButton;
    [SerializeField] private SettingsPanel m_settingsPanel;

    [Header("--- Pages")]
    [SerializeField] private LeaderboardPage m_leaderboard;

    [Header("--- Locked tabs")]
    [SerializeField] private TMP_Text m_floatingTextTemplate;
    [SerializeField] private string m_lockedMessage = "Coming soon";

    private int m_current = -1;
    private Tween m_slide;

    void Awake()
    {
        for (int i = 0; i < m_tabs.Length; i++)
        {
            int index = i;
            if (m_tabs[i] != null)
                m_tabs[i].Button.onClick.AddListener(() => OnTabClicked(index));
        }
        if (m_coinButton != null) m_coinButton.onClick.AddListener(() => SelectTab(m_shopIndex, true));
        if (m_heartButton != null) m_heartButton.onClick.AddListener(() => SelectTab(m_shopIndex, true));
        if (m_settingsButton != null && m_settingsPanel != null) m_settingsButton.onClick.AddListener(m_settingsPanel.Open);
    }

    void OnEnable()
    {
        // every time the menu comes back: start on Home with fresh leaderboard data
        Canvas.ForceUpdateCanvases();
        SelectTab(m_homeIndex, false);
        StartCoroutine(SnapNextFrame());
    }

    // the first OnEnable can come before the canvas has laid out the viewport: frame the page again next frame
    System.Collections.IEnumerator SnapNextFrame()
    {
        yield return null;
        SnapToCurrent();
    }

    void OnRectTransformDimensionsChange()
    {
        // keep the current page framed when the screen size / orientation changes
        if (m_current >= 0 && isActiveAndEnabled)
            SnapToCurrent();
    }

    public void OnTabClicked(int index)
    {
        if (index < 0 || index >= m_tabs.Length || m_tabs[index] == null)
            return;
        if (m_tabs[index].Locked)
        {
            m_tabs[index].Nudge();
            FloatingText.Spawn(m_floatingTextTemplate, m_tabs[index].Rect, m_lockedMessage);
            return;
        }
        SelectTab(index, true);
    }

    public void SelectTab(int index, bool animate)
    {
        if (index < 0 || index >= m_tabs.Length)
            return;
        bool changed = index != m_current;
        m_current = index;
        if (index == m_leaderboardIndex && m_leaderboard != null)
            m_leaderboard.Refresh();

        for (int i = 0; i < m_tabs.Length; i++)
            if (m_tabs[i] != null)
                m_tabs[i].SetSelected(i == index, animate && changed);

        float width = m_viewport != null ? m_viewport.rect.width : 0f;
        Vector2 target = new Vector2(-index * width, 0f);
        m_slide?.Kill();
        if (m_content != null)
        {
            if (animate && changed)
                m_slide = m_content.DOAnchorPos(target, m_slideDuration).SetEase(Ease.InOutCubic).SetUpdate(true);
            else
                m_content.anchoredPosition = target;
        }
        MoveHighlight(animate && changed);
    }

    void SnapToCurrent()
    {
        m_slide?.Kill();
        if (m_content != null && m_viewport != null)
            m_content.anchoredPosition = new Vector2(-m_current * m_viewport.rect.width, 0f);
        MoveHighlight(false);
    }

    void MoveHighlight(bool animate)
    {
        if (m_selectedHighlight == null || m_current < 0 || m_tabs[m_current] == null)
            return;
        RectTransform tab = m_tabs[m_current].Rect;
        // the highlight shares the tab's parent: copy the tab's horizontal anchors (eased)
        Vector2 min = new Vector2(tab.anchorMin.x, m_selectedHighlight.anchorMin.y);
        Vector2 max = new Vector2(tab.anchorMax.x, m_selectedHighlight.anchorMax.y);
        m_selectedHighlight.DOKill();
        if (animate)
        {
            DOTween.To(() => m_selectedHighlight.anchorMin, v => m_selectedHighlight.anchorMin = v, min, m_slideDuration).SetEase(Ease.InOutCubic).SetUpdate(true).SetTarget(m_selectedHighlight);
            DOTween.To(() => m_selectedHighlight.anchorMax, v => m_selectedHighlight.anchorMax = v, max, m_slideDuration).SetEase(Ease.InOutCubic).SetUpdate(true).SetTarget(m_selectedHighlight);
        }
        else
        {
            m_selectedHighlight.anchorMin = min;
            m_selectedHighlight.anchorMax = max;
        }
    }
}
