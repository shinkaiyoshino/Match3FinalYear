using CodeMonkey.Utils;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/*
 * Level editor (scene Match3Gem_LevelEditor, used in Play Mode). Edits the level asset directly.
 * Hover a cell and:
 *   1-5          paint that gem (the level's gem list, in order)
 *   6 or 0       paint "random" (a random gem is picked each time the level starts)
 *   H / V        horizontal / vertical line bomb      B  square bomb (gift)
 *   C            colour bomb                          S  seeker (snowflake)
 *   N            remove the special
 *   Right click  paint the current cell type (Normal / Blocked)
 *   Tab          next cell type (Keypad 1 also works)
 * Whole level:
 *   G            fill every open cell with random gems that make no match (a fixed layout)
 *   F            set every open cell to "random" (a new layout each play)
 *   X            remove every special
 *   L            reload the asset (after changing width / height / gem list in the Inspector)
 *   [ / ]        previous / next level of the list
 * Changes are saved to the asset when you switch level and when Play Mode stops.
 */
public class LevelEditorTool : MonoBehaviour
{
    [Tooltip("Level being edited (the first of the list below if this is empty)")]
    [SerializeField] private LevelScriptableObj m_levelSO;
    [Tooltip("Optional: levels you can flip through with [ and ] (e.g. the same list as GameMaster)")]
    [SerializeField] private List<LevelScriptableObj> m_levels = new List<LevelScriptableObj>();
    [SerializeField] private Transform m_gemPrefab;
    [SerializeField] private Transform m_gridBackgroundPrefab;
    [SerializeField] private Transform m_cameraTransform;
    [SerializeField] private Transform m_gridContainer;
    [SerializeField] private TextMeshProUGUI m_levelText;
    [SerializeField] private TextMeshProUGUI m_currentCellType;
    [Tooltip("Optional text for the controls list (left empty: the controls are added under the brush text)")]
    [SerializeField] private TextMeshProUGUI m_helpText;
    [Tooltip("Special-gem art; left empty, the project's Match3VfxConfig is used")]
    [SerializeField] private Match3VfxConfig m_vfxConfig;
    [SerializeField] private float m_cellSize = 5f;

    private CustomGrid2D<EditorVisualCell> m_grid2D;
    private Dictionary<Vector2Int, CellData> m_cellLookup = new Dictionary<Vector2Int, CellData>();
    private int m_typeCount = 0;
    private CellScriptableObj m_selectedCellType;
    private int m_levelIndex;

    const string ControlsText =
        "1-5 gem   6/0 random   H/V line   B bomb   C colour   S seeker   N no special\n" +
        "Right click: paint cell type   Tab: next cell type\n" +
        "G random fixed fill   F all random   X clear specials   L reload   [ ] level";

    private void Awake()
    {
#if UNITY_EDITOR
        if (m_vfxConfig == null)
            m_vfxConfig = UnityEditor.AssetDatabase.LoadAssetAtPath<Match3VfxConfig>("Assets/ScriptableObjects/Config/Match3VfxConfig.asset");
#endif
        m_levels.RemoveAll(l => l == null);
        if (m_levelSO == null && m_levels.Count > 0)
            m_levelSO = m_levels[0];
        m_levelIndex = Mathf.Max(0, m_levels.IndexOf(m_levelSO));
        if (m_levelSO == null)
        {
            Debug.LogError("LevelEditorTool: no level assigned.");
            enabled = false;
            return;
        }
        BuildEditor();
    }

