using System.Collections.Generic;

// Shape of a blast fired by a special gem (or by two specials combined)
public enum BlastKind
{
    Row,          // line bomb (horizontal)
    Column,       // line bomb (vertical)
    Square,       // square bomb (radius from config)
    Color,        // colour bomb: every gem of one type
    Seeker,       // plus around itself, then flies to a gem
    Cross,        // line + line: row + column
    BigCross,     // line + square: 3 rows + 3 columns
    BigSquare,    // square + square: bigger square
    ClearAll      // colour bomb + colour bomb: whole board
}

// One pending special effect, resolved by BoardGameplay in waves (chain reactions = next wave)
public class Activation
{
    public int x;
    public int y;
    public BlastKind kind;
    public int radius;
    public GemType color = GemType.None;            // Color: the type to clear (None = pick the most common)
    public GemSpecialType carried = GemSpecialType.None; // Seeker: special effect fired where it lands
    public GemScriptableObj gem;                    // gem art of the special (tint)

    public static BlastKind KindOf(GemSpecialType special)
    {
        switch (special)
        {
            case GemSpecialType.BombHorizontal: return BlastKind.Row;
            case GemSpecialType.BombVertical: return BlastKind.Column;
            case GemSpecialType.BombSquare: return BlastKind.Square;
            case GemSpecialType.BombClearSameGem: return BlastKind.Color;
            default: return BlastKind.Seeker;
        }
    }
}

// A group of connected matching gems found in one scan
public class MatchGroup
{
    public List<CellData> cells = new List<CellData>();
    public GemScriptableObj gem;
    public GemSpecialType create = GemSpecialType.None;   // special made by this group
    public CellData pivot;                                // where the special appears
    public int longestRun;
    public int score;
}
