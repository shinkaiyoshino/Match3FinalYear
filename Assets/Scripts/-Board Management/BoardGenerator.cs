using System.Collections.Generic;
using UnityEngine;

public class BoardGenerator : MonoBehaviour
{
    [Header("Board Configs")]
    [SerializeField] float m_cellSize = 5f;        // should match your CustomGrid2D cell size
    [SerializeField] int m_maxGenerateTries = 30;  // max attempts to regenerate when no available move found
    [SerializeField] private Transform m_gridContainer;

    private GameMaster m_gameMaster;
    private Match3Config m_config;
    private CustomGrid2D<RuntimeCell> m_runtimeGrid;
    private List<GemScriptableObj> m_gemPool = new List<GemScriptableObj>();
    private LevelScriptableObj m_runtimeOnlyLevel;
    private LevelScriptableObj m_selectedLevel;
    private CellData[,] m_cells;                   // O(1) lookup of the runtime cells (same objects as m_runtimeOnlyLevel.levelCellList)

    //small runtime wrapper to ref grid
    private class RuntimeCell
    {
        public CustomGrid2D<RuntimeCell> grid;
        public int x;
        public int y;
        public RuntimeCell(CustomGrid2D<RuntimeCell> g, int x, int y)
        {
            this.grid = g; this.x = x; this.y = y;
        }
    }

    #region ------------ Public Initial Func
    public void Init(GameMaster gameMaster, LevelScriptableObj selectedLevel, Match3Config config)
    {
        m_gameMaster = gameMaster;
        m_selectedLevel = selectedLevel;
        m_config = config;
        GenerateLevel();
    }
    #endregion

    #region ------------ Generating logic (no visual)
    //----------------------------------------
    // Generating level
    //----------------------------------------
    private void GenerateLevel()
    {
        //Check level selected
        if (m_selectedLevel == null)
        {
            Debug.LogError("ERROR-BoardGenerator: Level not selected!");
            return;
        }

        //Set game state while generating level
        m_gameMaster.SetGameState(GameState.Busy);

        //*** Clone the Level Scriptable Object so it doesn't directly change the level data
        m_runtimeOnlyLevel = ScriptableObject.CreateInstance<LevelScriptableObj>();
        CloneLevel(m_selectedLevel, m_runtimeOnlyLevel);

        //Clean and Start Init
        m_gemPool.Clear();
        if (m_runtimeOnlyLevel.availableGemList != null && m_runtimeOnlyLevel.availableGemList.Count > 0)
            m_gemPool.AddRange(m_runtimeOnlyLevel.availableGemList);
        else
            Debug.LogError("ERROR-BoardGenerator: list gem is empty. Check if there gem in the list or if the list is null (Check Level Scriptable Object)!.");
        InitGrid();
        GenerateValidBoardLoop();
    }
    //----------------------------------------
    // Set Clone Level (To be the temp data for runtime only)
    //----------------------------------------
    void CloneLevel(LevelScriptableObj sourceLevel, LevelScriptableObj cloneLevel)
    {
        cloneLevel.levelName = sourceLevel.levelName;
        cloneLevel.width = sourceLevel.width;
        cloneLevel.height = sourceLevel.height;
        cloneLevel.moveAmount = sourceLevel.moveAmount;
        cloneLevel.goalType = sourceLevel.goalType;
        cloneLevel.targetScore = sourceLevel.targetScore;
        cloneLevel.availableGemList = new List<GemScriptableObj>(sourceLevel.availableGemList);
        cloneLevel.ramdomGenerateGem = sourceLevel.ramdomGenerateGem;
        cloneLevel.availableCellTypeList = new List<CellScriptableObj>(sourceLevel.availableCellTypeList);
        cloneLevel.levelCellList = new List<CellData>();

        foreach (var cell in sourceLevel.levelCellList)
        {
            var newCell = new CellData();
            newCell.x = cell.x;
            newCell.y = cell.y;
            newCell.cellTypeInfo = cell.cellTypeInfo;
            newCell.currentContainedGem = cell.currentContainedGem;
            newCell.specialType = cell.specialType;
            cloneLevel.levelCellList.Add(newCell);
        }
    }