    //------------------------------------------------------------------
    // Build the editor grid from the level asset
    //------------------------------------------------------------------
    private void BuildEditor()
    {
        foreach (Transform child in m_gridContainer)
            Destroy(child.gameObject);

        m_grid2D = new CustomGrid2D<EditorVisualCell>(m_levelSO.width, m_levelSO.height, m_cellSize, true, m_gridContainer,
            (CustomGrid2D<EditorVisualCell> g, int x, int y) => new EditorVisualCell(this, g, x, y));

        if (m_levelSO.levelCellList == null)
            m_levelSO.levelCellList = new List<CellData>();
        bool isNewLevel = m_levelSO.levelCellList.Count == 0;
        // cells outside the board (width / height made smaller) are dropped
        int removed = m_levelSO.levelCellList.RemoveAll(c => c == null || c.x < 0 || c.y < 0 || c.x >= m_levelSO.width || c.y >= m_levelSO.height);
        RebuildLookup();

        for (int x = 0; x < m_grid2D.GetWidth(); x++)
        {
            for (int y = 0; y < m_grid2D.GetHeight(); y++)
            {
                CellData cell = GetLevelCellDataByPos(x, y);
                if (cell == null)
                {
                    // new cell: a normal cell; on a brand new level a gem that makes no match, else "random"
                    cell = new CellData { x = x, y = y, cellTypeInfo = DefaultCellType() };
                    m_levelSO.levelCellList.Add(cell);
                    m_cellLookup[new Vector2Int(x, y)] = cell;
                    cell.currentContainedGem = isNewLevel ? GetRandomValidGem(x, y) : m_levelSO.ramdomGenerateGem;
                }
                if (cell.cellTypeInfo == null)
                    cell.cellTypeInfo = DefaultCellType();
                CreateVisualCell(m_grid2D.GetCellObject(x, y), cell);
            }
        }
        if (isNewLevel || removed > 0)
            MarkDirty();
        Debug.Log($"LOG-LevelEditorTool: editing '{m_levelSO.name}' ({m_levelSO.width}x{m_levelSO.height})");

        m_grid2D.UpdateCamera(m_cameraTransform);
        m_typeCount = 0;
        SwapCellTypeEditor();
        RefreshLevelText();
        if (m_helpText != null)
            m_helpText.text = ControlsText;
    }

    private void Update()
    {
        if (m_grid2D == null)
            return;
        HandleLevelCommands();

        Vector3 mouseWorldPosition = UtilsClass.GetMouseWorldPosition();
        m_grid2D.GetXY(mouseWorldPosition, out int x, out int y);
        if (!IsValidPosition(x, y))
            return;
        EditorVisualCell cellObj = m_grid2D.GetCellObject(x, y);

        // gems (hold a key and sweep the mouse to paint several cells)
        for (int i = 0; i < 5; i++)
            if (Input.GetKey(KeyCode.Alpha1 + i) && i < m_levelSO.availableGemList.Count)
                cellObj.SetGem(m_levelSO.availableGemList[i], true);
        if (Input.GetKey(KeyCode.Alpha6) || Input.GetKey(KeyCode.Alpha0))
            cellObj.SetGem(m_levelSO.ramdomGenerateGem, true);

        // specials
        if (Input.GetKey(KeyCode.H)) cellObj.SetSpecial(GemSpecialType.BombHorizontal);
        if (Input.GetKey(KeyCode.V)) cellObj.SetSpecial(GemSpecialType.BombVertical);
        if (Input.GetKey(KeyCode.B)) cellObj.SetSpecial(GemSpecialType.BombSquare);
        if (Input.GetKey(KeyCode.C)) cellObj.SetSpecial(GemSpecialType.BombClearSameGem);
        if (Input.GetKey(KeyCode.S)) cellObj.SetSpecial(GemSpecialType.Seeker);
        if (Input.GetKey(KeyCode.N)) cellObj.SetSpecial(GemSpecialType.None);

        // cell type
        if (Input.GetMouseButton(1) && m_selectedCellType != null)
            cellObj.SetCellType(m_selectedCellType);
    }

