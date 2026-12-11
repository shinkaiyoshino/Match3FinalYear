using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Tools > Match3 > Create Example Levels
// Builds the example level assets from the text layouts below (only the ones that don't exist yet, so edits made later in
// the level editor are kept: delete an asset to have it rebuilt), then fills GameMaster's level list in the open scene if
// that list is empty (otherwise the newly created levels are added at the end of it).
//
// Layout: one line per board row, TOP row first, cells separated by spaces.
//   .   random gem (a new one each time the level starts)
//   #   blocked cell
//   S H D X C   a fixed gem: Star, Heart, Diamond, Hexa, Circle
//   suffix h / v / b / c / s   that gem starts as a special: horizontal line, vertical line, square bomb (gift),
//                              colour bomb, seeker (snowflake). ".h" = a random-coloured line bomb.
public static class Match3ExampleLevels
{
    const string LevelFolder = "Assets/ScriptableObjects/LevelSO";
    const string TemplateLevel = LevelFolder + "/level-2.asset";

    class LevelDef
    {
        public string file, name;
        public int moves, target;
        public bool guide;       // show the How-to-play guide when the level starts
        public GemType[] gems;   // gem types used by the level (fewer types = more matches = easier)
        public string[] rows;
    }

    static readonly GemType[] AllGems = { GemType.Star, GemType.Heart, GemType.Diamond, GemType.Hexa, GemType.Circle };

    static readonly LevelDef[] Levels =
    {
        // A gentle start: small open board, only 4 gem types, one line bomb waiting in the middle to show what specials do.
        new LevelDef
        {
            file = "Level_01_FirstSnow", name = "Level 1", moves = 15, target = 8000, guide = true,
            gems = new[] { GemType.Star, GemType.Heart, GemType.Diamond, GemType.Circle },
            rows = new[]
            {
                ". . . . . .",
                ". . . . . .",
                ". . .h . . .",
                ". . . . . .",
                ". . . . . .",
                ". . . . . .",
            },
        },
        // A shaped board: a Christmas tree with a colour bomb as the star on top and a trunk at the bottom.
        new LevelDef
        {
            file = "Level_03_ChristmasTree", name = "Level 3", moves = 20, target = 20000,
            gems = AllGems,
            rows = new[]
            {
                "# # # Sc # # #",
                "# # . . . # #",
                "# . . . . . #",
                "# # . . . # #",
                "# . . . . . #",
                ". . . . . . .",
                ". . . . . . .",
                "# # . . . # #",
                "# # . . . # #",
            },
        },
        // A wreath: rounded corners, a hole in the middle and four snowflake seekers ready to fly.
        new LevelDef
        {
            file = "Level_04_SnowWreath", name = "Level 4", moves = 22, target = 30000,
            gems = AllGems,
            rows = new[]
            {
                "# # . . . . # #",
                "# .s . . . . .s #",
                ". . . . . . . .",
                ". . . # # . . .",
                ". . . # # . . .",
                ". . . . . . . .",
                "# .s . . . . .s #",
                "# # . . . . # #",
            },
        },
        // Two short walls split the middle into lanes (the gems must be matched around them); a horizontal line bomb
        // waits at each end of the sleigh track.
        new LevelDef
        {
            file = "Level_05_SleighTracks", name = "Level 5", moves = 18, target = 25000,
            gems = AllGems,
            rows = new[]
            {
                ".h . . . . . . .",
                ". . . . . . . .",
                ". . # . . # . .",
                ". . # . . # . .",
                ". . # . . # . .",
                ". . # . . # . .",
                ". . . . . . . .",
                ". . . . . . . .h",
            },
        },
        // A gingerbread house: pointed roof with two gift boxes on top (swap them for a 5x5 combo), two windows and a door.
        new LevelDef
        {
            file = "Level_06_GingerbreadHouse", name = "Level 6", moves = 20, target = 30000,
            gems = AllGems,
            rows = new[]
            {
                "# # # .b .b # # #",
                "# # . . . . # #",
                "# . . . . . . #",
                ". . . . . . . .",
                ". . . . . . . .",
                ". # . . . . # .",
                ". . . . . . . .",
                ". . . # # . . .",
                ". . . # # . . .",
            },
        },
        // A snowman: head with snowflake eyes, a narrow neck, a round body with a striped button and a wide base.
        new LevelDef
        {
            file = "Level_07_Snowman", name = "Level 7", moves = 22, target = 35000,
            gems = AllGems,
            rows = new[]
            {
                "# # . . . # #",
                "# # .s . .s # #",
                "# # # . # # #",
                "# . . . . . #",
                "# . . .v . . #",
                "# # . . . # #",
                ". . . . . . .",
                ". . . . . . .",
                ". . . . . . .",
                "# . . . . . #",
            },
        },
        // A big star-shaped diamond: a rainbow bauble in the centre and a gift box at each of the four points.
        new LevelDef
        {
            file = "Level_08_StarryNight", name = "Level 8", moves = 25, target = 40000,
            gems = AllGems,
            rows = new[]
            {
                "# # # # .b # # # #",
                "# # # . . . # # #",
                "# # . . . . . # #",
                "# . . . . . . . #",
                ".b . . . .c . . . .b",
                "# . . . . . . . #",
                "# # . . . . . # #",
                "# # # . . . # # #",
                "# # # # .b # # # #",
            },
        },
    };

