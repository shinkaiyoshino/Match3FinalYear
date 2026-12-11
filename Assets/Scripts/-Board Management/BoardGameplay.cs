using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using CodeMonkey.Utils;
using UnityEngine.EventSystems;

// Board rules: input, swap, match shapes, special gems, combos, chain reactions, gravity, shuffle, hint, finale.
// Data changes here first; BoardVisual animates them. Rules/timing come from Match3Config.
//
// Special gems:
//   match 4 in a line      -> line bomb (clears a column for a horizontal match, a row for a vertical one)
//   L / T / + shape        -> square bomb (3x3)
//   match 5 in a line      -> colour bomb (swap it with any gem to clear every gem of that type)
//   2x2 square             -> seeker (clears a plus around itself, then flies to a gem)
//   Specials fire when swapped (config swapFiresSpecials, no match needed), when matched, or when hit by a blast.
//   Swapping two specials always combines them (see IESwapCombo).
public class BoardGameplay : MonoBehaviour
{
    private GameMaster m_gameMaster;
    private BoardGenerator m_board;
    private BoardVisual m_visual;
    private Match3Config m_config;

    private bool m_isInputEnabled = false;

    // input
    private CellData m_selected;
    private Vector2 m_downPos;
    private bool m_pointerDown;
    private bool m_swipeUsed;
    private bool m_pressedOnSelected;

    // hint
    private float m_idleTimer;
    private bool m_hintShown;

    public void Init(GameMaster gameMaster, BoardGenerator boardGenerator, BoardVisual boardVisual, Match3Config config)
    {
        m_gameMaster = gameMaster;
        m_board = boardGenerator;
        m_visual = boardVisual;
        m_config = config;
        m_selected = null;
        m_pointerDown = false;
        ResetIdle();
    }

    public void UpdateGameplayState(GameState curState)
    {
        m_isInputEnabled = curState == GameState.PlayerMove;
        if (!m_isInputEnabled)
        {
            m_pointerDown = false;
            if (m_visual != null && m_board != null)
            {
                Deselect();
                ResetIdle();
            }
        }
    }

    private void Update()
    {
        if (!m_gameMaster || m_board == null)
            return;
        if (m_gameMaster.GetCurrentGameState() != GameState.PlayerMove || !m_isInputEnabled)
            return;
        InputHandling();
        HintTick();
    }

    //--------------------------------------------------------------------
    // Input: swipe a gem, or tap a gem then tap a neighbour
    //--------------------------------------------------------------------
    void InputHandling()
    {
        if (Input.GetMouseButtonDown(0))
        {
            ResetIdle();
            // a press on a UI button (menu / back) is not a board press
            if (IsPointerOverButton())
                return;
            Vector2 pos = UtilsClass.GetMouseWorldPosition();
            CellData cell = m_board.GetCellDataFromWorldPos(pos);
            if (cell == null || cell.IsBlocked || !cell.HasGem)
            {
                Deselect();
                return;
            }

            if (m_selected != null && cell != m_selected && m_config.allowTapToSwap && IsAdjacent(m_selected, cell))
            {
                CellData from = m_selected;
                Deselect();
                StartSwap(from, cell);
                return;
            }

            m_pressedOnSelected = cell == m_selected;
            if (!m_pressedOnSelected)
            {
                Deselect();
                Select(cell);
            }
            m_pointerDown = true;
            m_swipeUsed = false;
            m_downPos = pos;
        }

        if (m_pointerDown && Input.GetMouseButton(0) && m_selected != null && !m_swipeUsed)
        {
            Vector2 drag = (Vector2)UtilsClass.GetMouseWorldPosition() - m_downPos;
            if (drag.magnitude >= m_config.dragThresholdInCells * m_board.GetCellSize())
            {
                m_swipeUsed = true;
                Vector2Int dir = DetectDragDirection(drag);
                CellData from = m_selected;
                CellData target = m_board.GetCellData(from.x + dir.x, from.y + dir.y);
                Deselect();
                if (target != null && !target.IsBlocked && target.HasGem)
                    StartSwap(from, target);
            }
        }

        if (Input.GetMouseButtonUp(0))
        {
            if (m_pointerDown && !m_swipeUsed && (m_pressedOnSelected || !m_config.allowTapToSwap))
                Deselect(); // second tap on the same gem (or tap-to-swap off) lets go of it
            m_pointerDown = false;
        }
    }

