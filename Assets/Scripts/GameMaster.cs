using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

// Game flow: menu <-> gameplay, score / moves, win / lose, finale, retry, music.
public class GameMaster : MonoBehaviour
{
    [Header("--- References")]
    [SerializeField] BoardGenerator m_boardGenerator;
    [SerializeField] BoardVisual m_boardVisual;
    [SerializeField] BoardGameplay m_boardGameplay;
    [SerializeField] GameUI m_gameUI;
    [Tooltip("How-to-play pages, shown when a level with 'Show Guide' ticked starts")]
    [SerializeField] GuidePanel m_guidePanel;

    [Header("--- Configs (swap or tune these assets in the Inspector)")]
    [SerializeField] Match3Config m_config;
    [SerializeField] Match3VfxConfig m_vfxConfig;
    [SerializeField] Match3AudioConfig m_audioConfig;

    [Header("--- Levels")]
    [Tooltip("Levels played in this order. Winning a level moves on to the next one; after the last one the set starts " +
             "again from the first. Leave empty (or put one level) to always play the level below.")]
    [SerializeField] List<LevelScriptableObj> m_levels = new List<LevelScriptableObj>();
    [Tooltip("Level played when the list above is empty (assign the same SO you used in LevelEditorTool)")]
    [SerializeField] LevelScriptableObj m_selectedLevel;
    [Tooltip("Text of the win popup's button when another level follows")]
    [SerializeField] string m_nextLevelButtonText = "Next";
    [Tooltip("Camera glide when the next level has a different board size")]
    [SerializeField] float m_cameraReframeDuration = 0.6f;

    [Header("--- Sound Effects (fallback when the audio config has no music)")]
    [SerializeField] private AudioClip m_musicLoops;
    [SerializeField] private float m_masterSoundVolume = 0.8f;

    private GameState m_gameState;
    private int m_currentMoveLeft;
    private int m_currentScore;
    private int m_currentObjectiveScore;
    private bool m_hasStartedGame;
    private bool m_isMainMenuOpen = true;
    private bool m_isRestarting;
    private bool m_targetReachedShown;
    private GameState m_stateBeforeMenu = GameState.Busy;
    private int m_session;              // bumped on every new game so old win / lose sequences cannot show popups
    private Coroutine m_endSequence;
    private int m_levelIndex;
    private bool m_advanceOnRetry;      // the last game was won and another level follows

    void Awake()
    {
        // big combos run hundreds of small tweens at once
        DG.Tweening.DOTween.SetTweensCapacity(1000, 250);
        if (m_config == null)
        {
            Debug.LogWarning("GameMaster: no Match3Config assigned, using defaults. Run Tools > Match3 > Setup Xmas Polish.");
            m_config = ScriptableObject.CreateInstance<Match3Config>();
        }
        if (m_vfxConfig == null)
            m_vfxConfig = ScriptableObject.CreateInstance<Match3VfxConfig>();
        if (m_audioConfig == null)
            m_audioConfig = ScriptableObject.CreateInstance<Match3AudioConfig>();
        m_levels.RemoveAll(l => l == null);
        SelectLevel(PlayerProgress.LevelIndex);
    }

    //--------------------------------------------------------------------
    // Level set: played in order, loops back to the first
    //--------------------------------------------------------------------
    public int LevelCount => m_levels.Count;
    public int CurrentLevelIndex => m_levelIndex;

    void SelectLevel(int index)
    {
        if (m_levels.Count == 0)
        {
            m_levelIndex = 0;
            return;
        }
        m_levelIndex = ((index % m_levels.Count) + m_levels.Count) % m_levels.Count;
        m_selectedLevel = m_levels[m_levelIndex];
    }

    IEnumerator IEFrameCameraFor(LevelScriptableObj level, float duration)
    {
        Camera cam = Camera.main;
        if (cam == null || level == null)
            yield break;
        BoardCameraFraming.GetFraming(cam.aspect, level.width, level.height, m_boardGenerator.GetCellSize(), out Vector3 pos, out float size);
        if ((cam.transform.position - pos).sqrMagnitude < 0.0001f && Mathf.Abs(cam.orthographicSize - size) < 0.001f)
            yield break;
        cam.transform.DOMove(pos, duration).SetEase(Ease.InOutSine).SetLink(gameObject);
        yield return cam.DOOrthoSize(size, duration).SetEase(Ease.InOutSine).SetLink(gameObject).WaitForCompletion();
    }