    //----------------------------------------
    // Initial Base Grid
    //----------------------------------------
    void InitGrid()
    {
        if (m_gridContainer.childCount > 0)
        {
            foreach (Transform cell in m_gridContainer)
                Destroy(cell.gameObject);
        }
        m_runtimeGrid = new CustomGrid2D<RuntimeCell>(m_runtimeOnlyLevel.width, m_runtimeOnlyLevel.height, m_cellSize, false, m_gridContainer,
            (CustomGrid2D<RuntimeCell> g, int x, int y) => new RuntimeCell(g, x, y));
    }

    //----------------------------------------
    // Loop Generating level until it valid
    //----------------------------------------
    void GenerateValidBoardLoop()
    {
        //Keep the designer's original gems so every retry starts from the level file again
        EnsureLevelCellListExists();
        var designed = new Dictionary<CellData, GemScriptableObj>();
        foreach (var c in m_runtimeOnlyLevel.levelCellList)
            designed[c] = c.currentContainedGem;

        int tries = 0;
        do
        {
            foreach (var pair in designed)
                pair.Key.currentContainedGem = pair.Value;
            GenerateBoardPreventMatches();
            tries++;
            if (tries >= m_maxGenerateTries)
            {
                Debug.LogWarning($"BoardGenerator: reached {m_maxGenerateTries} tries. Stopping with current board.");
                break;
            }
        } while (!IsTherePossibleMove());
    }

    //----------------------------------------
    // Generate board while avoid having match-3 (and 2x2 squares) at initial case
    //----------------------------------------
    void GenerateBoardPreventMatches()
    {
        //Fill cells left-to-right, bottom-to-top (same as your CustomGrid2D)
        for (int x = 0; x < m_runtimeGrid.GetWidth(); x++)
        {
            for (int y = 0; y < m_runtimeGrid.GetHeight(); y++)
            {
                CellData levelCellData = m_cells[x, y];
                if (levelCellData == null)
                {
                    Debug.LogError($"ERROR-BoardGenerator: no CellData at {x},{y}");
                    continue;
                }

                //If this cell is blocked, clear any gem
                if (levelCellData.IsBlocked)
                {
                    levelCellData.ClearContent();
                    continue;
                }

                //If the level file specifies a concrete gem that is NOT the random placeholder, keep it.
                //Otherwise we choose a random gem from the available pool, but we ensure it doesn't create a match.
                GemScriptableObj currentGem = levelCellData.currentContainedGem;
                if (IsRandomGeneratedGem(currentGem))
                    levelCellData.currentContainedGem = GetRandomValidGem(x, y);

                //Write back to the grid's internal CellData (CustomGrid2D made one on initialization)
                m_runtimeGrid.SetupCellData(x, y, levelCellData.cellTypeInfo, levelCellData.currentContainedGem);
            }
        }
    }

