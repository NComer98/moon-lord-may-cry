#nullable enable

using System;
using System.IO;
using System.Numerics;

namespace MoonLordMayCry.Core.Abstractions;

public readonly record struct BodyState(
    Vector2 Position,
    Vector2 Velocity,
    int WidthPx,
    int HeightPx,
    bool OnGround)
{
    public float RightPx => Position.X + WidthPx;

    public float BottomPx => Position.Y + HeightPx;

    public Vector2 Center => new(Position.X + WidthPx * 0.5f, Position.Y + HeightPx * 0.5f);

    public void Write(BinaryWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.Write(Position.X);
        writer.Write(Position.Y);
        writer.Write(Velocity.X);
        writer.Write(Velocity.Y);
        writer.Write(WidthPx);
        writer.Write(HeightPx);
        writer.Write(OnGround);
    }

    public static BodyState Read(BinaryReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        float x = reader.ReadSingle();
        float y = reader.ReadSingle();
        float vx = reader.ReadSingle();
        float vy = reader.ReadSingle();
        int widthPx = reader.ReadInt32();
        int heightPx = reader.ReadInt32();
        bool onGround = reader.ReadBoolean();
        return new BodyState(new Vector2(x, y), new Vector2(vx, vy), widthPx, heightPx, onGround);
    }
}
