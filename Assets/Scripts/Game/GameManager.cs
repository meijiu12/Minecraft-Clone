using UnityEngine;
using System;   // ← 新增：Action 委托需要这个

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState { MainMenu, Playing, Paused, Inventory, Dialogue }

    [SerializeField] private GameState state = GameState.MainMenu;
    public GameState State => state;

    /// <summary>★ 状态事件：状态改变就广播，任何系统都能订阅</summary>
    public static event Action<GameState> OnStateChanged;

    // 玩家输入组件：保留在这里统一开关（"能不能操作角色"是全局规则）
    private MouseLook mouseLook;
    private FirstPersonController fpsController;
    private BlockInteraction blockInteraction;

    private void Awake()
    {
        Instance = this;
        mouseLook        = FindObjectOfType<MouseLook>();
        fpsController    = FindObjectOfType<FirstPersonController>();
        blockInteraction = FindObjectOfType<BlockInteraction>();
    }

    private void Start()
    {
        // 强制广播一次当前状态，让所有面板"第一次就位"
        OnStateChanged?.Invoke(State);
        EnterMainMenu();
    }

    private void Update()
    {
        if (InputManager.Instance.PausePressed)
        {
            if (State == GameState.Playing)
                PauseGame();            // 游戏里按 ESC → 暂停
            else if (State == GameState.Paused)
                ResumeGame();           // 暂停时再按 ESC → 继续
            else if (State == GameState.Dialogue)
                CloseDialogue();        // NPC 对话界面按 ESC → 退出对话回到游戏
            // ★ Inventory / MainMenu 状态：ESC 不响应（物品栏必须用 E 关闭）
        }
    }


    public void EnterMainMenu()
    {
        SetState(GameState.MainMenu);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SetInputEnabled(false);
    }

    public void EnterGame()
    {
        SetState(GameState.Playing);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SetInputEnabled(true);
    }

    public void PauseGame()
    {
        SetState(GameState.Paused);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SetInputEnabled(false);
    }

    public void ResumeGame() => EnterGame();

    // ★★★ 新增：打开物品栏（游戏不暂停，但锁定玩家输入） ★★★
    public void OpenInventory()
    {
        if (State != GameState.Playing) return;   // 只有游戏中才能打开

        SetState(GameState.Inventory);
        Time.timeScale = 1f;                       // 游戏继续跑，不暂停
        Cursor.lockState = CursorLockMode.None;    // 解锁鼠标
        Cursor.visible = true;                     // 显示鼠标

        // ★ 锁定"输入"而非"禁用组件"：保留重力，玩家自然落地
        if (fpsController)    fpsController.SetMovementLocked(true);
        if (mouseLook)        mouseLook.SetLookLocked(true);
        if (blockInteraction) blockInteraction.enabled = false;   // 方块交互保持禁用
    }

    // ★★★ 新增：关闭物品栏，回到游戏 ★★★
    public void CloseInventory()
    {
        if (State != GameState.Inventory) return;
          
            // ★ 关闭前把光标物品放回物品栏
        if (Inventory.Instance != null)
            Inventory.Instance.ReturnCursorToInventory();

        SetState(GameState.Playing);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (fpsController)    fpsController.SetMovementLocked(false);
        if (mouseLook)        mouseLook.SetLookLocked(false);
        if (blockInteraction) blockInteraction.enabled = true;
    }

    /// <summary>打开 NPC 多轮对话与动态任务面板（锁定移动与视角、解锁鼠标指针，世界保持运行）。</summary>
    public void OpenDialogue()
    {
        if (State != GameState.Playing) return;

        SetState(GameState.Dialogue);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (fpsController)    fpsController.SetMovementLocked(true);
        if (mouseLook)        mouseLook.SetLookLocked(true);
        if (blockInteraction) blockInteraction.enabled = false;
    }

    /// <summary>关闭 NPC 对话面板，恢复第一人称游戏操控与鼠标锁定。</summary>
    public void CloseDialogue()
    {
        if (State != GameState.Dialogue) return;

        SetState(GameState.Playing);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (fpsController)    fpsController.SetMovementLocked(false);
        if (mouseLook)        mouseLook.SetLookLocked(false);
        if (blockInteraction) blockInteraction.enabled = true;
    }

    /// <summary>★ 唯一改状态的入口：改值 + 广播；相同状态不重复广播</summary>
    private void SetState(GameState newState)
    {
        if (state == newState) return;
        state = newState;
        OnStateChanged?.Invoke(state);
    }

    private void SetInputEnabled(bool on)
    {
        if (fpsController)    fpsController.enabled    = on;
        if (mouseLook)        mouseLook.enabled        = on;
        if (blockInteraction) blockInteraction.enabled = on;
    }

    /// <summary>退出游戏（编辑器里=停止播放，打包后=退出）</summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
