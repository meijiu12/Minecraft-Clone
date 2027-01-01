using System;
using UnityEngine;

/// <summary>
/// 世界环境与昼夜天气管理器（L1 状态感知层维度 4 辅助组件）。
/// 维护与 Python 契约严格对齐的时段（day/dusk/night）与天气（clear/rain）状态，
/// 状态变化时广播 OnEnvironmentChanged 事件供 PlayerStateCollector 实时感知。
/// </summary>
public class WorldEnvironment : MonoBehaviour
{
    public static WorldEnvironment Instance { get; private set; }

    [Header("昼夜循环设置")]
    [Tooltip("是否自动随游戏时间流转昼夜")]
    [SerializeField] private bool autoCycle = true;
    [Tooltip("完整一天对应的现实秒数（默认 300 秒 = 5 分钟）")]
    [SerializeField] private float dayLengthSeconds = 300f;
    [Range(0f, 1f)]
    [SerializeField] private float normalizedTime = 0.25f;

    [Header("当前环境状态（与 Python schemas.py 枚举严格一致）")]
    [SerializeField] private string timeOfDay = "day";
    [SerializeField] private string weather = "clear";

    /// <summary>游戏内时段或天气发生变化时广播。</summary>
    public event Action OnEnvironmentChanged;

    /// <summary>当前时段字符串（day / dusk / night）。</summary>
    public string TimeOfDay => timeOfDay;

    /// <summary>当前天气字符串（clear / rain）。</summary>
    public string Weather => weather;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        UpdateTimeLabelFromNormalized();
    }

    private void Update()
    {
        if (!autoCycle || dayLengthSeconds <= 1f) return;

        normalizedTime = (normalizedTime + Time.deltaTime / dayLengthSeconds) % 1f;
        string prev = timeOfDay;
        UpdateTimeLabelFromNormalized();
        if (prev != timeOfDay)
            OnEnvironmentChanged?.Invoke();
    }

    /// <summary>按归一化时间片映射为标准三段式时段（day / dusk / night）。</summary>
    private void UpdateTimeLabelFromNormalized()
    {
        if (normalizedTime < 0.55f)
            timeOfDay = "day";
        else if (normalizedTime < 0.72f)
            timeOfDay = "dusk";
        else
            timeOfDay = "night";
    }

    /// <summary>手动设置时段（供联调或测试夜间荒漠任务使用）。</summary>
    public void SetTimeOfDay(string newTime)
    {
        if (newTime != "day" && newTime != "dusk" && newTime != "night") return;
        if (timeOfDay == newTime) return;
        timeOfDay = newTime;
        normalizedTime = newTime == "day" ? 0.25f : (newTime == "dusk" ? 0.62f : 0.85f);
        OnEnvironmentChanged?.Invoke();
    }

    /// <summary>手动设置天气状态（clear / rain）。</summary>
    public void SetWeather(string newWeather)
    {
        if (newWeather != "clear" && newWeather != "rain") return;
        if (weather == newWeather) return;
        weather = newWeather;
        OnEnvironmentChanged?.Invoke();
    }

    /// <summary>Inspector 快捷测试：在晴天与雨天之间切换。</summary>
    [ContextMenu("测试：切换晴天/雨天")]
    private void DebugToggleWeather()
    {
        SetWeather(weather == "clear" ? "rain" : "clear");
    }
}
