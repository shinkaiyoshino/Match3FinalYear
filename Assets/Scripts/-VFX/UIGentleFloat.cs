using UnityEngine;

// Slow, calm idle motion for a UI element (the menu logo): a soft vertical bob and a gentle "breathing" scale,
// both sine-eased so they never snap. Runs on unscaled time so it keeps moving while the game is paused.
public class UIGentleFloat : MonoBehaviour
{
    [Tooltip("Vertical bob, in canvas pixels")]
    [SerializeField] private float m_bobAmplitude = 8f;
    [SerializeField] private float m_bobPeriod = 3.2f;
    [Tooltip("Extra scale at the top of the breath (0.02 = 2%)")]
    [SerializeField] private float m_breathAmount = 0.015f;
    [SerializeField] private float m_breathPeriod = 4.5f;

    private RectTransform m_rect;
    private Vector2 m_basePos;
    private Vector3 m_baseScale;

    void Awake()
    {
        m_rect = transform as RectTransform;
        m_basePos = m_rect != null ? m_rect.anchoredPosition : Vector2.zero;
        m_baseScale = transform.localScale;
    }

    void OnDisable()
    {
        if (m_rect != null)
            m_rect.anchoredPosition = m_basePos;
        transform.localScale = m_baseScale;
    }

    void Update()
    {
        float t = Time.unscaledTime;
        if (m_rect != null && m_bobPeriod > 0f)
            m_rect.anchoredPosition = m_basePos + Vector2.up * Mathf.Sin(t * Mathf.PI * 2f / m_bobPeriod) * m_bobAmplitude;
        if (m_breathPeriod > 0f)
            transform.localScale = m_baseScale * (1f + (Mathf.Sin(t * Mathf.PI * 2f / m_breathPeriod) * 0.5f + 0.5f) * m_breathAmount);
    }
}
