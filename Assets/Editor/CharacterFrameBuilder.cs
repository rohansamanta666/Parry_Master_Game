using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Builds the hero's and the boss's animation frames from their idle artwork (menu: Tools > Build Character Frames).
//
// How a frame is made: the idle PNG is split into parts (boots, torso, cape, lantern, ...) by simple pixel
// regions. Parts are moved by whole art pixels and stacked again. Swords, arms and effects are drawn as new
// art pixels on the character's own pixel grid, in colours taken from the idle art.
// Every frame keeps the idle canvas size and centre pivot, so swapping frames never moves the feet.
// All coordinates are pixels of the source PNG, counted from the top-left corner (+y is down).
public static class CharacterFrameBuilder
{
    const string HeroSource = "Assets/Art/PlayerIdle.png";
    const string BossSource = "Assets/Art/Boss.png";
    const string HeroFolder = "Assets/Art/Frames/Hero";
    const string BossFolder = "Assets/Art/Frames/Boss";

    // The art grids, measured from the PNGs (where their colour edges line up).
    // The hero is clean pixel art: one art pixel is 35.12 px and the grid starts at (2.5, 15.75).
    static readonly Grid HeroGrid = new Grid(35.12f, 2.5f, 15.75f);
    // The boss is hand-placed pixel art with slightly uneven pixels of about 27 px. New drawing uses this grid.
    static readonly Grid BossGrid = new Grid(27f, 12f, 11.5f);
    // Parts move in steps of one art pixel (values kept from Part A, so the run and walk frames stay identical).
    const float HeroStep = 35.2f, BossStep = 26.5f;
    // Bottom edge of the boot soles. Poses that crouch are cut off here so nothing sinks into the floor.
    const int HeroFloor = 1174, BossFloor = 1144, NoFloor = int.MaxValue;

    static readonly Color32 Clear = new Color32(0, 0, 0, 0);

    // The hero's idle art only shows its sword's dark hilt over the shoulder, so the drawn blade uses the
    // hero's own armour steel (light and mid tones), the hilt's dark colour and the blue of the gauntlet cuffs.
    static readonly SwordStyle HeroSword = new SwordStyle
    {
        Outline = Hex(0x0b0f16), Light = Hex(0x84999f), Shade = Hex(0x566f77),
        Grip = Hex(0x1b2931), Guard = Hex(0x4a99c8), Length = 330f,
    };

    // The boss's idle blade: a light column beside a shaded column, a dark outline, a grey hilt,
    // about 400 px from the hand to the tip.
    static readonly SwordStyle BossSword = new SwordStyle
    {
        Outline = Hex(0x100a07), Light = Hex(0x9c8a87), Shade = Hex(0x52403f),
        Grip = Hex(0x403e44), Guard = Hex(0x6a6268), Length = 400f,
    };
    static readonly Color32 BossOutline = Hex(0x100a07);
    static readonly Color32 Gauntlet = Hex(0x2a2933), GauntletLight = Hex(0x434a5a); // the boss's slate gauntlets

    [MenuItem("Tools/Build Character Frames")]
    public static void Build()
    {
        Directory.CreateDirectory(HeroFolder);
        Directory.CreateDirectory(BossFolder);
        AssetDatabase.DeleteAsset(HeroFolder + "/Hero_SwingWindup.png"); // dropped: the strike now shows on the hit frame
        BuildHero();
        BuildBoss();
        AssetDatabase.Refresh();
        ImportLike(HeroSource, HeroFolder);
        ImportLike(BossSource, BossFolder);
        Debug.Log("CharacterFrameBuilder: frames written to " + HeroFolder + " and " + BossFolder);
    }

    // =====================================================================================================
    // Hero (drawn facing right)
    // =====================================================================================================

    static string HeroPart(int x, int y)
    {
        if (x >= 915 && y >= 380 && y < 566) return "sword";                  // the sword's dark hilt behind the right shoulder
        if (x < 317 && y >= 560 || x < 420 && y >= 1021) return "cape";       // cape hanging on the left
        if (x >= 990 && y >= 815 && y < 1010) return "tail";                  // scarf tail on the right
        if (y >= 1091) return x < 700 ? "backBoot" : "frontBoot";
        return "torso";
    }

    // The front gauntlet (art pixels 25..27 across, 25..28 down). It is redrawn over a drawn sword's grip,
    // so the hand closes around the hilt.
    static readonly RectInt HeroFist = new RectInt(880, 893, 106, 141);
    static readonly Vector2 HeroFistCentre = new Vector2(933, 946); // the grip point, centre of art pixel (26, 26)
    static readonly Vector2 HeroBallSpawn = new Vector2(1117, 606); // where the Shadow Ball appears: 0.5 units ahead of the centre

