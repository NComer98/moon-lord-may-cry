#nullable enable

using System;
using System.Numerics;
using MoonLordMayCry.Core.Abstractions;

namespace MoonLordMayCry.Sim;

/// <summary>
/// Tile grid (16 px/tile, +Y down) supporting solid blocks and one-way top-edge platforms.
/// </summary>
public sealed class SimTileGrid
{
    private const float TileEdgeEpsilonPx = 1e-3f;

    private readonly SimTileType[] _tiles;

    public SimTileGrid(int widthTiles, int heightTiles)
    {
        if (widthTiles <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(widthTiles), widthTiles, "Grid width must be positive.");
        }

        if (heightTiles <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(heightTiles), heightTiles, "Grid height must be positive.");
        }

        WidthTiles = widthTiles;
        HeightTiles = heightTiles;
        _tiles = new SimTileType[widthTiles * heightTiles];
    }

    public int WidthTiles { get; }

    public int HeightTiles { get; }

    public SimTileType GetTile(int tileX, int tileY)
    {
        if (tileX < 0 || tileX >= WidthTiles || tileY < 0 || tileY >= HeightTiles)
        {
            return SimTileType.Solid;
        }

        return _tiles[tileY * WidthTiles + tileX];
    }

    public void SetTile(int tileX, int tileY, SimTileType type)
    {
        if (tileX < 0 || tileX >= WidthTiles)
        {
            throw new ArgumentOutOfRangeException(nameof(tileX), tileX, $"Tile X must be in [0, {WidthTiles - 1}].");
        }

        if (tileY < 0 || tileY >= HeightTiles)
        {
            throw new ArgumentOutOfRangeException(nameof(tileY), tileY, $"Tile Y must be in [0, {HeightTiles - 1}].");
        }

        _tiles[tileY * WidthTiles + tileX] = type;
    }

    public bool IsSolid(int tileX, int tileY) => GetTile(tileX, tileY) == SimTileType.Solid;

    public bool IsPlatform(int tileX, int tileY) => GetTile(tileX, tileY) == SimTileType.Platform;

    /// <summary>
    /// Axis-separated swept AABB collision against solid tiles and one-way platforms.
    /// Exact contact where desired position lands flush on a tile surface does not set collide.
    /// </summary>
    public void ResolveAabbCollision(
        Vector2 position,
        Vector2 desiredVelocity,
        int widthPx,
        int heightPx,
        bool fallThroughPlatforms,
        out Vector2 clampedVelocity,
        out bool collideX,
        out bool collideY)
    {
        float pxPerTile = Tick.PxPerTile;
        float clampedVx = desiredVelocity.X;
        float clampedVy = desiredVelocity.Y;

        if (desiredVelocity.X > 0f)
        {
            float prevRight = position.X + widthPx;
            float targetRight = prevRight + desiredVelocity.X;

            int topTile = (int)MathF.Floor(position.Y / pxPerTile);
            int bottomTile = (int)MathF.Floor((position.Y + heightPx - TileEdgeEpsilonPx) / pxPerTile);
            int startTileX = (int)MathF.Floor((prevRight - TileEdgeEpsilonPx) / pxPerTile);
            int endTileX = (int)MathF.Floor(targetRight / pxPerTile);

            for (int tileX = startTileX; tileX <= endTileX; tileX++)
            {
                float tileLeftPx = tileX * pxPerTile;
                if (tileLeftPx < prevRight - TileEdgeEpsilonPx || tileLeftPx >= targetRight)
                {
                    continue;
                }

                for (int tileY = topTile; tileY <= bottomTile; tileY++)
                {
                    if (IsSolid(tileX, tileY))
                    {
                        float maxVx = MathF.Max(0f, tileLeftPx - prevRight);
                        if (maxVx < clampedVx)
                        {
                            clampedVx = maxVx;
                        }
                    }
                }
            }
        }
        else if (desiredVelocity.X < 0f)
        {
            float prevLeft = position.X;
            float targetLeft = prevLeft + desiredVelocity.X;

            int topTile = (int)MathF.Floor(position.Y / pxPerTile);
            int bottomTile = (int)MathF.Floor((position.Y + heightPx - TileEdgeEpsilonPx) / pxPerTile);
            int startTileX = (int)MathF.Floor((prevLeft + TileEdgeEpsilonPx) / pxPerTile);
            int endTileX = (int)MathF.Floor(targetLeft / pxPerTile);

            for (int tileX = startTileX; tileX >= endTileX; tileX--)
            {
                float tileRightPx = (tileX + 1) * pxPerTile;
                if (tileRightPx > prevLeft + TileEdgeEpsilonPx || tileRightPx <= targetLeft)
                {
                    continue;
                }

                for (int tileY = topTile; tileY <= bottomTile; tileY++)
                {
                    if (IsSolid(tileX, tileY))
                    {
                        float minVx = MathF.Min(0f, tileRightPx - prevLeft);
                        if (minVx > clampedVx)
                        {
                            clampedVx = minVx;
                        }
                    }
                }
            }
        }

        float resolvedX = position.X + clampedVx;

        if (desiredVelocity.Y > 0f)
        {
            float prevBottom = position.Y + heightPx;
            float targetBottom = prevBottom + desiredVelocity.Y;

            int leftTile = (int)MathF.Floor(resolvedX / pxPerTile);
            int rightTile = (int)MathF.Floor((resolvedX + widthPx - TileEdgeEpsilonPx) / pxPerTile);
            int startTileY = (int)MathF.Floor((prevBottom - TileEdgeEpsilonPx) / pxPerTile);
            int endTileY = (int)MathF.Floor(targetBottom / pxPerTile);

            for (int tileY = startTileY; tileY <= endTileY; tileY++)
            {
                float tileTopPx = tileY * pxPerTile;
                if (tileTopPx < prevBottom - TileEdgeEpsilonPx || tileTopPx >= targetBottom)
                {
                    continue;
                }

                for (int tileX = leftTile; tileX <= rightTile; tileX++)
                {
                    SimTileType tile = GetTile(tileX, tileY);
                    bool blocksDownward =
                        tile == SimTileType.Solid ||
                        (tile == SimTileType.Platform && !fallThroughPlatforms && prevBottom <= tileTopPx + TileEdgeEpsilonPx);

                    if (blocksDownward)
                    {
                        float maxVy = MathF.Max(0f, tileTopPx - prevBottom);
                        if (maxVy < clampedVy)
                        {
                            clampedVy = maxVy;
                        }
                    }
                }
            }
        }
        else if (desiredVelocity.Y < 0f)
        {
            float prevTop = position.Y;
            float targetTop = prevTop + desiredVelocity.Y;

            int leftTile = (int)MathF.Floor(resolvedX / pxPerTile);
            int rightTile = (int)MathF.Floor((resolvedX + widthPx - TileEdgeEpsilonPx) / pxPerTile);
            int startTileY = (int)MathF.Floor((prevTop + TileEdgeEpsilonPx) / pxPerTile);
            int endTileY = (int)MathF.Floor(targetTop / pxPerTile);

            for (int tileY = startTileY; tileY >= endTileY; tileY--)
            {
                float tileBottomPx = (tileY + 1) * pxPerTile;
                if (tileBottomPx > prevTop + TileEdgeEpsilonPx || tileBottomPx <= targetTop)
                {
                    continue;
                }

                for (int tileX = leftTile; tileX <= rightTile; tileX++)
                {
                    if (IsSolid(tileX, tileY))
                    {
                        float minVy = MathF.Min(0f, tileBottomPx - prevTop);
                        if (minVy > clampedVy)
                        {
                            clampedVy = minVy;
                        }
                    }
                }
            }
        }

        collideX = clampedVx != desiredVelocity.X;
        collideY = clampedVy != desiredVelocity.Y;
        clampedVelocity = new Vector2(clampedVx, clampedVy);
    }
}
