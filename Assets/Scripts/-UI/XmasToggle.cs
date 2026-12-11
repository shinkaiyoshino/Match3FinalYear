using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Festive on/off switch: the track cross-fades green/grey and the knob slides (eased). Tap anywhere on it.
[RequireComponent(typeof(Button))]
public class XmasToggle : MonoBehaviour
{
    [SerializeField] private Image m_trackOn;
    [SerializeField] private Image m_trackOff;
    [SerializeField] private RectTransform m_knob;
    [SerializeField] private float m_knobTravel = 32f;
    [SerializeField] private float m_duration = 0.22f;

    public UnityEvent<bool> onValueChanged = new UnityEvent<bool>();
    public bool IsOn { get; private set; } = true;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() => SetIsOn(!IsOn, true, true));
    }

    public void SetIsOn(bool on, bool animate, bool notify = false)
    {
        IsOn = on;
        float d = animate ? m_duration : 0f;
        if (m_knob != null)
        {
            m_knob.DOKill();
            Vector2 pos = new Vector2(on ? m_knobTravel : -m_knobTravel, m_knob.anchoredPosition.y);
            if (d > 0f) m_knob.DOAnchorPos(pos, d).SetEase(Ease.OutBack, 1.4f).SetUpdate(true);
            else m_knob.anchoredPosition = pos;
        }
        Fade(m_trackOn, on ? 1f : 0f, d);
        Fade(m_trackOff, on ? 0f : 1f, d);
        if (notify)
            onValueChanged.Invoke(on);
    }

    static void Fade(Image img, float a, float d)
    {
        if (img == null) return;
        img.DOKill();
        if (d > 0f) img.DOFade(a, d).SetEase(Ease.OutSine).SetUpdate(true);
        else { Color c = img.color; c.a = a; img.color = c; }
    }
}