    [MenuItem("Tools/Match3/Create Example Levels")]
    public static void CreateFromMenu()
    {
        var created = Create();
        AddToGameMaster(created);
        Debug.Log(created.Count > 0
            ? "Match3ExampleLevels: created " + string.Join(", ", created)
            : "Match3ExampleLevels: all example levels already exist (delete one to rebuild it)");
    }

    public static List<string> Create()
    {
        var created = new List<string>();
        var template = AssetDatabase.LoadAssetAtPath<LevelScriptableObj>(TemplateLevel);
        var gemByType = new Dictionary<GemType, GemScriptableObj>();
        GemScriptableObj randomGem = null;
        foreach (string guid in AssetDatabase.FindAssets("t:GemScriptableObj"))
        {
            var gem = AssetDatabase.LoadAssetAtPath<GemScriptableObj>(AssetDatabase.GUIDToAssetPath(guid));
            if (gem == null) continue;
            if (gem.gemType == GemType.RandomGenerate) randomGem = gem;
            else if (!gemByType.ContainsKey(gem.gemType)) gemByType[gem.gemType] = gem;
        }
        CellScriptableObj normal = null, blocked = null;
        foreach (string guid in AssetDatabase.FindAssets("t:CellScriptableObj"))
        {
            var cell = AssetDatabase.LoadAssetAtPath<CellScriptableObj>(AssetDatabase.GUIDToAssetPath(guid));
            if (cell == null) continue;
            if (cell.cellType == CellType.Blocked) blocked = cell; else normal = cell;
        }
        if (template != null && template.ramdomGenerateGem != null)
            randomGem = template.ramdomGenerateGem;
        if (randomGem == null || normal == null || blocked == null)
        {
            Debug.LogError("Match3ExampleLevels: gem / cell assets not found (Assets/ScriptableObjects/GemSO, CellSO).");
            return created;
        }

        foreach (var def in Levels)
        {
            string path = $"{LevelFolder}/{def.file}.asset";
            if (AssetDatabase.LoadAssetAtPath<LevelScriptableObj>(path) != null)
                continue;
            var level = ScriptableObject.CreateInstance<LevelScriptableObj>();
            level.levelName = def.name;
            level.height = def.rows.Length;
            level.width = def.rows[0].Split(' ').Length;
            level.goalType = GoalType.Score;
            level.moveAmount = def.moves;
            level.targetScore = def.target;
            level.showGuide = def.guide;
            level.ramdomGenerateGem = randomGem;
            level.availableGemList = new List<GemScriptableObj>();
            foreach (var t in def.gems)
                if (gemByType.TryGetValue(t, out var g))
                    level.availableGemList.Add(g);
            level.availableCellTypeList = new List<CellScriptableObj> { normal, blocked };
            level.levelCellList = new List<CellData>();

            for (int r = 0; r < def.rows.Length; r++)
            {
                string[] cells = def.rows[r].Split(' ');
                if (cells.Length != level.width)
                    Debug.LogError($"Match3ExampleLevels: {def.file} row {r} has {cells.Length} cells, expected {level.width}");
                int y = level.height - 1 - r;
                for (int x = 0; x < level.width && x < cells.Length; x++)
                {
                    string token = cells[x];
                    var cell = new CellData { x = x, y = y, cellTypeInfo = normal, currentContainedGem = randomGem };
                    if (token[0] == '#')
                    {
                        cell.cellTypeInfo = blocked;
                        cell.currentContainedGem = null;
                    }
                    else
                    {
                        if (token[0] != '.' && gemByType.TryGetValue(LetterToGem(token[0]), out var fixedGem))
                            cell.currentContainedGem = fixedGem;
                        if (token.Length > 1)
                            cell.specialType = SuffixToSpecial(token[1]);
                    }
                    level.levelCellList.Add(cell);
                }
            }
            AssetDatabase.CreateAsset(level, path);
            created.Add(def.file);
        }
        AssetDatabase.SaveAssets();
        return created;
    }

