using DG.Tweening;
using UnityEngine;

// Generic one-shot VFX player put on the root of every VFX prefab (Assets/FX/Prefabs/Match3).
// - plays every child ParticleSystem, tinted with the colour given by the game,
// - fades / scales every child SpriteRenderer in and out with eased tweens (nothing pops),
// - optionally stretches its sprites along local X (beams / rays),
// - stops emitting and lets live particles finish before the object is destroyed.
// All timings are editable on the prefab.
public class FxPlayer : MonoBehaviour
{
    [Header("--- Lifetime")]
    [Tooltip("Seconds until the object is destroyed (<= 0: kept until Release() is called)")]
    [SerializeField] private float m_lifetime = 1.4f;
    [Tooltip("Particles stop emitting this many seconds after Play")]
    [SerializeField] private float m_emitDuration = 0.25f;

    [Header("--- Tint")]
    [SerializeField] private bool m_tintParticles = true;
    [SerializeField] private bool m_tintSprites = true;
    [Tooltip("How much of the game colour is mixed in (0 = keep the authored colour)")]
    [Range(0f, 1f)] [SerializeField] private float m_tintAmount = 0.75f;
    [Tooltip("Particle systems that keep their own colour (e.g. white snow powder)")]
    [SerializeField] private ParticleSystem[] m_untintedParticles;

    [Header("--- Sprite animation")]
    [SerializeField] private SpriteRenderer[] m_sprites;
    [SerializeField] private float m_fadeIn = 0.08f;
    [SerializeField] private float m_hold = 0.06f;
    [SerializeField] private float m_fadeOut = 0.45f;
    [SerializeField] private float m_startScale = 0.5f;
    [SerializeField] private float m_endScale = 1.25f;
    [SerializeField] private Ease m_scaleEase = Ease.OutCubic;

    [Header("--- Stretch (beams / rays)")]
    [SerializeField] private bool m_stretchAlongX = false;
    [Tooltip("Grow from the root towards +X (ray) instead of from the middle (beam)")]
    [SerializeField] private bool m_stretchFromStart = false;
    [SerializeField] private float m_stretchDuration = 0.22f;

    private ParticleSystem[] m_particles;
    private Vector3[] m_spriteBaseScale;
    private Color[] m_spriteBaseColor;
    private Sequence m_sequence;
    private bool m_released;

    void Awake()
    {
        if (m_sprites == null || m_sprites.Length == 0)
            m_sprites = GetComponentsInChildren<SpriteRenderer>(true);
        m_particles = GetComponentsInChildren<ParticleSystem>(true);
        m_spriteBaseScale = new Vector3[m_sprites.Length];
        m_spriteBaseColor = new Color[m_sprites.Length];
        for (int i = 0; i < m_sprites.Length; i++)
        {
            m_spriteBaseScale[i] = m_sprites[i].transform.localScale;
            m_spriteBaseColor[i] = m_sprites[i].color;
            m_sprites[i].color = WithAlpha(m_spriteBaseColor[i], 0f); // invisible until Play
        }
    }

