using UnityEngine;

/// <summary>
/// 暂停面板 —— 只在 Paused 状态显示
/// </summary>
public class PauseMenuPanel : UIPanel
{
    protected override bool ShouldShow(GameManager.GameState state)
    {
        return state == GameManager.GameState.Paused;
    }

}
