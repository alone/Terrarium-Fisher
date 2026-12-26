// Part of the developer tool: how every block, wall and piece of furniture looks once it is placed.
// Writes one "tile" line for each item: which part of the game's sheet it uses, and what it stands on.
using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

public static partial class ExtractData
{
    static void Tiles()
    {
        foreach (int id in Enumerable.Range(1, ItemID.Count - 1).Where(q => ContentSamples.ItemsByType.ContainsKey(q)))
        {
            Item i = ContentSamples.ItemsByType[id]; int t = i.createTile; if (t < 0) continue;
            if (!Terraria.Main.tileFrameImportant[t]) { Line("tile", id, "block", Terraria.Main.tileSolid[t] ? 1 : 0); continue; }
            TileObjectData d = TileObjectData.GetTileData(t, i.placeStyle); if (d == null) { Line("tile", id, "piece", 0, 0, 1, 1, 0, 16, 16, 16); continue; }
            int style = d.CalculatePlacementStyle(i.placeStyle, 0, 0), row = 0, wrap = d.StyleWrapLimit; if (wrap > 0) { row = style / wrap * d.StyleLineSkip; style %= wrap; }
            int x = d.CoordinateFullWidth * (d.StyleHorizontal ? style : row), y = d.CoordinateFullHeight * (d.StyleHorizontal ? row : style);
            int stands = d.AnchorWall ? 2 : d.AnchorTop.tileCount > 0 && d.AnchorBottom.tileCount == 0 ? 1 : 0; // on the floor, from the ceiling, on a wall
            Line(new object[] { "tile", id, "piece", x, y, d.Width, d.Height, stands, d.CoordinateWidth, d.CoordinatePadding, d.DrawYOffset }.Concat(d.CoordinateHeights.Select(v => (object)v)).ToArray());
        }
    }

    // Everything that flies: how many frames its picture has, how it moves, and how big it is.
    static void Shots()
    {
        for (int t = 1; t < ProjectileID.Count; t++) { Projectile p = new Projectile(); p.SetDefaults(t); Line("shot", t, Terraria.Main.projFrames[t], p.aiStyle, p.width, p.height); }
    }
}