    // length: world length along local X for stretch prefabs (ignored otherwise)
    public FxPlayer Play(Color tint, float length = 0f)
    {
        float lossyX = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        float localLength = length / lossyX;

        foreach (var ps in m_particles)
        {
            if (m_tintParticles && System.Array.IndexOf(m_untintedParticles ?? new ParticleSystem[0], ps) < 0)
            {
                var main = ps.main;
                Color baseColor = main.startColor.color;
                main.startColor = Color.Lerp(baseColor, tint * new Color(1, 1, 1, baseColor.a), m_tintAmount);
            }
            if (m_stretchAlongX && length > 0f)
            {
                var shape = ps.shape;
                if (shape.enabled)
                {
                    Vector3 s = shape.scale;
                    shape.scale = new Vector3(localLength, s.y, s.z);
                    if (m_stretchFromStart)
                        shape.position = new Vector3(localLength * 0.5f, shape.position.y, shape.position.z);
                }
            }
            ps.Play(true);
        }
        if (m_emitDuration > 0f)
            DOVirtual.DelayedCall(m_emitDuration, StopEmitting, false).SetLink(gameObject);

        m_sequence = DOTween.Sequence().SetLink(gameObject);
        for (int i = 0; i < m_sprites.Length; i++)
        {
            SpriteRenderer sr = m_sprites[i];
            FxSpriteAnim anim = sr.GetComponent<FxSpriteAnim>();
            bool tintThis = anim != null ? anim.tint : m_tintSprites;
            Color target = tintThis ? Color.Lerp(m_spriteBaseColor[i], tint * new Color(1, 1, 1, m_spriteBaseColor[i].a), m_tintAmount) : m_spriteBaseColor[i];
            sr.color = WithAlpha(target, 0f);
            Vector3 baseScale = m_spriteBaseScale[i];
            Transform t = sr.transform;

            float delay = anim != null ? anim.delay : 0f;
            float fadeIn = anim != null ? anim.fadeIn : m_fadeIn;
            float hold = anim != null ? anim.hold : m_hold;
            float fadeOut = anim != null ? anim.fadeOut : m_fadeOut;
            float startScale = anim != null ? anim.startScale : m_startScale;
            float endScale = anim != null ? anim.endScale : m_endScale;
            Ease scaleEase = anim != null ? anim.scaleEase : m_scaleEase;
            float total = fadeIn + hold + fadeOut;

            if (m_stretchAlongX && length > 0f)
            {
                t.localScale = new Vector3(0f, baseScale.y * startScale, baseScale.z);
                m_sequence.Insert(delay, t.DOScaleX(localLength, m_stretchDuration).SetEase(Ease.OutCubic));
                m_sequence.Insert(delay, t.DOScaleY(baseScale.y * endScale, total).SetEase(Ease.OutSine));
                if (m_stretchFromStart)
                {
                    t.localPosition = new Vector3(0f, t.localPosition.y, t.localPosition.z);
                    m_sequence.Insert(delay, t.DOLocalMoveX(localLength * 0.5f, m_stretchDuration).SetEase(Ease.OutCubic));
                }
            }
            else
            {
                t.localScale = baseScale * startScale;
                m_sequence.Insert(delay, t.DOScale(baseScale * endScale, total).SetEase(scaleEase));
            }
            if (anim != null && Mathf.Abs(anim.spin) > 0.01f)
                m_sequence.Insert(delay, t.DOLocalRotate(new Vector3(0, 0, anim.spin), total, RotateMode.LocalAxisAdd).SetEase(Ease.OutSine));
            m_sequence.Insert(delay, sr.DOFade(target.a, fadeIn).SetEase(Ease.OutSine));
            if (m_lifetime > 0f)
                m_sequence.Insert(delay + fadeIn + hold, sr.DOFade(0f, fadeOut).SetEase(Ease.InQuad));
        }

        if (m_lifetime > 0f)
            Destroy(gameObject, m_lifetime);
        return this;
    }

    public void StopEmitting()
    {
        if (m_particles == null)
            return;
        foreach (var ps in m_particles)
            if (ps != null)
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // For looping effects (Seeker projectile): stop emitting, fade sprites, destroy once particles are gone
    public void Release(float fade = 0.25f)
    {
        if (m_released)
            return;
        m_released = true;
        StopEmitting();
        foreach (var sr in m_sprites)
            if (sr != null)
            {
                sr.DOKill();
                sr.DOFade(0f, fade).SetEase(Ease.InQuad).SetLink(gameObject);
            }
        float maxLife = fade;
        foreach (var ps in m_particles)
            if (ps != null)
                maxLife = Mathf.Max(maxLife, ps.main.startLifetime.constantMax);
        Destroy(gameObject, maxLife + 0.1f);
    }

    static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}
