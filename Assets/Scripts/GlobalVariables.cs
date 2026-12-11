using System.Collections.Generic;
using UnityEngine;

public class GlobalVariables
{

}

public class GlobalFunction
{
    //----------------------------------------
    // Utility helpers to compare GemScriptableObj gemtype
    //----------------------------------------
    public static bool CompareGemType(GemScriptableObj gem1, GemScriptableObj gem2)
    {
        if (gem1 == null || gem2 == null)
            return false;
        return gem1.gemType == gem2.gemType;
    }
    public static void RemoveGemTypeFromList(List<GemScriptableObj> list, GemScriptableObj sample)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (CompareGemType(list[i], sample))
                list.RemoveAt(i);
        }
    }

    //----------------------------------------
    // Two cells can be part of the same match: both hold a gem of the same type,
    // and neither is a colour bomb (a colour bomb has no colour of its own).
    //----------------------------------------
    public static bool CanMatch(CellData a, CellData b)
    {
        if (a == null || b == null)
            return false;
        if (a.specialType == GemSpecialType.BombClearSameGem || b.specialType == GemSpecialType.BombClearSameGem)
            return false;
        return CompareGemType(a.currentContainedGem, b.currentContainedGem);
    }

    public static bool IsLineBomb(GemSpecialType type)
    {
        return type == GemSpecialType.BombHorizontal || type == GemSpecialType.BombVertical;
    }
    //----------------------------------------
}
public enum GameState
{
    Busy,
    PlayerMove,
    GameOver
}
public enum GoalType
{
    Score
}
public enum GemType
{
    None,
    Star,
    Heart,
    Diamond,
    Hexa,
    Circle,
    RandomGenerate
}
// NOTE: keep the order (values are serialized in level assets). New types go at the end.
public enum GemSpecialType
{
    None,
    BombSquare,        // L / T / + shape  -> explodes in a square
    BombVertical,      // match-4          -> clears one column
    BombHorizontal,    // match-4          -> clears one row
    BombClearSameGem,  // match-5 in a line -> colour bomb, clears every gem of one type
    Seeker             // 2x2 square       -> clears a plus around itself, then flies to a gem and clears it
}
public enum CellType
{
    Normal,
    Blocked
}
