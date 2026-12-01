using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pages, in the order of the contents: their texts (one sentence per element) and placeholder diagrams. The
/// diagrams carry no words, and nothing in them stands for a real body, count or arrangement.
/// </summary>
public static partial class BuildKspedia
{
    // The window's state colours; the shape always carries the state too.
    private static readonly Color Amber = new Color32(240, 180, 70, 255);
    private static readonly Color Blue = new Color32(105, 170, 255, 255);
    private static readonly Color Green = new Color32(110, 205, 125, 255);

    private static readonly Color Ink = new Color32(234, 240, 236, 255);
    private static readonly Color Faded = new Color32(143, 164, 168, 255);
    private static readonly Color Frame = new Color32(143, 164, 168, 110);
    private static readonly Color Shade = new Color32(12, 21, 28, 150);
    private static readonly Color Starlight = new Color32(250, 246, 230, 255);

    private static List<Page> Pages() => new List<Page>
    {
        Discovery(), Magnitude(), Sky(), Survey(), Moons(), ObserveStudy(), Rewards(), Observatory(),
    };

    // ---------------- 1 ----------------

    private static Page Discovery()
    {
        var page = Begin("skywatch-discovery", "How a celestial body is discovered");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Most of the sky starts unknown.", 18, Bright, 40, 78, 720, 24);
        Label(page, "Intro2", "The Observatory, next to the Tracking Station, reveals it step by step.", 18, Bright,
            40, 102, 720, 24);

        var states = new[] { "Unknown", "Resolved", "Surveyed", "Characterized" };
        var actions = new[] { "Survey", "Observe", "Study" };
        for (var i = 0; i < states.Length; i++)
        {
            var x = 40 + i * 190;
            d.Fill(x, 195, 150, 150, Shade);
            d.Box(x, 195, 150, 150, 1.5f, Frame);
            Label(page, "State" + i, states[i], 19, Bright, x - 5, 356, 160, 26, TextAnchor.UpperCenter);

            if (i == 0)
            {
                d.Disc(x + 40, 230, 1.5f, Faded);
                d.Disc(x + 112, 262, 1f, Faded);
                d.Disc(x + 70, 312, 1.2f, Faded);
                continue;
            }

            var colour = i == 1 ? Amber : i == 2 ? Blue : Green;
            // The same example orbit in the last three panels, the body at the same place on it.
            if (i < 3) d.Arc(x + 75, 390, 120, 235, 305, 2.5f, colour);
            if (i == 1) d.Ring(x + 75, 270, 11, 3f, colour);
            if (i == 2) d.Disc(x + 75, 270, 13, colour);
            if (i == 3)
            {
                d.Disc(x + 75, 270, 18, colour);
                foreach (var sx in new[] { -1, 1 })
                foreach (var sy in new[] { -1, 1 })
                    d.Path(2.5f, colour, 0f, new Vector2(x + 75 + sx * 36, 270 + sy * 20),
                        new Vector2(x + 75 + sx * 36, 270 + sy * 36), new Vector2(x + 75 + sx * 20, 270 + sy * 36));
            }

            d.Arrow(x - 34, 270, x - 6, 270, 2.5f, Accent);
            Label(page, "Action" + i, actions[i - 1], 17, Accent, x - 75, 168, 110, 24, TextAnchor.UpperCenter);
        }

        Label(page, "Gives0", "Hidden everywhere.", 15, Dim, 40, 386, 150, 40, TextAnchor.UpperCenter);
        Label(page, "Gives1", "Its orbit is determined: you know its name and path.", 15, Dim, 230, 386, 150, 60,
            TextAnchor.UpperCenter);
        Label(page, "Gives2a", "You know what kind of body it is.", 15, Dim, 420, 386, 150, 40,
            TextAnchor.UpperCenter);
        Label(page, "Gives2b", "It is on the map.", 15, Dim, 420, 424, 150, 20, TextAnchor.UpperCenter);
        Label(page, "Gives3", "Charted for flights: it can be targeted.", 15, Dim, 610, 386, 150, 40,
            TextAnchor.UpperCenter);

        Label(page, "Vessel", "A vessel that enters a body's sphere of influence charts it at once.", 17, Bright,
            40, 480, 720, 24);
        Label(page, "Moons", "Moons are found after their planet.", 17, Bright, 40, 510, 720, 24);
        return End(page);
    }

