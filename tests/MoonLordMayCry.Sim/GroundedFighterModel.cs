#nullable enable

using System;
using System.Numerics;
using MoonLordMayCry.Core.Abstractions;

namespace MoonLordMayCry.Sim;

/// <summary>
/// Behavioral approximation of a grounded walking fighter NPC (zombie-like).
/// </summary>
public sealed class GroundedFighterModel : IVanillaAiModel
{
    public GroundedFighterModel(GroundedFighterTuning? tuning = null)
    {
        Tuning = tuning ?? GroundedFighterTuning.Default;
    }

    public GroundedFighterTuning Tuning { get; }

    public void StepAi(SimBody body, SimWorld world)
    {
        // Grounded horizontal drag/walk runs only when Velocity.Y == 0f (verified in
        // zombie_knockback_right.csv ticks 24-26: on tick 25 pre-AI vy is still 1.95 so
        // 0.8x drag waits until tick 26 after post-AI floor clamp zeroes vy).
        if (body.Velocity.Y != 0f)
        {
            return;
        }

        float vx = body.Velocity.X;

        if (MathF.Abs(vx) > Tuning.MaxWalkSpeedPxPerTick)
        {
            vx *= Tuning.GroundKnockbackDragFactor;
        }
        else if (body.WalkDirection != 0)
        {
            int dir = body.WalkDirection > 0 ? 1 : -1;
            body.Facing = dir > 0 ? Facing.Right : Facing.Left;

            float previousVx = vx;
            vx += dir * Tuning.WalkAccelPxPerTick2;

            // Snap opposing residual velocity to zero when stepping into the reversal deadband.
            if (dir < 0 && previousVx > 0f && vx > 0f && vx < Tuning.WalkZeroSnapThresholdPxPerTick)
            {
                vx = 0f;
            }
            else if (dir > 0 && previousVx < 0f && vx < 0f && vx > -Tuning.WalkZeroSnapThresholdPxPerTick)
            {
                vx = 0f;
            }

            vx = Math.Clamp(vx, -Tuning.MaxWalkSpeedPxPerTick, Tuning.MaxWalkSpeedPxPerTick);
        }
        else
        {
            if (vx > 0f)
            {
                vx = MathF.Max(0f, vx - Tuning.WalkAccelPxPerTick2);
            }
            else if (vx < 0f)
            {
                vx = MathF.Min(0f, vx + Tuning.WalkAccelPxPerTick2);
            }
        }

        body.Velocity = new Vector2(vx, body.Velocity.Y);
    }
}
