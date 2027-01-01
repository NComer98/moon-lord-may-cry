#nullable enable

using System.IO;
using System.Numerics;
using MoonLordMayCry.Core.Abstractions;
using Xunit;

namespace MoonLordMayCry.Core.Tests;

public sealed class BodyStateTests
{
    [Fact]
    public void BodyState_ComputedBoundsAndCenter_MatchTerrariaTopLeftOrigin()
    {
        var state = new BodyState(
            Position: new Vector2(100f, 200f),
            Velocity: new Vector2(1.5f, -2.0f),
            WidthPx: 18,
            HeightPx: 40,
            OnGround: false);

        Assert.Equal(118f, state.RightPx);
        Assert.Equal(240f, state.BottomPx);
        Assert.Equal(new Vector2(109f, 220f), state.Center);
        Assert.Equal(-1, (int)Facing.Left);
        Assert.Equal(1, (int)Facing.Right);
    }

    [Fact]
    public void BodyState_BinaryRoundTrip_PreservesAllFields()
    {
        var samples = new[]
        {
            new BodyState(new Vector2(224.3789f, 392.0f), new Vector2(-3.25f, 1.95f), 18, 40, OnGround: true),
            new BodyState(new Vector2(-12.5f, 0.25f), new Vector2(0.0f, -9.75f), 20, 42, OnGround: false)
        };

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (BodyState sample in samples)
            {
                sample.Write(writer);
            }
        }

        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        foreach (BodyState expected in samples)
        {
            BodyState actual = BodyState.Read(reader);
            Assert.Equal(expected, actual);
        }

        Assert.Equal(stream.Length, stream.Position);
    }
}