    static void BuildHero()
    {
        Img src = Img.Load(HeroSource);
        var parts = Split(src, HeroPart);
        string[] order = { "cape", "tail", "backBoot", "frontBoot", "torso", "sword" };
        string[] noSword = { "cape", "tail", "backBoot", "frontBoot", "torso" }; // the sword is in the hand instead
        float s = HeroStep;
        Grid g = HeroGrid;

        // Run: the lifted boot steps forward (+x) while the other plants; the body dips 1 art pixel on each contact.
        // Capes only flutter up and down: a sideways move would open a see-through seam where they meet the torso.
        Save(Compose(src, parts, order, s, NoFloor, ("frontBoot", 1, -1), ("backBoot", -1, 0), ("cape", 0, -1), ("tail", 0, -1)), HeroFolder, "Hero_Run0");
        Save(Compose(src, parts, order, s, NoFloor, ("torso", 0, 1), ("sword", 0, 1), ("cape", 0, 1), ("tail", 0, 1)), HeroFolder, "Hero_Run1");
        Save(Compose(src, parts, order, s, NoFloor, ("backBoot", 1, -1), ("frontBoot", -1, 0), ("cape", 0, -1), ("tail", 0, -1)), HeroFolder, "Hero_Run2");
        Save(Compose(src, parts, order, s, NoFloor, ("torso", 0, 1), ("sword", 0, 1), ("cape", 0, 1), ("tail", 0, 1)), HeroFolder, "Hero_Run3");

        // Jump: boots tucked up, cape and tail trail below. Fall: boots hang down, cape and tail lift.
        Save(Compose(src, parts, order, s, NoFloor, ("frontBoot", 0, -1), ("backBoot", 0, -1), ("cape", 0, 1), ("tail", 0, 1)), HeroFolder, "Hero_Jump");
        Save(Compose(src, parts, order, s, NoFloor, ("frontBoot", 0, 1), ("backBoot", 0, 1), ("cape", 0, -1), ("tail", 0, -1)), HeroFolder, "Hero_Fall");

        // K strike, shown from the frame the swing is accepted (that is when the hit lands): the body leans in and
        // the sword points forward from the front fist. The trail of the cut is its own effect frame (below).
        Vector2 strikeDirection = new Vector2(1f, 0.12f);
        Img strike = Compose(src, parts, noSword, s, NoFloor, ("torso", 1, 0), ("cape", 1, 0), ("tail", 1, 0));
        HeroSwordInFist(src, strike, 1, strikeDirection);
        Save(strike, HeroFolder, "Hero_SwingStrike");

        // K recovery: the sword comes down in front until its tip rests at the floor line.
        Img recover = Compose(src, parts, noSword, s, NoFloor);
        HeroSwordInFist(src, recover, 0, new Vector2(0.8f, 0.6f));
        Save(recover, HeroFolder, "Hero_SwingRecover");

        // J guard (the parry window): the sword held up in front of the chest.
        Img guard = Compose(src, parts, noSword, s, NoFloor);
        HeroSwordInFist(src, guard, 0, new Vector2(0.29f, -0.96f));
        Save(guard, HeroFolder, "Hero_Guard");

        // Successful parry: the guard is knocked back a step. The flash is a separate effect frame.
        Img deflect = Compose(src, parts, noSword, s, NoFloor, ("torso", -1, 0), ("cape", -1, 0), ("tail", -1, 0), ("frontBoot", 0, -1));
        HeroSwordInFist(src, deflect, -1, new Vector2(0.5f, -0.87f));
        Save(deflect, HeroFolder, "Hero_ParrySuccess");

        // Shadow dash: leaning forward with the boots tucked and the cape and scarf lifted by the speed.
        Img dash = Compose(src, parts, order, s, NoFloor, ("torso", 1, 0), ("sword", 1, 0), ("cape", 1, -1), ("tail", 1, -1), ("frontBoot", 1, -1), ("backBoot", 0, -1));
        Save(dash, HeroFolder, "Hero_Dash");

        // Heal: a short crouch while the heart is restored (the green glow is an effect frame).
        Save(Compose(src, parts, order, s, HeroFloor, ("torso", 0, 2), ("sword", 0, 2), ("cape", 0, 1), ("tail", 0, 2)), HeroFolder, "Hero_Heal");

        // Shadow Ball cast: leaning into the throw with the feet braced.
        Save(Compose(src, parts, order, s, NoFloor, ("torso", 1, 0), ("sword", 1, 0), ("cape", 1, 0), ("tail", 1, 0), ("backBoot", -1, 0), ("frontBoot", 1, 0)), HeroFolder, "Hero_Cast");

        // Hurt: a flinch backwards with the front boot lifted (the red flash comes from PlayerCombat).
        Save(Compose(src, parts, order, s, NoFloor, ("torso", -1, 0), ("sword", -1, 0), ("cape", -1, 0), ("tail", -1, 0), ("frontBoot", 0, -1)), HeroFolder, "Hero_Hurt");

        // Defeat: slumped to the knees, the cape pooled on the floor and the sword dropped flat in front.
        Img defeat = Compose(src, parts, noSword, s, HeroFloor, ("torso", 0, 3), ("cape", 0, 2), ("tail", 0, 3));
        DrawSword(defeat, g, HeroSword, g.Centre(new Vector2Int(27, 31)), new Vector2(1f, 0f));
        defeat.ClearBelow(HeroFloor);
        Save(defeat, HeroFolder, "Hero_Defeat");

        // Effect frames (same canvas; shown on their own layers so the body's colour flashes do not tint them).
        Save(Trail(dash, Mathf.RoundToInt(3 * g.Size), Mathf.RoundToInt(6 * g.Size), new Color32(150, 90, 255, 255)), HeroFolder, "Hero_FxDashTrail");

        Img parryFx = new Img(src.W, src.H);
        Burst(parryFx, g, g.Cell(new Vector2(1008, 760)), 4, new Color32(255, 255, 255, 255), new Color32(113, 211, 237, 235));
        Save(parryFx, HeroFolder, "Hero_FxParry");

        Img healFx = new Img(src.W, src.H);
        Color32 green = new Color32(110, 255, 140, 235), pale = new Color32(220, 255, 225, 255);
        foreach (var at in new[] { new Vector2Int(7, 12), new Vector2Int(31, 10), new Vector2Int(19, 2), new Vector2Int(4, 21), new Vector2Int(34, 20) })
            Plus(healFx, g, at, green, pale);
        foreach (var at in new[] { new Vector2Int(12, 6), new Vector2Int(27, 4), new Vector2Int(2, 15), new Vector2Int(35, 14), new Vector2Int(9, 27), new Vector2Int(30, 29) })
            g.Fill(healFx, at, green);
        Save(healFx, HeroFolder, "Hero_FxHeal");

        // K sword trail: the path the blade swept, from overhead down to the strike pose, brightest next to the
        // blade and fading (and thinning) toward where the swing began. Shown only while the swing arc shows.
        Img swingFx = new Img(src.W, src.H);
        SwingTrail(swingFx, g, HeroFistCentre + new Vector2(HeroStep, 0f), strikeDirection, HeroSword.Length + 20f);
        Save(swingFx, HeroFolder, "Hero_FxSwingTrail");

        Img castFx = new Img(src.W, src.H);
        Burst(castFx, g, g.Cell(HeroBallSpawn), 3, new Color32(235, 200, 255, 255), new Color32(150, 80, 255, 220));
        Save(castFx, HeroFolder, "Hero_FxCast");
    }

