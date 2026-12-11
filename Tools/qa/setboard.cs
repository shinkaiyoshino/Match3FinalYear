// QA helper for Unity MCP / `unity` CLI "script eval" (Play Mode, after pressing Play: run Tools/qa/play.cs first).
// Lays out the board from Tools/qa/board.txt and performs one real swap through BoardGameplay.
// board.txt: one line per board row, TOP row first, cells separated by spaces; last line = "x1 y1 x2 y2" (swap from -> to).
// Add the word "finale" to the swap line ("2 1 2 0 finale") to test the win + bonus finale instead (target 1, 6 moves).
// Letters: S star, H heart, D diamond, X hexa, C circle, # keep blocked. Suffix per cell: h/v line, b bomb, c colour bomb, s seeker.
using System.Reflection;
using System.Collections;
var flags = BindingFlags.NonPublic | BindingFlags.Instance;
var gen = UnityEngine.Object.FindFirstObjectByType<BoardGenerator>();
var vis = UnityEngine.Object.FindFirstObjectByType<BoardVisual>();
var gp = UnityEngine.Object.FindFirstObjectByType<BoardGameplay>();
var gm = UnityEngine.Object.FindFirstObjectByType<GameMaster>();
string[] rows = System.IO.File.ReadAllLines("Tools/qa/board.txt");
var pool = gen.GetGemPool();
GemScriptableObj G(char ch) { var t = ch=='S'?GemType.Star:ch=='H'?GemType.Heart:ch=='D'?GemType.Diamond:ch=='X'?GemType.Hexa:GemType.Circle; return pool.Find(g => g.gemType == t); }
int h = gen.GetHeight();
var swapLine = rows[rows.Length-1].Split(' ');
for (int r = 0; r < h; r++) {
  var cells = rows[r].Split(' ');
  int y = h - 1 - r;
  for (int x = 0; x < cells.Length; x++) {
    var c = gen.GetCellData(x, y); var s = cells[x];
    if (s[0] == '#') continue;
    c.currentContainedGem = G(s[0]);
    c.specialType = GemSpecialType.None;
    if (s.Length > 1) c.specialType = s[1]=='h'?GemSpecialType.BombHorizontal:s[1]=='v'?GemSpecialType.BombVertical:s[1]=='b'?GemSpecialType.BombSquare:s[1]=='c'?GemSpecialType.BombClearSameGem:GemSpecialType.Seeker;
  }
}
bool finale = swapLine.Length > 4 && swapLine[4] == "finale";
// a high target + many moves keep the level from ending during tests (finale mode: target reached on the next match)
typeof(GameMaster).GetField("m_currentObjectiveScore", flags).SetValue(gm, finale ? 1 : 10000000);
typeof(GameMaster).GetField("m_currentMoveLeft", flags).SetValue(gm, finale ? 6 : 99);
gm.SetGameState(GameState.Busy);
IEnumerator Run() {
  yield return vis.StartCoroutine(vis.IEShuffleBoardVisual());
  yield return new UnityEngine.WaitForSeconds(0.3f);
  var a = gen.GetCellData(int.Parse(swapLine[0]), int.Parse(swapLine[1]));
  var b = gen.GetCellData(int.Parse(swapLine[2]), int.Parse(swapLine[3]));
  typeof(BoardGameplay).GetMethod("StartSwap", flags).Invoke(gp, new object[]{a, b});
}
vis.StartCoroutine(Run());
return "started";
