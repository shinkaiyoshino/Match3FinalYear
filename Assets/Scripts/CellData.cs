using System;
using UnityEngine;

[System.Serializable]
public class CellData
{
    public int x;
    public int y;
    public CellScriptableObj cellTypeInfo;
    public GemScriptableObj currentContainedGem;
    [Tooltip("Special power held by the gem in this cell (None for a normal gem). Can be pre-placed in a level asset.")]
    public GemSpecialType specialType;

    public bool IsBlocked => cellTypeInfo != null && cellTypeInfo.cellType == CellType.Blocked;
    public bool HasGem => currentContainedGem != null;
    public bool HasSpecial => currentContainedGem != null && specialType != GemSpecialType.None;

    public void ClearContent()
    {
        currentContainedGem = null;
        specialType = GemSpecialType.None;
    }

    // Swap gem + special between two cells (the gem carries its power with it)
    public static void SwapContent(CellData a, CellData b)
    {
        (a.currentContainedGem, b.currentContainedGem) = (b.currentContainedGem, a.currentContainedGem);
        (a.specialType, b.specialType) = (b.specialType, a.specialType);
    }

    // Move content from 'from' into this (empty) cell
    public void TakeContentFrom(CellData from)
    {
        currentContainedGem = from.currentContainedGem;
        specialType = from.specialType;
        from.ClearContent();
    }
}
