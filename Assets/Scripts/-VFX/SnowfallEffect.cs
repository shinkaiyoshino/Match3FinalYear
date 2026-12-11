using UnityEngine;

// Keeps the gentle background snowfall (a normal ParticleSystem on the same GameObject, tune it in the Inspector)
// framed to the camera: the emitter sits just above the top edge and the whole effect is scaled with the camera's
// orthographic size, so the snow looks the same on every board size. Changes are eased, never snapped.
// Author the ParticleSystem for a camera of size 'Reference Ortho Size' (5 by default).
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

    private Vector3 m_velocity;
    private float m_scaleVelocity;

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
