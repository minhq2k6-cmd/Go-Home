using UnityEngine;

[CreateAssetMenu(menuName = "Puzzle/Level Library")]
public class LevelLibrary : ScriptableObject
{
    public LevelData[] levels = new LevelData[20];
    public int Capacity => levels != null ? levels.Length : 0;
    public LevelData GetLevel(int number)
    {
        if (levels == null || number < 1 || number > levels.Length) return null;
        LevelData level = levels[number - 1];
        return level != null && level.levelNumber == number && level.Validate(out _) ? level : null;
    }
    public int FirstAvailableLevel()
    {
        for (int n = 1; n <= Capacity; n++) if (GetLevel(n) != null) return n;
        return 0;
    }
}