    // ---------------- 2 ----------------

    private static Page Magnitude()
    {
        var page = Begin("skywatch-magnitude", "Magnitude and reach");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Magnitude says how bright a celestial body looks from home.", 18, Bright,
            40, 78, 720, 24);
        Label(page, "Intro2", "The higher the number, the fainter it is.", 18, Bright, 40, 102, 720, 24);

        // The scale, bright at the top; what is below the reach line is dimmed.
        d.Line(72, 160, 72, 420, 1.5f, Frame);
        var radii = new[] { 15f, 11f, 8f, 6f, 4f, 3f, 2f };
        for (var i = 0; i < radii.Length; i++)
        {
            var y = 172 + i * 39;
            d.Disc(72, y, radii[i], y < 310 ? Starlight : new Color(Faded.r, Faded.g, Faded.b, 0.45f));
        }
        d.Line(46, 309, 180, 309, 2.5f, Accent);
        Label(page, "Brighter", "brighter", 15, Dim, 98, 162, 100, 20);
        Label(page, "Reach", "reach", 15, Accent, 130, 287, 80, 20);
        Label(page, "Fainter", "fainter", 15, Dim, 98, 396, 100, 20);

        // Three things that make a body fainter: size, distance from home, distance from the star.
        for (var i = 0; i < 3; i++) d.Box(240 + i * 178, 148, 164, 90, 1.5f, Frame);
        d.Disc(292, 193, 27, Starlight);
        d.Disc(366, 193, 8, Faded);

        d.Ring(436, 193, 10, 2.5f, Ink);
        d.Line(450, 188, 478, 178, 1.5f, Frame);
        d.Disc(488, 175, 9, Starlight);
        d.Line(450, 200, 550, 214, 1.5f, Frame, 5f);
        d.Disc(562, 216, 6, Faded);

        Sun(d, 618, 193, 11);
        d.Disc(660, 172, 9, Starlight);
        d.Line(634, 198, 718, 215, 1.5f, Frame, 5f);
        d.Disc(732, 218, 7, Faded);
        Label(page, "Fainter3", "Smaller, farther from home or farther from its star: fainter.", 15, Dim,
            240, 246, 520, 20, TextAnchor.UpperCenter);

        // One body over time: below the reach line now, above it at its best.
        d.Fill(240, 280, 520, 140, Shade);
        d.Line(250, 350, 750, 350, 2f, Accent, 8f);
        var wave = new Vector2[61];
        for (var i = 0; i < wave.Length; i++)
        {
            var t = i / 60f;
            wave[i] = new Vector2(260 + 480 * t, 350 + 48 * Mathf.Cos((t - 0.12f) * Mathf.PI * 2f * 1.1f));
        }
        d.Path(2.5f, Ink, 0f, wave);
        d.Disc(wave[7].x, wave[7].y, 7, Faded);
        d.Disc(wave[34].x, wave[34].y, 8, Starlight);
        Label(page, "Now", "now", 15, Bright, wave[7].x - 30, wave[7].y - 32, 60, 20, TextAnchor.UpperCenter);
        Label(page, "Best", "best", 15, Bright, wave[34].x - 30, wave[34].y - 30, 60, 20, TextAnchor.UpperCenter);

