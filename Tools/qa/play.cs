var ui = UnityEngine.Object.FindFirstObjectByType<GameUI>();
var f = typeof(GameUI).GetField("m_playButton", System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
((UnityEngine.UI.Button)f.GetValue(ui)).onClick.Invoke();
return "play";
