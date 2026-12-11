using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// Mock shop (UI only): heart packs with price buttons. Buttons can be pressed (sound + bounce) but buy nothing.
public class ShopPage : MonoBehaviour
{
    [Tooltip("The pack cards; each card's price button gets the bounce")]
    [SerializeField] private RectTransform[] m_cards;
    [SerializeField] private Button[] m_buyButtons;

    void Awake()
    {
        for (int i = 0; i < m_buyButtons.Length; i++)
        {
            int index = i;
            if (m_buyButtons[i] != null)
                m_buyButtons[i].onClick.AddListener(() => Wiggle(index));
        }
    }

    void OnEnable()
    {
        // cards drift in softly whenever the page becomes active
        for (int i = 0; i < m_cards.Length; i++)
        {
            if (m_cards[i] == null) continue;
            CanvasGroup cg = m_cards[i].GetComponent<CanvasGroup>();
            if (cg == null) cg = m_cards[i].gameObject.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 0f;
            cg.DOFade(1f, 0.3f).SetDelay(0.1f + i * 0.08f).SetEase(Ease.OutSine).SetUpdate(true);
        }
    }

    // purely visual: the card gives a happy little bounce
    void Wiggle(int index)
    {
        if (index >= m_cards.Length || m_cards[index] == null) return;
        RectTransform card = m_cards[index];
        card.DOKill(true);
        card.DOPunchScale(Vector3.one * 0.04f, 0.3f, 6, 0.6f).SetUpdate(true);
    }
}
