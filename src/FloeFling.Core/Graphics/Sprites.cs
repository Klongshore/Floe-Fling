namespace FloeFling.Core.Graphics;

/// <summary>The game's own pixel art: a scarf-wearing polar bear, a puffin, a seal and friends.</summary>
public static class Sprites
{
    // Polar bear standing on its hind legs, facing right. 24 x 28. The oar arm is drawn separately.
    public static readonly string[] Bear =
    {
        "..........GG....GG......",
        ".........GCWG..GWCG.....",
        ".........GWWWGGWWWWG....",
        "........GWWWWWWWWWWWG...",
        "........GWWWWWWWWKWWWG..",
        "........GWWWWWWWWWWWWWGG",
        "........GCWWWWWWWWWWWWKK",
        ".........GCWWWWWWWWWWGG.",
        "..........GCWWWWWWWGG...",
        "........GSSsSSsSSsSSG...",
        ".......GSsSSsSSsSSsSSG..",
        "......GSsGWWWWWWWWWWWG..",
        ".....GSSGWWWWWWWWWWWWWG.",
        ".....GsSGWWWWWWWWWWWWWG.",
        ".....GSsGWWWWWWWWWWWWWG.",
        ".....GGGGWWWWWWWWWWWWWG.",
        "......GCWWWWWWWWWWWWWWG.",
        "......GCWWWWWWWWWWWWWCG.",
        "......GCCWWWWWWWWWWWWCG.",
        "......GCCWWWWWWWWWWWCCG.",
        ".......GCCWWWWWWWWWCCG..",
        ".......GCCCWWWWWWWCCCG..",
        "........GCCCWWWWWCCCG...",
        "........GCCWWGGGWWCCG...",
        "........GCWWWG.GWWWCG...",
        "........GCWWWG.GWWWWG...",
        ".......GCWWWWG.GWWWWWG..",
        ".......GKKKKKG.GKKKKKG..",
    };

    public const int BearShoulderX = 14, BearShoulderY = 12;

    public static int BearPalette(char ch) => ch switch
    {
        'W' => Canvas.Hex(0xF4F7FB),
        'C' => Canvas.Hex(0xC5D3E2),
        'G' => Canvas.Hex(0x56667C),
        'K' => Canvas.Hex(0x1A1E28),
        'S' => Canvas.Hex(0xC8323C),
        's' => Canvas.Hex(0xF3E4C6),
        _ => Canvas.Hex(0xFF00FF),
    };

    // Puffin standing (and belly sliding when rotated), facing right. 13 x 13.
    public static readonly string[] Puffin =
    {
        ".....KKKK....",
        "...KKWWWWK...",
        "..KKWWWEWWYOO",
        "..KKWWWWWWYRR",
        "..KKKWWWWWYOO",
        ".KKKKKKWWK...",
        "KKKKKKKWWWW..",
        "KKKKKKKWWWWW.",
        ".KKKKKKWWWWW.",
        "..KKKKKWWWWW.",
        "...KKKKWWWW..",
        "....KKKWWW...",
        "....FF..FF...",
    };

    public static readonly string[] PuffinWingUp =
    {
        "..KK...........",
        "..KKK..KKKK....",
        "...KKKKWWWWK...",
        "....KKWWWEWWYOO",
        "....KKWWWWWWYRR",
        "...KKKKWWWWWYOO",
        "KKKKKKKKKWWK...",
        ".KKKKKKKKWWWW..",
        "..KKKKKKKWWWWW.",
        "...KKKKKKWWWW..",
        "....KKKKKWWW...",
        "......FF.......",
    };

    public static readonly string[] PuffinWingDown =
    {
        "...............",
        ".......KKKK....",
        ".....KKWWWWK...",
        "....KKWWWEWWYOO",
        "....KKWWWWWWYRR",
        "...KKKKWWWWWYOO",
        "KKKKKKKKKWWK...",
        ".KKKKKKKKWWWW..",
        "..KKKKKKKWWWWW.",
        "..KKKKKKKWWWW..",
        ".KKK.KKKKWWW...",
        "KK....FF.......",
    };

    public static int PuffinPalette(char ch) => ch switch
    {
        'K' => Canvas.Hex(0x15161C),
        'W' => Canvas.Hex(0xF6F6F2),
        'E' => Canvas.Hex(0x3A2A2A),
        'Y' => Canvas.Hex(0x9AA0A8),
        'O' => Canvas.Hex(0xF08A24),
        'R' => Canvas.Hex(0xD8382E),
        'F' => Canvas.Hex(0xF5822A),
        _ => Canvas.Hex(0xFF00FF),
    };

