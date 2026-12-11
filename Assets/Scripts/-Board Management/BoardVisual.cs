using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Everything the player SEES on the board. BoardGameplay changes the data first, then asks this class to animate it.
// Every appear / disappear / move here is a tween (no instant pops): see Match3Config timings.
public class BoardVisual : MonoBehaviour
{
    [Header("--- References")]
    [SerializeField] private Transform m_gemPrefab;
    [SerializeField] private Transform m_cellBackgroundPrefab;
    [SerializeField] private Transform m_cameraTransform;
    [SerializeField] private Transform m_gridContainer;

    [Header("--- Look")]
    [Tooltip("Gems cleared by one match pop one after another this far apart (seconds)")]
    [SerializeField] private float m_matchClearStagger = 0.035f;
    [Tooltip("Show a floating score where gems are cleared")]
    [SerializeField] private bool m_showScorePopups = true;

    private CustomGrid2D<RuntimeVisualCell> m_grid2D;
    private GameMaster m_gameMaster;
    private BoardGenerator m_generatedBoard;
    private Match3Config m_config;
    private Match3VfxConfig m_vfx;
    private Match3AudioConfig m_audio;

    private GemView[,] m_views;
    private SpriteRenderer[,] m_backgrounds;
    private Transform m_gemContainer;
    private Transform m_cellContainer;
    private Transform m_fxContainer;
    private readonly List<GemView> m_hinted = new List<GemView>();
    private readonly List<SpriteRenderer> m_boardPanels = new List<SpriteRenderer>();
    private Tween m_shakeTween;
    private Vector3 m_cameraRestPos;

    private int Width => m_generatedBoard.GetWidth();
    private int Height => m_generatedBoard.GetHeight();
    public float CellSize => m_generatedBoard.GetCellSize();

    public void Init(GameMaster gameMaster, BoardGenerator boardGenerator, Match3Config config, Match3VfxConfig vfx, Match3AudioConfig audio)
    {
        m_generatedBoard = boardGenerator;
        m_gameMaster = gameMaster;
        m_config = config;
        m_vfx = vfx;
        m_audio = audio;
    }

    #region +++++ Positions
    public Vector3 CellCorner(int x, int y) => m_grid2D.GetWorldPos(x, y);
    public Vector3 CellCenter(int x, int y) => m_grid2D.GetWorldPos(x, y) + new Vector3(CellSize, CellSize) * 0.5f;
    public Vector3 CellCenter(CellData c) => CellCenter(c.x, c.y);
    GemView View(CellData c) => c == null ? null : m_views[c.x, c.y];
    #endregion

    #region +++++ Build / exit
    // Board appears with a soft diagonal wave (cells first, then gems)
    public IEnumerator IEBuildBoard()
    {
        int width = Width;
        int height = Height;
        m_grid2D = new CustomGrid2D<RuntimeVisualCell>(width, height, CellSize, false, m_gridContainer,
            (grid, x, y) => new RuntimeVisualCell());
        m_views = new GemView[width, height];
        m_backgrounds = new SpriteRenderer[width, height];

        m_cellContainer = CreateContainer("CellContainer");
        m_gemContainer = CreateContainer("GemContainer");
        m_fxContainer = CreateContainer("FxContainer");

        float total = m_config.boardBuildDuration;
        float diagonalSteps = Mathf.Max(1, width + height - 2);
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        BuildBoardPanel(seq);
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                CellData cellData = m_generatedBoard.GetCellData(x, y);
                float delay = (x + (height - 1 - y)) / diagonalSteps * total * 0.6f;

                //Setup Background cell
                var cellBackground = Instantiate(m_cellBackgroundPrefab, CellCorner(x, y), Quaternion.identity, m_cellContainer);
                cellBackground.name = $"cell Bg: {x} - {y}";
                cellBackground.localScale = Vector3.one * CellSize;
                SpriteRenderer bg = cellBackground.Find("sprite").GetComponent<SpriteRenderer>();
                if (cellData.IsBlocked && cellData.cellTypeInfo.sprite != null)
                    bg.sprite = cellData.cellTypeInfo.sprite;
                m_backgrounds[x, y] = bg;
                if (m_vfx.styleBoard)
                    bg.color = cellData.IsBlocked ? m_vfx.blockedCellColor : ((x + y) % 2 == 0 ? m_vfx.cellColorA : m_vfx.cellColorB);
                Color bgColor = bg.color;
                bg.color = new Color(bgColor.r, bgColor.g, bgColor.b, 0f);
                bg.transform.localScale = Vector3.one * 0.6f;
                seq.Insert(delay, bg.DOFade(bgColor.a, 0.3f).SetEase(Ease.OutSine));
                seq.Insert(delay, bg.transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack));

