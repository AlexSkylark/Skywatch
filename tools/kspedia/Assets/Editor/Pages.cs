using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pages, in the order of the contents: their texts (one sentence per element) and placeholder diagrams. The
/// diagrams carry no words, and nothing in them stands for a real body, count or arrangement.
///
/// Every page reads the same way: the picture first, each caption beside or under the part it explains, and the
/// rules that have no picture as a ruled list of notes at the bottom.
/// </summary>
public static partial class BuildKspedia
{
    // The window's state colours; the shape always carries the state too.
    private static readonly Color Amber = new Color32(240, 180, 70, 255);
    private static readonly Color Blue = new Color32(105, 170, 255, 255);
    private static readonly Color Green = new Color32(110, 205, 125, 255);

    private static readonly Color Ink = new Color32(234, 240, 236, 255);
    private static readonly Color Faded = new Color32(143, 164, 168, 255);
    private static readonly Color Dim = new Color32(143, 164, 168, 130);
    private static readonly Color Frame = new Color32(143, 164, 168, 110);
    private static readonly Color Shade = new Color32(12, 21, 28, 150);
    private static readonly Color Night = new Color32(12, 21, 28, 255);
    private static readonly Color Starlight = new Color32(250, 246, 230, 255);
    // The star's sector and the one opposite it, the same in the sky seen from above and in the strip.
    private static readonly Color StarTint = new Color32(250, 246, 230, 30);
    private static readonly Color OppositeTint = new Color32(139, 190, 192, 50);

    private static List<Page> Pages() => new List<Page>
    {
        Discovery(), Magnitude(), Sky(), Survey(), Moons(), ObserveStudy(), Rewards(), Observatory(),
    };

    // ---------------- 1 ----------------

    private static Page Discovery()
    {
        var page = Begin("skywatch-discovery", "How a celestial body is discovered", 0);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Most of the sky starts unknown.", 18, 40, 78, 720, 24);
        Label(page, "Intro2", "The Observatory, next to the Tracking Station, reveals it step by step.", 18,
            40, 102, 720, 24);

        // Four panels; each action sits on the arrow that it is.
        const float top = 176, size = 132, pitch = 196;
        var states = new[] { "Unknown", "Resolved", "Surveyed", "Characterized" };
        var actions = new[] { "Survey", "Observe", "Study" };
        var colours = new[] { Faded, Amber, Blue, Green };
        for (var i = 0; i < states.Length; i++)
        {
            var x = 40 + i * pitch;
            float cx = x + size / 2f, cy = top + size / 2f;
            d.Fill(x, top, size, size, Shade);
            d.Box(x, top, size, size, 1.5f, Frame);
            Label(page, "State" + i, states[i], 19, x - 24, top + size + 10, size + 48, 26, TextAnchor.UpperCenter,
                i == 0 ? (Color?)null : colours[i]);

            if (i == 0)
            {
                d.Disc(x + 34, top + 32, 1.5f, Faded);
                d.Disc(x + 100, top + 58, 1f, Faded);
                d.Disc(x + 58, top + 104, 1.2f, Faded);
                continue;
            }

            // The same example orbit in the middle panels, the body at the same place on it.
            if (i < 3) d.Arc(cx, cy + 100, 100, 238, 302, 2.5f, colours[i]);
            if (i == 1) HollowMark(d, cx, cy, 10, 3f, Amber);
            if (i == 2) d.Disc(cx, cy, 12, Blue);
            if (i == 3)
            {
                d.Disc(cx, cy, 16, Green);
                Brackets(d, cx, cy, 32, 14, 2.5f, Green);
            }

            d.Arrow(x - 52, cy + 8, x - 12, cy + 8, 2.5f, Accent);
            Label(page, "Action" + i, actions[i - 1], 15, x - 64, cy - 20, 64, 20, TextAnchor.UpperCenter);
        }

        const float gives = top + size + 44;
        Label(page, "Gives0", "Hidden everywhere.", 15, 20, gives, 172, 40, TextAnchor.UpperCenter);
        Label(page, "Gives1", "Its orbit is determined: you know its name and path.", 15, 216, gives, 172, 80,
            TextAnchor.UpperCenter);
        Label(page, "Gives2a", "You know what kind of body it is.", 15, 412, gives, 172, 40,
            TextAnchor.UpperCenter);
        Label(page, "Gives2b", "It is on the map.", 15, 412, gives + 40, 172, 20, TextAnchor.UpperCenter);
        Label(page, "Gives3", "Charted for flights: it can be targeted.", 15, 608, gives, 172, 60,
            TextAnchor.UpperCenter);

        Notes(page, 452,
            "Vessel", "A vessel that enters a body's sphere of influence charts it at once.",
            "Moons", "Moons are found after their planet.");
        return End(page);
    }