    // A seal snoozing on a floe, head to the left. 18 x 7.
    public static readonly string[] Seal =
    {
        "..LLL.............",
        ".LKLLL............",
        "NLLLLLL...........",
        ".LLDLLLLLLLLL.....",
        "..LLLLLLDLLLLLLL..",
        "...LLLLLLLLLLLLLLD",
        "....BBBBBBBBBBBDDD",
    };

    public static readonly string[] SealUp =
    {
        "..LLL.............",
        ".LKLLL............",
        "NLLLLLL...........",
        ".LLDLLLLL.........",
        "..LLLLLLDLLLL.....",
        "...LLLLLLLLLLLLL.D",
        "....BBBBBBBBBBBBDD",
    };

    public static int SealPalette(char ch) => ch switch
    {
        'L' => Canvas.Hex(0x8C98AA),
        'D' => Canvas.Hex(0x5D697B),
        'B' => Canvas.Hex(0xBAC4D0),
        'K' => Canvas.Hex(0x15161C),
        'N' => Canvas.Hex(0x2A2E38),
        _ => Canvas.Hex(0xFF00FF),
    };

    /// <summary>A little silver sand eel, wiggling.</summary>
    public static void DrawEel(Canvas c, int x, int y, double t)
    {
        void Px(int px, int py, int col) => c.FillRect(x + (px - x) * 2, y + (py - y) * 2, 2, 2, col);
        int silver = Canvas.Hex(0xD9E6EE), blue = Canvas.Hex(0x7FA8C4);
        for (int i = 0; i < 9; i++)
        {
            int yy = y + (int)Math.Round(Math.Sin(t * 8 + i * 0.9) * 1.3);
            Px(x - 4 + i, yy, i < 2 ? blue : silver);
            if (i is > 2 and < 7) Px(x - 4 + i, yy + 1, blue);
        }
        Px(x + 4, y + (int)Math.Round(Math.Sin(t * 8 + 8 * 0.9) * 1.3), Canvas.Hex(0x15161C));
        // sparkle
        double tw = (Math.Sin(t * 5 + x) + 1) / 2;
        if (tw > 0.6)
        {
            int s = Canvas.Hex(0xFFFFFF);
            Px(x, y - 4, s);
            Px(x - 1, y - 4, Canvas.Hex(0xBFE8FF));
            Px(x + 1, y - 4, Canvas.Hex(0xBFE8FF));
            Px(x, y - 5, Canvas.Hex(0xBFE8FF));
            Px(x, y - 3, Canvas.Hex(0xBFE8FF));
        }
    }

    /// <summary>A snow drift: a soft white mound sitting on the ice.</summary>
    public static void DrawDrift(Canvas c, int x, int groundY, int scale = 2)
    {
        int white = Canvas.Hex(0xF7FBFF), shade = Canvas.Hex(0xC6DAEC), edge = Canvas.Hex(0x9DB7CF);
        for (int dx = -9; dx <= 9; dx++)
        {
            double f = 1 - (dx * dx) / 81.0;
            int h = (int)Math.Round(8 * Math.Sqrt(Math.Max(0, f)));
            for (int dy = 0; dy < h; dy++)
            {
                int col = dy == h - 1 ? edge : dx > 3 || dy < 2 ? shade : white;
                if (dy == h - 1 && dx < 0) col = white;
                c.FillRect(x + dx * scale, groundY - (1 + dy) * scale + 1, scale, scale, col);
            }
        }
        c.FillRect(x - 3 * scale, groundY - 6 * scale, scale, scale, Canvas.Hex(0xFFFFFF));
        c.FillRect(x - 2 * scale, groundY - 7 * scale, scale, scale, Canvas.Hex(0xFFFFFF));
    }

    /// <summary>The puffin's face filling a square, for the window icon.</summary>
    public static void DrawIcon(Canvas c)
    {
        int size = c.Width;
        // round ice-blue badge
        int bg = Canvas.Hex(0x2D6E9E), rim = Canvas.Hex(0xBFE3F7);
        int r = size / 2 - 1;
        c.FillCircle(size / 2, size / 2, r, rim);
        c.FillCircle(size / 2, size / 2, Math.Max(1, r - Math.Max(1, size / 16)), bg);
        int scale = Math.Max(1, (size - 4) / 13);
        int w = 13 * scale;
        c.Sprite((size - w) / 2, (size - w) / 2 + scale / 2, Puffin, PuffinPalette, false, scale);
    }
}
