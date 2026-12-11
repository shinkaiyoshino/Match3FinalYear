using DG.Tweening;
using TMPro;
using UnityEngine;

// Floating "+1,800" text shown where gems were cleared. Lives on the ScorePopup prefab (editable font / colours / motion).
public class ScorePopup : MonoBehaviour
{
    [SerializeField] private TextMeshPro m_text;
    [SerializeField] private float m_riseDistance = 1.2f;   // in board cells
    [SerializeField] private float m_duration = 1.0f;
    [SerializeField] private float m_fadeOut = 0.35f;
    [SerializeField] private float m_popScale = 1.15f;
    [Tooltip("Mix of the gem colour into the text colour")]
    [Range(0f, 1f)] [SerializeField] private float m_tintAmount = 0.35f;

    public void Show(int score, Color tint, float cellSize)
    {
        if (m_text == null)
            m_text = GetComponentInChildren<TextMeshPro>();
        if (m_text == null)
        {
            Destroy(gameObject);
            return;
        }
        m_text.text = $"+{score:N0}";
        Color baseColor = m_text.color;
        m_text.color = new Color(Mathf.Lerp(baseColor.r, tint.r, m_tintAmount), Mathf.Lerp(baseColor.g, tint.g, m_tintAmount), Mathf.Lerp(baseColor.b, tint.b, m_tintAmount), 0f);

        Vector3 baseScale = transform.localScale;
        transform.localScale = baseScale * 0.5f;
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Insert(0f, FadeText(1f, 0.15f).SetEase(Ease.OutSine));
        seq.Insert(0f, transform.DOScale(baseScale * m_popScale, 0.22f).SetEase(Ease.OutBack));
        seq.Insert(0.22f, transform.DOScale(baseScale, 0.2f).SetEase(Ease.OutSine));
        seq.Insert(0f, transform.DOMoveY(transform.position.y + m_riseDistance * cellSize, m_duration).SetEase(Ease.OutCubic));
        seq.Insert(m_duration - m_fadeOut, FadeText(0f, m_fadeOut).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(gameObject));
    }

    // TextMeshPro (3D) has no DOFade shortcut in free DOTween
    Tween FadeText(float alpha, float duration)
    {
        return DOTween.ToAlpha(() => m_text.color, c => m_text.color = c, alpha, duration);
    }
}