    void Start()
    {
        m_gameState = GameState.Busy;
        // Frame the camera for this level now, so nothing in the world jumps when the board is built
        if (m_selectedLevel != null)
            BoardCameraFraming.Frame(Camera.main, m_selectedLevel.width, m_selectedLevel.height, m_boardGenerator.GetCellSize());
        foreach (var snow in FindObjectsByType<SnowfallEffect>(FindObjectsSortMode.None))
            snow.Snap();

        m_gameUI.SetAudio(m_audioConfig);
        m_gameUI.SetLevelButtonText(LevelDisplayName);
        m_gameUI.InitializeMenu(OnPlayButton, OnBackToMainMenu);
        SoundManager.PlayMusicFadeIn(GetMusic(), m_audioConfig.menuMusicVolume, m_audioConfig.musicFadeDuration * 1.5f);
    }

    AudioClip GetMusic() => m_audioConfig.music != null ? m_audioConfig.music : m_musicLoops;

    private void OnPlayButton()
    {
        m_isMainMenuOpen = false;
        SoundManager.FadeMusicTo(m_audioConfig.musicVolume, m_audioConfig.musicFadeDuration);
        if (!m_hasStartedGame)
        {
            m_hasStartedGame = true;
            m_boardGameplay.UpdateGameplayState(GameState.Busy);
            StartCoroutine(InitiateGame(m_gameUI.MenuFadeDuration * 0.6f));
            return;
        }

        SetGameState(m_stateBeforeMenu);
    }

    private void OnBackToMainMenu()
    {
        m_stateBeforeMenu = m_gameState;
        m_isMainMenuOpen = true;
        m_gameState = GameState.Busy;
        m_boardGameplay.UpdateGameplayState(m_gameState);
        SoundManager.FadeMusicTo(m_audioConfig.menuMusicVolume, m_audioConfig.musicFadeDuration);
    }

    IEnumerator InitiateGame(float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);
        SetGameState(GameState.Busy);
        m_session++;
        m_boardGenerator.Init(this, m_selectedLevel, m_config);
        m_boardVisual.Init(this, m_boardGenerator, m_config, m_vfxConfig, m_audioConfig);
        m_boardGameplay.Init(this, m_boardGenerator, m_boardVisual, m_config);
        m_currentScore = 0;
        m_targetReachedShown = false;
        m_currentMoveLeft = m_selectedLevel.moveAmount;
        m_gameUI.UpdateLevelName(m_selectedLevel.levelName);

        //Init UI
        //More objective can be added in the future
        switch (m_selectedLevel.goalType)
        {
            case GoalType.Score:
                m_currentObjectiveScore = m_selectedLevel.targetScore;
                m_gameUI.UpdateScoreObjective(m_currentObjectiveScore);
                break;
            default:
                break;
        }
        m_gameUI.UpdateMoveLeft(m_currentMoveLeft);
        m_gameUI.UpdateScore(m_currentScore);