    // Draws the hero's sword held in the front fist, then redraws the fist over the grip so the hand wraps it.
    // 'shift' is how far the torso (which carries the fist) was moved, in art pixels.
    static void HeroSwordInFist(Img src, Img frame, int shift, Vector2 direction)
    {
        int dx = Mathf.RoundToInt(shift * HeroStep);
        DrawSword(frame, HeroGrid, HeroSword, HeroFistCentre + new Vector2(dx, 0), direction);
        for (int y = HeroFist.yMin; y < HeroFist.yMax; y++)
            for (int x = HeroFist.xMin; x < HeroFist.xMax; x++)
                if (src.Get(x, y).a > 0) frame.Blend(x + dx, y, src.Get(x, y));
        frame.ClearBelow(HeroFloor); // a sword resting on the floor stops at the floor line
    }

    // =====================================================================================================
    // Boss (drawn facing left)
    // =====================================================================================================

    // Walk frames use the Part A parts (unchanged, so the approved walk cycle stays identical).
    static string BossPart(int x, int y)
    {
        if (x < 300 && y >= 480 && y < 840 || x < 400 && y >= 545 && y < 840) return "lantern"; // lantern and its glow, below the arm
        if (x >= 880 && y >= 700 || x >= 1000 && y >= 600) return "cape";
        if (y >= 1060) return x < 640 ? "frontBoot" : "backBoot";
        return "torso";
    }

    // Attack poses: the whole lantern arm (sleeve, hand, hook, lantern) moves with the body.
    static bool InLanternArm(int x, int y) => x < 405 && y >= 340 && y < 880;

    static string BossPosePart(int x, int y)
    {
        if (InLanternArm(x, y)) return "lantern";
        if (x >= 880 && y >= 700 || x >= 1000 && y >= 600) return "cape";
        if (y >= 1060) return x < 640 ? "frontBoot" : "backBoot";
        return "torso";
    }

    // The idle sword: tip at the front boot, hilt at the back hip, where the slate gauntlet of the sword hand is.
    static readonly Vector2 IdleSwordTip = new Vector2(520, 1085), IdleSwordHilt = new Vector2(805, 768);
    const float IdleSwordHalfWidth = 46f; // light column + shade column + outline, measured across the blade
    static readonly RectInt IdleSwordHand = new RectInt(790, 705, 135, 95);
    // The sword arm's shoulder (under the back pauldron). Drawn arms run from here to the hand, behind the body.
    static readonly Vector2 SwordShoulder = new Vector2(850, 470);

