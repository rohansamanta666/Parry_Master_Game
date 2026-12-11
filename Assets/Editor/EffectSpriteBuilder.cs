using System.IO;
using UnityEditor;
using UnityEngine;

// Draws the small pixel-art effect sprites (menu: Tools > Build Effect Sprites) into Assets/Art/Effects:
//   Fireball / FireballReflected  - flame flying right (+x) with its tail behind; Fireball.cs rotates it along the velocity
//   BossSlashArc                  - the quick slash's sweep, exactly the size of the slash hitbox (2.8 x 2.6 units)
//   Shield / ShieldFlash          - the parry shield in front of the hero, and its bright version on a successful parry
//   HeartFull / HeartEmpty        - HUD hearts
//   HitSpark                      - the small amber spark where a hit lands on the boss (HitSpark.cs)
// All are transparent PNGs, Point filtered, uncompressed. Rows are listed top row first.
public static class EffectSpriteBuilder
{
    const string Folder = "Assets/Art/Effects";

    [MenuItem("Tools/Build Effect Sprites")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);

        // Fireball: 24 x 12 px at 24 px per unit. The round head is 10.4 px = 0.43 units across, matching the
        // 0.45 hit square; the pivot is the head's centre, so the hit square stays centred on the visible flame.
        var fire = new[] { C(255, 250, 220), C(255, 214, 80), C(255, 138, 28), C(214, 58, 22) };
        var ice = new[] { C(255, 255, 255), C(210, 242, 255), C(120, 200, 255), C(50, 105, 225) };
        Save("Fireball", Flame(fire), 24, 12, 24f, new Vector2(16f / 24f, 0.5f));
        Save("FireballReflected", Flame(ice), 24, 12, 24f, new Vector2(16f / 24f, 0.5f));

        // Slash arc: 28 x 26 px at 10 px per unit = 2.8 x 2.6 units, the slash hitbox. Drawn facing left like
        // the boss; its leftmost pixels are the hitbox's far edge (3.3 units in front of the boss's centre).
        Save("BossSlashArc", SlashArc(28, 26), 28, 26, 10f, new Vector2(0.5f, 0.5f));

        string[] shield =
        {
            ".OOOOOOO.",
            "OhhhcmmmO",
            "OhllcmmmO",
            "OhllcmmmO",
            "OlllcmmmO",
            "OlllcmmmO",
            ".OllcmmO.",
            ".OllcmmO.",
            "..OlcmO..",
            "...OcO...",
            "....O....",
        };
        Save("Shield", Map(shield, ('O', C(16, 34, 58)), ('h', C(225, 248, 255)), ('l', C(130, 210, 245)),
                                   ('c', C(235, 250, 255)), ('m', C(60, 140, 210))), 9, 11, 20f, new Vector2(0.5f, 0.5f));
        Save("ShieldFlash", Map(shield, ('O', C(150, 235, 255)), ('h', C(255, 255, 255)), ('l', C(245, 252, 255)),
                                        ('c', C(255, 255, 255)), ('m', C(215, 245, 255))), 9, 11, 20f, new Vector2(0.5f, 0.5f));

        string[] heart =
        {
            "..OOO.OOO..",
            ".OrrrOrrrO.",
            "OrhhrrrrrrO",
            "OrhrrrrrrrO",
            "OrrrrrrrrdO",
            ".OrrrrrrdO.",
            "..OrrrrdO..",
            "...OrrdO...",
            "....OdO....",
            ".....O.....",
        };
        Save("HeartFull", Map(heart, ('O', C(45, 10, 22)), ('r', C(232, 48, 72)), ('h', C(255, 175, 185)), ('d', C(160, 24, 48))),
             11, 10, 10f, new Vector2(0.5f, 0.5f));
        Save("HeartEmpty", Map(heart, ('O', C(150, 150, 170)), ('r', C(40, 40, 55, 140)), ('h', C(40, 40, 55, 140)), ('d', C(40, 40, 55, 140))),
             11, 10, 10f, new Vector2(0.5f, 0.5f));

        // Hit spark: 11 x 11 px at 20 px per unit = 0.55 units. A white-hot core, four amber rays and short diagonals.
        string[] spark =
        {
            ".....o.....",
            ".....a.....",
            "..o..a..o..",
            "...a.y.a...",
            "....yWy....",
            "oaayWWWyaao",
            "....yWy....",
            "...a.y.a...",
            "..o..a..o..",
            ".....a.....",
            ".....o.....",
        };
        Save("HitSpark", Map(spark, ('W', C(255, 250, 225)), ('y', C(255, 214, 90)), ('a', C(255, 166, 32)), ('o', C(205, 98, 18, 200))),
             11, 11, 20f, new Vector2(0.5f, 0.5f));

