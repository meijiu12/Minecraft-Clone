using UnityEngine;

/// <summary>
/// 主菜单面板 —— 只在 MainMenu 状态显示
/// </summary>
public class MainMenuPanel : UIPanel
{
    protected override bool ShouldShow(GameManager.GameState state)
    {
        return state == GameManager.GameState.MainMenu;
    }
}
