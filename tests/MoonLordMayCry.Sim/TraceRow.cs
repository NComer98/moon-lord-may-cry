#nullable enable

namespace MoonLordMayCry.Sim;

public sealed record TraceRow(
    int Tick,
    string Entity,
    float X,
    float Y,
    float Vx,
    float Vy,
    bool OnGround,
    string State,
    string Flags);