        Label(page, "Limit", "The Observatory sees only bodies brighter than its reach.", 16, Bright,
            40, 442, 720, 22);
        Label(page, "Move", "Bodies move.", 16, Bright, 40, 468, 720, 22);
        Label(page, "Closest", "One too faint today may come within reach at its closest.", 16, Bright,
            40, 494, 720, 22);
        Label(page, "Moment", "Each known body shows its best moment: how bright, and in how many days.", 16, Bright,
            40, 520, 720, 22);
        return End(page);
    }

    // ---------------- 3 ----------------

    private static Page Sky()
    {
        var page = Begin("skywatch-sky", "The sky");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro",
            "A survey looks in one place: the home world's surroundings, or one of 8 sectors of the sky.", 18, Bright,
            40, 74, 720, 44);
        Label(page, "Surroundings", "The surroundings can always be surveyed.", 15, Dim, 40, 122, 720, 20);
        Label(page, "Greyed", "A greyed sky strip means sectors are not available yet: upgrade the Observatory.", 15, Dim,
            40, 146, 440, 40);
        // Beside it: a small greyed strip, an arrow, the same strip lit.
        MiniStrip(d, 520, 150, false);
        d.Arrow(610, 160, 636, 160, 2.5f, Accent);
        MiniStrip(d, 646, 150, true);

        // Seen from above: the star, the home world, one inner and one outer example orbit, 8 wedges.
        const float starX = 190, starY = 292, homeX = 262;
        d.Ring(starX, starY, 72, 1.5f, Frame);
        d.Ring(starX, starY, 36, 1.5f, Frame);
        d.Arc(starX, starY, 134, -50, 50, 1.5f, Frame);
        for (var i = 0; i < 8; i++)
        {
            var angle = (22.5f + i * 45f) * Mathf.Deg2Rad;
            d.Line(homeX, starY, homeX + Mathf.Cos(angle) * 110, starY + Mathf.Sin(angle) * 110, 1f, Frame);
        }
        Sun(d, starX, starY, 12);
        d.Ring(homeX, starY, 8, 3f, Ink);
        d.Disc(starX + 36 * 0.5f, starY - 36 * 0.866f, 4, Faded);
        d.Disc(starX + 134, starY, 7, Starlight);
        d.Ring(starX + 134, starY, 13, 2f, Accent);
        d.Line(homeX + 10, starY, starX + 118, starY, 1.5f, Accent, 5f);

        Label(page, "Inner", "Inner planets never stray far from the star.", 15, Bright, 460, 202, 300, 40);
        Label(page, "Outer", "Outer planets are closest, and brightest, opposite it: the dashed line.", 15, Bright,
            460, 256, 300, 40);
        Label(page, "Moon", "A moon is in its planet's sector.", 15, Bright, 460, 318, 300, 20);

        // The strip, as the window draws it, tied to the wedges.
        const float stripX = 80, stripY = 438, cell = 80;
        d.Line(homeX, starY + 8, stripX, stripY, 1f, Frame, 4f);
        d.Line(homeX, starY + 8, stripX + 8 * cell, stripY, 1f, Frame, 4f);
        d.Fill(stripX, stripY, 8 * cell, 52, new Color32(12, 21, 28, 235));
        for (var i = 0; i <= 8; i++) d.Line(stripX + i * cell, stripY, stripX + i * cell, stripY + 52, 1f, Frame);
        d.Box(stripX, stripY, 8 * cell, 52, 1.5f, Frame);
        Sun(d, stripX + 1.5f * cell, stripY + 26, 9);
        d.Line(stripX + 5.5f * cell, stripY + 3, stripX + 5.5f * cell, stripY + 49, 2f, Accent, 5f);
        d.Ring(stripX + 3.5f * cell, stripY + 24, 8, 2.5f, Amber);
        d.Disc(stripX + 6.5f * cell, stripY + 30, 8, Blue);
        d.Wave(stripX + 2.5f * cell, stripY - 12, 26, 5, 1f, 2.5f, Ink);

        Label(page, "Ring", "Ring: orbit known.", 15, Bright, 80, 502, 200, 20);
        Label(page, "Dot", "Dot: observed.", 15, Bright, 290, 502, 200, 20);
        Label(page, "Hint", "~: the sector's last survey left a hint.", 15, Bright, 80, 526, 640, 20);
        return End(page);
    }

    // ---------------- 4 ----------------

    private static Page Survey()
    {
        var page = Begin("skywatch-survey", "What a survey finds");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Each celestial body within reach has its own chance to be found.", 18, Bright,
            40, 78, 720, 24);
        Label(page, "Intro2", "The brighter it is, the better.", 18, Bright, 40, 102, 720, 24);

        // One sky cell with a reach line.
        d.Fill(60, 144, 240, 314, Shade);
        d.Box(60, 144, 240, 314, 1.5f, Frame);
        d.Line(60, 346, 300, 346, 2.5f, Accent);
        d.Disc(125, 190, 10, Starlight);
        d.Disc(230, 222, 8, Starlight);
        d.Disc(165, 262, 7, Starlight);
        var chance = new Color(Starlight.r, Starlight.g, Starlight.b, 0.45f);
        d.Disc(110, 324, 6, chance);
        d.Disc(238, 330, 5.5f, chance);
        foreach (var speck in new[]
                 {
                     new Vector2(98, 372), new Vector2(180, 388), new Vector2(250, 366), new Vector2(140, 420),
                 })
            d.Disc(speck.x, speck.y, 2f, Faded);

        d.Arrow(310, 256, 372, 256, 3f, Accent);
        for (var i = 0; i < 2; i++)
        {
            d.Box(388 + i * 50, 235, 40, 40, 1.5f, Frame);
            d.Ring(408 + i * 50, 255, 10, 3f, Amber);
        }
        d.Plus(508, 255, 22, 3f, Ink);

        Label(page, "Confirms", "A survey confirms a few objects, brightest first.", 15, Bright, 388, 156, 372, 20);
        Label(page, "Capacity", "A better Observatory confirms more.", 15, Bright, 388, 180, 372, 20);
        Label(page, "More", "More objects detected: survey the same place again.", 15, Bright, 388, 284, 372, 20);
        Label(page, "Near", "Near the reach, a survey can miss a body.", 15, Dim, 316, 320, 444, 20);
        Label(page, "Within", "Well within it, almost never.", 15, Dim, 316, 342, 444, 20);
        Label(page, "Signals", "Faint signals: something is just beyond reach.", 15, Bright, 316, 378, 444, 20);
        Label(page, "Wait", "Wait for a better moment or a better instrument.", 15, Bright, 316, 400, 444, 20);

        Label(page, "Paid", "Every survey is paid.", 16, Bright, 40, 488, 720, 22);
        Label(page, "Remembers", "Each place remembers what its last survey found.", 16, Bright, 40, 514, 720, 22);
        return End(page);
    }

    // ---------------- 5 ----------------

    private static Page Moons()
    {
        var page = Begin("skywatch-moons", "Moons");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro", "A moon is found after its planet, in the same part of the sky.", 18, Bright,
            40, 78, 720, 24);

        for (var i = 0; i < 3; i++)
        {
            var x = 40 + i * 260;
            d.Fill(x, 122, 200, 200, Shade);
            d.Box(x, 122, 200, 200, 1.5f, Frame);
        }
        d.Arrow(250, 222, 290, 222, 3f, Accent);
        d.Arrow(510, 222, 550, 222, 3f, Accent);

        // 1: an observed planet with the halo.
        d.Disc(140, 222, 22, Blue);
        d.Arc(140, 222, 52, 0, 360, 2.5f, Ink, 7f);

        // 2: its sector, and a survey of it.
        for (var i = 0; i < 8; i++) d.Box(312 + i * 22, 242, 22, 34, 1f, Frame);
        d.Fill(312 + 5 * 22, 242, 22, 34, new Color(Accent.r, Accent.g, Accent.b, 0.35f));
        d.Box(312 + 5 * 22, 242, 22, 34, 2f, Accent);
        d.Disc(312 + 5 * 22 + 11, 259, 5, Blue);
        d.Arrow(433, 168, 433, 232, 3f, Accent);

        // 3: the eyepiece, with one example moon found.
        d.Ring(660, 222, 86, 4f, Faded);
        d.Disc(660, 222, 18, Blue);
        d.Ring(660, 222, 54, 1.5f, Amber);
        d.Ring(660 + 54 * 0.766f, 222 - 54 * 0.643f, 7, 2.5f, Amber);

        Label(page, "Halo",
            "Once a planet is observed, a dashed halo means faint companions: moons within reach.", 15, Bright,
            40, 332, 200, 80, TextAnchor.UpperCenter);
        Label(page, "Find", "To find them, survey the planet's sector.", 15, Bright, 300, 332, 200, 40,
            TextAnchor.UpperCenter);
        Label(page, "Traces", "Faint traces: something may be there, but it needs a better instrument.", 15, Bright,
            560, 332, 200, 60, TextAnchor.UpperCenter);

        Label(page, "Study", "Studying the planet first makes its moons easier to confirm.", 16, Bright,
            40, 456, 720, 22);
        Label(page, "Home", "Moons of the home world are found by surveying its surroundings.", 16, Bright,
            40, 484, 720, 22);
        Label(page, "Order", "Observe a planet before its moons, and study it before studying them.", 16, Bright,
            40, 512, 720, 22);
        return End(page);
    }

    // ---------------- 6 ----------------

    private static Page ObserveStudy()
    {
        var page = Begin("skywatch-observe-study", "Observe and study");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Select a known celestial body in the Observatory to observe it.", 18, Bright,
            40, 74, 720, 24);
        Label(page, "Intro2", "Then study it.", 18, Bright, 40, 98, 720, 24);
        Label(page, "Observing", "Observing tells what kind of body it is: its classification code.", 15, Bright,
            40, 128, 720, 20);

        Label(page, "Example", "Example", 15, Dim, 40, 158, 120, 20);
        Label(page, "Code", "R4a", 34, Bright, 40, 178, 120, 42);

        // One pictogram per part of the code: rocky or gaseous, size, atmosphere, ocean (dimmed: not in the example).
        d.Fill(40, 228, 380, 62, Shade);
        d.Disc(68, 259, 17, Ink);
        d.Ring(110, 259, 17, 2f, Ink);
        for (var i = -1; i <= 1; i++) d.Line(97, 259 + i * 7, 123, 259 + i * 7, 2f, Ink);
        d.Ring(170, 259, 11, 2.5f, Ink);
        d.Ring(214, 259, 22, 2.5f, Ink);
        d.Disc(292, 259, 13, Ink);
        d.Arc(292, 259, 23, 0, 360, 2.5f, Faded, 5f);
        for (var i = -1; i <= 1; i++) d.Wave(375, 259 + i * 11, 56, 4, 2f, 2f, new Color(1f, 1f, 1f, 0.3f));

        Label(page, "Rocky", "R: rocky.", 15, Bright, 448, 154, 312, 20);
        Label(page, "Gaseous", "G: gaseous.", 15, Bright, 448, 176, 312, 20);
        Label(page, "Digit", "Digit: size.", 15, Bright, 448, 198, 312, 20);
        Label(page, "Size", "The home world is 5; each step doubles or halves the radius.", 15, Bright,
            448, 220, 312, 40);
        Label(page, "Atmosphere", "a: atmosphere.", 15, Bright, 448, 262, 312, 20);
        Label(page, "Ocean", "o: ocean.", 15, Bright, 448, 284, 312, 20);

        Label(page, "Charts", "Studying charts it for flights.", 16, Bright, 40, 306, 420, 22);

        // Time: one track with one activity and a second waiting, then what makes activities long.
        d.Fill(40, 336, 420, 108, Shade);
        d.Line(52, 354, 448, 354, 1.5f, Frame);
        d.Fill(60, 344, 150, 20, Accent);
        d.Box(218, 344, 100, 20, 2f, Faded, 5f);
        d.Disc(66, 386, 9, Starlight);
        d.Fill(96, 381, 70, 10, Accent);
        d.Disc(66, 408, 3, Faded);
        d.Fill(96, 403, 210, 10, Accent);
        d.Ring(66, 429, 11, 2f, Ink);
        d.Disc(77, 429, 3, Ink);
        d.Fill(96, 424, 300, 10, Accent);

        Label(page, "OneThing", "The Observatory does one thing at a time.", 15, Bright, 480, 336, 280, 40);
        Label(page, "Long", "Faint bodies take longer; long orbits make long studies.", 15, Bright,
            480, 386, 280, 40);

        Label(page, "Finishes", "An activity finishes unless you cancel it, with no refund.", 15, Bright,
            40, 458, 720, 20);
        Label(page, "Warp", "Time warp stops when it ends.", 15, Bright, 40, 482, 720, 20);
        Label(page, "Vessel", "If a vessel reaches the body first, the activity stops: it is already charted.", 15,
            Bright, 40, 506, 720, 40);
        return End(page);
    }

    // ---------------- 7 ----------------

    private static Page Rewards()
    {
        var page = Begin("skywatch-rewards", "Rewards");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Each step pays science once.", 18, Bright, 40, 74, 720, 24);
        Label(page, "Intro2", "In Career, actions cost funds and surveys also pay reputation.", 18, Bright,
            40, 98, 720, 24);
        Label(page, "ScienceMode", "In Science mode, actions cost only time.", 15, Dim, 40, 126, 720, 20);

        // The campaign: three growing segments under their state symbols, filling from the left.
        d.Ring(65, 186, 9, 3f, Amber);
        d.Disc(140, 186, 10, Blue);
        d.Disc(280, 186, 10, Green);
        var segments = new[] { new Vector2(40, 50), new Vector2(94, 92), new Vector2(190, 180) };
        foreach (var segment in segments)
        {
            d.Fill(segment.x, 206, segment.y, 26, Shade);
            d.Box(segment.x, 206, segment.y, 26, 1.5f, Frame);
        }
        d.Fill(42, 208, 46, 22, Amber);
        d.Fill(96, 208, 88, 22, Blue);
        d.Fill(192, 208, 60, 22, Green);
        d.Arrow(40, 248, 370, 248, 2f, Faded);

        Label(page, "Campaign",
            "A celestial body's science all goes into one R&D archive entry: its observing campaign.", 15, Bright,
            420, 168, 340, 60);
        Label(page, "Fills", "It fills as the body advances.", 15, Bright, 420, 232, 340, 20);

        // The archive row: a grey disc first, a picture (a generic disc too) later.
        foreach (var x in new[] { 40, 228 })
        {
            d.Fill(x, 278, 142, 48, Shade);
            d.Box(x, 278, 142, 48, 1.5f, Frame);
            d.Fill(x + 52, 291, 74, 7, Faded);
            d.Fill(x + 52, 307, 48, 7, Frame);
        }
        d.Disc(66, 302, 17, new Color32(107, 115, 120, 255));
        d.Disc(254, 302, 17, new Color32(160, 140, 120, 255));
        d.Disc(248, 296, 6, new Color32(196, 178, 156, 255));
        d.Arrow(190, 302, 220, 302, 2.5f, Accent);

        Label(page, "Listed", "The archive lists a body once its orbit is determined.", 15, Bright,
            420, 276, 340, 40);
        Label(page, "Earlier", "Results you already had about a hidden body appear when it is found.", 15, Bright,
            420, 320, 340, 40);

        // Contracts: closed, then open for a charted body or one a vessel reached.
        Lock(d, 40, 384, false);
        d.Arrow(160, 420, 196, 420, 2.5f, Accent);
        Lock(d, 208, 384, true);
        d.Disc(336, 402, 10, Green);
        Vessel(d, 336, 440);

        Label(page, "Offers", "Mission Control offers contracts only for bodies you have studied or reached.", 15,
            Bright, 420, 390, 340, 40);
        Label(page, "Accepted", "Contracts you already accepted are not changed.", 15, Bright, 420, 440, 340, 40);
        return End(page);
    }

    // ---------------- 8 ----------------

    private static Page Observatory()
    {
        var page = Begin("skywatch-observatory", "The Observatory");
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "At the Space Center, left-click the Observatory to open it.", 18, Bright,
            40, 74, 720, 24);
        Label(page, "Intro2", "Right-click for its menu.", 18, Bright, 40, 98, 720, 24);
        Label(page, "Tracking", "In the Tracking Station, use its toolbar button.", 15, Dim, 40, 126, 720, 20);
        Label(page, "Improves", "Each upgrade improves three things.", 18, Bright, 40, 164, 720, 24);

        // Three before -> after panels, each reusing a mark from another page.
        var captions = new[]
        {
            "Reaches fainter celestial bodies.", "Confirms more objects per survey.", "Finishes activities faster.",
        };
        var names = new[] { "Reach", "Confirms", "Speed" };
        for (var i = 0; i < 3; i++)
        {
            var x = 40 + i * 250;
            d.Fill(x, 200, 220, 160, Shade);
            d.Box(x, 200, 220, 160, 1.5f, Frame);
            d.Arrow(x + 98, 280, x + 122, 280, 2.5f, Accent);
            Label(page, "Caption" + names[i], captions[i], 15, Bright, x, 372, 220, 40, TextAnchor.UpperCenter);
        }

        // 1. The scale of page 2: the reach line drops and one more mark is lit.
        for (var state = 0; state < 2; state++)
        {
            var x = 40 + 6 + state * 118 + 40;
            d.Line(x, 214, x, 346, 1.5f, Frame);
            var radii = new[] { 8f, 6.5f, 5f, 4f, 3f };
            var lit = state == 0 ? 3 : 4;
            for (var mark = 0; mark < radii.Length; mark++)
                d.Disc(x, 226 + mark * 26, radii[mark],
                    mark < lit ? Starlight : new Color(Faded.r, Faded.g, Faded.b, 0.45f));
            var reach = state == 0 ? 281f : 307f;
            d.Line(x - 28, reach, x + 28, reach, 2.5f, Accent);
        }

        // 2. The slots of page 4: one more is filled.
        for (var state = 0; state < 2; state++)
        for (var slot = 0; slot < 3; slot++)
        {
            var x = 290 + 6 + state * 118 + slot * 30;
            d.Box(x, 266, 28, 28, 1.5f, Frame);
            if (slot < 2 + state) d.Ring(x + 14, 280, 7, 2.5f, Amber);
        }

        // 3. The activity bar of page 6: the same bar, shorter.
        for (var state = 0; state < 2; state++)
        {
            var x = 540 + 6 + state * 118;
            d.Line(x, 280, x + 90, 280, 1.5f, Frame);
            d.Fill(x, 272, state == 0 ? 86 : 48, 16, Accent);
        }

        Label(page, "Upgrade", "Upgrade from its window or its menu: funds in Career, science in Science mode.", 15,
            Bright, 40, 462, 720, 20);
        Label(page, "Running", "An activity already running keeps the level it started with.", 15, Bright,
            40, 488, 720, 20);
        return End(page);
    }

    // ---------------- Symbols ----------------

    /// <summary>The star: neutral, with short rays so it never reads as a body.</summary>
    private static void Sun(Painter d, float x, float y, float radius)
    {
        d.Disc(x, y, radius * 0.7f, Starlight);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * 45f * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            d.Line(x + direction.x * radius, y + direction.y * radius, x + direction.x * radius * 1.5f,
                y + direction.y * radius * 1.5f, 2f, Starlight);
        }
    }

    /// <summary>A small copy of the sky strip: 8 cells, greyed or lit.</summary>
    private static void MiniStrip(Painter d, float x, float y, bool lit)
    {
        Color fill = lit ? new Color32(21, 35, 43, 235) : new Color32(33, 43, 48, 210);
        Color line = lit ? Accent : (Color)new Color32(90, 100, 105, 160);
        for (var i = 0; i < 8; i++)
        {
            d.Fill(x + i * 11, y, 11, 20, fill);
            d.Box(x + i * 11, y, 11, 20, 1f, line);
        }
        if (!lit) return;
        d.Disc(x + 2.5f * 11, y + 10, 2.5f, Starlight);
        d.Disc(x + 6.5f * 11, y + 8, 2f, Starlight);
    }

    /// <summary>A small vessel: nose, hull, fins and exhaust.</summary>
    private static void Vessel(Painter d, float x, float y)
    {
        d.Path(2.5f, Ink, 0f, new Vector2(x - 7, y - 6), new Vector2(x, y - 20), new Vector2(x + 7, y - 6));
        d.Fill(x - 7, y - 6, 14, 22, Ink);
        d.Path(2.5f, Ink, 0f, new Vector2(x - 7, y + 6), new Vector2(x - 14, y + 17), new Vector2(x - 7, y + 15));
        d.Path(2.5f, Ink, 0f, new Vector2(x + 7, y + 6), new Vector2(x + 14, y + 17), new Vector2(x + 7, y + 15));
        d.Disc(x, y + 22, 3, Faded);
    }

    /// <summary>A contract card with a padlock.</summary>
    private static void Lock(Painter d, float x, float y, bool open)
    {
        d.Fill(x, y, 108, 74, Shade);
        d.Box(x, y, 108, 74, 1.5f, Frame);
        var lift = open ? 8f : 0f;
        d.Arc(x + 54, y + 32 - lift, 13, 180, 360, 3.5f, Ink);
        d.Line(x + 41, y + 32 - lift, x + 41, y + 40 - lift, 3.5f, Ink);
        if (!open) d.Line(x + 67, y + 32, x + 67, y + 40, 3.5f, Ink);
        d.Fill(x + 35, y + 39, 38, 26, Ink);
    }
}
