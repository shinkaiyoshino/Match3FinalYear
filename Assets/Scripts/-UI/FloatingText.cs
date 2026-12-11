using DG.Tweening;
using TMPro;
using UnityEngine;

// "Coming soon" style text that pops up over a UI element, floats up and fades away.
// Uses an inactive template TMP in the scene (style it in the Inspector).
public static class FloatingText
{
    public static void Spawn(TMP_Text template, RectTransform over, string text, float rise = 90f, float duration = 1.1f)
    {
        if (template == null || over == null)
            return;
        Transform parent = template.transform.parent;
        TMP_Text t = Object.Instantiate(template, parent);
        t.gameObject.SetActive(true);
        t.text = text;
        RectTransform rt = t.rectTransform;
        // start just above the element, kept fully inside the screen (tabs at the edges would cut the text)
        var parentRt = parent as RectTransform;
        Vector2 local = parentRt != null ? (Vector2)parentRt.InverseTransformPoint(over.position) : Vector2.zero;
        float half = t.GetPreferredValues(text).x * 0.5f + 24f;
        if (parentRt != null)
        {
            float limit = Mathf.Max(0f, parentRt.rect.width * 0.5f - half);
            local.x = Mathf.Clamp(local.x, -limit, limit);
        }
        rt.anchoredPosition = local + new Vector2(0f, 90f);
        t.alpha = 0f;
        rt.localScale = Vector3.one * 0.6f;

        Sequence seq = DOTween.Sequence().SetUpdate(true).SetLink(t.gameObject);
        seq.Insert(0f, DOTween.To(() => t.alpha, a => t.alpha = a, 1f, 0.15f).SetEase(Ease.OutSine));
        seq.Insert(0f, rt.DOScale(1.08f, 0.22f).SetEase(Ease.OutBack));
        seq.Insert(0.22f, rt.DOScale(1f, 0.15f).SetEase(Ease.OutSine));
        seq.Insert(0f, rt.DOAnchorPosY(rt.anchoredPosition.y + rise, duration).SetEase(Ease.OutCubic));
        seq.Insert(duration - 0.35f, DOTween.To(() => t.alpha, a => t.alpha = a, 0f, 0.35f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Object.Destroy(t.gameObject));
    }
}