    // Example set in play order: Level 1, the original level 2, then Levels 3-8
    static readonly string[] SetOrder =
    {
        "Level_01_FirstSnow", "level-2", "Level_03_ChristmasTree", "Level_04_SnowWreath",
        "Level_05_SleighTracks", "Level_06_GingerbreadHouse", "Level_07_Snowman", "Level_08_StarryNight",
    };

    public static List<LevelScriptableObj> ExampleSet()
    {
        var set = new List<LevelScriptableObj>();
        foreach (string file in SetOrder)
        {
            var l = AssetDatabase.LoadAssetAtPath<LevelScriptableObj>($"{LevelFolder}/{file}.asset");
            if (l != null) set.Add(l);
        }
        return set;
    }

    // Empty list: the whole example set. Otherwise the levels created in this run are added at the end.
    public static void AddToGameMaster(List<string> createdFiles)
    {
        var gm = Object.FindFirstObjectByType<GameMaster>();
        if (gm == null)
            return;
        var so = new SerializedObject(gm);
        var list = so.FindProperty("m_levels");
        if (list == null)
            return;
        var current = new List<Object>();
        for (int i = 0; i < list.arraySize; i++)
            current.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
        var toAdd = new List<LevelScriptableObj>();
        foreach (var level in ExampleSet())
            if (!current.Contains(level) && (current.Count == 0 || createdFiles.Contains(level.name)))
                toAdd.Add(level);
        if (toAdd.Count == 0)
            return;
        foreach (var level in toAdd)
        {
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = level;
        }
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gm.gameObject.scene);
        Debug.Log($"Match3ExampleLevels: added {toAdd.Count} level(s) to GameMaster's list (save the scene to keep it).");
    }

    static GemType LetterToGem(char c)
    {
        switch (c)
        {
            case 'S': return GemType.Star;
            case 'H': return GemType.Heart;
            case 'D': return GemType.Diamond;
            case 'X': return GemType.Hexa;
            default: return GemType.Circle;
        }
    }

    static GemSpecialType SuffixToSpecial(char c)
    {
        switch (c)
        {
            case 'h': return GemSpecialType.BombHorizontal;
            case 'v': return GemSpecialType.BombVertical;
            case 'b': return GemSpecialType.BombSquare;
            case 'c': return GemSpecialType.BombClearSameGem;
            case 's': return GemSpecialType.Seeker;
            default: return GemSpecialType.None;
        }
    }
}