    private void HandleLevelCommands()
    {
        if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Keypad1))
            SwapCellTypeEditor();
        if (Input.GetKeyDown(KeyCode.G))
            FillAll(randomPlaceholder: false);
        if (Input.GetKeyDown(KeyCode.F))
            FillAll(randomPlaceholder: true);
        if (Input.GetKeyDown(KeyCode.X))
            ForEachCell(c => c.SetSpecial(GemSpecialType.None));
        if (Input.GetKeyDown(KeyCode.L))
            SwitchTo(m_levelSO);
        if (m_levels.Count > 1 && Input.GetKeyDown(KeyCode.RightBracket))
            SwitchTo(m_levels[(m_levelIndex + 1) % m_levels.Count]);
        if (m_levels.Count > 1 && Input.GetKeyDown(KeyCode.LeftBracket))
            SwitchTo(m_levels[(m_levelIndex - 1 + m_levels.Count) % m_levels.Count]);
    }

    private void SwitchTo(LevelScriptableObj level)
    {
        SaveLevel();
        m_levelSO = level;
        m_levelIndex = Mathf.Max(0, m_levels.IndexOf(level));
        BuildEditor();
    }

    private void FillAll(bool randomPlaceholder)
    {
        // clear first so the "no match" check only sees gems placed in this pass
        ForEachCell(c => { if (!c.cellData.IsBlocked) c.cellData.currentContainedGem = null; });
        for (int x = 0; x < m_grid2D.GetWidth(); x++)
            for (int y = 0; y < m_grid2D.GetHeight(); y++)
            {
                var c = m_grid2D.GetCellObject(x, y);
                if (c.cellData.IsBlocked)
                    continue;
                c.SetGem(randomPlaceholder ? m_levelSO.ramdomGenerateGem : GetRandomValidGem(x, y));
            }
    }

    private void ForEachCell(System.Action<EditorVisualCell> action)
    {
        for (int x = 0; x < m_grid2D.GetWidth(); x++)
            for (int y = 0; y < m_grid2D.GetHeight(); y++)
                action(m_grid2D.GetCellObject(x, y));
    }

    //------------------------------------------------------------------
    // Helpers
    //------------------------------------------------------------------
    private CellScriptableObj DefaultCellType()
    {
        // the normal cell type (the list's first entry if none is marked Normal)
        foreach (var t in m_levelSO.availableCellTypeList)
            if (t != null && t.cellType == CellType.Normal)
                return t;
        return m_levelSO.availableCellTypeList.Count > 0 ? m_levelSO.availableCellTypeList[0] : null;
    }

    private GemScriptableObj GetRandomValidGem(int x, int y)
    {
        if (m_levelSO.availableGemList.Count == 0)
            return null;
        List<GemScriptableObj> validGemPool = new List<GemScriptableObj>(m_levelSO.availableGemList);

        // no 3 in a row: left 2 and down 2
        RemoveIfPair(validGemPool, GetLevelCellDataByPos(x - 1, y), GetLevelCellDataByPos(x - 2, y));
        RemoveIfPair(validGemPool, GetLevelCellDataByPos(x, y - 1), GetLevelCellDataByPos(x, y - 2));
        // no 2x2 square (it makes a seeker)
        CellData left = GetLevelCellDataByPos(x - 1, y), down = GetLevelCellDataByPos(x, y - 1), diag = GetLevelCellDataByPos(x - 1, y - 1);
        if (IsConcrete(left) && IsConcrete(down) && IsConcrete(diag) &&
            GlobalFunction.CompareGemType(left.currentContainedGem, down.currentContainedGem) &&
            GlobalFunction.CompareGemType(left.currentContainedGem, diag.currentContainedGem))
            GlobalFunction.RemoveGemTypeFromList(validGemPool, left.currentContainedGem);

        if (validGemPool.Count == 0)
            return m_levelSO.availableGemList[Random.Range(0, m_levelSO.availableGemList.Count)];
        return validGemPool[Random.Range(0, validGemPool.Count)];
    }

    private bool IsConcrete(CellData c)
    {
        return c != null && !c.IsBlocked && c.currentContainedGem != null && c.currentContainedGem.gemType != GemType.RandomGenerate;
    }

    private void RemoveIfPair(List<GemScriptableObj> pool, CellData a, CellData b)
    {
        if (IsConcrete(a) && IsConcrete(b) && GlobalFunction.CompareGemType(a.currentContainedGem, b.currentContainedGem))
            GlobalFunction.RemoveGemTypeFromList(pool, a.currentContainedGem);
    }

    private void RebuildLookup()
    {
        m_cellLookup.Clear();
        foreach (CellData cellData in m_levelSO.levelCellList)
            m_cellLookup[new Vector2Int(cellData.x, cellData.y)] = cellData;
    }

    private CellData GetLevelCellDataByPos(int x, int y)
    {
        return m_cellLookup.TryGetValue(new Vector2Int(x, y), out var c) ? c : null;
    }

    private void SwapCellTypeEditor()
    {
        int availableCellTypeCount = m_levelSO.availableCellTypeList.Count;
        if (availableCellTypeCount > 0)
        {
            m_typeCount %= availableCellTypeCount;
            m_selectedCellType = m_levelSO.availableCellTypeList[m_typeCount];
            m_typeCount = (m_typeCount + 1) % availableCellTypeCount;
        }
        string brush = m_selectedCellType != null
            ? $"Cell brush (right click): {m_selectedCellType.cellName}"
            : "ERROR: No Available Cell Types (Level cant be edit)";
        m_currentCellType.text = m_helpText == null ? brush + "\n" + ControlsText : brush;
    }

    private void RefreshLevelText()
    {
        string title = string.IsNullOrEmpty(m_levelSO.levelName) ? m_levelSO.name : m_levelSO.levelName;
        string index = m_levels.Count > 1 ? $"  ({m_levelIndex + 1}/{m_levels.Count})" : "";
        m_levelText.text = $"{title}{index}  -  {m_levelSO.width}x{m_levelSO.height}, {m_levelSO.moveAmount} moves, target {m_levelSO.targetScore:N0}";
    }

    private void CreateVisualCell(EditorVisualCell visualCell, CellData cellData)
    {
        visualCell.cellData = cellData;

        //Background cell
        Transform cellSlotVisualTransform = Instantiate(m_gridBackgroundPrefab, visualCell.GetWorldPosition(), Quaternion.identity);
        cellSlotVisualTransform.name = $"cell Bg: {cellData.x} - {cellData.y}";
        cellSlotVisualTransform.SetParent(m_gridContainer);
        cellSlotVisualTransform.localScale = Vector3.one * m_cellSize;
        visualCell.bgSpriteRenderer = cellSlotVisualTransform.Find("sprite").GetComponent<SpriteRenderer>();

        //Gem visual (GemView shows the special overlay too)
        Transform gemVisualTransform = Instantiate(m_gemPrefab, visualCell.GetWorldPosition(), Quaternion.identity);
        gemVisualTransform.SetParent(cellSlotVisualTransform);
        gemVisualTransform.localScale = Vector3.one;
        visualCell.gemView = gemVisualTransform.GetComponent<GemView>();
        visualCell.gemSpriteRenderer = gemVisualTransform.Find("sprite").GetComponent<SpriteRenderer>();
        visualCell.gemSpriteRenderer.sortingOrder = visualCell.bgSpriteRenderer.sortingOrder + 1;

        visualCell.Refresh();
    }

    private bool IsValidPosition(int x, int y)
    {
        return x >= 0 && y >= 0 && x < m_grid2D.GetWidth() && y < m_grid2D.GetHeight();
    }

    private void MarkDirty()
    {
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(m_levelSO);
#endif
    }

    private void SaveLevel()
    {
#if UNITY_EDITOR
        if (m_levelSO != null)
            UnityEditor.AssetDatabase.SaveAssetIfDirty(m_levelSO);
#endif
    }

    private void OnDisable()
    {
        SaveLevel();
    }

    //Visual cell wrapper to show board editor
    private class EditorVisualCell
    {
        public SpriteRenderer gemSpriteRenderer;
        public SpriteRenderer bgSpriteRenderer;
        public GemView gemView;
        public CellData cellData;

        private readonly LevelEditorTool tool;
        private readonly CustomGrid2D<EditorVisualCell> grid2D;
        private readonly int x;
        private readonly int y;

        public EditorVisualCell(LevelEditorTool tool, CustomGrid2D<EditorVisualCell> grid, int x, int y)
        {
            this.tool = tool;
            this.grid2D = grid;
            this.x = x;
            this.y = y;
        }

        public Vector3 GetWorldPosition()
        {
            return grid2D.GetWorldPos(x, y);
        }

        public void SetGem(GemScriptableObj gemSO, bool isMouseClick = false)
        {
            if (gemSO == null)
                return;
            if (cellData.IsBlocked)
            {
                if (isMouseClick)
                    Debug.LogWarning("LevelEditorTool: cannot place a gem in a blocked cell.");
                return;
            }
            if (cellData.currentContainedGem == gemSO)
                return;
            cellData.currentContainedGem = gemSO;
            Refresh();
            tool.MarkDirty();
        }

        public void SetSpecial(GemSpecialType special)
        {
            if (cellData.IsBlocked || cellData.specialType == special)
                return;
            cellData.specialType = special;
            Refresh();
            tool.MarkDirty();
        }

        public void SetCellType(CellScriptableObj cellType)
        {
            if (cellData.cellTypeInfo == cellType)
                return;
            cellData.cellTypeInfo = cellType;
            if (cellData.IsBlocked)
                cellData.specialType = GemSpecialType.None;
            else if (cellData.currentContainedGem == null)
                cellData.currentContainedGem = tool.m_levelSO.ramdomGenerateGem;
            Refresh();
            tool.MarkDirty();
        }

        public void Refresh()
        {
            if (cellData.cellTypeInfo != null)
                bgSpriteRenderer.sprite = cellData.cellTypeInfo.sprite;
            // same checkerboard as the game board, so special-gem art (white stripes / ribbons) reads the same way
            var vfx = tool.m_vfxConfig;
            if (vfx != null)
                bgSpriteRenderer.color = cellData.IsBlocked ? Color.white : ((x + y) % 2 == 0 ? vfx.cellColorA : vfx.cellColorB);
            bool show = !cellData.IsBlocked && cellData.currentContainedGem != null;
            gemSpriteRenderer.gameObject.SetActive(show);
            if (!show)
                return;
            if (gemView != null)
                gemView.Setup(cellData.currentContainedGem, cellData.specialType, tool.m_vfxConfig);
            else
                gemSpriteRenderer.sprite = cellData.currentContainedGem.sprite;
        }
    }
}