    // ---------------- 2 ----------------

    private static Page Magnitude()
    {
        var page = Begin("skywatch-magnitude", "Magnitude and reach", 0);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Magnitude says how bright a celestial body looks from home.", 18,
            40, 78, 720, 24);
        Label(page, "Intro2", "The higher the number, the fainter it is.", 18, 40, 102, 720, 24);

        // One figure: the scale on the left is the chart's vertical axis, and the reach line crosses both.
        const float reach = 262;
        d.Fill(190, 150, 570, 196, Shade);
        d.Line(80, 160, 80, 338, 1.5f, Frame);
        var radii = new[] { 11f, 9f, 7f, 5.5f, 4f, 3f, 2f };
        for (var i = 0; i < radii.Length; i++)
        {
            var y = 168 + i * 27;
            d.Disc(80, y, radii[i], y < reach ? Starlight : Dim);
        }
        d.Line(48, reach, 760, reach, 2f, Accent);
        Label(page, "Brighter", "brighter", 15, 104, 158, 80, 20);
        Label(page, "Fainter", "fainter", 15, 104, 320, 80, 20);
        Label(page, "Reach", "reach", 15, 680, reach - 23, 72, 20, TextAnchor.UpperRight);

        // One body over time: below the reach line now, above it at its best.
        var wave = new Vector2[61];
        for (var i = 0; i < wave.Length; i++)
        {
            var t = i / 60f;
            wave[i] = new Vector2(206 + 538 * t, reach + 60 * Mathf.Cos((t - 0.12f) * Mathf.PI * 2f * 1.1f));
        }
        d.Path(2.5f, Ink, 0f, wave);
        d.Disc(wave[12].x, wave[12].y, 7, Faded);
        d.Disc(wave[35].x, wave[35].y, 8, Starlight);
        Label(page, "Now", "now", 15, wave[12].x - 30, wave[12].y - 32, 60, 20, TextAnchor.UpperCenter);
        Label(page, "Best", "best", 15, wave[35].x - 30, wave[35].y - 32, 60, 20, TextAnchor.UpperCenter);

        Label(page, "Limit", "The Observatory sees only bodies brighter than its reach.", 15, 40, 358, 720, 20);
        Label(page, "Move", "Bodies move.", 15, 40, 380, 720, 20);
        Label(page, "Closest", "One too faint today may come within reach at its closest.", 15,
            40, 402, 720, 20);
        Label(page, "Moment", "Each known body shows its best moment: how bright, and in how many days.", 15,
            40, 424, 720, 20);