                //Setup Gem visual if exist
                if (cellData.HasGem)
                {
                    GemView view = CreateGemView(cellData, CellCorner(x, y));
                    seq.Insert(delay + total * 0.35f, view.Appear(0.3f, 0f));
                    m_views[x, y] = view;
                }
            }
        }
        // a few soft pops while the wave runs (not one per gem)
        for (int i = 0; i < 5; i++)
            seq.InsertCallback(total * 0.35f + i * total * 0.15f, () => Match3AudioConfig.Play(m_audio.gemPopIn));
        yield return seq.WaitForCompletion();
    }

    // Rounded dark panel + frosty rim under the cells, so gems and effects read clearly over the sky
    void BuildBoardPanel(Sequence seq)
    {
        m_boardPanels.Clear();
        if (!m_vfx.styleBoard || m_vfx.boardPanel == null)
            return;
        Vector3 center = new Vector3(Width * CellSize * 0.5f, Height * CellSize * 0.5f, 0f);
        float pad = m_vfx.boardPanelPadding;
        AddPanel("BoardRim", center, new Vector2(Width + pad * 2f + m_vfx.boardRimWidth * 2f, Height + pad * 2f + m_vfx.boardRimWidth * 2f), m_vfx.boardRimColor, -30, seq);
        AddPanel("BoardPanel", center, new Vector2(Width + pad * 2f, Height + pad * 2f), m_vfx.boardPanelColor, -20, seq);
    }

    void AddPanel(string panelName, Vector3 center, Vector2 sizeInCells, Color color, int order, Sequence seq)
    {
        var go = new GameObject(panelName);
        go.transform.SetParent(m_cellContainer, false);
        go.transform.position = center;
        go.transform.localScale = Vector3.one * CellSize;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = m_vfx.boardPanel;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = sizeInCells;
        sr.sortingOrder = order;
        sr.color = new Color(color.r, color.g, color.b, 0f);
        go.transform.localScale = Vector3.one * CellSize * 0.97f;
        seq.Insert(0f, sr.DOFade(color.a, 0.45f).SetEase(Ease.OutSine));
        seq.Insert(0f, go.transform.DOScale(CellSize, 0.55f).SetEase(Ease.OutCubic));
        m_boardPanels.Add(sr);
    }

    Transform CreateContainer(string containerName)
    {
        Transform t = new GameObject(containerName).transform;
        t.SetParent(m_grid2D.GetGridContainer());
        t.position = Vector3.zero;
        return t;
    }

    GemView CreateGemView(CellData cellData, Vector3 rootPos)
    {
        Transform visualGem = Instantiate(m_gemPrefab, rootPos, Quaternion.identity, m_gemContainer);
        visualGem.localScale = Vector3.one * CellSize;
        GemView view = visualGem.GetComponent<GemView>();
        if (view == null)
            view = visualGem.gameObject.AddComponent<GemView>();
        view.Setup(cellData.currentContainedGem, cellData.specialType, m_vfx);
        return view;
    }

    // Board leaves with the reverse wave, then everything is destroyed
    public IEnumerator IECleanAllVisual()
    {
        if (m_views == null)
            yield break;
        HideHint();
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        int width = m_views.GetLength(0);
        int height = m_views.GetLength(1);
        float steps = Mathf.Max(1, width + height - 2);
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                float delay = (x + y) / steps * 0.45f;
                if (m_views[x, y] != null)
                    seq.Insert(delay, m_views[x, y].Hide(0.28f, 0f, false));
                SpriteRenderer bg = m_backgrounds[x, y];
                if (bg != null)
                {
                    bg.DOKill();
                    seq.Insert(delay + 0.1f, bg.DOFade(0f, 0.3f).SetEase(Ease.InQuad));
                    seq.Insert(delay + 0.1f, bg.transform.DOScale(0.6f, 0.3f).SetEase(Ease.InBack));
                }
            }
        }
        foreach (var panel in m_boardPanels)
        {
            if (panel == null) continue;
            panel.DOKill();
            seq.Insert(0.35f, panel.DOFade(0f, 0.35f).SetEase(Ease.InQuad));
        }
        yield return seq.WaitForCompletion();
        m_boardPanels.Clear();
        Destroy(m_gemContainer.gameObject);
        Destroy(m_cellContainer.gameObject);
        Destroy(m_fxContainer.gameObject, 2.5f);
        m_views = null;
        m_backgrounds = null;
    }
    #endregion

    #region +++++ Selection / hint
    public void SelectVisualCell(CellData cell)
    {
        Match3AudioConfig.Play(m_audio.select);
        View(cell)?.SetSelected(true, m_vfx);
    }

    public void DeselectVisualCell(CellData cell)
    {
        View(cell)?.SetSelected(false, m_vfx);
    }

    public void ShowHint(CellData a, CellData b)
    {
        HideHint();
        GemView va = View(a), vb = View(b);
        if (va == null || vb == null)
            return;
        Vector3 dir = CellCenter(b) - CellCenter(a);
        va.StartHint(dir, CellSize * 0.12f, m_vfx);
        vb.StartHint(-dir, CellSize * 0.12f, m_vfx);
        m_hinted.Add(va);
        m_hinted.Add(vb);
    }

    public void HideHint()
    {
        foreach (var v in m_hinted)
            if (v != null)
                v.StopHint();
        m_hinted.Clear();
    }
    #endregion

    #region +++++ Swap
    public IEnumerator IESwapAnimation(CellData cell1, CellData cell2, bool isSwapBack = false)
    {
        GemView a = View(cell1), b = View(cell2);
        if (a == null || b == null)
            yield break;
        if (isSwapBack)
            Match3AudioConfig.Play(m_audio.swapBack);
        else
            Match3AudioConfig.Play(m_audio.swap);

        Vector3 posA = CellCorner(cell1.x, cell1.y);
        Vector3 posB = CellCorner(cell2.x, cell2.y);
        a.SetLifted(true);
        Sequence seq = DOTween.Sequence().SetLink(gameObject);
        float d = m_config.swapDuration * (isSwapBack ? 1.15f : 1f);
        seq.Join(a.MoveTo(posB, d, Ease.InOutSine));
        seq.Join(b.MoveTo(posA, d, Ease.InOutSine));
        yield return seq.WaitForCompletion();
        a.SetLifted(false);

        //Re-reference both visual data
        m_views[cell1.x, cell1.y] = b;
        m_views[cell2.x, cell2.y] = a;
    }
    #endregion

    #region +++++ Matches / clears
    // Clears the matched gems. Groups that create a special first pull their gems into the special's cell.
    public IEnumerator IEResolveGroups(List<MatchGroup> groups, int cascadeLevel)
    {
        float wait = 0f;
        float pitch = 1f + m_audio.cascadePitchStep * Mathf.Max(0, cascadeLevel - 1);
        Match3AudioConfig.Play(m_audio.match, Mathf.Min(pitch, 1.5f));
        bool anySpecial = false;

        foreach (MatchGroup group in groups)
        {
            Color tint = m_vfx.GetGemColor(group.gem);
            Vector3 centroid = Vector3.zero;
            foreach (var c in group.cells)
                centroid += CellCenter(c);
            centroid /= Mathf.Max(1, group.cells.Count);

            if (group.create != GemSpecialType.None && group.pivot != null)
            {
                anySpecial = true;
                float merge = m_config.mergeToSpecialDuration;
                Vector3 pivotCorner = CellCorner(group.pivot.x, group.pivot.y);
                foreach (var c in group.cells)
                {
                    if (c == group.pivot)
                        continue;
                    GemView v = View(c);
                    if (v != null)
                        v.PlayMergeInto(pivotCorner, merge, 0f);
                    m_views[c.x, c.y] = null;
                }
                GemView pivotView = View(group.pivot);
                GemSpecialType create = group.create;
                Vector3 pivotCenter = CellCenter(group.pivot);
                DOVirtual.DelayedCall(merge * 0.85f, () =>
                {
                    if (pivotView != null)
                        pivotView.MorphToSpecial(create, m_vfx);
                    SpawnFx(m_vfx.specialCreated, pivotCenter, tint, 1f, 0f);
                }, false).SetLink(gameObject);
                wait = Mathf.Max(wait, merge + 0.35f);
            }
            else
            {
                float i = 0;
                foreach (var c in SortedByDistance(group.cells, centroid))
                {
                    GemView v = View(c);
                    if (v != null)
                    {
                        float delay = i * m_matchClearStagger;
                        v.PlayClear(m_config.clearDuration, delay, m_fxContainer, m_vfx.clearFlash);
                        SpawnFxDelayed(m_vfx.matchBurst, CellCenter(c), tint, delay + m_config.clearDuration * 0.3f);
                        wait = Mathf.Max(wait, delay + m_config.clearDuration);
                    }
                    m_views[c.x, c.y] = null;
                    i++;
                }
            }
            if (m_showScorePopups && group.score > 0)
                ShowScorePopup(centroid, group.score, tint);
        }
        if (anySpecial)
            DOVirtual.DelayedCall(m_config.mergeToSpecialDuration * 0.85f, () => Match3AudioConfig.Play(m_audio.specialCreate), false).SetLink(gameObject);
        yield return new WaitForSeconds(wait);
    }

    // Clears cells hit by blasts. delays: per cell start time (the blast sweeps across the board)
    public IEnumerator IEClearCells(Dictionary<CellData, float> delays, bool burst = true)
    {
        float wait = 0f;
        foreach (var pair in delays)
        {
            CellData c = pair.Key;
            GemView v = View(c);
            if (v == null)
                continue;
            Color tint = m_vfx.GetGemColor(v.Gem);
            v.PlayClear(m_config.clearDuration, pair.Value, m_fxContainer, m_vfx.clearFlash);
            if (burst)
                SpawnFxDelayed(m_vfx.matchBurst, CellCenter(c), tint, pair.Value + m_config.clearDuration * 0.3f);
            m_views[c.x, c.y] = null;
            wait = Mathf.Max(wait, pair.Value + m_config.clearDuration);
        }
        yield return new WaitForSeconds(wait);
    }

    public void ShowScorePopup(Vector3 worldPos, int score, Color tint)
    {
        if (m_vfx.scorePopup == null)
            return;
        GameObject go = Instantiate(m_vfx.scorePopup, worldPos + Vector3.back, Quaternion.identity, m_fxContainer);
        go.transform.localScale = Vector3.one * CellSize;
        ScorePopup popup = go.GetComponent<ScorePopup>();
        if (popup != null)
            popup.Show(score, tint, CellSize);
    }
    #endregion

    #region +++++ Specials
    public Tween MorphToSpecial(CellData cell, GemSpecialType special, float soundPitch = 1f)
    {
        GemView v = View(cell);
        if (v == null)
            return null;
        Match3AudioConfig.Play(m_audio.specialCreate, soundPitch);
        SpawnFx(m_vfx.specialCreated, CellCenter(cell), m_vfx.GetGemColor(v.Gem), 1f, 0f);
        return v.MorphToSpecial(special, m_vfx);
    }

    // Specials about to fire swell and brighten (anticipation), all at once
    public IEnumerator IEChargeSpecials(List<CellData> cells)
    {
        float d = m_vfx.specialChargeDuration;
        if (d <= 0f)
            yield break;
        bool any = false;
        foreach (var c in cells)
        {
            GemView v = View(c);
            if (v == null) continue;
            v.PlayCharge(d);
            any = true;
        }
        if (any)
            yield return new WaitForSeconds(d);
    }

    // Two specials swapped together: the dragged one glides onto the other with a soft flash
    public IEnumerator IEMergeForCombo(CellData from, CellData into)
    {
        GemView v = View(from);
        m_views[from.x, from.y] = null;
        Match3AudioConfig.Play(m_audio.combo);
        if (v != null)
            v.PlayMergeInto(CellCorner(into.x, into.y), m_config.mergeToSpecialDuration, 0f);
        yield return new WaitForSeconds(m_config.mergeToSpecialDuration * 0.8f);
        SpawnFx(m_vfx.comboFlash, CellCenter(into), Color.white, 1.4f, 0f);
    }

    // VFX + sound for one blast (cells are cleared separately with IEClearCells)
    public void PlayBlastFx(Activation act, List<CellData> colorTargets)
    {
        Vector3 origin = CellCenter(act.x, act.y);
        Color tint = act.gem != null ? m_vfx.GetGemColor(act.gem) : Color.white;

        switch (act.kind)
        {
            case BlastKind.Row:
                Match3AudioConfig.Play(m_audio.lineBlast);
                SpawnLineBeams(act.x, act.y, true, false, tint, 1f);
                break;
            case BlastKind.Column:
                Match3AudioConfig.Play(m_audio.lineBlast);
                SpawnLineBeams(act.x, act.y, false, true, tint, 1f);
                break;
            case BlastKind.Square:
                Match3AudioConfig.Play(m_audio.squareBlast);
                SpawnFx(m_vfx.squareBlast, origin, tint, 1f + act.radius, 0f);
                Shake(1f);
                break;
            case BlastKind.BigSquare:
                Match3AudioConfig.Play(m_audio.combo);
                SpawnFx(m_vfx.comboFlash, origin, tint, 2f, 0f);
                SpawnFx(m_vfx.squareBlast, origin, tint, 1f + act.radius, 0f);
                Shake(1.8f);
                break;
            case BlastKind.Cross:
                Match3AudioConfig.Play(m_audio.combo);
                SpawnFx(m_vfx.comboFlash, origin, tint, 1.4f, 0f);
                SpawnLineBeams(act.x, act.y, true, true, tint, 1.2f);
                Shake(1.2f);
                break;
            case BlastKind.BigCross:
                Match3AudioConfig.Play(m_audio.combo);
                SpawnFx(m_vfx.comboFlash, origin, tint, 1.8f, 0f);
                for (int d = -1; d <= 1; d++)
                {
                    if (act.y + d >= 0 && act.y + d < Height) SpawnLineBeams(act.x, act.y + d, true, false, tint, 1f);
                    if (act.x + d >= 0 && act.x + d < Width) SpawnLineBeams(act.x + d, act.y, false, true, tint, 1f);
                }
                Shake(1.6f);
                break;
            case BlastKind.Color:
            case BlastKind.ClearAll:
                Match3AudioConfig.Play(act.kind == BlastKind.ClearAll ? m_audio.combo : m_audio.colorBlast);
                SpawnFx(m_vfx.colorBurst, origin, Color.white, act.kind == BlastKind.ClearAll ? 2.5f : 1.3f, 0f);
                if (act.kind == BlastKind.ClearAll)
                    SpawnFx(m_vfx.comboFlash, origin, Color.white, 3f, 0f);
                Shake(act.kind == BlastKind.ClearAll ? 2.2f : 0.8f);
                if (colorTargets != null && act.kind == BlastKind.Color)
                {
                    int i = 0;
                    foreach (var target in colorTargets)
                    {
                        Vector3 to = CellCenter(target);
                        Vector3 diff = to - origin;
                        if (diff.sqrMagnitude < 0.01f)
                            continue;
                        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
                        Color c = m_vfx.GetGemColor(target.currentContainedGem);
                        float delay = i * m_config.blastStaggerPerCell;
                        DOVirtual.DelayedCall(delay, () => SpawnFx(m_vfx.colorRay, origin, c, 1f, angle, diff.magnitude), false).SetLink(gameObject);
                        i++;
                    }
                }
                break;
            case BlastKind.Seeker:
                Match3AudioConfig.Play(m_audio.squareBlast);
                SpawnFx(m_vfx.squareBlast, origin, tint, 0.8f, 0f);
                break;
        }
    }

    // Beams start at the bomb and stop at the board edge, one per direction (they sweep like the clears do)
    void SpawnLineBeams(int x, int y, bool horizontal, bool vertical, Color tint, float scale)
    {
        Vector3 origin = CellCenter(x, y);
        if (horizontal)
        {
            SpawnLineBeam(origin, 0f, (Width - x - 0.5f) * CellSize, tint, scale);
            SpawnLineBeam(origin, 180f, (x + 0.5f) * CellSize, tint, scale);
        }
        if (vertical)
        {
            SpawnLineBeam(origin, 90f, (Height - y - 0.5f) * CellSize, tint, scale);
            SpawnLineBeam(origin, 270f, (y + 0.5f) * CellSize, tint, scale);
        }
    }

    // One direction: the beam opens behind a glowing comet that reaches each cell as it clears
    void SpawnLineBeam(Vector3 origin, float angle, float length, Color tint, float scale)
    {
        if (length <= 0.01f)
            return;
        SpawnFx(m_vfx.lineBeam, origin, tint, scale, angle, length);
        if (m_vfx.lineHead == null)
            return;
        GameObject head = Instantiate(m_vfx.lineHead, origin + Vector3.back * 2f, Quaternion.Euler(0, 0, angle), m_fxContainer);
        head.transform.localScale = Vector3.one * CellSize * scale;
        FxPlayer fx = head.GetComponent<FxPlayer>();
        if (fx != null)
            fx.Play(tint);
        Vector3 dir = Quaternion.Euler(0, 0, angle) * Vector3.right;
        float travel = Mathf.Max(0.08f, length / CellSize * m_config.blastStaggerPerCell);
        head.transform.DOMove(origin + Vector3.back * 2f + dir * (length + CellSize * 0.3f), travel).SetEase(Ease.Linear).SetLink(head)
            .OnComplete(() => { if (fx != null) fx.Release(0.18f); else Destroy(head); });
    }

    // Gentle camera nudge (strength x Match3VfxConfig.cameraShake cells); always settles back on the framing
    void Shake(float multiplier)
    {
        if (multiplier >= 1f)
            PlayerProgress.Vibrate();
        float strength = m_vfx.cameraShake * multiplier * CellSize;
        Camera cam = Camera.main;
        if (strength <= 0f || cam == null)
            return;
        if (m_shakeTween != null && m_shakeTween.IsActive())
            m_shakeTween.Kill();
        else
            m_cameraRestPos = cam.transform.position;
        cam.transform.position = m_cameraRestPos;
        m_shakeTween = cam.transform.DOShakePosition(0.28f, new Vector3(strength, strength, 0f), 14, 90f, false, true)
            .SetLink(gameObject)
            .OnComplete(() => cam.transform.position = m_cameraRestPos)
            .OnKill(() => { if (cam != null) cam.transform.position = m_cameraRestPos; });
    }

    // The seeker's snowflake flies in a soft arc to its target
    public IEnumerator IESeekerFlight(Vector3 fromCenter, CellData target, Color tint)
    {
        Match3AudioConfig.Play(m_audio.seekerFly);
        Vector3 to = CellCenter(target);
        float duration = m_config.seekerFlightDuration;
        if (m_vfx.seekerProjectile == null)
        {
            yield return new WaitForSeconds(duration);
            yield break;
        }
        GameObject go = Instantiate(m_vfx.seekerProjectile, fromCenter + Vector3.back, Quaternion.identity, m_fxContainer);
        go.transform.localScale = Vector3.one * CellSize;
        FxPlayer fx = go.GetComponent<FxPlayer>();
        if (fx != null)
            fx.Play(tint);
        Vector3 mid = (fromCenter + to) * 0.5f + Vector3.up * CellSize * 1.5f;
        Tween path = go.transform.DOPath(new[] { fromCenter + Vector3.back, mid + Vector3.back, to + Vector3.back }, duration, PathType.CatmullRom)
            .SetEase(Ease.InOutSine).SetLink(go);
        go.transform.DORotate(new Vector3(0, 0, -360f), duration, RotateMode.FastBeyond360).SetEase(Ease.InOutSine).SetLink(go);
        yield return path.WaitForCompletion();
        if (fx != null)
            fx.Release();
        else
            Destroy(go);
    }

    GameObject SpawnFx(GameObject prefab, Vector3 worldPos, Color tint, float scale, float zRotation, float length = 0f)
    {
        if (prefab == null)
            return null;
        GameObject go = Instantiate(prefab, worldPos + Vector3.back, Quaternion.Euler(0, 0, zRotation), m_fxContainer);
        go.transform.localScale = Vector3.one * CellSize * scale;
        FxPlayer fx = go.GetComponent<FxPlayer>();
        if (fx != null)
            fx.Play(tint, length);
        return go;
    }

    void SpawnFxDelayed(GameObject prefab, Vector3 worldPos, Color tint, float delay)
    {
        if (prefab == null)
            return;
        DOVirtual.DelayedCall(delay, () => SpawnFx(prefab, worldPos, tint, 1f, 0f), false).SetLink(gameObject);
    }
    #endregion

    #region +++++ Gravity / refill / shuffle
    // falls: gems moving down (data already moved). spawns: new gems with their start row above the board.
    public IEnumerator IECollapse(List<(CellData from, CellData to)> falls, List<(CellData cell, int startRow)> spawns)
    {
        int width = Width, height = Height;
        var newViews = new GemView[width, height];
        var movedFrom = new HashSet<(int, int)>();
        foreach (var f in falls)
            movedFrom.Add((f.from.x, f.from.y));
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                if (!movedFrom.Contains((x, y)))
                    newViews[x, y] = m_views[x, y];

        float wait = 0f;
        foreach (var f in falls)
        {
            GemView v = m_views[f.from.x, f.from.y];
            newViews[f.to.x, f.to.y] = v;
            if (v == null)
                continue;
            float d = FallDuration(f.from.y - f.to.y);
            float delay = f.to.x * 0.012f;
            v.FallTo(CellCorner(f.to.x, f.to.y), d, delay);
            wait = Mathf.Max(wait, delay + d + 0.23f);
        }

        int popSounds = 0;
        foreach (var s in spawns)
        {
            Vector3 start = CellCorner(s.cell.x, s.startRow);
            GemView v = CreateGemView(s.cell, start);
            newViews[s.cell.x, s.cell.y] = v;
            float d = FallDuration(s.startRow - s.cell.y);
            float delay = s.cell.x * 0.012f;
            // fade in while entering from above the board
            v.Appear(0.2f, delay);
            v.FallTo(CellCorner(s.cell.x, s.cell.y), d, delay);
            wait = Mathf.Max(wait, delay + d + 0.23f);
            if (popSounds < 3)
            {
                popSounds++;
                DOVirtual.DelayedCall(delay + d, () => Match3AudioConfig.Play(m_audio.gemPopIn), false).SetLink(gameObject);
            }
        }
        m_views = newViews;
        yield return new WaitForSeconds(wait);
    }

    float FallDuration(int cells)
    {
        return Mathf.Max(m_config.minFallDuration, Mathf.Sqrt(Mathf.Max(1, cells)) / Mathf.Sqrt(m_config.fallSpeed) * 0.55f);
    }

    // Gems shrink away, the data is shuffled, then the new layout grows back in
    public IEnumerator IEShuffleBoardVisual()
    {
        HideHint();
        int width = Width, height = Height;
        Sequence hide = DOTween.Sequence().SetLink(gameObject);
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                if (m_views[x, y] != null)
                    hide.Insert((x + y) * 0.02f, m_views[x, y].Hide(0.25f, 0f, true));
        yield return hide.WaitForCompletion();

        Sequence show = DOTween.Sequence().SetLink(gameObject);
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                CellData cell = m_generatedBoard.GetCellData(x, y);
                m_views[x, y] = null;
                if (cell == null || !cell.HasGem)
                    continue;
                GemView v = CreateGemView(cell, CellCorner(x, y));
                m_views[x, y] = v;
                show.Insert((x + y) * 0.02f, v.Appear(0.3f, 0f));
            }
        }
        Match3AudioConfig.Play(m_audio.gemPopIn);
        yield return show.WaitForCompletion();
    }
    #endregion

    //++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
    // Grid Object Class (the grid only needs a placeholder per cell)
    //++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
    private class RuntimeVisualCell { }

    IEnumerable<CellData> SortedByDistance(List<CellData> cells, Vector3 center)
    {
        var list = new List<CellData>(cells);
        list.Sort((a, b) => (CellCenter(a) - center).sqrMagnitude.CompareTo((CellCenter(b) - center).sqrMagnitude));
        return list;
    }
}