    static void BuildBoss()
    {
        Img src = Img.Load(BossSource);
        float s = BossStep;

        // Walk: boots step forward (-x) in turn, body dips on contact, the lantern swings and the cape flutters.
        var walkParts = Split(src, BossPart);
        string[] walkOrder = { "cape", "backBoot", "frontBoot", "torso", "lantern" };
        Save(Compose(src, walkParts, walkOrder, s, NoFloor, ("frontBoot", -1, -1), ("lantern", 1, 0), ("cape", 0, -1)), BossFolder, "Boss_Walk0");
        Save(Compose(src, walkParts, walkOrder, s, NoFloor, ("torso", 0, 1), ("lantern", 0, 1), ("cape", 0, 1)), BossFolder, "Boss_Walk1");
        Save(Compose(src, walkParts, walkOrder, s, NoFloor, ("backBoot", -1, -1), ("lantern", -1, 0), ("cape", 0, -1)), BossFolder, "Boss_Walk2");
        Save(Compose(src, walkParts, walkOrder, s, NoFloor, ("torso", 0, 1), ("lantern", 0, 1), ("cape", 0, 1)), BossFolder, "Boss_Walk3");

        // Sword poses start from the idle art with its sword and sword hand painted out (WithoutIdleSword).
        // Each pose = body (parts moved + the sword arm drawn behind the body) and a sword layer (hand + sword),
        // which the game tints with the move's tell colour during the windup.
        Img clean = WithoutIdleSword(src);
        var p = Split(clean, BossPosePart);

        // Quick slash. Windup: leaning back, sword raised up behind. Swing: leaning in, sword level across the
        // front with the smear of the cut sweeping through the slash hitbox. Recover: sword lowered in front.
        SaveBossPose(clean, p, "Slash", "Windup", new Vector2Int(1, 0), new Vector2(935, 300), new Vector2(0.8f, -0.6f), glow: true);
        SaveBossPose(clean, p, "Slash", "Swing", new Vector2Int(-1, 0), new Vector2(420, 820), new Vector2(-0.98f, 0.2f),
            smear: new[] { new Vector2(470, 330), new Vector2(290, 360), new Vector2(150, 480), new Vector2(75, 660), new Vector2(55, 860) },
            extra: new[] { ("frontBoot", -1, 0) });
        SaveBossPose(clean, p, "Slash", "Recover", Vector2Int.zero, new Vector2(470, 900), new Vector2(-0.88f, 0.47f));

        // Lunge. Windup: a low crouch with the sword pointed forward at the hip. Thrust: the whole body pitched
        // forward, back leg driving, sword level at the waist. Recover: half upright, sword lowered.
        SaveBossPose(clean, p, "Lunge", "Windup", new Vector2Int(1, 2), new Vector2(780, 900), new Vector2(-1f, 0f), glow: true);
        SaveBossPose(clean, p, "Lunge", "Thrust", new Vector2Int(-2, 1), new Vector2(420, 860), new Vector2(-1f, 0f),
            speedLines: true, extra: new[] { ("backBoot", 1, 0), ("frontBoot", -1, 0) });
        SaveBossPose(clean, p, "Lunge", "Recover", new Vector2Int(-1, 1), new Vector2(450, 880), new Vector2(-0.9f, 0.44f));

        // Sword Slam. Raise: the sword going up over the back shoulder. Hold: overhead, pointing back (the cyan tell).
        // Strike: bent forward with the tip driven into the floor where the shockwave starts. Recover: half upright.
        SaveBossPose(clean, p, "Slam", "Raise", Vector2Int.zero, new Vector2(900, 320), new Vector2(0.7f, -0.71f), glow: true);
        SaveBossPose(clean, p, "Slam", "Hold", new Vector2Int(1, 0), new Vector2(720, 95), new Vector2(1f, 0.05f), glow: true);
        SaveBossPose(clean, p, "Slam", "Strike", new Vector2Int(-2, 2), new Vector2(520, 880), new Vector2(-0.785f, 0.62f));
        SaveBossPose(clean, p, "Slam", "Recover", new Vector2Int(-1, 1), new Vector2(520, 900), new Vector2(-0.9f, 0.42f));

        // Fireball volley: the sword stays at the hip (idle art); the lantern arm lifts. Release adds a flare
        // and is shown for every fireball that spawns.
        Save(LiftLantern(src, 3), BossFolder, "Boss_VolleyCharge");
        Img release = LiftLantern(src, 4);
        Flare(release, BossGrid, BossGrid.Cell(new Vector2(215, 544)), 5, 3, new Color32(200, 120, 255, 235), new Color32(255, 215, 150, 255));
        Save(release, BossFolder, "Boss_VolleyRelease");
        Save(LiftLantern(src, 1), BossFolder, "Boss_VolleyRecover");
    }

