using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "How to play" guide: a popup with a title, a picture and one short line of text per page, a Next button to go to
// the next page ("Let's play!" on the last one) and page dots. Shown when a level with showGuide starts (Level 1);
// the board waits until it is closed. Pages (title / picture / text) are edited in the Inspector.
public class GuidePanel : MonoBehaviour
{
    [System.Serializable]
    public class Page
    {
        public string title;
        public Sprite image;
        [TextArea(2, 4)] public string text;
    }

    [SerializeField] private List<Page> m_pages = new List<Page>();

    [Header("--- Parts")]
    [SerializeField] private CanvasGroup m_group;
    [SerializeField] private RectTransform m_panel;
    [Tooltip("Title, picture and text: fades / slides when the page changes")]
    [SerializeField] private CanvasGroup m_content;
    [SerializeField] private TMP_Text m_title;
    [Tooltip("On the title text (it stays on the ribbon): fades out / in when the page changes")]
    [SerializeField] private CanvasGroup m_titleGroup;
    [SerializeField] private Image m_image;
    [SerializeField] private TMP_Text m_text;
    [SerializeField] private Button m_nextButton;
    [SerializeField] private TMP_Text m_nextLabel;
    [Tooltip("Optional: closes the guide at any page")]
    [SerializeField] private Button m_closeButton;
    [Tooltip("One dot is made per page from this template (inactive child of the dots row)")]
    [SerializeField] private Image m_dotTemplate;

    [Header("--- Look")]
    [SerializeField] private string m_nextText = "Next";
    [SerializeField] private string m_lastText = "Let's play!";
    [SerializeField] private Color m_dotOn = new Color(0.82f, 0.2f, 0.22f, 1f);
    [SerializeField] private Color m_dotOff = new Color(0.55f, 0.45f, 0.38f, 0.45f);
    [SerializeField] private float m_pageSlide = 60f;

    private readonly List<Image> m_dots = new List<Image>();
    private int m_index;
    private bool m_isOpen;
    private bool m_turning;
    private Vector2 m_contentBasePos;

    public bool IsOpen => m_isOpen;
    public int PageCount => m_pages.Count;

    void Awake()
    {
        if (m_nextButton != null) m_nextButton.onClick.AddListener(OnNext);
        if (m_closeButton != null) m_closeButton.onClick.AddListener(Close);
        if (m_content != null) m_contentBasePos = ((RectTransform)m_content.transform).anchoredPosition;
    }

    // Opens on the first page and waits until the player closes the guide
    public IEnumerator IEShow()
    {
        if (m_pages.Count == 0)
            yield break;
        Open();
        while (m_isOpen)
            yield return null;
    }

    public void Open()
    {
        BuildDots();
        m_turning = false;
        m_index = 0;
        ApplyPage(0);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        m_isOpen = true;
        m_group.DOKill();
        m_panel.DOKill();
        m_group.alpha = 0f;
        m_group.interactable = true;
        m_group.blocksRaycasts = true;
        m_panel.localScale = Vector3.one * 0.85f;
        m_group.DOFade(1f, 0.3f).SetEase(Ease.OutSine).SetUpdate(true);
        m_panel.DOScale(1f, 0.42f).SetEase(Ease.OutBack, 1.2f).SetUpdate(true);
    }

    public void Close()
    {
        if (!m_isOpen)
            return;
        m_group.DOKill();
        m_panel.DOKill();
        m_group.interactable = false;
        m_group.blocksRaycasts = false;
        m_group.DOFade(0f, 0.25f).SetEase(Ease.InQuad).SetUpdate(true);
        m_panel.DOScale(0.92f, 0.25f).SetEase(Ease.InQuad).SetUpdate(true)
            .OnComplete(() =>
            {
                gameObject.SetActive(false);
                m_panel.localScale = Vector3.one;
                m_isOpen = false;
            });
    }

    void OnNext()
    {
        if (m_turning)
            return;
        if (m_index >= m_pages.Count - 1)
        {
            Close();
            return;
        }
        TurnTo(m_index + 1);
    }

    // Current page slides out to the left and fades, the next one slides in from the right
    void TurnTo(int index)
    {
        m_turning = true;
        var rt = (RectTransform)m_content.transform;
        m_content.DOKill();
        rt.DOKill();
        Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        seq.Append(m_content.DOFade(0f, 0.16f).SetEase(Ease.InSine));
        seq.Join(rt.DOAnchorPos(m_contentBasePos + Vector2.left * m_pageSlide, 0.16f).SetEase(Ease.InSine));
        if (m_titleGroup != null) seq.Join(m_titleGroup.DOFade(0f, 0.16f).SetEase(Ease.InSine));
        seq.AppendCallback(() =>
        {
            m_index = index;
            ApplyPage(index);
            rt.anchoredPosition = m_contentBasePos + Vector2.right * m_pageSlide;
        });
        seq.Append(m_content.DOFade(1f, 0.22f).SetEase(Ease.OutSine));
        seq.Join(rt.DOAnchorPos(m_contentBasePos, 0.26f).SetEase(Ease.OutCubic));
        if (m_titleGroup != null) seq.Join(m_titleGroup.DOFade(1f, 0.22f).SetEase(Ease.OutSine));
        seq.OnComplete(() => m_turning = false);
    }

    void ApplyPage(int index)
    {
        Page p = m_pages[index];
        if (m_title != null) m_title.text = p.title;
        if (m_text != null) m_text.text = p.text;
        if (m_image != null)
        {
            m_image.sprite = p.image;
            m_image.enabled = p.image != null;
        }
        if (m_nextLabel != null)
            m_nextLabel.text = index >= m_pages.Count - 1 ? m_lastText : m_nextText;
        for (int i = 0; i < m_dots.Count; i++)
        {
            Image d = m_dots[i];
            d.DOKill();
            d.DOColor(i == index ? m_dotOn : m_dotOff, 0.2f).SetUpdate(true).SetLink(d.gameObject);
            d.rectTransform.DOScale(i == index ? 1.25f : 1f, 0.2f).SetEase(Ease.OutSine).SetUpdate(true).SetLink(d.gameObject);
        }
        if (m_content != null && !m_turning)
        {
            m_content.alpha = 1f;
            if (m_titleGroup != null) m_titleGroup.alpha = 1f;
            ((RectTransform)m_content.transform).anchoredPosition = m_contentBasePos;
        }
    }

    void BuildDots()
    {
        if (m_dotTemplate == null || m_dots.Count == m_pages.Count)
            return;
        foreach (var d in m_dots)
            if (d != null) Destroy(d.gameObject);
        m_dots.Clear();
        for (int i = 0; i < m_pages.Count; i++)
        {
            Image d = Instantiate(m_dotTemplate, m_dotTemplate.transform.parent);
            d.name = "Dot" + (i + 1);
            d.gameObject.SetActive(true);
            d.color = m_dotOff;
            m_dots.Add(d);
        }
    }
}