    //----------------------------------------
    // Ensure levelSO.levelCellList not empty + build the 2D lookup
    //----------------------------------------
    void EnsureLevelCellListExists()
    {
        if (m_runtimeOnlyLevel.levelCellList == null)
        {
            Debug.LogWarning("WARNING-BoardGenerator: The list is Null, Generate new list of gem randomly");
            m_runtimeOnlyLevel.levelCellList = new List<CellData>();
        }

        int width = m_runtimeGrid.GetWidth();
        int height = m_runtimeGrid.GetHeight();
        m_cells = new CellData[width, height];
        foreach (CellData cellData in m_runtimeOnlyLevel.levelCellList)
        {
            if (cellData.x >= 0 && cellData.y >= 0 && cellData.x < width && cellData.y < height && m_cells[cellData.x, cellData.y] == null)
                m_cells[cellData.x, cellData.y] = cellData;
        }

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (m_cells[x, y] != null)
                {
                    if (m_cells[x, y].cellTypeInfo == null)
                        m_cells[x, y].cellTypeInfo = m_runtimeOnlyLevel.availableCellTypeList[0];
                    continue;
                }
                var newCell = new CellData { x = x, y = y, cellTypeInfo = m_runtimeOnlyLevel.availableCellTypeList[0], currentContainedGem = null };
                m_runtimeOnlyLevel.levelCellList.Add(newCell);
                m_cells[x, y] = newCell;
            }
        }
    }

    //----------------------------------------
    // Check if current gem is random generate type (an empty slot is random too)
    //----------------------------------------
    bool IsRandomGeneratedGem(GemScriptableObj gemSO)
    {
        if (gemSO == null)
            return true;
        return gemSO.gemType == GemType.RandomGenerate;
    }

    //----------------------------------------
    // Pick a random gem that valid (not create match-3 / 2x2 square at (x,y))
    //----------------------------------------
    GemScriptableObj GetRandomValidGem(int x, int y)
    {
        if (m_gemPool.Count == 0)
            return null;

        //Build candidate list and remove types which would create a 3-in-a-row horizontally or vertically
        List<GemScriptableObj> validGemPool = new List<GemScriptableObj>(m_gemPool);

        //Check cell left 2:
        CellData left1 = GetCellData(x - 1, y);
        CellData left2 = GetCellData(x - 2, y);
        if (left1 != null && left2 != null && GlobalFunction.CompareGemType(left1.currentContainedGem, left2.currentContainedGem))
            GlobalFunction.RemoveGemTypeFromList(validGemPool, left1.currentContainedGem);

        //Check cell down 2:
        CellData down1 = GetCellData(x, y - 1);
        CellData down2 = GetCellData(x, y - 2);
        if (down1 != null && down2 != null && GlobalFunction.CompareGemType(down1.currentContainedGem, down2.currentContainedGem))
            GlobalFunction.RemoveGemTypeFromList(validGemPool, down1.currentContainedGem);

        //Check 2x2 square (left, down, down-left)
        if (IsSquareMatchEnabled())
        {
            CellData downLeft = GetCellData(x - 1, y - 1);
            if (left1 != null && down1 != null && downLeft != null &&
                GlobalFunction.CompareGemType(left1.currentContainedGem, down1.currentContainedGem) &&
                GlobalFunction.CompareGemType(left1.currentContainedGem, downLeft.currentContainedGem))
                GlobalFunction.RemoveGemTypeFromList(validGemPool, left1.currentContainedGem);
        }

        //In case there no valid gem, just put random
        if (validGemPool.Count == 0)
            return m_gemPool[Random.Range(0, m_gemPool.Count)];

        return validGemPool[Random.Range(0, validGemPool.Count)];
    }

    bool IsSquareMatchEnabled() => m_config == null || m_config.squareMatchCreatesSeeker;

    //----------------------------------------
    // Validate if the swap is a valid move
    //----------------------------------------
    bool IsSwapMoveValid(CellData cell1, CellData cell2)
    {
        if (cell1 == null || cell2 == null || cell1.IsBlocked || cell2.IsBlocked || !cell1.HasGem || !cell2.HasGem)
            return false;

        // Colour bomb swaps with anything; two specials always combine
        if (cell1.specialType == GemSpecialType.BombClearSameGem || cell2.specialType == GemSpecialType.BombClearSameGem)
            return true;
        if (cell1.HasSpecial && cell2.HasSpecial)
            return true;
        if (m_config != null && m_config.swapFiresSpecials && (cell1.HasSpecial || cell2.HasSpecial))
            return true;

        CellData.SwapContent(cell1, cell2);
        bool result = IsThereMatchAt(cell1.x, cell1.y) || IsThereMatchAt(cell2.x, cell2.y);
        CellData.SwapContent(cell1, cell2);
        return result;
    }
    #endregion

    #region ------------ Public Functions (for others scripts)
    public int GetWidth() => m_runtimeGrid.GetWidth();
    public int GetHeight() => m_runtimeGrid.GetHeight();
    public float GetCellSize() => m_cellSize;
    public LevelScriptableObj GetLevelDataSO() => m_selectedLevel;
    public Vector3 GetCellWorldPos(Vector2 pos)
    {
        m_runtimeGrid.GetXY(pos, out int x, out int y);
        return m_runtimeGrid.GetWorldPos(x, y);
    }
    public GemScriptableObj GetRandomGem()
    {
        return m_gemPool[Random.Range(0, m_gemPool.Count)];
    }
    public List<GemScriptableObj> GetGemPool() => m_gemPool;
    public CellData GetCellDataFromWorldPos(Vector2 pos)
    {
        m_runtimeGrid.GetXY(pos, out int x, out int y);
        return GetCellData(x, y);
    }
    public CellData GetCellData(int x, int y)
    {
        if (m_cells == null || x < 0 || y < 0 || x >= m_cells.GetLength(0) || y >= m_cells.GetLength(1))
            return null;
        return m_cells[x, y];
    }
    public bool IsInside(int x, int y) => m_cells != null && x >= 0 && y >= 0 && x < m_cells.GetLength(0) && y < m_cells.GetLength(1);

    public bool IsTherePossibleMove()
    {
        return FindPossibleMove(out _, out _);
    }

    // Finds a swap that makes a match / combo (used for the shuffle check and for the hint)
    public bool FindPossibleMove(out CellData from, out CellData to)
    {
        from = null; to = null;
        for (int x = 0; x < GetWidth(); x++)
        {
            for (int y = 0; y < GetHeight(); y++)
            {
                CellData cell = GetCellData(x, y);
                if (cell == null || cell.IsBlocked || !cell.HasGem)
                    continue;

                // Try swap with gem on the right, then with the upper gem
                CellData right = GetCellData(x + 1, y);
                if (IsSwapMoveValid(cell, right)) { from = cell; to = right; return true; }
                CellData up = GetCellData(x, y + 1);
                if (IsSwapMoveValid(cell, up)) { from = cell; to = up; return true; }
            }
        }
        return false;
    }

    public bool HasAnyMatchOnBoard()
    {
        for (int x = 0; x < GetWidth(); x++)
            for (int y = 0; y < GetHeight(); y++)
                if (IsThereMatchAt(x, y))
                    return true;
        return false;
    }

    public bool IsThereMatchAt(int x, int y)
    {
        CellData checkCell = GetCellData(x, y);
        if (checkCell == null || !checkCell.HasGem || checkCell.specialType == GemSpecialType.BombClearSameGem)
            return false;

        //--- Horizontal check
        int count = 1;
        for (int i = x - 1; GlobalFunction.CanMatch(checkCell, GetCellData(i, y)); i--) count++;
        for (int i = x + 1; GlobalFunction.CanMatch(checkCell, GetCellData(i, y)); i++) count++;
        if (count >= 3)
            return true;

        //--- Vertical check
        count = 1;
        for (int j = y - 1; GlobalFunction.CanMatch(checkCell, GetCellData(x, j)); j--) count++;
        for (int j = y + 1; GlobalFunction.CanMatch(checkCell, GetCellData(x, j)); j++) count++;
        if (count >= 3)
            return true;

        //--- 2x2 square check (any of the 4 squares that contain this cell)
        if (IsSquareMatchEnabled())
        {
            for (int dx = -1; dx <= 0; dx++)
            {
                for (int dy = -1; dy <= 0; dy++)
                {
                    CellData a = GetCellData(x + dx, y + dy);
                    CellData b = GetCellData(x + dx + 1, y + dy);
                    CellData c = GetCellData(x + dx, y + dy + 1);
                    CellData d = GetCellData(x + dx + 1, y + dy + 1);
                    if (GlobalFunction.CanMatch(checkCell, a) && GlobalFunction.CanMatch(checkCell, b) &&
                        GlobalFunction.CanMatch(checkCell, c) && GlobalFunction.CanMatch(checkCell, d))
                        return true;
                }
            }
        }
        return false;
    }
    #endregion
}