    // One boss sword pose: Boss_<move><phase>.png (body) and Boss_<move><phase>Sword.png (hand + sword layer).
    // 'lean' moves the torso, lantern arm and cape together (+x is back, +y is down) and the shoulder with them.
    static void SaveBossPose(Img clean, Dictionary<string, Img> parts, string move, string phase, Vector2Int lean,
        Vector2 hand, Vector2 direction, Vector2[] smear = null, bool speedLines = false, bool glow = false,
        params (string part, int dx, int dy)[] extra)
    {
        Vector2 shoulder = SwordShoulder + new Vector2(lean.x * BossStep, lean.y * BossStep);

        // The sword arm is drawn first, so the body covers it: only the part reaching out past the body shows.
        var arm = new Img(clean.W, clean.H);
        DrawLimb(arm, BossGrid, shoulder, hand, Gauntlet, GauntletLight, BossOutline);
        var withArm = new Dictionary<string, Img>(parts) { ["arm"] = arm };
        if (speedLines)
        {
            var lines = new Img(clean.W, clean.H);
            foreach (var (y, from) in new[] { (580, 1020), (720, 990), (860, 1050), (990, 1000) })
                foreach (var c in BlockLine(BossGrid.Cell(new Vector2(from, y)), BossGrid.Cell(new Vector2(1245, y))))
                    BossGrid.Fill(lines, c, new Color32(215, 200, 195, 70));
            withArm["speedLines"] = lines;
        }

        var moves = new List<(string, int, int)>
        {
            ("torso", lean.x, lean.y), ("lantern", lean.x, lean.y), ("cape", lean.x, lean.y),
        };
        moves.AddRange(extra);
        string[] order = { "speedLines", "arm", "cape", "backBoot", "frontBoot", "torso", "lantern" };
        Save(Compose(clean, withArm, order, BossStep, BossFloor, moves.ToArray()), BossFolder, "Boss_" + move + phase);

        var sword = new Img(clean.W, clean.H);
        if (smear != null) DrawSmear(sword, BossGrid, new Color32(240, 230, 222, 110), smear);
        DrawSword(sword, BossGrid, BossSword, hand, direction, glow);
        DrawGauntlet(sword, BossGrid, hand);
        sword.ClearBelow(BossFloor); // the slam's tip stops at the floor line
        Save(sword, BossFolder, "Boss_" + move + phase + "Sword");
    }

    // The boss's own pixel grid around the sword, measured from its edges (its art pixels are slightly uneven).
    const float SwordAreaColumn = 26.85f, SwordAreaColumnStart = 13.5f, SwordAreaRow = 27.55f, SwordAreaRowStart = 26f;