    // Only buttons block the board (background images on the canvases do not)
    static readonly List<RaycastResult> s_uiHits = new List<RaycastResult>();
    static bool IsPointerOverButton()
    {
        if (EventSystem.current == null)
            return false;
        var data = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
        s_uiHits.Clear();
        EventSystem.current.RaycastAll(data, s_uiHits);
        foreach (var hit in s_uiHits)
            if (hit.gameObject != null && hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null)
                return true;
        return false;
    }

    void Select(CellData cell)
    {
        m_selected = cell;
        m_visual.SelectVisualCell(cell);
    }

    void Deselect()
    {
        if (m_selected != null)
        {
            m_visual.DeselectVisualCell(m_selected);
            m_selected = null;
        }
    }

    Vector2Int DetectDragDirection(Vector2 drag)
    {
        if (Mathf.Abs(drag.x) > Mathf.Abs(drag.y))
            return drag.x > 0 ? Vector2Int.right : Vector2Int.left;
        return drag.y > 0 ? Vector2Int.up : Vector2Int.down;
    }

    static bool IsAdjacent(CellData a, CellData b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;

    void StartSwap(CellData from, CellData to)
    {
        ResetIdle();
        StartCoroutine(IESwapAndCheck(from, to));
    }

    //--------------------------------------------------------------------
    // Hint after a few idle seconds
    //--------------------------------------------------------------------
    void HintTick()
    {
        if (m_config.hintDelay <= 0f || m_hintShown || m_selected != null)
            return;
        m_idleTimer += Time.deltaTime;
        if (m_idleTimer < m_config.hintDelay)
            return;
        if (m_board.FindPossibleMove(out CellData a, out CellData b))
        {
            m_visual.ShowHint(a, b);
            m_hintShown = true;
        }
        else
            m_idleTimer = 0f;
    }

    void ResetIdle()
    {
        m_idleTimer = 0f;
        if (m_hintShown && m_visual != null)
            m_visual.HideHint();
        m_hintShown = false;
    }

    //--------------------------------------------------------------------
    // Swap and check match logic
    //--------------------------------------------------------------------
    IEnumerator IESwapAndCheck(CellData from, CellData to)
    {
        m_gameMaster.SetGameState(GameState.Busy);

        //Swap visually, then logically (the dragged gem is now in 'to')
        yield return StartCoroutine(m_visual.IESwapAnimation(from, to));
        CellData.SwapContent(from, to);

        bool isCombo = (from.HasSpecial && to.HasSpecial) ||
                       from.specialType == GemSpecialType.BombClearSameGem ||
                       to.specialType == GemSpecialType.BombClearSameGem ||
                       (m_config.swapFiresSpecials && (from.HasSpecial || to.HasSpecial));
        if (isCombo)
        {
            m_gameMaster.OnMoveSpend();
            yield return StartCoroutine(IESwapCombo(from, to));
        }
        else
        {
            List<MatchGroup> groups = FindMatchGroups(new List<CellData> { to, from });
            if (groups.Count == 0)
            {
                // No match -> swap back (no move spent)
                CellData.SwapContent(from, to);
                yield return StartCoroutine(m_visual.IESwapAnimation(from, to, true));
                m_gameMaster.SetGameState(GameState.PlayerMove);
                yield break;
            }
            m_gameMaster.OnMoveSpend();
            yield return StartCoroutine(IEResolveBoard(groups, 0));
        }

        yield return StartCoroutine(IEEnsurePlayableBoard());
        m_gameMaster.OnTurnResolved();
    }

    //--------------------------------------------------------------------
    // Two specials (or a colour bomb) swapped together
    //--------------------------------------------------------------------
    IEnumerator IESwapCombo(CellData from, CellData to)
    {
        var acts = new List<Activation>();
        GemSpecialType dragged = to.specialType;
        GemSpecialType other = from.specialType;

        if (dragged == GemSpecialType.BombClearSameGem || other == GemSpecialType.BombClearSameGem)
        {
            CellData bomb = dragged == GemSpecialType.BombClearSameGem ? to : from;
            CellData partner = bomb == to ? from : to;

            if (partner.specialType == GemSpecialType.BombClearSameGem)
            {
                // Colour bomb + colour bomb: the whole board
                yield return StartCoroutine(m_visual.IEMergeForCombo(partner, bomb));
                partner.ClearContent();
                acts.Add(new Activation { x = bomb.x, y = bomb.y, kind = BlastKind.ClearAll });
            }
            else if (partner.HasSpecial)
            {
                // Colour bomb + special: every gem of the partner's type becomes that special, then they all fire
                GemType color = partner.currentContainedGem.gemType;
                GemSpecialType special = partner.specialType;
                var targets = new List<CellData>();
                ForEachCell(c =>
                {
                    if (c != partner && c.HasGem && !c.HasSpecial && c.currentContainedGem.gemType == color)
                        targets.Add(c);
                });
                m_visual.PlayBlastFx(new Activation { x = bomb.x, y = bomb.y, kind = BlastKind.Color }, targets);
                yield return StartCoroutine(m_visual.IEClearCells(new Dictionary<CellData, float> { { bomb, 0f } }));
                bomb.ClearContent();

                float pitch = 1f;
                foreach (var t in targets)
                {
                    GemSpecialType s = GlobalFunction.IsLineBomb(special)
                        ? (Random.value < 0.5f ? GemSpecialType.BombHorizontal : GemSpecialType.BombVertical)
                        : special;
                    t.specialType = s;
                    m_visual.MorphToSpecial(t, s, Mathf.Min(pitch, 1.4f));
                    pitch += 0.03f;
                    yield return new WaitForSeconds(m_config.blastStaggerPerCell * 1.5f);
                }
                yield return new WaitForSeconds(0.35f);
                acts.Add(ActivationFor(partner));
                foreach (var t in targets)
                    acts.Add(ActivationFor(t));
            }
            else
            {
                // Colour bomb + normal gem: clear every gem of that type
                acts.Add(new Activation { x = bomb.x, y = bomb.y, kind = BlastKind.Color, color = partner.currentContainedGem.gemType });
            }
        }
        else if (!(from.HasSpecial && to.HasSpecial))
        {
            // One special swapped with a normal gem: it fires where it landed (any match the normal gem
            // made is resolved after the blast and the refill)
            CellData special = to.HasSpecial ? to : from;
            acts.Add(ActivationFor(special));
        }
        else
        {
            // Two specials: the dragged one merges onto the other's cell ('to' keeps the dragged gem)
            yield return StartCoroutine(m_visual.IEMergeForCombo(from, to));
            GemScriptableObj gem = to.currentContainedGem;
            from.ClearContent();

            bool line1 = GlobalFunction.IsLineBomb(dragged), line2 = GlobalFunction.IsLineBomb(other);
            bool square1 = dragged == GemSpecialType.BombSquare, square2 = other == GemSpecialType.BombSquare;
            bool seeker1 = dragged == GemSpecialType.Seeker, seeker2 = other == GemSpecialType.Seeker;

            if (line1 && line2)
                acts.Add(new Activation { x = to.x, y = to.y, kind = BlastKind.Cross, gem = gem });
            else if ((line1 && square2) || (square1 && line2))
                acts.Add(new Activation { x = to.x, y = to.y, kind = BlastKind.BigCross, gem = gem });
            else if (square1 && square2)
                acts.Add(new Activation { x = to.x, y = to.y, kind = BlastKind.BigSquare, radius = m_config.doubleSquareBombRadius, gem = gem });
            else if (seeker1 && seeker2)
            {
                for (int i = 0; i < Mathf.Max(1, m_config.doubleSeekerCount); i++)
                    acts.Add(new Activation { x = to.x, y = to.y, kind = BlastKind.Seeker, gem = gem });
            }
            else
            {
                // Seeker + line / square: the seeker carries the other special to its target
                GemSpecialType carried = seeker1 ? other : dragged;
                acts.Add(new Activation { x = to.x, y = to.y, kind = BlastKind.Seeker, carried = carried, gem = gem });
            }
        }

        yield return StartCoroutine(IEProcessActivations(acts, null, 1));
        yield return StartCoroutine(IECollapse());
        yield return StartCoroutine(IEResolveBoard(FindMatchGroups(null), 1));
    }

    //--------------------------------------------------------------------
    // Resolve matches + cascades until the board is still
    //--------------------------------------------------------------------
    IEnumerator IEResolveBoard(List<MatchGroup> groups, int cascade)
    {
        while (groups != null && groups.Count > 0)
        {
            cascade++;
            yield return StartCoroutine(IEResolveGroups(groups, cascade));
            yield return StartCoroutine(IECollapse());
            groups = FindMatchGroups(null);
        }
    }

    IEnumerator IEResolveGroups(List<MatchGroup> groups, int cascade)
    {
        var acts = new List<Activation>();
        var created = new HashSet<CellData>();
        foreach (var g in groups)
        {
            g.score = ComputeGroupScore(g, cascade);
            m_gameMaster.AddScore(g.score);
            foreach (var c in g.cells)
            {
                if (c == g.pivot && g.create != GemSpecialType.None)
                    continue;
                if (c.HasSpecial)
                    acts.Add(ActivationFor(c)); // matched specials fire after the match clears
            }
        }

        yield return StartCoroutine(m_visual.IEResolveGroups(groups, cascade));

        foreach (var g in groups)
        {
            foreach (var c in g.cells)
            {
                if (c == g.pivot && g.create != GemSpecialType.None)
                {
                    c.specialType = g.create;
                    created.Add(c);
                }
                else
                    c.ClearContent();
            }
        }

        if (acts.Count > 0)
            yield return StartCoroutine(IEProcessActivations(acts, created, cascade));
    }

    int ComputeGroupScore(MatchGroup g, int cascade)
    {
        int mult = m_config.match3Multiplier;
        if (g.longestRun >= 5 || g.create == GemSpecialType.BombClearSameGem || g.create == GemSpecialType.BombSquare)
            mult = m_config.match5Multiplier;
        else if (g.longestRun == 4)
            mult = m_config.match4Multiplier;
        return Mathf.RoundToInt(g.cells.Count * m_config.scorePerGem * mult * CascadeMultiplier(cascade));
    }

    float CascadeMultiplier(int cascade)
    {
        return Mathf.Min(m_config.maxCascadeMultiplier, 1f + m_config.cascadeBonusStep * Mathf.Max(0, cascade - 1));
    }

    //--------------------------------------------------------------------
    // Blasts, resolved in waves: specials hit by a blast fire in the next wave
    //--------------------------------------------------------------------
    IEnumerator IEProcessActivations(List<Activation> initial, HashSet<CellData> protectedCells, int cascade)
    {
        var triggered = new HashSet<CellData>();
        foreach (var a in initial)
        {
            CellData origin = m_board.GetCellData(a.x, a.y);
            if (origin != null)
                triggered.Add(origin);
        }
        var queue = new List<Activation>(initial);
        var reserved = new HashSet<CellData>();
        int safety = 0;

        while (queue.Count > 0 && safety++ < 64)
        {
            List<Activation> wave = queue;
            queue = new List<Activation>();
            var clear = new Dictionary<CellData, float>();
            var flights = new List<(Activation act, CellData target, Coroutine co)>();

            void Hit(CellData c, float delay)
            {
                if (c == null || c.IsBlocked || !c.HasGem)
                    return;
                if (protectedCells != null && protectedCells.Contains(c))
                    return;
                if (c.HasSpecial && !triggered.Contains(c))
                {
                    triggered.Add(c);
                    queue.Add(ActivationFor(c));
                    return;
                }
                if (!clear.TryGetValue(c, out float existing) || existing > delay)
                    clear[c] = delay;
            }

            // the specials about to fire swell and brighten for a moment (anticipation)
            var charging = new List<CellData>();
            foreach (var act in wave)
            {
                CellData origin = m_board.GetCellData(act.x, act.y);
                if (origin != null && origin.HasGem && !charging.Contains(origin))
                    charging.Add(origin);
            }
            if (charging.Count > 0)
                yield return StartCoroutine(m_visual.IEChargeSpecials(charging));

            foreach (var act in wave)
            {
                List<(CellData cell, float delay)> affected = ComputeAffected(act, out List<CellData> colorTargets);
                m_visual.PlayBlastFx(act, colorTargets);
                foreach (var hit in affected)
                    Hit(hit.cell, hit.delay);

                if (act.kind == BlastKind.Seeker)
                {
                    CellData origin = m_board.GetCellData(act.x, act.y);
                    CellData target = PickSeekerTarget(origin, clear, reserved, protectedCells);
                    if (target != null)
                    {
                        reserved.Add(target);
                        Color tint = Color.white;
                        Coroutine co = StartCoroutine(m_visual.IESeekerFlight(m_visual.CellCenter(act.x, act.y), target, tint));
                        flights.Add((act, target, co));
                    }
                }
            }

            yield return StartCoroutine(IEClearAndScore(clear, cascade, wave[0]));

            if (flights.Count > 0)
            {
                foreach (var f in flights)
                    yield return f.co;
                var landing = new Dictionary<CellData, float>();
                foreach (var f in flights)
                {
                    CellData t = f.target;
                    if (f.act.carried != GemSpecialType.None)
                    {
                        // carried special fires where the seeker lands
                        triggered.Add(t);
                        queue.Add(new Activation
                        {
                            x = t.x, y = t.y, kind = Activation.KindOf(f.act.carried),
                            radius = m_config.squareBombRadius, gem = f.act.gem
                        });
                    }
                    else if (t.HasGem && !t.IsBlocked)
                    {
                        if (t.HasSpecial && !triggered.Contains(t))
                        {
                            triggered.Add(t);
                            queue.Add(ActivationFor(t));
                        }
                        else
                            landing[t] = 0f;
                    }
                }
                if (landing.Count > 0)
                    yield return StartCoroutine(IEClearAndScore(landing, cascade, null));
            }

            if (queue.Count > 0)
                yield return new WaitForSeconds(m_config.chainWaveDelay);
        }
    }

    IEnumerator IEClearAndScore(Dictionary<CellData, float> clear, int cascade, Activation scoreAt)
    {
        if (clear.Count == 0)
            yield break;
        int points = Mathf.RoundToInt(clear.Count * m_config.scorePerBlastedGem * CascadeMultiplier(cascade));
        m_gameMaster.AddScore(points);
        if (scoreAt != null)
            m_visual.ShowScorePopup(m_visual.CellCenter(scoreAt.x, scoreAt.y), points, Color.white);
        yield return StartCoroutine(m_visual.IEClearCells(clear));
        foreach (var c in clear.Keys)
            c.ClearContent();
    }

    List<(CellData, float)> ComputeAffected(Activation act, out List<CellData> colorTargets)
    {
        var list = new List<(CellData, float)>();
        colorTargets = null;
        float st = m_config.blastStaggerPerCell;
        int w = m_board.GetWidth(), h = m_board.GetHeight();
        int x = act.x, y = act.y;
        list.Add((m_board.GetCellData(x, y), 0f));

        void Row(int row) { for (int i = 0; i < w; i++) list.Add((m_board.GetCellData(i, row), Mathf.Abs(i - x) * st)); }
        void Col(int col) { for (int j = 0; j < h; j++) list.Add((m_board.GetCellData(col, j), Mathf.Abs(j - y) * st)); }
        void Square(int r)
        {
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                    list.Add((m_board.GetCellData(x + dx, y + dy), Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * st * 2f));
        }

        switch (act.kind)
        {
            case BlastKind.Row: Row(y); break;
            case BlastKind.Column: Col(x); break;
            case BlastKind.Square: Square(Mathf.Max(1, act.radius)); break;
            case BlastKind.BigSquare: Square(Mathf.Max(1, act.radius)); break;
            case BlastKind.Cross: Row(y); Col(x); break;
            case BlastKind.BigCross:
                for (int d = -1; d <= 1; d++) { Row(y + d); Col(x + d); }
                break;
            case BlastKind.Seeker:
                list.Add((m_board.GetCellData(x + 1, y), st));
                list.Add((m_board.GetCellData(x - 1, y), st));
                list.Add((m_board.GetCellData(x, y + 1), st));
                list.Add((m_board.GetCellData(x, y - 1), st));
                break;
            case BlastKind.Color:
            {
                GemType color = act.color != GemType.None ? act.color : MostCommonGemType();
                colorTargets = new List<CellData>();
                var targets = colorTargets;
                ForEachCell(c =>
                {
                    if (c.HasGem && c.specialType != GemSpecialType.BombClearSameGem && c.currentContainedGem.gemType == color)
                        targets.Add(c);
                });
                for (int i = 0; i < colorTargets.Count; i++)
                    list.Add((colorTargets[i], 0.15f + i * st));
                break;
            }
            case BlastKind.ClearAll:
                ForEachCell(c => list.Add((c, (Mathf.Abs(c.x - x) + Mathf.Abs(c.y - y)) * st)));
                break;
        }
        return list;
    }

    Activation ActivationFor(CellData c)
    {
        return new Activation
        {
            x = c.x,
            y = c.y,
            kind = Activation.KindOf(c.specialType),
            radius = m_config.squareBombRadius,
            gem = c.currentContainedGem
        };
    }

    CellData PickSeekerTarget(CellData origin, Dictionary<CellData, float> clearing, HashSet<CellData> reserved, HashSet<CellData> protectedCells)
    {
        var candidates = new List<CellData>();
        ForEachCell(c =>
        {
            if (c == origin || !c.HasGem || c.IsBlocked || clearing.ContainsKey(c) || reserved.Contains(c))
                return;
            if (protectedCells != null && protectedCells.Contains(c))
                return;
            if (origin != null && Mathf.Abs(c.x - origin.x) + Mathf.Abs(c.y - origin.y) <= 1)
                return;
            candidates.Add(c);
        });
        return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)];
    }

    GemType MostCommonGemType()
    {
        var counts = new Dictionary<GemType, int>();
        ForEachCell(c =>
        {
            if (!c.HasGem || c.specialType == GemSpecialType.BombClearSameGem)
                return;
            GemType t = c.currentContainedGem.gemType;
            counts[t] = counts.TryGetValue(t, out int n) ? n + 1 : 1;
        });
        GemType best = GemType.None;
        int bestCount = -1;
        foreach (var pair in counts)
            if (pair.Value > bestCount) { best = pair.Key; bestCount = pair.Value; }
        return best;
    }

    //--------------------------------------------------------------------
    // Match scan: runs of 3+, 2x2 squares, joined into groups by shared cells
    //--------------------------------------------------------------------
    List<MatchGroup> FindMatchGroups(List<CellData> preferredPivots)
    {
        int w = m_board.GetWidth(), h = m_board.GetHeight();
        var shapes = new List<List<CellData>>();
        var shapeKind = new List<int>(); // 0 = horizontal run, 1 = vertical run, 2 = square

        // horizontal runs
        for (int y = 0; y < h; y++)
        {
            int x = 0;
            while (x < w)
            {
                CellData start = m_board.GetCellData(x, y);
                var run = new List<CellData> { start };
                int next = x + 1;
                while (next < w && GlobalFunction.CanMatch(start, m_board.GetCellData(next, y)))
                {
                    run.Add(m_board.GetCellData(next, y));
                    next++;
                }
                if (run.Count >= 3 && GlobalFunction.CanMatch(start, start)) { shapes.Add(run); shapeKind.Add(0); }
                x = next;
            }
        }
        // vertical runs
        for (int x = 0; x < w; x++)
        {
            int y = 0;
            while (y < h)
            {
                CellData start = m_board.GetCellData(x, y);
                var run = new List<CellData> { start };
                int next = y + 1;
                while (next < h && GlobalFunction.CanMatch(start, m_board.GetCellData(x, next)))
                {
                    run.Add(m_board.GetCellData(x, next));
                    next++;
                }
                if (run.Count >= 3 && GlobalFunction.CanMatch(start, start)) { shapes.Add(run); shapeKind.Add(1); }
                y = next;
            }
        }
        // 2x2 squares
        if (m_config.squareMatchCreatesSeeker)
        {
            for (int x = 0; x < w - 1; x++)
            {
                for (int y = 0; y < h - 1; y++)
                {
                    CellData a = m_board.GetCellData(x, y), b = m_board.GetCellData(x + 1, y);
                    CellData c = m_board.GetCellData(x, y + 1), d = m_board.GetCellData(x + 1, y + 1);
                    if (GlobalFunction.CanMatch(a, b) && GlobalFunction.CanMatch(a, c) && GlobalFunction.CanMatch(a, d))
                    {
                        shapes.Add(new List<CellData> { a, b, c, d });
                        shapeKind.Add(2);
                    }
                }
            }
        }

        // union shapes sharing a cell
        int[] parent = new int[shapes.Count];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
        var owner = new Dictionary<CellData, int>();
        for (int i = 0; i < shapes.Count; i++)
        {
            foreach (var cell in shapes[i])
            {
                if (owner.TryGetValue(cell, out int o))
                    parent[Find(i)] = Find(o);
                else
                    owner[cell] = i;
            }
        }

        var byRoot = new Dictionary<int, List<int>>();
        for (int i = 0; i < shapes.Count; i++)
        {
            int r = Find(i);
            if (!byRoot.TryGetValue(r, out var l)) byRoot[r] = l = new List<int>();
            l.Add(i);
        }

        var groups = new List<MatchGroup>();
        foreach (var members in byRoot.Values)
        {
            var g = new MatchGroup();
            var cellSet = new HashSet<CellData>();
            bool hasH = false, hasV = false, hasSquare = false;
            List<CellData> longest = null;
            int longestKind = 0;
            var inH = new HashSet<CellData>();
            var inV = new HashSet<CellData>();
            foreach (int i in members)
            {
                foreach (var cell in shapes[i])
                    if (cellSet.Add(cell))
                        g.cells.Add(cell);
                if (shapeKind[i] == 2) { hasSquare = true; continue; }
                if (shapeKind[i] == 0) { hasH = true; inH.UnionWith(shapes[i]); }
                else { hasV = true; inV.UnionWith(shapes[i]); }
                if (longest == null || shapes[i].Count > longest.Count) { longest = shapes[i]; longestKind = shapeKind[i]; }
            }
            g.gem = g.cells[0].currentContainedGem;
            g.longestRun = longest != null ? longest.Count : 2;

            // which special does this shape make?
            if (g.longestRun >= 5)
                g.create = GemSpecialType.BombClearSameGem;
            else if (hasH && hasV)
                g.create = GemSpecialType.BombSquare;
            else if (g.longestRun == 4)
            {
                bool horizontalMatch = longestKind == 0;
                g.create = (horizontalMatch == m_config.lineBombPerpendicularToMatch) ? GemSpecialType.BombVertical : GemSpecialType.BombHorizontal;
            }
            else if (hasSquare)
                g.create = GemSpecialType.Seeker;

            if (g.create != GemSpecialType.None)
                g.pivot = PickPivot(g, preferredPivots, inH, inV, longest);
            if (g.pivot == null)
                g.create = GemSpecialType.None;
            groups.Add(g);
        }
        return groups;
    }

    CellData PickPivot(MatchGroup g, List<CellData> preferred, HashSet<CellData> inH, HashSet<CellData> inV, List<CellData> longest)
    {
        bool Free(CellData c) => c != null && !c.HasSpecial;
        if (preferred != null)
            foreach (var p in preferred)
                if (g.cells.Contains(p) && Free(p))
                    return p;
        if (g.create == GemSpecialType.BombSquare)
            foreach (var c in g.cells)
                if (inH.Contains(c) && inV.Contains(c) && Free(c))
                    return c;
        if (longest != null && Free(longest[longest.Count / 2]))
            return longest[longest.Count / 2];
        foreach (var c in g.cells)
            if (Free(c))
                return c;
        return null;
    }

    //--------------------------------------------------------------------
    // Gravity + refill
    //--------------------------------------------------------------------
    IEnumerator IECollapse()
    {
        int w = m_board.GetWidth(), h = m_board.GetHeight();
        var falls = new List<(CellData from, CellData to)>();
        var spawns = new List<(CellData cell, int startRow)>();
        for (int x = 0; x < w; x++)
        {
            var slots = new List<CellData>();
            for (int y = 0; y < h; y++)
            {
                CellData c = m_board.GetCellData(x, y);
                if (c != null && !c.IsBlocked)
                    slots.Add(c);
            }
            int write = 0;
            for (int read = 0; read < slots.Count; read++)
            {
                if (!slots[read].HasGem)
                    continue;
                if (read != write)
                {
                    slots[write].TakeContentFrom(slots[read]);
                    falls.Add((slots[read], slots[write]));
                }
                write++;
            }
            // new gems start just above the column's top open cell (on shaped boards they don't cross blocked rows above it)
            int spawnBase = slots.Count > 0 ? slots[slots.Count - 1].y + 1 : h;
            for (int k = write; k < slots.Count; k++)
            {
                slots[k].currentContainedGem = m_board.GetRandomGem();
                slots[k].specialType = GemSpecialType.None;
                spawns.Add((slots[k], spawnBase + (k - write)));
            }
        }
        if (falls.Count == 0 && spawns.Count == 0)
            yield break;
        yield return StartCoroutine(m_visual.IECollapse(falls, spawns));
    }

    //--------------------------------------------------------------------
    // Shuffle board when there no possible move
    //--------------------------------------------------------------------
    IEnumerator IEEnsurePlayableBoard()
    {
        if (m_board.IsTherePossibleMove())
            yield break;
        m_gameMaster.SetGameState(GameState.Busy);
        int tries = 0;
        do
        {
            ShuffleBoardData();
            tries++;
        } while ((!m_board.IsTherePossibleMove() || m_board.HasAnyMatchOnBoard()) && tries < 100);
        yield return StartCoroutine(m_visual.IEShuffleBoardVisual());
    }

    void ShuffleBoardData()
    {
        var cells = new List<CellData>();
        var contents = new List<(GemScriptableObj gem, GemSpecialType special)>();
        ForEachCell(c =>
        {
            if (!c.IsBlocked && c.HasGem)
            {
                cells.Add(c);
                contents.Add((c.currentContainedGem, c.specialType));
            }
        });
        for (int i = 0; i < contents.Count; i++)
        {
            int r = Random.Range(i, contents.Count);
            (contents[i], contents[r]) = (contents[r], contents[i]);
        }
        for (int i = 0; i < cells.Count; i++)
        {
            cells[i].currentContainedGem = contents[i].gem;
            cells[i].specialType = contents[i].special;
        }
    }

    //--------------------------------------------------------------------
    // Finale: leftover moves turn gems into line bombs that fire for bonus points
    //--------------------------------------------------------------------
    public IEnumerator IEPlayFinale(int movesLeft, System.Action onMoveConverted)
    {
        int conversions = Mathf.Min(movesLeft, m_config.finaleMaxConversions);
        var used = new HashSet<CellData>();
        for (int i = 0; i < movesLeft; i++)
        {
            onMoveConverted?.Invoke();
            if (i < conversions)
            {
                var candidates = new List<CellData>();
                ForEachCell(c => { if (c.HasGem && !c.HasSpecial && !c.IsBlocked && !used.Contains(c)) candidates.Add(c); });
                if (candidates.Count > 0)
                {
                    CellData pick = candidates[Random.Range(0, candidates.Count)];
                    used.Add(pick);
                    pick.specialType = Random.value < 0.5f ? GemSpecialType.BombHorizontal : GemSpecialType.BombVertical;
                    m_visual.MorphToSpecial(pick, pick.specialType, 1f + Mathf.Min(0.4f, i * 0.04f));
                }
                yield return new WaitForSeconds(m_config.finaleConvertInterval);
            }
        }
        yield return new WaitForSeconds(0.4f);

        // fire the specials two at a time, letting the board settle in between
        int safety = 0;
        while (safety++ < 40)
        {
            var specials = new List<CellData>();
            ForEachCell(c => { if (c.HasSpecial) specials.Add(c); });
            if (specials.Count == 0)
            {
                List<MatchGroup> groups = FindMatchGroups(null);
                if (groups.Count == 0)
                    break;
                yield return StartCoroutine(IEResolveBoard(groups, 0));
                continue;
            }
            var acts = new List<Activation>();
            for (int i = 0; i < Mathf.Min(2, specials.Count); i++)
                acts.Add(ActivationFor(specials[Random.Range(0, specials.Count)]));
            if (acts.Count == 2 && acts[0].x == acts[1].x && acts[0].y == acts[1].y)
                acts.RemoveAt(1);
            yield return StartCoroutine(IEProcessActivations(acts, null, 1));
            yield return StartCoroutine(IECollapse());
        }
    }

    //--------------------------------------------------------------------
    void ForEachCell(System.Action<CellData> action)
    {
        int w = m_board.GetWidth(), h = m_board.GetHeight();
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                CellData c = m_board.GetCellData(x, y);
                if (c != null)
                    action(c);
            }
    }
}
