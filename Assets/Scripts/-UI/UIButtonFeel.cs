using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

// Soft press feedback for any button: dips a little while held, springs back on release (eased, unscaled time).
public class UIButtonFeel : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    [SerializeField] private float m_pressedScale = 0.93f;
    [SerializeField] private float m_downDuration = 0.08f;
    [SerializeField] private float m_upDuration = 0.25f;

    private Vector3 m_baseScale = Vector3.one;
    private bool m_pressed;

    void Awake()
    {
        m_baseScale = transform.localScale;
    }

    void OnDisable()
    {
        transform.DOKill();
        transform.localScale = m_baseScale;
        m_pressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        m_pressed = true;
        transform.DOKill();
        transform.DOScale(m_baseScale * m_pressedScale, m_downDuration).SetEase(Ease.OutQuad).SetUpdate(true);
    }

    public void OnPointerUp(PointerEventData eventData) => Release();
    public void OnPointerExit(PointerEventData eventData) => Release();

    void Release()
    {
        if (!m_pressed)
            return;
        m_pressed = false;
        transform.DOKill();
        transform.DOScale(m_baseScale, m_upDuration).SetEase(Ease.OutBack, 2f).SetUpdate(true);
    }
}
