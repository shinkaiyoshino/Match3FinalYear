using DG.Tweening;
using UnityEngine;

// Keeps the gentle background snowfall (a normal ParticleSystem on the same GameObject, tune it in the Inspector)
// framed to the camera: the emitter sits just above the top edge and the whole effect is scaled with the camera's
// orthographic size, so the snow looks the same on every board size. Changes are eased, never snapped.
// Author the ParticleSystem for a camera of size 'Reference Ortho Size' (5 by default).
// SetVisible() fades the whole layer in / out (used by the snow drawn over the main menu).
[ExecuteAlways]
[RequireComponent(typeof(ParticleSystem))]
public class SnowfallEffect : MonoBehaviour
{
    [SerializeField] private Camera m_camera;
    [Tooltip("Ortho size the particle system is authored for")]
    [SerializeField] private float m_referenceOrthoSize = 5f;
    [Tooltip("Emitter height above the top edge, as a fraction of the view height")]
    [SerializeField] private float m_topMargin = 0.08f;
    [Tooltip("Seconds to ease into a new camera framing")]
    [SerializeField] private float m_followSmoothTime = 0.6f;

    [Header("--- Show / hide fade")]
    [Tooltip("Visible when the scene starts (the menu snow is shown by GameUI instead)")]
    [SerializeField] private bool m_visibleOnStart = true;
    [Tooltip("Material colour property faded by SetVisible (_TintColor for Legacy Particles shaders)")]
    [SerializeField] private string m_tintProperty = "_TintColor";

    private Vector3 m_velocity;
    private float m_scaleVelocity;
    private float m_alpha = 1f;
    private float m_baseTintAlpha = -1f;
    private Material m_runtimeMaterial;
    private Tween m_fadeTween;
    private bool m_visibilitySet;   // someone (GameUI) already chose; Start must not override it

    void Start()
    {
        if (!Application.isPlaying)
            return;
        if (!m_visibleOnStart && !m_visibilitySet)
            SetVisible(false, 0f);
    }

    // Eased show / hide of the whole snow layer. Shown: emits again (pre-warmed so the screen is not empty).
    // Hidden: flakes fade out with the layer, then the system stops and clears.
    public void SetVisible(bool visible, float duration)
    {
        if (!Application.isPlaying)
            return;
        m_visibilitySet = true;
        var ps = GetComponent<ParticleSystem>();
        m_fadeTween?.Kill();
        if (visible && !ps.isPlaying)
            ApplyAlpha(0f); // fade in from nothing
        if (visible && (!ps.isPlaying || m_alpha <= 0.001f))
        {
            ps.Clear(true);
            ps.Play(true);
        }
        float target = visible ? 1f : 0f;
        if (duration <= 0f)
        {
            ApplyAlpha(target);
            if (!visible) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return;
        }
        m_fadeTween = DOTween.To(() => m_alpha, ApplyAlpha, target, duration)
            .SetEase(visible ? Ease.OutSine : Ease.InQuad).SetUpdate(true).SetLink(gameObject)
            .OnComplete(() => { if (!visible) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); });
    }

    void ApplyAlpha(float a)
    {
        m_alpha = a;
        if (m_runtimeMaterial == null)
        {
            var r = GetComponent<ParticleSystemRenderer>();
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(m_tintProperty))
                return;
            m_runtimeMaterial = r.material; // runtime copy, the asset is never changed
            m_baseTintAlpha = m_runtimeMaterial.GetColor(m_tintProperty).a;
        }
        Color c = m_runtimeMaterial.GetColor(m_tintProperty);
        c.a = m_baseTintAlpha * a;
        m_runtimeMaterial.SetColor(m_tintProperty, c);
    }

    void OnDestroy()
    {
        if (m_runtimeMaterial != null)
            Destroy(m_runtimeMaterial);
    }

    void OnEnable()
    {
        Snap();
    }

    void LateUpdate()
    {
        Camera cam = GetCamera();
        if (cam == null)
            return;
        GetTarget(cam, out Vector3 targetPos, out float targetScale);
        if (!Application.isPlaying)
        {
            transform.position = targetPos;
            transform.localScale = Vector3.one * targetScale;
            return;
        }
        transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref m_velocity, m_followSmoothTime);
        float s = Mathf.SmoothDamp(transform.localScale.x, targetScale, ref m_scaleVelocity, m_followSmoothTime);
        transform.localScale = Vector3.one * s;
    }

    // Jump straight to the camera framing (used when the scene starts, before anything is visible)
    public void Snap()
    {
        Camera cam = GetCamera();
        if (cam == null)
            return;
        GetTarget(cam, out Vector3 targetPos, out float targetScale);
        transform.position = targetPos;
        transform.localScale = Vector3.one * targetScale;
        m_velocity = Vector3.zero;
        m_scaleVelocity = 0f;
    }

    Camera GetCamera()
    {
        if (m_camera == null)
            m_camera = Camera.main;
        return m_camera;
    }

    void GetTarget(Camera cam, out Vector3 pos, out float scale)
    {
        float size = cam.orthographicSize;
        scale = size / Mathf.Max(0.01f, m_referenceOrthoSize);
        Vector3 camPos = cam.transform.position;
        pos = new Vector3(camPos.x, camPos.y + size * (1f + m_topMargin * 2f), 0f);
    }
}
