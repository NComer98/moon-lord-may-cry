#nullable enable

namespace MoonLordMayCry.Sim;

internal readonly record struct ScheduledStrike(
    SimBody Target,
    int AtTick,
    int Damage,
    float Knockback,
    int HitDirection,
    bool Crit);
