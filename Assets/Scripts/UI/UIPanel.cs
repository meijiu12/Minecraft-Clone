using UnityEngine;

/// <summary>
/// UI 面板基类 —— 订阅 GameManager 状态事件，按状态自动显示/隐藏
/// 子类只需要回答一个问题：我在什么状态显示？
/// </summary>
public abstract class UIPanel : MonoBehaviour
{
    protected virtual void Awake()
    {
        GameManager.OnStateChanged += HandleStateChanged;
        // 订阅后立刻按当前状态设置一次显隐，不依赖广播
        if (GameManager.Instance != null)
            gameObject.SetActive(ShouldShow(GameManager.Instance.State));
    }

    protected virtual void OnDestroy()
    {
        GameManager.OnStateChanged -= HandleStateChanged;
    }

    private void HandleStateChanged(GameManager.GameState state)
    {
        gameObject.SetActive(ShouldShow(state));
    }

    /// <summary>子类决定：这个面板在哪个状态显示</summary>
    protected abstract bool ShouldShow(GameManager.GameState state);
}
