using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// Settings popup: music, sound and vibration switches (all saved). Opens / closes with an eased fade + pop.
public class SettingsPanel : MonoBehaviour
{
    [SerializeField] private CanvasGroup m_group;
    [SerializeField] private RectTransform m_panel;
    [SerializeField] private Button m_closeButton;
    [Tooltip("Tapping the dark area around the panel also closes it")]
    [SerializeField] private Button m_dimButton;
    [SerializeField] private XmasToggle m_musicToggle;
    [SerializeField] private XmasToggle m_soundToggle;
    [SerializeField] private XmasToggle m_vibrationToggle;
    [Tooltip("The menu snow draws above the menu: it fades out while the panel is open")]
    [SerializeField] private SnowfallEffect m_menuSnow;

    void Awake()
    {
        if (m_closeButton != null) m_closeButton.onClick.AddListener(Close);
        if (m_dimButton != null) m_dimButton.onClick.AddListener(Close);
        if (m_musicToggle != null) m_musicToggle.onValueChanged.AddListener(on => SoundManager.MuteMusic(!on));
        if (m_soundToggle != null) m_soundToggle.onValueChanged.AddListener(on => SoundManager.MuteSound(!on));
        if (m_vibrationToggle != null) m_vibrationToggle.onValueChanged.AddListener(on =>
        {
            PlayerProgress.VibrationOn = on;
            if (on) PlayerProgress.Vibrate(); // a little buzz so the player feels it is on
        });
    }

    public void Open()
    {
        // read the saved values every time, so the switches always show the truth
        if (m_musicToggle != null) m_musicToggle.SetIsOn(SoundManager.IsMusicOn(), false);
        if (m_soundToggle != null) m_soundToggle.SetIsOn(SoundManager.IsSoundOn(), false);
        if (m_vibrationToggle != null) m_vibrationToggle.SetIsOn(PlayerProgress.VibrationOn, false);

        gameObject.SetActive(true);
        if (m_menuSnow != null) m_menuSnow.SetVisible(false, 0.25f);
        m_group.DOKill();
        m_panel.DOKill();
        m_group.alpha = 0f;
        m_group.interactable = true;
        m_group.blocksRaycasts = true;
        m_panel.localScale = Vector3.one * 0.85f;
        m_group.DOFade(1f, 0.25f).SetEase(Ease.OutSine).SetUpdate(true);
        m_panel.DOScale(1f, 0.38f).SetEase(Ease.OutBack, 1.3f).SetUpdate(true);
    }

    public void Close()
    {
        if (m_menuSnow != null && gameObject.activeSelf) m_menuSnow.SetVisible(true, 0.4f);
        m_group.DOKill();
        m_panel.DOKill();
        m_group.interactable = false;
        m_group.blocksRaycasts = false;
        m_group.DOFade(0f, 0.2f).SetEase(Ease.InQuad).SetUpdate(true);
        m_panel.DOScale(0.92f, 0.2f).SetEase(Ease.InQuad).SetUpdate(true)
            .OnComplete(() => { gameObject.SetActive(false); m_panel.localScale = Vector3.one; });
    }
}
