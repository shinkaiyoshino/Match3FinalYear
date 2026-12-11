using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One tab of the home screen's bottom bar. Selected: icon grows and lifts, label fades in. Locked: padlock badge.
[RequireComponent(typeof(Button))]
public class TabButton : MonoBehaviour
{
    [SerializeField] private RectTransform m_icon;
    [SerializeField] private TMP_Text m_label;
    [SerializeField] private GameObject m_lockBadge;
    [SerializeField] private bool m_locked;
    [SerializeField] private float m_selectedScale = 1.22f;
    [SerializeField] private float m_selectedLift = 26f;
    [SerializeField] private float m_duration = 0.3f;

    public bool Locked => m_locked;
    private Button m_button;
    // looked up on first use: HomeScreen.Awake can run before this tab's Awake
    public Button Button => m_button != null ? m_button : (m_button = GetComponent<Button>());
    public RectTransform Rect => (RectTransform)transform;

    private Vector2 m_iconBasePos;
    private bool m_init;

    void Awake() => Init();

    void Init()
    {
        if (m_init) return;
        m_init = true;
        if (m_icon != null) m_iconBasePos = m_icon.anchoredPosition;
        if (m_lockBadge != null) m_lockBadge.SetActive(m_locked);
    }

    public void SetSelected(bool selected, bool animate)
    {
        Init();
        float d = animate ? m_duration : 0f;
        if (m_icon != null)
        {
            m_icon.DOKill();
            Vector3 scale = Vector3.one * (selected ? m_selectedScale : 1f);
            Vector2 pos = m_iconBasePos + (selected ? Vector2.up * m_selectedLift : Vector2.zero);
            if (d > 0f)
            {
                m_icon.DOScale(scale, d).SetEase(selected ? Ease.OutBack : Ease.OutSine).SetUpdate(true);
                m_icon.DOAnchorPos(pos, d).SetEase(Ease.OutCubic).SetUpdate(true);
            }
            else { m_icon.localScale = scale; m_icon.anchoredPosition = pos; }
        }
        if (m_label != null)
        {
            m_label.DOKill();
            float a = selected ? 1f : 0f;
            if (d > 0f) DOTween.To(() => m_label.alpha, v => m_label.alpha = v, a, d * 0.8f).SetEase(Ease.OutSine).SetUpdate(true).SetTarget(m_label);
            else m_label.alpha = a;
        }
    }

    // Small "no" wiggle used when a locked tab is tapped
    public void Nudge()
    {
        if (m_icon == null) return;
        m_icon.DOKill(true);
        m_icon.DOPunchRotation(new Vector3(0, 0, 12f), 0.35f, 8, 0.6f).SetUpdate(true);
    }
}