        AssetDatabase.Refresh();
        foreach (string name in new[] { "Fireball", "FireballReflected", "BossSlashArc", "Shield", "ShieldFlash", "HeartFull", "HeartEmpty", "HitSpark" })
            Import(name);
        Debug.Log("EffectSpriteBuilder: sprites written to " + Folder);
    }

    // A teardrop of flame on a 24 x 12 canvas: round head centred at (16, 6), tail to the left.
    // Colour goes from the bright core to the dark edge, and gets darker further back along the tail.
    static Color32[] Flame(Color32[] palette)
    {
        const int W = 24, H = 12;
        const float cx = 16f, cy = 6f, radius = 5.2f, tail = 15f;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                float across;
                if (dx >= 0f) across = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                else
                {
                    float half = radius * (1f + dx / tail);
                    if ((x * 5 + y * 3) % 4 == 0) half -= 0.8f; // a ragged, flickering edge
                    if (half <= 0.3f) continue;
                    across = Mathf.Abs(dy) / half;
                }
                if (across > 1f) continue;
                float back = Mathf.Max(0f, -dx) / tail;     // 0 at the head .. 1 at the tail's end
                float heat = across * 0.8f + back * 1.1f;   // 0 = core
                Color32 c = heat < 0.3f ? palette[0] : heat < 0.55f ? palette[1] : heat < 0.82f ? palette[2] : palette[3];
                if (back > 0.6f) c.a = (byte)Mathf.RoundToInt(255f * (1f - (back - 0.6f) / 0.4f * 0.6f));
                px[y * W + x] = c;
            }
        return px;
    }

    // The band between two circles: thick at the front (left), thinning toward the top and bottom.
    // A bright leading edge on the outside; the top (where the cut began) fades out.
    static Color32[] SlashArc(int w, int h)
    {
        var px = new Color32[w * h];
        // Outer edge: a circle whose leftmost pixel is the hitbox's far edge. Inner edge: a slightly smaller circle
        // shifted right, so the band is 5 px (0.5 units) thick at the front and tapers off above and below.
        Vector2 outerCentre = new Vector2(w - 1.5f, h / 2f), innerCentre = new Vector2(w + 1f, h / 2f);
        float outer = w - 1.5f, inner = w - 4f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float d1 = Vector2.Distance(p, outerCentre), d2 = Vector2.Distance(p, innerCentre);
                if (d1 > outer || d2 <= inner) continue;
                float fromEdge = outer - d1;
                Color32 c = fromEdge < 1.6f ? C(255, 253, 232) : fromEdge < 3.2f ? C(255, 240, 150, 235) : C(255, 225, 110, 170);
                float age = 1f - p.y / h; // the top is where the swing started
                c.a = (byte)Mathf.RoundToInt(c.a * Mathf.Lerp(1f, 0.35f, age));
                px[y * w + x] = c;
            }
        return px;
    }

    static Color32[] Map(string[] rows, params (char key, Color32 colour)[] palette)
    {
        int w = rows[0].Length, h = rows.Length;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                foreach (var entry in palette)
                    if (rows[y][x] == entry.key) px[y * w + x] = entry.colour;
        return px;
    }

    static Color32 C(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);

    static readonly System.Collections.Generic.Dictionary<string, (float ppu, Vector2 pivot)> settings =
        new System.Collections.Generic.Dictionary<string, (float, Vector2)>();

    // Writes the pixels (top row first) as a PNG.
    static void Save(string name, Color32[] topDown, int w, int h, float ppu, Vector2 pivot)
    {
        var bottomUp = new Color32[w * h];
        for (int y = 0; y < h; y++) System.Array.Copy(topDown, y * w, bottomUp, (h - 1 - y) * w, w);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(bottomUp);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        settings[name] = (ppu, pivot);
    }

    static void Import(string name)
    {
        string path = Folder + "/" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        var s = new TextureImporterSettings();
        importer.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Custom;
        s.spritePivot = settings[name].pivot;
        s.spritePixelsPerUnit = settings[name].ppu;
        s.alphaIsTransparency = true;
        importer.SetTextureSettings(s);
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }
}