    // Paints the idle sword (and the sword hand at the hip) out of the boss and repairs the armour under it.
    // Every pixel on the blade's diagonal band is refilled row by row: the armour left of the band continues in
    // up to the blade's centre line, the armour right of it continues in from the other side. The meeting point
    // is snapped to whole art pixels (one step per art-pixel row), so the repair is made of whole pixels and
    // the belt, coat and leg plates simply continue across where the blade was.
    static Img WithoutIdleSword(Img src)
    {
        var mask = new bool[src.W * src.H];
        Vector2 along = IdleSwordHilt - IdleSwordTip;
        float length = along.magnitude;
        along /= length;
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
            {
                Color32 c = src.Get(x, y);
                if (c.a == 0) continue;
                Vector2 d = new Vector2(x, y) - IdleSwordTip;
                float t = Vector2.Dot(d, along), across = Mathf.Abs(d.x * along.y - d.y * along.x);
                bool onBlade = t > -24f && t < length + 18f && across <= IdleSwordHalfWidth;
                bool onHand = IdleSwordHand.Contains(new Vector2Int(x, y)) && (IsSlate(c) || IsHiltGrey(c));
                mask[y * src.W + x] = onBlade || onHand;
            }

        Img result = src.Copy();
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; )
            {
                if (!mask[y * src.W + x]) { x++; continue; }
                int start = x;
                while (x < src.W && mask[y * src.W + x]) x++;
                int end = x - 1;
                Color32 left = BesideSpan(src, mask, y, start, -1), right = BesideSpan(src, mask, y, end, +1);
                float split = MeetingColumn(y);
                for (int i = start; i <= end; i++)
                    result.Set(i, y, Repair(left, right, i < split));
            }
        return result;
    }

    // The armour colour just outside a masked span, a few pixels out to skip the soft edge between art pixels.
    static Color32 BesideSpan(Img src, bool[] mask, int y, int edge, int step)
    {
        int x = edge + step * 4;
        if (x < 0 || x >= src.W || mask[y * src.W + x]) x = edge + step;
        return x < 0 || x >= src.W ? Clear : src.Get(x, y);
    }

    // Where the left and right armour meet on row y: the blade's centre line at the middle of that art-pixel row,
    // rounded to the nearest art-pixel column.
    static float MeetingColumn(int y)
    {
        float rowMiddle = SwordAreaRowStart + (Mathf.Floor((y - SwordAreaRowStart) / SwordAreaRow) + 0.5f) * SwordAreaRow;
        float centre = IdleSwordTip.x + (rowMiddle - IdleSwordTip.y) * (IdleSwordHilt.x - IdleSwordTip.x) / (IdleSwordHilt.y - IdleSwordTip.y);
        return SwordAreaColumnStart + Mathf.Round((centre - SwordAreaColumnStart) / SwordAreaColumn) * SwordAreaColumn;
    }

    static Color32 Repair(Color32 left, Color32 right, bool leftSide)
    {
        if (left.a < 128 && right.a < 128) return Clear;
        if (left.a < 128) return right; // at the silhouette's edge, only one side has armour
        if (right.a < 128) return left;
        return leftSide ? left : right;
    }
    // The sword hand's gauntlet is a dark bluish slate; the hilt is a neutral mid grey.
    static bool IsSlate(Color32 c) => c.a > 200 && c.b >= c.r && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < 80;
    static bool IsHiltGrey(Color32 c)
    {
        int max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        return c.a > 200 && Mathf.Abs(c.r - c.b) < 12 && max >= 55 && max <= 95;
    }

    // Lifts the lantern arm by 'blocks' art pixels. The hand and lantern rise the full amount; the sleeve bends
    // instead of tearing away: its columns rise less the nearer they are to the shoulder (x = 405), in
    // whole-pixel steps, so the arm comes up at an angle.
    static Img LiftLantern(Img src, int blocks)
    {
        var frame = new Img(src.W, src.H);
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
                if (src.Get(x, y).a > 0 && !InLanternArm(x, y)) frame.Set(x, y, src.Get(x, y));
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
            {
                Color32 c = src.Get(x, y);
                if (c.a == 0 || !InLanternArm(x, y)) continue;
                int band = Mathf.FloorToInt((405 - x) / BossStep); // 0 at the shoulder
                int lift = x < 300 ? blocks : Mathf.Min(blocks, Mathf.RoundToInt(blocks * band / 4f));
                frame.Blend(x, y - Mathf.RoundToInt(lift * BossStep), c);
            }
        return frame;
    }

    // =====================================================================================================
    // Drawing on the art grid
    // =====================================================================================================

    class SwordStyle
    {
        public Color32 Outline, Light, Shade, Grip, Guard;
        public float Length; // from the hand to the tip, in source pixels
    }

    // A sword like the idle ones: pommel and grip at the hand, a cross-guard, then a blade two art pixels thick
    // (a light edge beside a shaded edge, the shade below a flat blade and to the right of a steep one), all
    // with a one-pixel outline, snapped to the art grid.
    // 'glow' adds a one-pixel light halo around the sword: the game tints the windup sword with the move's
    // tell colour, so the halo becomes a clear yellow, red or cyan glow while the blade keeps its steel shading.
    static void DrawSword(Img img, Grid g, SwordStyle style, Vector2 hand, Vector2 direction, bool glow = false)
    {
        Vector2 d = direction.normalized;
        List<Vector2Int> line = BlockLine(g.Cell(hand - d * g.Size), g.Cell(hand + d * style.Length));
        bool flat = Mathf.Abs(d.x) > Mathf.Abs(d.y);
        Vector2Int side = flat ? new Vector2Int(0, 1) : new Vector2Int(1, 0);

        var cells = new Dictionary<Vector2Int, Color32>();
        int guardAt = Mathf.Min(2, line.Count - 1); // pommel, grip, then the guard
        for (int i = 0; i < line.Count; i++)
        {
            if (i < guardAt) { cells[line[i]] = style.Grip; continue; }
            if (i == guardAt) continue;
            cells[line[i]] = style.Light;
            if (i < line.Count - 1 && !cells.ContainsKey(line[i] + side)) cells[line[i] + side] = style.Shade; // the tip is one pixel
        }
        Vector2Int guard = line[guardAt];
        cells[guard] = style.Guard;
        cells[guard + side] = style.Guard;
        cells[guard - side] = style.Guard;
        DrawCells(img, g, cells, style.Outline, glow);
    }

    // An arm (sleeve) two art pixels thick from the shoulder to the hand, with a lighter top edge.
    static void DrawLimb(Img img, Grid g, Vector2 from, Vector2 to, Color32 fill, Color32 edge, Color32 outline)
    {
        List<Vector2Int> line = BlockLine(g.Cell(from), g.Cell(to));
        bool flat = Mathf.Abs(to.x - from.x) > Mathf.Abs(to.y - from.y);
        Vector2Int side = flat ? new Vector2Int(0, 1) : new Vector2Int(1, 0);
        var cells = new Dictionary<Vector2Int, Color32>();
        foreach (var c in line) { cells[c] = edge; if (!cells.ContainsKey(c + side)) cells[c + side] = fill; }
        DrawCells(img, g, cells, outline);
    }

    // The boss's slate gauntlet closed around the grip: 2 x 2 art pixels with a highlight.
    static void DrawGauntlet(Img img, Grid g, Vector2 hand)
    {
        Vector2Int c = g.Cell(hand);
        var cells = new Dictionary<Vector2Int, Color32>
        {
            [c] = GauntletLight, [c + new Vector2Int(1, 0)] = Gauntlet,
            [c + new Vector2Int(0, 1)] = Gauntlet, [c + new Vector2Int(1, 1)] = Gauntlet,
        };
        DrawCells(img, g, cells, BossOutline);
    }

    static void DrawCells(Img img, Grid g, Dictionary<Vector2Int, Color32> cells, Color32 outline, bool glow = false)
    {
        var edge = new HashSet<Vector2Int>();
        foreach (var c in cells.Keys)
            foreach (var n in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                if (!cells.ContainsKey(c + n)) edge.Add(c + n);
        if (glow)
        {
            var halo = new HashSet<Vector2Int>();
            foreach (var c in edge)
                foreach (var n in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
                    if (!cells.ContainsKey(c + n) && !edge.Contains(c + n)) halo.Add(c + n);
            foreach (var c in halo) g.Fill(img, c, new Color32(255, 255, 255, 170));
        }
        foreach (var c in edge) g.Fill(img, c, outline);
        foreach (var c in cells) g.Fill(img, c.Key, c.Value);
    }

    // A translucent streak two art pixels thick through the given points (the smear of a cut, speed lines).
    static void DrawSmear(Img img, Grid g, Color32 colour, params Vector2[] points)
    {
        var done = new HashSet<Vector2Int>();
        Color32 faint = colour;
        faint.a = (byte)(colour.a / 2);
        for (int i = 0; i + 1 < points.Length; i++)
            foreach (var c in BlockLine(g.Cell(points[i]), g.Cell(points[i + 1])))
            {
                if (done.Add(c)) g.Fill(img, c, colour);
                if (done.Add(c + Vector2Int.up)) g.Fill(img, c + Vector2Int.up, faint);
            }
    }

    // A quarter-circle band of art pixels around the hand, ending just above the blade: the sweep of a cut.
    static void SwingTrail(Img img, Grid g, Vector2 hand, Vector2 bladeDirection, float reach)
    {
        const float Sweep = 105f;           // degrees swept before the strike pose (from just past overhead)
        float bladeAngle = Mathf.Atan2(bladeDirection.y, bladeDirection.x) * Mathf.Rad2Deg; // +y is down
        float inner = reach - 6.5f * g.Size;
        Vector2Int min = g.Cell(hand - Vector2.one * (reach + g.Size)), max = g.Cell(hand + Vector2.one * (reach + g.Size));
        for (int cy = min.y; cy <= max.y; cy++)
            for (int cx = min.x; cx <= max.x; cx++)
            {
                var cell = new Vector2Int(cx, cy);
                Vector2 v = g.Centre(cell) - hand;
                float r = v.magnitude;
                float age = (bladeAngle - 4f - Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg) / Sweep; // 0 = by the blade, 1 = start
                if (r > reach || r < inner || age < 0f || age > 1f) continue;
                float across = (r - inner) / (reach - inner);  // 0 = inner edge, 1 = outer edge (the blade tip's path)
                if (across < age * 0.6f) continue;              // the older part of the trail is thinner
                bool edge = across > 0.72f;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(edge ? 255f : 225f, edge ? 120f : 70f, age));
                g.Fill(img, cell, edge ? new Color32(240, 252, 255, alpha) : new Color32(150, 222, 250, alpha));
            }
    }

    // A star-shaped flash: a 2 x 2 core and rays in 8 directions.
    static void Burst(Img img, Grid g, Vector2Int centre, int rays, Color32 core, Color32 ray)
    {
        var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
                           new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };
        for (int k = 0; k < dirs.Length; k++)
        {
            int reach = k < 4 ? rays : rays - 1; // diagonals a little shorter
            for (int i = 2; i <= reach + 1; i++) g.Fill(img, centre + dirs[k] * i, ray);
        }
        foreach (var o in new[] { Vector2Int.zero, Vector2Int.right, Vector2Int.up, Vector2Int.one })
            g.Fill(img, centre + o, core);
    }

    // A ring of short rays around a centre, leaving the middle clear (the volley's release, around the lantern).
    static void Flare(Img img, Grid g, Vector2Int centre, int inner, int length, Color32 ray, Color32 tip)
    {
        var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
                           new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) };
        for (int k = 0; k < dirs.Length; k++)
        {
            int start = k < 4 ? inner : inner - 1; // diagonal steps are longer
            for (int i = start; i < start + length; i++)
                g.Fill(img, centre + dirs[k] * i, i == start + length - 1 ? tip : ray);
        }
    }

    // A small "+" sign three art pixels wide.
    static void Plus(Img img, Grid g, Vector2Int at, Color32 arms, Color32 middle)
    {
        foreach (var o in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) g.Fill(img, at + o, arms);
        g.Fill(img, at, middle);
    }

    // Two fading silhouettes of a frame, offset backwards: an afterimage trail.
    static Img Trail(Img frame, int near, int far, Color32 colour)
    {
        var trail = new Img(frame.W, frame.H);
        foreach (var (offset, alpha) in new[] { (far, 60), (near, 120) })
            for (int y = 0; y < frame.H; y++)
                for (int x = 0; x < frame.W; x++)
                    if (frame.Get(x, y).a > 128)
                        trail.Blend(x - offset, y, new Color32(colour.r, colour.g, colour.b, (byte)alpha));
        return trail;
    }

    // ---------------- building blocks ----------------

    static Dictionary<string, Img> Split(Img src, Func<int, int, string> partOf)
    {
        var parts = new Dictionary<string, Img>();
        for (int y = 0; y < src.H; y++)
            for (int x = 0; x < src.W; x++)
            {
                Color32 c = src.Get(x, y);
                if (c.a == 0) continue;
                string name = partOf(x, y);
                if (!parts.TryGetValue(name, out Img part)) parts[name] = part = new Img(src.W, src.H);
                part.Set(x, y, c);
            }
        return parts;
    }

    // Stacks the parts in order; each named part can be moved by (dx, dy) art pixels (+y is down).
    // Nothing is drawn at or below 'floor' (pass NoFloor to keep everything).
    static Img Compose(Img like, Dictionary<string, Img> parts, string[] order, float step, int floor, params (string part, int dx, int dy)[] moves)
    {
        var frame = new Img(like.W, like.H);
        foreach (string name in order)
        {
            if (!parts.TryGetValue(name, out Img part)) continue;
            int dx = 0, dy = 0;
            foreach (var m in moves)
                if (m.part == name) { dx = Mathf.RoundToInt(m.dx * step); dy = Mathf.RoundToInt(m.dy * step); }
            for (int y = 0; y < part.H; y++)
                for (int x = 0; x < part.W; x++)
                {
                    Color32 c = part.Get(x, y);
                    if (c.a > 0 && y + dy < floor) frame.Blend(x + dx, y + dy, c);
                }
        }
        return frame;
    }

    static List<Vector2Int> BlockLine(Vector2Int a, Vector2Int b)
    {
        var cells = new List<Vector2Int>();
        int dx = Mathf.Abs(b.x - a.x), dy = -Mathf.Abs(b.y - a.y);
        int sx = a.x < b.x ? 1 : -1, sy = a.y < b.y ? 1 : -1, err = dx + dy;
        Vector2Int p = a;
        while (true)
        {
            cells.Add(p);
            if (p == b) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; p.x += sx; }
            if (e2 <= dx) { err += dx; p.y += sy; }
        }
        return cells;
    }

    static Color32 Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8 & 0xff), (byte)(rgb & 0xff), 255);

    static void Save(Img img, string folder, string name) => img.Save(Path.Combine(folder, name + ".png"));

    // Frames use the idle sprite's import settings: same pixels per unit, Point filter, no compression, centre pivot.
    static void ImportLike(string idlePath, string folder)
    {
        var idle = (TextureImporter)AssetImporter.GetAtPath(idlePath);
        var settings = new TextureImporterSettings();
        idle.ReadTextureSettings(settings);
        foreach (string file in Directory.GetFiles(folder, "*.png"))
        {
            string path = file.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.SetTextureSettings(settings);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = idle.spritePixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = idle.maxTextureSize;
            importer.SaveAndReimport();
        }
    }

    // A pixel-art grid: the size of one art pixel in source pixels and where the grid starts.
    readonly struct Grid
    {
        public readonly float Size, X0, Y0;
        public Grid(float size, float x0, float y0) { Size = size; X0 = x0; Y0 = y0; }

        public Vector2Int Cell(Vector2 p) => new Vector2Int(Mathf.FloorToInt((p.x - X0) / Size), Mathf.FloorToInt((p.y - Y0) / Size));
        public Vector2 Centre(Vector2Int c) => new Vector2(X0 + (c.x + 0.5f) * Size, Y0 + (c.y + 0.5f) * Size);

        // Paints one art pixel.
        public void Fill(Img img, Vector2Int c, Color32 colour)
        {
            int x0 = Mathf.RoundToInt(X0 + c.x * Size), x1 = Mathf.RoundToInt(X0 + (c.x + 1) * Size);
            int y0 = Mathf.RoundToInt(Y0 + c.y * Size), y1 = Mathf.RoundToInt(Y0 + (c.y + 1) * Size);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                    img.Blend(x, y, colour);
        }
    }

    // A plain RGBA image stored top row first, so coordinates match the PNG as seen in an image editor.
    class Img
    {
        public readonly int W, H;
        private readonly Color32[] px;

        public Img(int w, int h) { W = w; H = h; px = new Color32[w * h]; }

        public static Img Load(string path)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            var img = new Img(tex.width, tex.height);
            Color32[] bottomUp = tex.GetPixels32();
            for (int y = 0; y < img.H; y++) Array.Copy(bottomUp, (img.H - 1 - y) * img.W, img.px, y * img.W, img.W);
            UnityEngine.Object.DestroyImmediate(tex);
            return img;
        }

        public Img Copy() { var c = new Img(W, H); Array.Copy(px, c.px, px.Length); return c; }
        public void ClearBelow(int floor) { for (int y = Mathf.Max(0, floor); y < H; y++) for (int x = 0; x < W; x++) px[y * W + x] = default; }
        public Color32 Get(int x, int y) => px[y * W + x];
        public void Set(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }

        // Draws c over the existing pixel (standard "over" alpha blending).
        public void Blend(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            Color32 d = px[y * W + x];
            float sa = c.a / 255f, da = d.a / 255f, oa = sa + da * (1f - sa);
            if (oa <= 0f) return;
            byte Mix(byte s, byte t) => (byte)Mathf.RoundToInt((s * sa + t * da * (1f - sa)) / oa);
            px[y * W + x] = new Color32(Mix(c.r, d.r), Mix(c.g, d.g), Mix(c.b, d.b), (byte)Mathf.RoundToInt(oa * 255f));
        }

        public void Save(string path)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var bottomUp = new Color32[W * H];
            for (int y = 0; y < H; y++) Array.Copy(px, y * W, bottomUp, (H - 1 - y) * W, W);
            tex.SetPixels32(bottomUp);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}


