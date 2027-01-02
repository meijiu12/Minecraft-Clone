using System;

/// <summary>
/// L1 引擎数据感知层只读状态提供者接口（严格对齐开题报告模块解耦规范）。
/// 上游对话 UI、网络客户端与 L4 C# 规则任务校验器仅依赖本接口读取最新玩家状态快照，
/// 不直接耦合 Inventory / TerrainGenerator / PlayerProgression 等底层实现。
/// </summary>
public interface IPlayerStateProvider
{
    /// <summary>获取内存中实时维护的最新玩家状态快照对象。</summary>
    PlayerStateSnapshot CurrentSnapshot { get; }

    /// <summary>获取最近一次状态采集与序列化耗时（毫秒，硬指标 ≤ 200ms）。</summary>
    float LastCaptureCostMs { get; }

    /// <summary>当玩家背包、等级、任务进度、群系或环境变动导致快照刷新时触发。</summary>
    event Action<PlayerStateSnapshot> OnSnapshotUpdated;

    /// <summary>立即强制刷新一次完整快照并返回对象及本次采集耗时（毫秒）。</summary>
    PlayerStateSnapshot RefreshAndGetSnapshot(out float elapsedMs);

    /// <summary>立即刷新并将玩家状态快照序列化为带 schema_version 的 JSON 字符串。</summary>
    string CaptureJsonSnapshot(out float elapsedMs);
}
