using UnityEngine;

/// <summary>
/// HUD 面板 —— 跟随 GameManager 状态
/// Playing：显示
/// Paused ：保持显示（被暂停面板的半透明遮罩盖住）
/// MainMenu：隐藏
/// </summary>
public class HUDPanel : UIPanel
{
    protected override bool ShouldShow(GameManager.GameState state)
    {
        return state != GameManager.GameState.MainMenu
            && state != GameManager.GameState.Dialogue;
    }
}
