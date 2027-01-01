#nullable enable

namespace MoonLordMayCry.Sim;

/// <summary>
/// Tuning constants for the grounded fighter vanilla AI behavioral approximation.
/// All quantities use Terraria units (px, px/tick, px/tick^2).
/// </summary>
public sealed record GroundedFighterTuning(
    float GravityPxPerTick2 = 0.3f,
    float MaxFallSpeedPxPerTick = 10.0f,
    float WalkAccelPxPerTick2 = 0.07f,
    float MaxWalkSpeedPxPerTick = 1.0f,
    float WalkZeroSnapThresholdPxPerTick = 0.01f,
    float GroundKnockbackDragFactor = 0.8f,
    float KnockbackVerticalRatio = 0.75f,
    float CritKnockbackMultiplier = 1.4f)
{
    // calibrated: tests/fixtures/traces/zombie_knockback_right.csv
    public static GroundedFighterTuning Default { get; } = new();
}