        // Why a body is fainter, in the caption's order: smaller, farther from home, farther from its star.
        // In the last two the bodies are the same size, so only the distance differs.
        const float row = 496;
        d.Line(40, 462, 760, 462, 1f, Frame);
        d.Disc(76, row, 18, Starlight);
        d.Disc(134, row, 6, Dim);
        d.Line(184, row - 20, 184, row + 20, 1f, Frame);
        d.Line(228, row, 324, row, 1f, Frame);
        d.Ring(216, row, 8, 2.5f, Ink);
        d.Disc(250, row, 7, Starlight);
        d.Disc(318, row, 7, Dim);
        d.Line(350, row - 20, 350, row + 20, 1f, Frame);
        d.Line(398, row, 490, row, 1f, Frame);
        Sun(d, 378, row, 9);
        d.Disc(416, row, 7, Starlight);
        d.Disc(484, row, 7, Dim);
        Label(page, "Fainter3", "Smaller, farther from home or farther from its star: fainter.", 15,
            530, row - 20, 230, 60);
        return End(page);
    }

    // ---------------- 3 ----------------

    private static Page Sky()
    {
        var page = Begin("skywatch-sky", "The sky", 0);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro",
            "A survey looks in one place: the home world's surroundings, or one of 8 sectors of the sky.", 18,
            40, 74, 720, 44);

        // The sky around the home world, seen from above: 8 equal sectors, the star in one of them, an inner and an
        // outer example orbit around the star.
        const float homeX = 150, homeY = 232, sky = 92, starX = homeX - 54;
        d.Wedge(homeX, homeY, 0, sky, 157.5f, 202.5f, StarTint);
        d.Wedge(homeX, homeY, 0, sky, -22.5f, 22.5f, OppositeTint);
        for (var i = 0; i < 8; i++)
        {
            var angle = (22.5f + i * 45f) * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            d.Line(homeX + direction.x * 14, homeY + direction.y * 14, homeX + direction.x * sky,
                homeY + direction.y * sky, 1f, Frame);
        }
        d.Ring(homeX, homeY, sky, 1.5f, Frame);
        d.Ring(starX, homeY, 24, 1.5f, Faded);
        d.Arc(starX, homeY, 120, -30, 30, 1.5f, Faded);
        d.Line(homeX + 12, homeY, homeX + sky, homeY, 1.5f, Accent, 5f);
        Sun(d, starX, homeY, 10);
        d.Disc(starX + 12, homeY - 20.8f, 4, Faded);
        d.Ring(homeX, homeY, 7, 3f, Ink);
        OuterPlanet(d, starX + 120, homeY);

        // Each caption starts with the mark it talks about.
        d.Disc(296, 188, 4, Faded);
        Label(page, "Inner", "Inner planets never stray far from the star.", 15, 318, 178, 442, 20);
        OuterPlanet(d, 296, 228);
        Label(page, "Outer", "Outer planets are closest, and brightest, opposite it: the dashed line.", 15,
            318, 218, 442, 40);
        d.Disc(294, 282, 5, Faded);
        d.Disc(304, 274, 2, Faded);
        Label(page, "Moon", "A moon is in its planet's sector.", 15, 318, 272, 442, 20);

        // The same sky unrolled into the window's strip: the star's sector and the one opposite it keep their tint.
        d.Arrow(homeX, 332, homeX, 352, 2.5f, Accent);
        const float stripX = 40, stripY = 360, cell = 90, stripHeight = 52;
        d.Fill(stripX, stripY, 8 * cell, stripHeight, new Color32(12, 21, 28, 235));
        d.Fill(stripX + cell, stripY, cell, stripHeight, StarTint);
        d.Fill(stripX + 5 * cell, stripY, cell, stripHeight, OppositeTint);
        for (var i = 1; i < 8; i++)
            d.Line(stripX + i * cell, stripY, stripX + i * cell, stripY + stripHeight, 1f, Frame);
        d.Box(stripX, stripY, 8 * cell, stripHeight, 1.5f, Frame);
        Sun(d, stripX + 1.5f * cell, stripY + 26, 9);
        d.Line(stripX + 5.5f * cell, stripY + 4, stripX + 5.5f * cell, stripY + stripHeight - 4, 1.5f, Accent, 5f);
        d.Wave(stripX + 18, stripY + 12, 16, 3, 1f, 2f, Ink);
        d.Ring(stripX + 3.5f * cell, stripY + 26, 8, 2.5f, Amber);
        d.Disc(stripX + 6.5f * cell, stripY + 26, 8, Blue);

        // The legend, each entry under the cell that shows its mark.
        Label(page, "Hint", "~: the sector's last survey left a hint.", 15, stripX, 420, 250, 40);
        Label(page, "Ring", "Ring: orbit known.", 15, stripX + 3 * cell, 420, 200, 20);
        Label(page, "Dot", "Dot: observed.", 15, stripX + 6 * cell, 420, 180, 20);

        d.Line(40, 472, 760, 472, 1f, Frame);
        d.Disc(46, 497, 2.5f, Accent);
        Label(page, "Greyed", "A greyed sky strip means sectors are not available yet: upgrade the Observatory.", 16,
            60, 486, 450, 44);
        MiniStrip(d, 544, 498, false);
        d.Arrow(640, 508, 662, 508, 2.5f, Accent);
        MiniStrip(d, 672, 498, true);
        d.Disc(46, 547, 2.5f, Accent);
        Label(page, "Surroundings", "The surroundings can always be surveyed.", 16, 60, 536, 700, 22);
        return End(page);
    }

    // ---------------- 4 ----------------

    private static Page Survey()
    {
        var page = Begin("skywatch-survey", "What a survey finds", 0);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Each celestial body within reach has its own chance to be found.", 18,
            40, 78, 720, 24);
        Label(page, "Intro2", "The brighter it is, the better.", 18, 40, 102, 720, 24);

        // One sky cell, bright at the top, with the reach line; a bracket ties each band to what the survey says.
        const float left = 40, top = 150, width = 210, bottom = 430, reach = 340;
        d.Fill(left, top, width, bottom - top, Shade);
        d.Box(left, top, width, bottom - top, 1.5f, Frame);
        d.Line(left, reach, left + width, reach, 2f, Accent);
        Label(page, "Reach", "reach", 15, left + 8, reach + 2, 60, 20);
        d.Disc(95, 188, 9, Starlight);
        d.Disc(190, 218, 8, Starlight);
        d.Disc(128, 258, 7, Starlight);
        var chance = new Color(Starlight.r, Starlight.g, Starlight.b, 0.45f);
        d.Disc(88, 316, 5.5f, chance);
        d.Disc(200, 322, 5, chance);
        foreach (var speck in new[]
                 {
                     new Vector2(150, 372), new Vector2(215, 364), new Vector2(118, 410), new Vector2(196, 404),
                 })
            d.Disc(speck.x, speck.y, 2f, Faded);

        const float column = 292;
        Bracket(d, left + width + 8, top + 4, 286);
        Bracket(d, left + width + 8, 294, reach - 4);
        Bracket(d, left + width + 8, reach + 4, bottom - 4);

        // Well within reach: confirmed, as many as there are slots; '+' is what was left for the next survey.
        Label(page, "Confirms", "A survey confirms a few objects, brightest first.", 15, column, 158, 468, 20);
        Label(page, "Capacity", "A better Observatory confirms more.", 15, column, 180, 468, 20);
        for (var i = 0; i < 2; i++)
        {
            d.Fill(column + i * 42, 212, 34, 34, Shade);
            d.Box(column + i * 42, 212, 34, 34, 1.5f, Frame);
            d.Ring(column + 17 + i * 42, 229, 9, 3f, Amber);
        }
        d.Plus(column + 102, 229, 18, 3f, Ink);
        Label(page, "More", "More moving objects await follow-up: survey the same place again.", 15,
            column + 126, 209, 340, 40);

        Label(page, "Near", "Near the reach, a survey can miss a body.", 15, column, 294, 468, 20);
        Label(page, "Within", "Well within it, almost never.", 15, column, 316, 468, 20);

        Label(page, "Signals", "Faint traces: something is just beyond reach.", 15, column, 364, 468, 20);
        Label(page, "Wait", "Wait for a better moment or a better instrument.", 15, column, 386, 468, 20);

        Notes(page, 458,
            "Paid", "Every survey is paid.",
            "Remembers", "Each place remembers what its last survey found.");
        return End(page);
    }

    // ---------------- 5 ----------------

    private static Page Moons()
    {
        var page = Begin("skywatch-moons", "Moons", 0);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro", "A moon is found after its planet, in the same part of the sky.", 18,
            40, 78, 720, 24);

        const float top = 128, size = 180, middle = top + size / 2f;
        for (var i = 0; i < 3; i++)
        {
            var x = 40 + i * 260;
            d.Fill(x, top, 200, size, Shade);
            d.Box(x, top, 200, size, 1.5f, Frame);
        }
        d.Arrow(250, middle, 290, middle, 2.5f, Accent);
        d.Arrow(510, middle, 550, middle, 2.5f, Accent);

        // 1: an observed planet with the halo.
        d.Disc(140, middle, 20, Blue);
        d.Arc(140, middle, 48, 0, 360, 2.5f, Ink, 7f);

        // 2: its sector in the strip, and a survey of it.
        for (var i = 0; i < 8; i++) d.Box(312 + i * 22, middle + 12, 22, 34, 1f, Frame);
        d.Fill(312 + 5 * 22, middle + 12, 22, 34, new Color(Accent.r, Accent.g, Accent.b, 0.35f));
        d.Box(312 + 5 * 22, middle + 12, 22, 34, 2f, Accent);
        d.Disc(312 + 5 * 22 + 11, middle + 29, 5, Blue);
        d.Arrow(433, middle - 52, 433, middle + 2, 2.5f, Accent);

        // 3: through the eyepiece, one example moon confirmed on its orbit.
        d.Ring(660, middle, 78, 3f, Frame);
        d.Ring(660, middle, 48, 1.5f, Amber);
        d.Disc(660, middle, 16, Blue);
        HollowMark(d, 660 + 48 * 0.766f, middle - 48 * 0.643f, 6, 2.5f, Amber);

        const float captions = top + size + 12;
        Label(page, "Halo",
            "Once a planet is observed, a dashed halo means faint companions: moons within reach.", 15,
            25, captions, 230, 80, TextAnchor.UpperCenter);
        Label(page, "Find", "To find them, survey the planet's sector.", 15, 285, captions, 230, 40,
            TextAnchor.UpperCenter);
        Label(page, "Study", "Studying the planet first makes its moons easier to confirm.", 15,
            545, captions, 230, 60, TextAnchor.UpperCenter);

        Notes(page, 424,
            "Traces", "Faint traces: something may be there, but it needs a better instrument.",
            "Home", "Moons of the home world are found by surveying its surroundings.",
            "Order", "Observe a planet before its moons, and study it before studying them.");
        return End(page);
    }

    // ---------------- 6 ----------------

    private static Page ObserveStudy()
    {
        var page = Begin("skywatch-observe-study", "Observe and study", 0);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Select a known celestial body in the Observatory to observe it.", 18,
            40, 74, 720, 24);
        Label(page, "Intro2", "Then study it.", 18, 40, 98, 720, 24);

        // Observe: the state mark of page 1, then the code. The example's own picture is drawn from its three parts:
        // a solid body (R), a little smaller than the home world (4), with an atmosphere (a).
        d.Disc(48, 150, 6, Blue);
        Label(page, "Observing", "Observing tells what kind of body it is: its classification code.", 15,
            64, 140, 696, 20);

        d.Fill(40, 170, 190, 142, Shade);
        d.Box(40, 170, 190, 142, 1.5f, Frame);
        Label(page, "Example", "Example", 15, 56, 180, 100, 20);
        Label(page, "Code", "R4a", 34, 56, 214, 100, 48);
        Atmosphere(d, 180, 240, 15);

        // The legend: one row per part of the code, its pictogram in front.
        const float icon = 268, text = 296;
        d.Disc(icon, 181, 8, Ink);
        Label(page, "Rocky", "R: rocky.", 15, text, 171, 464, 20);
        d.Ring(icon, 205, 8, 2f, Ink);
        d.Line(icon - 6, 202, icon + 6, 202, 1.5f, Ink);
        d.Line(icon - 6, 208, icon + 6, 208, 1.5f, Ink);
        Label(page, "Gaseous", "G: gaseous.", 15, text, 195, 464, 20);
        d.Ring(icon - 10, 233, 4, 2f, Ink);
        d.Ring(icon + 6, 229, 8, 2f, Ink);
        Label(page, "Digit", "Digit: size.", 15, text, 219, 464, 20);
        Label(page, "Size", "The home world is 5; each step doubles or halves the radius.", 15,
            text, 243, 464, 20);
        Atmosphere(d, icon, 277, 6);
        Label(page, "Atmosphere", "a: atmosphere.", 15, text, 267, 464, 20);
        d.Wave(icon, 298, 20, 2.5f, 1.5f, 2f, Ink);
        d.Wave(icon, 305, 20, 2.5f, 1.5f, 2f, Ink);
        Label(page, "Ocean", "o: ocean.", 15, text, 291, 464, 20);

        // Study: the charted mark of page 1.
        d.Disc(48, 342, 5, Green);
        Brackets(d, 48, 342, 10, 4, 1.5f, Green);
        Label(page, "Charts", "Studying charts it for flights.", 15, 64, 332, 696, 20);

        // Time, left: one activity running and a second one waiting for it.
        d.Fill(40, 362, 340, 36, Shade);
        d.Line(50, 380, 370, 380, 1.5f, Frame);
        d.Fill(58, 371, 130, 18, Accent);
        d.Box(196, 371, 90, 18, 2f, Faded, 5f);
        Label(page, "OneThing", "The Observatory does one thing at a time.", 15, 40, 406, 340, 20);

        // Time, right: a bright body against a faint one, a short orbit against a long one.
        d.Disc(428, 370, 6, Starlight);
        d.Fill(444, 366, 40, 8, Accent);
        d.Disc(428, 390, 3, Faded);
        d.Fill(444, 386, 110, 8, Accent);
        d.Ring(608, 370, 4, 1.5f, Ink);
        d.Disc(612, 370, 2, Ink);
        d.Fill(626, 366, 40, 8, Accent);
        d.Ring(608, 390, 8, 1.5f, Ink);
        d.Disc(616, 390, 2.5f, Ink);
        d.Fill(626, 386, 120, 8, Accent);
        Label(page, "Long", "Faint bodies take longer; long orbits make long studies.", 15, 420, 406, 340, 40);

        Notes(page, 458,
            "Finishes", "An activity finishes unless you cancel it, with no refund.",
            "Warp", "Time warp stops when it ends.",
            "Vessel", "If a vessel reaches the body first, the activity stops: it is already charted.");
        return End(page);
    }

    // ---------------- 7 ----------------

    private static Page Rewards()
    {
        var page = Begin("skywatch-rewards", "Rewards", 16);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "Each step pays science once.", 18, 40, 74, 720, 24);
        Label(page, "Intro2", "In Career, actions cost funds and surveys also pay reputation.", 18,
            40, 98, 720, 24);
        Label(page, "ScienceMode", "In Science mode, actions cost only time.", 15, 40, 114, 720, 20);

        // Three rows, the picture on the left and what it means on the right.
        // The campaign: a growing segment per step, each under its state mark. This body is Surveyed, so two are paid.
        d.Ring(65, 178, 8, 3f, Amber);
        d.Disc(140, 178, 9, Blue);
        d.Disc(280, 178, 9, Green);
        var segments = new[] { new Vector2(40, 50), new Vector2(94, 92), new Vector2(190, 180) };
        foreach (var segment in segments)
        {
            d.Fill(segment.x, 198, segment.y, 26, Shade);
            d.Box(segment.x, 198, segment.y, 26, 1.5f, Frame);
        }
        d.Fill(42, 200, 46, 22, Amber);
        d.Fill(96, 200, 88, 22, Blue);
        Label(page, "Campaign",
            "A celestial body's science all goes into one R&D archive entry: its observing campaign.", 15,
            420, 164, 340, 60);
        Label(page, "Fills", "It fills as the body advances.", 15, 420, 212, 340, 20);

        // The archive row: a grey disc first, a picture (a generic disc too) later.
        d.Line(40, 258, 760, 258, 1f, Frame);
        foreach (var x in new[] { 40, 228 })
        {
            d.Fill(x, 286, 142, 48, Shade);
            d.Box(x, 286, 142, 48, 1.5f, Frame);
            d.Fill(x + 52, 299, 74, 7, Faded);
            d.Fill(x + 52, 315, 48, 7, Frame);
        }
        d.Disc(66, 310, 17, new Color32(107, 115, 120, 255));
        d.Disc(254, 310, 17, new Color32(160, 140, 120, 255));
        d.Disc(248, 304, 6, new Color32(196, 178, 156, 255));
        d.Arrow(190, 310, 220, 310, 2.5f, Accent);
        Label(page, "Listed", "The archive lists a body once its orbit is determined.", 15,
            420, 270, 340, 40);
        Label(page, "Earlier", "Results you already had about a hidden body appear when it is found.", 15,
            420, 314, 340, 40);

        // Contracts: closed, then opened by either key over the arrow: a charted body, or a vessel that reached it.
        d.Line(40, 370, 760, 370, 1f, Frame);
        Lock(d, 40, 392, false);
        d.Disc(192, 412, 8, Green);
        Brackets(d, 192, 412, 15, 6, 2f, Green);
        Vessel(d, 236, 410);
        d.Arrow(160, 442, 262, 442, 2.5f, Accent);
        Lock(d, 272, 392, true);
        Label(page, "Offers", "Mission Control offers contracts only for bodies you have studied or reached.", 15,
            420, 386, 340, 60);
        Label(page, "Accepted", "Contracts you already accepted are not changed.", 15, 420, 436, 340, 40);
        return End(page);
    }

    // ---------------- 8 ----------------

    private static Page Observatory()
    {
        var page = Begin("skywatch-observatory", "The Observatory", 10);
        var d = page.Diagrams;
        Heading(page);
        Label(page, "Intro1", "At the Space Center, left-click the Observatory to open it.", 18,
            40, 74, 720, 24);
        Label(page, "Intro2", "Right-click for its menu.", 18, 40, 98, 720, 24);
        Label(page, "Tracking", "In the Tracking Station, use its toolbar button.", 15, 40, 118, 720, 20);
        Label(page, "Improves", "Each upgrade improves three things.", 18, 40, 166, 720, 24);

        // Three before -> after panels, each reusing a mark from another page.
        const float top = 204, height = 140, middle = top + height / 2f;
        var captions = new[]
        {
            "Reaches fainter celestial bodies.", "Confirms more objects per survey.", "Finishes activities faster.",
        };
        var names = new[] { "Reach", "Confirms", "Speed" };
        for (var i = 0; i < 3; i++)
        {
            var x = 40 + i * 250;
            d.Fill(x, top, 220, height, Shade);
            d.Box(x, top, 220, height, 1.5f, Frame);
            d.Arrow(x + 96, middle, x + 124, middle, 2.5f, Accent);
            Label(page, "Caption" + names[i], captions[i], 15, x, top + height + 12, 220, 40,
                TextAnchor.UpperCenter);
        }

        // 1. The scale of page 2: the reach line drops and one more mark is lit.
        for (var state = 0; state < 2; state++)
        {
            var x = 40 + 52 + state * 116;
            d.Line(x, top + 14, x, top + height - 14, 1.5f, Frame);
            var radii = new[] { 8f, 6.5f, 5f, 4f, 3f };
            var lit = state == 0 ? 3 : 4;
            for (var mark = 0; mark < radii.Length; mark++)
                d.Disc(x, top + 26 + mark * 22, radii[mark], mark < lit ? Starlight : Dim);
            // Halfway between the last lit mark and the first dimmed one, so the line never touches a mark.
            var reach = top + 26 + (lit - 0.5f) * 22f;
            d.Line(x - 26, reach, x + 26, reach, 2f, Accent);
        }

        // 2. The slots of page 4: one more is filled.
        for (var state = 0; state < 2; state++)
        for (var slot = 0; slot < 3; slot++)
        {
            var x = 290 + 10 + state * 124 + slot * 26;
            d.Box(x, middle - 12, 24, 24, 1.5f, Frame);
            if (slot < 2 + state) d.Ring(x + 12, middle, 6, 2.5f, Amber);
        }

        // 3. The activity bar of page 6: the same track, done sooner.
        for (var state = 0; state < 2; state++)
        {
            var x = 540 + 12 + state * 122;
            d.Line(x, middle, x + 74, middle, 1.5f, Frame);
            d.Fill(x, middle - 7, state == 0 ? 70 : 38, 14, Accent);
        }

        Notes(page, 420,
            "Upgrade", "Upgrade from its window or its menu: funds in Career, science in Science mode.",
            "Running", "An activity already running keeps the level it started with.");
        return End(page);
    }

    // ---------------- Layout ----------------

    /// <summary>The rules that have no picture: a ruled list at the bottom of the page, as name and text pairs.</summary>
    private static void Notes(Page page, float y, params string[] entries)
    {
        page.Diagrams.Line(40, y, 760, y, 1f, Frame);
        for (var i = 0; i < entries.Length; i += 2)
        {
            var line = y + 14 + i / 2 * 26;
            page.Diagrams.Disc(46, line + 11, 2.5f, Accent);
            Label(page, entries[i], entries[i + 1], 16, 60, line, 700, 22);
        }
    }

    /// <summary>A ']' along a band of a picture, with a tick toward the captions on its right.</summary>
    private static void Bracket(Painter d, float x, float top, float bottom)
    {
        d.Path(1.5f, Frame, 0f, new Vector2(x, top), new Vector2(x + 8, top), new Vector2(x + 8, bottom),
            new Vector2(x, bottom));
        d.Line(x + 8, (top + bottom) / 2f, x + 20, (top + bottom) / 2f, 1.5f, Frame);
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

    /// <summary>The hollow ring of a body whose orbit is known, cleared inside so the orbit does not cross it.</summary>
    private static void HollowMark(Painter d, float x, float y, float radius, float thickness, Color colour)
    {
        d.Disc(x, y, radius, Night);
        d.Ring(x, y, radius, thickness, colour);
    }

    /// <summary>Target brackets around a point: the four corners of a square.</summary>
    private static void Brackets(Painter d, float x, float y, float reach, float arm, float thickness, Color colour)
    {
        foreach (var sx in new[] { -1, 1 })
        foreach (var sy in new[] { -1, 1 })
            d.Path(thickness, colour, 0f, new Vector2(x + sx * reach, y + sy * (reach - arm)),
                new Vector2(x + sx * reach, y + sy * reach), new Vector2(x + sx * (reach - arm), y + sy * reach));
    }

    /// <summary>The outer example planet, ringed as the one closest to home.</summary>
    private static void OuterPlanet(Painter d, float x, float y)
    {
        d.Disc(x, y, 11, Night);
        d.Disc(x, y, 6, Starlight);
        d.Ring(x, y, 11, 2f, Accent);
    }

    /// <summary>A body with an atmosphere: a soft glow, never dashed (the dashed halo means faint companions).</summary>
    private static void Atmosphere(Painter d, float x, float y, float radius)
    {
        d.Disc(x, y, radius * 1.75f, new Color(Ink.r, Ink.g, Ink.b, 0.25f));
        d.Disc(x, y, radius, Ink);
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

    /// <summary>A small vessel: a rounded hull with a window, two fins and a nozzle.</summary>
    private static void Vessel(Painter d, float x, float y)
    {
        d.Line(x - 5, y + 4, x - 11, y + 15, 3f, Ink);
        d.Line(x + 5, y + 4, x + 11, y + 15, 3f, Ink);
        d.Fill(x - 3.5f, y + 12, 7, 5, Ink);
        d.Line(x, y - 9, x, y + 7, 12f, Ink);
        d.Disc(x, y - 5, 2.5f, Night);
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
