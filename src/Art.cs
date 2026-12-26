// Cuts pieces out of the installed game's pictures: animation frames, blocks, walls and furniture.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// One frame, ready to draw. W and H are its size in the game, even when the picture was made smaller.
public class Frame { public BitmapSource Image; public double W, H, Top; } // Top: empty space above the drawing

public class Art
{
    readonly SpriteLoader loader;
    public Art(SpriteLoader loader) { this.loader = loader; }

    static readonly Sprite None = new Sprite { W = 2, H = 2, Pixels = new int[4] }; // stands in for a missing picture

    public Sprite Sheet(string file) { return loader.Load(file, 1) ?? None; }

    public Sprite Item(int id) { return loader.Load(id) ?? None; }

    // Light drawn in greys, coloured and made see-through where it is dark.
    public Sprite Glow(Sprite s, int c)
    {
        Sprite r = Tint(s, c); for (int i = 0; i < r.Pixels.Length; i++) { int q = s.Pixels[i], light = Math.Max(q >> 16 & 255, Math.Max(q >> 8 & 255, q & 255)); r.Pixels[i] = r.Pixels[i] & 0xFFFFFF | light << 24; }
        return r;
    }

    public static Sprite Cut(Sprite s, int x0, int y0, int w, int h)
    {
        Sprite r = new Sprite { W = Math.Max(1, w), H = Math.Max(1, h) }; r.Pixels = new int[r.W * r.H];
        for (int y = 0; y < r.H; y++) for (int x = 0; x < r.W; x++) if (x0 + x >= 0 && y0 + y >= 0 && x0 + x < s.W && y0 + y < s.H) r.Pixels[y * r.W + x] = s.Pixels[(y0 + y) * s.W + x0 + x];
        return r;
    }

    // Multiplies by a colour: how the game itself makes night, and slimes of every colour.
    public static Sprite Tint(Sprite s, int c)
    {
        if (c == 0xFFFFFF) return s;
        int r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255; int[] p = new int[s.Pixels.Length];
        for (int i = 0; i < p.Length; i++) { int q = s.Pixels[i]; p[i] = q & unchecked((int)0xFF000000) | (q >> 16 & 255) * r / 255 << 16 | (q >> 8 & 255) * g / 255 << 8 | (q & 255) * b / 255; }
        return new Sprite { W = s.W, H = s.H, Pixels = p };
    }

    public static Sprite Brighten(Sprite s, double by)
    {
        Func<int, int> up = v => Math.Min(255, (int)(v * by));
        return new Sprite { W = s.W, H = s.H, Pixels = s.Pixels.Select(q => q & unchecked((int)0xFF000000) | up(q >> 16 & 255) << 16 | up(q >> 8 & 255) << 8 | up(q & 255)).ToArray() }; // walls are solid, so nothing outgrows its alpha
    }

    // Smaller by averaging, so thin lines survive.
    public static Sprite Shrink(Sprite s, double size)
    {
        if (size >= 1) return s;
        Sprite r = new Sprite { W = Math.Max(1, (int)Math.Round(s.W * size)), H = Math.Max(1, (int)Math.Round(s.H * size)) }; r.Pixels = new int[r.W * r.H];
        double sx = (double)s.W / r.W, sy = (double)s.H / r.H;
        for (int y = 0; y < r.H; y++)
            for (int x = 0; x < r.W; x++)
            {
                double y0 = y * sy, y1 = y0 + sy, x0 = x * sx, x1 = x0 + sx, a = 0, red = 0, green = 0, blue = 0;
                for (int v = (int)y0; v < y1 && v < s.H; v++)
                    for (int u = (int)x0; u < x1 && u < s.W; u++)
                    {
                        double f = (Math.Min(v + 1, y1) - Math.Max(v, y0)) * (Math.Min(u + 1, x1) - Math.Max(u, x0)); int c = s.Pixels[v * s.W + u];
                        a += f * (c >> 24 & 255); red += f * (c >> 16 & 255); green += f * (c >> 8 & 255); blue += f * (c & 255);
                    }
                double n = sx * sy; r.Pixels[y * r.W + x] = (int)(a / n) << 24 | (int)(red / n) << 16 | (int)(green / n) << 8 | (int)(blue / n);
            }
        return r;
    }

    // Terraria draws each pixel as 2x2. This gives the original pixels.
    public static Sprite Half(Sprite s)
    {
        Sprite r = new Sprite { W = s.W / 2, H = s.H / 2 }; r.Pixels = new int[r.W * r.H];
        for (int y = 0; y < r.H; y++) for (int x = 0; x < r.W; x++) r.Pixels[y * r.W + x] = s.Pixels[y * 2 * s.W + x * 2];
        return r;
    }

    public static Frame Ready(Sprite s, double size = 1)
    {
        int top = 0; while (top < s.H - 1 && !Enumerable.Range(0, s.W).Any(x => (s.Pixels[top * s.W + x] >> 24 & 255) > 40)) top++;
        return new Frame { Image = Pictures.Of(Shrink(s, size)), W = s.W, H = s.H, Top = top };
    }

