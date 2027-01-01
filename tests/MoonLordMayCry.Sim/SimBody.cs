#nullable enable

using System.Collections.Generic;
using System.Numerics;
using MoonLordMayCry.Core.Abstractions;

namespace MoonLordMayCry.Sim;

public sealed class SimBody
{
    private readonly List<string> _pendingFlags = new();

    public SimBody(
        string id,
        SimEntityRole role,
        Vector2 position,
        int widthPx,
        int heightPx,
        NpcArchetype archetype = NpcArchetype.None,
        IVanillaAiModel? aiModel = null,
        bool onGround = false)
    {
        Id = id;
        Role = role;
        Position = position;
        WidthPx = widthPx;
        HeightPx = heightPx;
        Archetype = archetype;
        AiModel = aiModel;
        OnGround = onGround;
    }

    public string Id { get; }

    public SimEntityRole Role { get; }

    public NpcArchetype Archetype { get; }

    public Vector2 Position { get; set; }

    public Vector2 Velocity { get; set; }

    public int WidthPx { get; }

    public int HeightPx { get; }

    public bool OnGround { get; set; }

    public bool CollideX { get; set; }

    public bool CollideY { get; set; }

    public Facing Facing { get; set; } = Facing.Left;

    public int WalkDirection { get; set; }

    public float KnockbackResist { get; set; } = 1.0f;

    public float GravityMultiplier { get; set; } = 1.0f;

    public bool NoGravity { get; set; }

    public bool NoTileCollide { get; set; }

    public bool FallThroughPlatforms { get; set; }

    public bool SuppressVanillaAi { get; set; }

    public IVanillaAiModel? AiModel { get; set; }

    public string? StateOverride { get; set; }

    public int Life { get; set; }

    public int LifeMax { get; set; }

    public float RightPx => Position.X + WidthPx;

    public float BottomPx => Position.Y + HeightPx;

    public string CurrentState => StateOverride ?? (OnGround ? "Walk" : "Airborne");

    public BodyState ToBodyState() => new(Position, Velocity, WidthPx, HeightPx, OnGround);

    public void ApplyBodyState(in BodyState state)
    {
        Position = state.Position;
        Velocity = state.Velocity;
        OnGround = state.OnGround;
    }

    public void AddFlag(string flag)
    {
        if (!string.IsNullOrWhiteSpace(flag) && !_pendingFlags.Contains(flag))
        {
            _pendingFlags.Add(flag);
        }
    }

    internal string ConsumeFlags()
    {
        if (_pendingFlags.Count == 0)
        {
            return string.Empty;
        }

        string joined = string.Join(";", _pendingFlags);
        _pendingFlags.Clear();
        return joined;
    }
}