        yield return StartCoroutine(m_boardVisual.IEBuildBoard());
        // Level 1 (or any level with showGuide) opens the How-to-play guide; the board waits until it is closed
        if (m_selectedLevel.showGuide && m_guidePanel != null)
            yield return StartCoroutine(m_guidePanel.IEShow());
        SetGameState(GameState.PlayerMove);
    }

    //--------------------------------------------------------------------
    // Called by BoardGameplay when a move (and all its cascades) has finished
    //--------------------------------------------------------------------
    public void OnTurnResolved()
    {
        bool reached = m_currentScore >= m_currentObjectiveScore;
        if (m_gameState == GameState.GameOver || m_endSequence != null)
            return;
        if (reached && (m_config.winWhenTargetReached || m_currentMoveLeft <= 0))
        {
            m_endSequence = StartCoroutine(IEWinSequence(m_session));
            return;
        }
        if (m_currentMoveLeft <= 0)
        {
            m_endSequence = StartCoroutine(IELoseSequence(m_session));
            return;
        }
        SetGameState(GameState.PlayerMove);
    }

    IEnumerator IEWinSequence(int session)
    {
        SetGameState(GameState.GameOver);
        if (!m_targetReachedShown)
        {
            m_targetReachedShown = true;
            m_gameUI.ShowTargetReached();
            yield return new WaitForSeconds(1.4f);
        }
        if (m_config.playBonusFinale && m_currentMoveLeft > 0)
        {
            yield return StartCoroutine(m_boardGameplay.IEPlayFinale(m_currentMoveLeft, () =>
            {
                m_currentMoveLeft = Mathf.Max(0, m_currentMoveLeft - 1);
                m_gameUI.UpdateMoveLeft(m_currentMoveLeft);
                AddScore(m_config.finaleBonusPerMove);
            }));
            yield return new WaitForSeconds(0.5f);
        }
        RecordBestScore();
        if (m_levels.Count > 1)
        {
            // progress is saved now, so the next level is waiting even if the game is closed
            PlayerProgress.LevelIndex = (m_levelIndex + 1) % m_levels.Count;
            m_advanceOnRetry = true;
        }
        if (session == m_session)
        {
            m_gameUI.SetWinButtonText(m_advanceOnRetry ? m_nextLevelButtonText : null);
            m_gameUI.OnWinPopup();
        }
        m_endSequence = null;
    }

    IEnumerator IELoseSequence(int session)
    {
        SetGameState(GameState.GameOver);
        yield return new WaitForSeconds(0.5f);
        RecordBestScore();
        if (session == m_session)
            m_gameUI.OnLosePopup();
        m_endSequence = null;
    }

    public void OnButtonRetry()
    {
        if (m_isRestarting)
            return;
        StartCoroutine(IERetry());
    }

    IEnumerator IERetry()
    {
        m_isRestarting = true;
        if (m_endSequence != null)
            StopCoroutine(m_endSequence);
        m_endSequence = null;
        m_boardGameplay.StopAllCoroutines(); // a move still resolving would keep touching the old board
        SetGameState(GameState.GameOver);
        m_gameUI.ResetAll();
        yield return StartCoroutine(m_boardVisual.IECleanAllVisual());
        if (m_advanceOnRetry)
        {
            // the win popup's button was "Next": move on to the next level of the set
            m_advanceOnRetry = false;
            SelectLevel(PlayerProgress.LevelIndex);
            m_gameUI.SetLevelButtonText(LevelDisplayName);
            yield return StartCoroutine(IEFrameCameraFor(m_selectedLevel, m_cameraReframeDuration));
        }
        yield return StartCoroutine(InitiateGame(0f));
        m_isRestarting = false;
    }

    public void OnMoveSpend()
    {
        if (m_currentMoveLeft > 0)
            m_currentMoveLeft--;
        m_gameUI.UpdateMoveLeft(m_currentMoveLeft);
    }

    public void SetGameState(GameState newState)
    {
        if (m_isMainMenuOpen)
        {
            m_stateBeforeMenu = newState;
            m_gameState = GameState.Busy;
        }
        else
        {
            m_gameState = newState;
        }
        m_boardGameplay.UpdateGameplayState(m_gameState);
    }

    public GameState GetCurrentGameState()
    {
        return m_gameState;
    }

    // Points are worked out by BoardGameplay (match size, specials, cascades)
    public void AddScore(int points)
    {
        if (points <= 0)
            return;
        m_currentScore += points;
        m_gameUI.UpdateScore(m_currentScore);
    }

    // Level identity for saved scores / the leaderboard
    public string LevelKey => m_selectedLevel != null ? m_selectedLevel.name : "";
    public string LevelDisplayName => m_selectedLevel == null ? "" :
        (string.IsNullOrEmpty(m_selectedLevel.levelName) ? m_selectedLevel.name : m_selectedLevel.levelName);

    void RecordBestScore()
    {
        PlayerProgress.RecordScore(LevelKey, m_currentScore);
    }

    public float GetMasterSoundVolume()
    {
        return m_masterSoundVolume;
    }
}
