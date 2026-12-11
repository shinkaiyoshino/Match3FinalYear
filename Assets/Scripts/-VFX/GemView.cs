using DG.Tweening;
using UnityEngine;

// The look of one gem on the board (root of GemPrefab). All visual changes are eased:
// appear, select pulse, special overlay, merge, clear, landing squash.
// References are filled by Tools > Match3 > Setup Xmas Polish; missing children are created at runtime.
public class GemView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer m_sprite;
    [Tooltip("Special-gem art drawn over the gem (stripes / gift ribbon / snowflake)")]
    [SerializeField] private SpriteRenderer m_overlay;
    [Tooltip("Soft frame shown when the gem is selected or hinted")]
    [SerializeField] private SpriteRenderer m_frame;
    [Tooltip("Particles released when the gem is cleared (child, inactive in the prefab)")]
    [SerializeField] private GameObject m_destroyParticles;
    [SerializeField] private int m_baseSortingOrder = 0;

    public GemScriptableObj Gem { get; private set; }
    public GemSpecialType Special { get; private set; }
    public Transform Visual => m_sprite.transform;
    public SpriteRenderer SpriteRenderer => m_sprite;

    private Vector3 m_visualBaseScale = Vector3.one;
    private Match3VfxConfig m_vfx;
    private Tween m_selectTween;
    private Tween m_pulseTween;
    private Sequence m_hintSequence;

    void Awake()
    {
        EnsureRefs();
    }

    public void EnsureRefs()
    {
        if (m_sprite == null)
        {
            Transform s = transform.Find("sprite");
            if (s != null) m_sprite = s.GetComponent<SpriteRenderer>();
        }
        if (m_destroyParticles == null)
        {
            Transform p = transform.Find("destroyParticles");
            if (p != null) m_destroyParticles = p.gameObject;
        }
        if (m_overlay == null && m_sprite != null)
            m_overlay = CreateChildRenderer("overlay", 1);
        if (m_frame == null && m_sprite != null)
            m_frame = CreateChildRenderer("frame", -1);
        m_visualBaseScale = Vector3.one;
        ApplySorting();
    }

    SpriteRenderer CreateChildRenderer(string childName, int orderOffset)
    {
        Transform existing = m_sprite.transform.Find(childName);
        if (existing != null)
            return existing.GetComponent<SpriteRenderer>();
        var go = new GameObject(childName);
        go.transform.SetParent(m_sprite.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = m_sprite.sortingLayerID;
        sr.color = new Color(1, 1, 1, 0);
        return sr;
    }

    void ApplySorting()
    {
        if (m_sprite == null) return;
        m_sprite.sortingOrder = m_baseSortingOrder;
        if (m_overlay != null) { m_overlay.sortingLayerID = m_sprite.sortingLayerID; m_overlay.sortingOrder = m_baseSortingOrder + 1; }
        if (m_frame != null) { m_frame.sortingLayerID = m_sprite.sortingLayerID; m_frame.sortingOrder = m_baseSortingOrder - 1; }
    }

    // Gems in motion draw above resting gems
    public void SetLifted(bool lifted)
    {
        int order = m_baseSortingOrder + (lifted ? 4 : 0);
        m_sprite.sortingOrder = order;
        if (m_overlay != null) m_overlay.sortingOrder = order + 1;
        if (m_frame != null) m_frame.sortingOrder = order - 1;
    }

    //------------------------------------------------------------------
    // Content
    //------------------------------------------------------------------
    public void Setup(GemScriptableObj gem, GemSpecialType special, Match3VfxConfig vfx)
    {
        EnsureRefs();
        m_vfx = vfx;
        Gem = gem;
        name = gem != null ? $"Gem: {gem.gemName}" : "Gem: -";
        ApplySpecialImmediate(special, vfx);
        if (m_frame != null)
        {
            m_frame.sprite = vfx != null ? vfx.selectionFrame : null;
            m_frame.color = new Color(1, 1, 1, 0);
        }
    }

    void ApplySpecialImmediate(GemSpecialType special, Match3VfxConfig vfx)
    {
        Special = special;
        bool isColorBomb = special == GemSpecialType.BombClearSameGem;
        m_sprite.sprite = isColorBomb && vfx != null && vfx.colorBombSprite != null ? vfx.colorBombSprite : (Gem != null ? Gem.sprite : null);
        Sprite overlay = vfx != null ? vfx.GetOverlay(special) : null;
        if (m_overlay != null)
        {
            m_overlay.sprite = overlay;
            m_overlay.transform.localRotation = (special == GemSpecialType.BombVertical && vfx != null && vfx.lineVerticalOverlay == null)
                ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
            m_overlay.color = new Color(1, 1, 1, overlay != null ? 1f : 0f);
        }
        StartSpecialPulse(vfx);
    }

    // Turns this gem into a special with a soft "charge up" (shrink a little, swap art, spring back)
    public Tween MorphToSpecial(GemSpecialType special, Match3VfxConfig vfx, float duration = 0.35f)
    {
        m_vfx = vfx;
        KillVisualTweens();
        Visual.localScale = m_visualBaseScale;
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Append(Visual.DOScale(m_visualBaseScale * 0.82f, duration * 0.35f).SetEase(Ease.InQuad));
        seq.AppendCallback(() =>
        {
            ApplySpecialImmediate(special, vfx);
            if (m_overlay != null && m_overlay.sprite != null)
            {
                m_overlay.color = new Color(1, 1, 1, 0);
                m_overlay.DOFade(1f, duration * 0.5f).SetEase(Ease.OutSine).SetLink(gameObject);
            }
        });
        seq.Append(Visual.DOScale(m_visualBaseScale * 1.12f, duration * 0.4f).SetEase(Ease.OutBack));
        seq.Append(Visual.DOScale(m_visualBaseScale, duration * 0.25f).SetEase(Ease.OutSine));
        return seq;
    }

    void StartSpecialPulse(Match3VfxConfig vfx)
    {
        m_pulseTween?.Kill();
        m_pulseTween = null;
        if (Special == GemSpecialType.None || m_overlay == null || vfx == null || vfx.specialPulsePeriod <= 0f)
            return;
        // Breathing glow on the overlay (sine both ways, no snap back)
        if (m_overlay.sprite != null)
            m_pulseTween = m_overlay.DOFade(0.65f, vfx.specialPulsePeriod * 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
        else // colour bomb: gentle scale breathing
            m_pulseTween = m_sprite.transform.DOScale(m_visualBaseScale * 1.05f, vfx.specialPulsePeriod * 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
    }

    //------------------------------------------------------------------
    // Appear / move
    //------------------------------------------------------------------
    public Tween Appear(float duration, float delay)
    {
        // the special's breathing glow would fight the fade-in over the same alpha / scale: pause it until the gem is in
        m_pulseTween?.Kill();
        m_pulseTween = null;
        Visual.localScale = Vector3.zero;
        SetAlpha(0f);
        Sequence seq = DOTween.Sequence().SetLink(gameObject).SetDelay(delay);
        seq.Join(Visual.DOScale(m_visualBaseScale, duration).SetEase(Ease.OutBack, 1.3f));
        seq.Join(m_sprite.DOFade(1f, duration * 0.6f).SetEase(Ease.OutSine));
        if (m_overlay != null && m_overlay.sprite != null)
            seq.Join(m_overlay.DOFade(1f, duration * 0.6f).SetEase(Ease.OutSine));
        if (Special != GemSpecialType.None)
            seq.AppendCallback(() => StartSpecialPulse(m_vfx));
        return seq;
    }

    public Tween FallTo(Vector3 worldPos, float duration, float delay)
    {
        SetLifted(true);
        Sequence seq = DOTween.Sequence().SetLink(gameObject).SetDelay(delay);
        seq.Append(transform.DOMove(worldPos, duration).SetEase(Ease.InQuad));
        // landing: small squash and an eased recovery
        seq.Append(Visual.DOScale(new Vector3(m_visualBaseScale.x * 1.08f, m_visualBaseScale.y * 0.9f, 1f), 0.07f).SetEase(Ease.OutQuad));
        seq.Append(Visual.DOScale(m_visualBaseScale, 0.16f).SetEase(Ease.OutBack));
        seq.OnComplete(() => SetLifted(false));
        return seq;
    }

    public Tween MoveTo(Vector3 worldPos, float duration, Ease ease = Ease.InOutSine)
    {
        return transform.DOMove(worldPos, duration).SetEase(ease).SetLink(gameObject);
    }

    //------------------------------------------------------------------
    // Selection / hint
    //------------------------------------------------------------------
    public void SetSelected(bool selected, Match3VfxConfig vfx)
    {
        m_selectTween?.Kill();
        Visual.DOKill();
        if (m_frame != null) m_frame.DOKill();
        if (selected)
        {
            // pop up, then breathe gently while held (the loop is its own tween: endless loops can't live inside a Sequence)
            m_selectTween = Visual.DOScale(m_visualBaseScale * 1.1f, 0.18f).SetEase(Ease.OutBack).SetLink(gameObject)
                .OnComplete(() => m_selectTween = Visual.DOScale(m_visualBaseScale * 1.04f, 0.6f)
                    .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject));
            if (m_frame != null && m_frame.sprite != null)
            {
                Color c = vfx != null ? vfx.selectionColor : Color.white;
                m_frame.color = new Color(c.r, c.g, c.b, 0f);
                m_frame.DOFade(c.a, 0.2f).SetEase(Ease.OutSine).SetLink(gameObject);
            }
        }
        else
        {
            m_selectTween = Visual.DOScale(m_visualBaseScale, 0.18f).SetEase(Ease.OutSine).SetLink(gameObject)
                .OnComplete(() => StartSpecialPulse(m_vfx));
            if (m_frame != null)
                m_frame.DOFade(0f, 0.18f).SetEase(Ease.InQuad).SetLink(gameObject);
        }
    }

    // Gentle nudge toward the neighbour it can swap with (repeats until StopHint)
    public void StartHint(Vector3 worldDirection, float distance, Match3VfxConfig vfx)
    {
        StopHint();
        Vector3 localOffset = transform.InverseTransformVector(worldDirection.normalized * distance);
        Vector3 basePos = Visual.localPosition;
        m_hintSequence = DOTween.Sequence().SetLink(gameObject);
        m_hintSequence.Append(Visual.DOLocalMove(basePos + localOffset, 0.35f).SetEase(Ease.InOutSine));
        m_hintSequence.Append(Visual.DOLocalMove(basePos, 0.35f).SetEase(Ease.InOutSine));
        m_hintSequence.Append(Visual.DOLocalMove(basePos + localOffset, 0.35f).SetEase(Ease.InOutSine));
        m_hintSequence.Append(Visual.DOLocalMove(basePos, 0.35f).SetEase(Ease.InOutSine));
        m_hintSequence.AppendInterval(1.4f);
        m_hintSequence.SetLoops(-1);
        m_hintBasePos = basePos;
        if (m_frame != null && m_frame.sprite != null)
        {
            Color c = vfx != null ? vfx.hintColor : Color.white;
            m_frame.color = new Color(c.r, c.g, c.b, 0f);
            m_frame.DOFade(c.a, 0.6f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
        }
    }
    private Vector3 m_hintBasePos;
    private bool HintActive => m_hintSequence != null && m_hintSequence.IsActive();

    public void StopHint()
    {
        if (!HintActive)
            return;
        m_hintSequence.Kill();
        m_hintSequence = null;
        Visual.DOLocalMove(m_hintBasePos, 0.2f).SetEase(Ease.OutSine).SetLink(gameObject);
        if (m_frame != null)
        {
            m_frame.DOKill();
            m_frame.DOFade(0f, 0.2f).SetEase(Ease.InQuad).SetLink(gameObject);
        }
    }

    //------------------------------------------------------------------
    // Charge (anticipation before a special fires)
    //------------------------------------------------------------------
    public Tween PlayCharge(float duration)
    {
        KillVisualTweens();
        StopHint();
        SetLifted(true);
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        seq.Join(Visual.DOScale(m_visualBaseScale * 1.28f, duration).SetEase(Ease.OutQuad));
        seq.Join(m_sprite.DOColor(new Color(1.8f, 1.8f, 1.8f, 1f), duration).SetEase(Ease.OutQuad));
        seq.Join(Visual.DOPunchRotation(new Vector3(0, 0, 9f), duration, 6, 0.5f));
        if (m_overlay != null && m_overlay.sprite != null)
            seq.Join(m_overlay.DOFade(1f, duration * 0.5f));
        return seq;
    }

    //------------------------------------------------------------------
    // Clear
    //------------------------------------------------------------------
    // Squash, then shrink + fade, release the authored particles, destroy at the end of the tween
    public Tween PlayClear(float duration, float delay, Transform particleParent, bool flash = true)
    {
        KillVisualTweens();
        StopHint();
        Sequence seq = DOTween.Sequence().SetLink(gameObject).SetDelay(delay);
        seq.Append(Visual.DOScale(m_visualBaseScale * 1.15f, duration * 0.3f).SetEase(Ease.OutQuad));
        if (flash) // brief brighten as it pops (colour above 1 lifts the gem towards white)
            seq.Join(m_sprite.DOColor(new Color(1.7f, 1.7f, 1.7f, 1f), duration * 0.3f).SetEase(Ease.OutQuad));
        seq.AppendCallback(() => ReleaseParticles(particleParent));
        seq.Append(Visual.DOScale(m_visualBaseScale * 0.2f, duration * 0.7f).SetEase(Ease.InBack));
        seq.Join(m_sprite.DOFade(0f, duration * 0.7f).SetEase(Ease.InQuad));
        if (m_overlay != null)
            seq.Join(m_overlay.DOFade(0f, duration * 0.5f).SetEase(Ease.InQuad));
        if (m_frame != null)
            seq.Join(m_frame.DOFade(0f, duration * 0.4f));
        seq.OnComplete(() => Destroy(gameObject));
        return seq;
    }

    // Slide into a merge point (match-4/5/L/T/square forming a special), fading on the way
    public Tween PlayMergeInto(Vector3 worldPos, float duration, float delay)
    {
        KillVisualTweens();
        StopHint();
        SetLifted(true);
        Sequence seq = DOTween.Sequence().SetLink(gameObject).SetDelay(delay);
        seq.Join(transform.DOMove(worldPos, duration).SetEase(Ease.InCubic));
        seq.Join(Visual.DOScale(m_visualBaseScale * 0.6f, duration).SetEase(Ease.InQuad));
        seq.Insert(duration * 0.4f, m_sprite.DOFade(0f, duration * 0.6f).SetEase(Ease.InQuad));
        if (m_overlay != null)
            seq.Insert(0f, m_overlay.DOFade(0f, duration * 0.5f));
        seq.OnComplete(() => Destroy(gameObject));
        return seq;
    }

    // Fade out in place (board exit, shuffle)
    public Tween Hide(float duration, float delay, bool destroyAfter)
    {
        KillVisualTweens();
        StopHint();
        Sequence seq = DOTween.Sequence().SetLink(gameObject).SetDelay(delay);
        seq.Join(Visual.DOScale(Vector3.zero, duration).SetEase(Ease.InBack));
        seq.Join(m_sprite.DOFade(0f, duration).SetEase(Ease.InQuad));
        if (m_overlay != null) seq.Join(m_overlay.DOFade(0f, duration * 0.7f));
        if (m_frame != null) seq.Join(m_frame.DOFade(0f, duration * 0.5f));
        if (destroyAfter)
            seq.OnComplete(() => Destroy(gameObject));
        return seq;
    }

    void ReleaseParticles(Transform parent)
    {
        if (m_destroyParticles == null)
            return;
        m_destroyParticles.transform.SetParent(parent, true);
        m_destroyParticles.SetActive(true);
        Destroy(m_destroyParticles, 2.5f);
        m_destroyParticles = null;
    }

    void KillVisualTweens()
    {
        m_selectTween?.Kill();
        m_pulseTween?.Kill();
        m_hintSequence?.Kill();
        m_hintSequence = null;
        Visual.DOKill();
        m_sprite.DOKill();
        if (m_overlay != null) m_overlay.DOKill();
        if (m_frame != null) m_frame.DOKill();
        transform.DOKill();
    }

    void SetAlpha(float a)
    {
        Color c = m_sprite.color; c.a = a; m_sprite.color = c;
        if (m_overlay != null && m_overlay.sprite != null) { c = m_overlay.color; c.a = a; m_overlay.color = c; }
    }
}