    // Every frame of a sheet, down the first column, then the next.
    public Sprite[] Sprites(string file, int rows, int columns = 1)
    {
        Sprite s = Sheet(file); int w = s.W / columns, h = s.H / rows;
        return Enumerable.Range(0, rows * columns).Select(i => Cut(s, i / rows * w, i % rows * h, w, h)).ToArray();
    }
    public Frame[] Frames(string file, int rows = 1, double size = 1, int columns = 1, int tint = 0xFFFFFF)
    {
        return Sprites(file, rows, columns).Select(s => Ready(Tint(s, tint), size)).ToArray();
    }

    // Furniture is stored as 16 pixel blocks with a gap of 2.
    public Sprite Furniture(string file, int x, int y, int wide, int high)
    {
        Sprite s = Sheet(file), r = new Sprite { W = wide * 16, H = high * 16, Pixels = new int[wide * high * 256] };
        for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) Paste(r, Cut(s, x + i * 18, y + j * 18, 16, 16), i * 16, j * 16);
        return r;
    }

    public static void Paste(Sprite to, Sprite s, int x0, int y0, double light = 1)
    {
        for (int y = Math.Max(0, -y0); y < s.H && y0 + y < to.H; y++)
            for (int x = Math.Max(0, -x0); x < s.W && x0 + x < to.W; x++)
            {
                int c = s.Pixels[y * s.W + x], a = c >> 24 & 255; if (a == 0) continue;
                int at = (y0 + y) * to.W + x0 + x, u = to.Pixels[at], n = 0;
                for (int b = 0; b <= 24; b += 8) { int over = c >> b & 255; if (b < 24) over = (int)(over * light); n |= Math.Min(255, over + (u >> b & 255) * (255 - a) / 255) << b; }
                to.Pixels[at] = n;
            }
    }

    // Blocks picked the way the game picks them: by which neighbours are solid too.
    public static void Blocks(Sprite to, Sprite sheet, Func<int, int, bool> solid, int wide, int high, int x0, int y0, Random r, double light = 1, int size = 16)
    {
        int step = size * 18 / 16;
        for (int j = 0; j < high; j++)
            for (int i = 0; i < wide; i++)
            {
                if (!solid(i, j)) continue;
                bool up = solid(i, j - 1), down = solid(i, j + 1), left = solid(i - 1, j), right = solid(i + 1, j); int v = r.Next(3), fx = 1 + v, fy = 1;
                if (!left && !right)
                {
                    if (up && down) { fx = 5; fy = v; } else if (down) { fx = 6 + v; fy = 0; } else if (up) { fx = 6 + v; fy = 3; } else { fx = 9 + v; fy = 3; }
                }
                else if (!up && !down) { if (left && right) { fx = 6 + v; fy = 4; } else { fx = right ? 9 : 12; fy = v; } }
                else if (!up && !left && down && right) { fx = v * 2; fy = 3; }
                else if (!up && !right && down && left) { fx = v * 2 + 1; fy = 3; }
                else if (!down && !left && up && right) { fx = v * 2; fy = 4; }
                else if (!down && !right && up && left) { fx = v * 2 + 1; fy = 4; }
                else if (!up && down) fy = 0;
                else if (!down && up) fy = 2;
                else if (!left && right) { fx = 0; fy = v; }
                else if (!right && left) { fx = 4; fy = v; }
                Paste(to, Cut(sheet, fx * step, fy * step, size, size), x0 + i * size, y0 + j * size, light);
            }
    }

    // A wall without edges, big enough to repeat without looking repeated.
    public Sprite Wall(int id, int wide, int high, int tint = 0xFFFFFF)
    {
        Sprite s = Sheet("Wall_" + id), r = new Sprite { W = wide * 16, H = high * 16, Pixels = new int[wide * high * 256] }; Random n = new Random(3);
        for (int j = 0; j < high; j++) for (int i = 0; i < wide; i++) Paste(r, Cut(s, 36 * (1 + n.Next(3)) + 8, 44, 16, 16), i * 16, j * 16);
        return Tint(r, tint);
    }

    // The inside of the ground, dark enough to write on: the backdrop of a page.
    public ImageBrush Earth(Sprite tile, int tint, double screen)
    {
        Sprite dark = Tint(tile, tint); for (int i = 0; i < dark.Pixels.Length; i++) dark.Pixels[i] |= unchecked((int)0xFF000000);
        ImageBrush b = new ImageBrush(Pictures.Of(dark)) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new System.Windows.Rect(0, 0, dark.W * screen, dark.H * screen) };
        RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.NearestNeighbor); b.Freeze(); return b;
    }
    public Sprite Solid(int tile, int wide, int high)
    {
        Sprite r = new Sprite { W = wide * 16, H = high * 16, Pixels = new int[wide * high * 256] }; Blocks(r, Sheet("Tiles_" + tile), (x, y) => true, wide, high, 0, 0, new Random(4)); return r;
    }
}
