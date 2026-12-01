using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the mod's KSPedia bundle: one prefab per page, the page database (titles and texts) and the bundle
/// definition the game reads to find them. Run by tools/build-kspedia.sh.
/// </summary>
public static class BuildKspedia
{
    private const string BundleName = "skywatch.ksp";
    private const string Folder = "Assets/Page";
    private const float Width = 800;
    private const float Height = 600;

    private static readonly Color Back = new Color(0.07f, 0.09f, 0.12f);
    private static readonly Color Box = new Color(0.16f, 0.21f, 0.28f);
    private static readonly Color Bright = new Color(0.93f, 0.95f, 0.97f);
    private static readonly Color Dim = new Color(0.66f, 0.72f, 0.79f);
    private static readonly Color Accent = new Color(0.55f, 0.82f, 1f);

    private sealed class Page
    {
        public string Name;
        public string Title;
        public readonly List<KeyValuePair<string, string>> Texts = new List<KeyValuePair<string, string>>();
        public string PrefabPath => Folder + "/" + Name + ".prefab";
    }

    public static void Build()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        var pages = new List<Page> { Discovery() };
        var database = Folder + "/skywatch_kspedia.xml";
        var definition = Folder + "/skywatch_bundle.xml";
        File.WriteAllText(database, Database(pages), new UTF8Encoding(false));
        File.WriteAllText(definition, Definition(pages, database), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        var assets = new List<string> { database, definition };
        foreach (var page in pages) assets.Add(page.PrefabPath);

        var output = "Build";
        Directory.CreateDirectory(output);
        var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets.ToArray() };
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new System.Exception("The KSPedia bundle was not built.");

        var target = Path.Combine("..", "..", "GameData", "Skywatch", "KSPedia");
        Directory.CreateDirectory(target);
        File.Copy(Path.Combine(output, BundleName), Path.Combine(target, BundleName), true);
    }

    // ---------------- Pages ----------------

    private static Page Discovery()
    {
        var page = new Page { Name = "skywatch-discovery", Title = "How a world is discovered" };
        var root = Root(page.Name);
        Label(page, root, "Heading", "How a world is discovered", 34, Accent, 40, 30, 720, 46);
        Label(page, root, "Intro",
            "Most of the sky starts unknown. The Observatory, next to the Tracking Station, reveals it one step at a time.",
            18, Bright, 40, 92, 720, 56);

        var states = new[]
        {
            new[] { "Unknown", "Hidden everywhere." },
            new[] { "Resolved", "You know its name and orbit." },
            new[] { "Surveyed", "You know what kind of world it is. It is on the map." },
            new[] { "Characterized", "Charted well enough to fly there: it can be targeted." },
        };
        var steps = new[] { "Survey", "Observe", "Study" };
        for (var i = 0; i < states.Length; i++)
        {
            var x = 40 + i * 190;
            var box = Panel(root, "Box" + i, Box, x, 220, 150, 190);
            Panel(box, "Disc", Color.Lerp(Box, Accent, i / 3f), 55, 16, 40, 40).GetComponent<Image>().sprite = Disc();
            Label(page, box, "State" + i, states[i][0], 19, Bright, 6, 68, 138, 28, TextAnchor.UpperCenter);
            Label(page, box, "Gives" + i, states[i][1], 15, Dim, 10, 102, 130, 80, TextAnchor.UpperCenter);
            if (i == 0) continue;
            Label(page, root, "Arrow" + i, ">", 28, Accent, x - 40, 296, 40, 36, TextAnchor.MiddleCenter);
            Label(page, root, "Step" + i, steps[i - 1], 17, Accent, x - 75, 186, 110, 26, TextAnchor.MiddleCenter);
        }

        Label(page, root, "Vessel",
            "A vessel that enters a world's sphere of influence charts it at once.", 17, Bright, 40, 450, 720, 30);
        Label(page, root, "Moons", "Moons are found after their planet.", 17, Dim, 40, 486, 720, 30);

        PrefabUtility.SaveAsPrefabAsset(root.gameObject, page.PrefabPath);
        Object.DestroyImmediate(root.gameObject);
        return page;
    }

    // ---------------- Pieces ----------------

    private static RectTransform Root(string name)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)root.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(Width, Height);
        root.GetComponent<Image>().color = Back;
        return rect;
    }

    /// <summary>A child placed from its parent's top-left corner.</summary>
    private static RectTransform Child(RectTransform parent, string name, float x, float y, float width, float height,
        params System.Type[] components)
    {
        var child = new GameObject(name, components);
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform Panel(RectTransform parent, string name, Color color, float x, float y, float width,
        float height)
    {
        var rect = Child(parent, name, x, y, width, height, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        rect.GetComponent<Image>().color = color;
        return rect;
    }

    /// <summary>A text the page database also holds, under the object's path in the page.</summary>
    private static void Label(Page page, RectTransform parent, string name, string text, int size, Color color, float x,
        float y, float width, float height, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        var rect = Child(parent, name, x, y, width, height, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        var label = rect.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = size;
        label.color = color;
        label.alignment = anchor;
        label.text = text;

        var path = name;
        for (var up = parent; up.parent != null; up = (RectTransform)up.parent) path = up.name + "/" + path;
        page.Texts.Add(new KeyValuePair<string, string>(path, text));
    }

    private static Sprite Disc() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

    // ---------------- The two XML files ----------------

    private static string Escape(string text) => SecurityElement.Escape(text);

    private static string Database(List<Page> pages)
    {
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<KSPedia Name=\"skywatch\">\n");
        xml.Append("  <Categories>\n    <Category Name=\"Skywatch\">\n      <Title>Skywatch</Title>\n");
        xml.Append("      <TitleScreen>").Append(pages[0].Name).Append("</TitleScreen>\n      <Screens>\n");
        for (var i = 1; i < pages.Count; i++) xml.Append("        <Screen>").Append(pages[i].Name).Append("</Screen>\n");
        xml.Append("      </Screens>\n    </Category>\n  </Categories>\n  <Screens>\n");
        foreach (var page in pages)
        {
            xml.Append("    <Screen Name=\"").Append(page.Name).Append("\">\n");
            xml.Append("      <AssetPath>").Append(page.PrefabPath).Append("</AssetPath>\n");
            xml.Append("      <Title>").Append(Escape(page.Title)).Append("</Title>\n      <Text>\n");
            foreach (var text in page.Texts)
                xml.Append("        <Text Name=\"").Append(Escape(text.Key)).Append("\"><Text>")
                    .Append(Escape(text.Value)).Append("</Text></Text>\n");
            xml.Append("      </Text>\n    </Screen>\n");
        }
        return xml.Append("  </Screens>\n</KSPedia>\n").ToString();
    }

    private static string Definition(List<Page> pages, string database)
    {
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n");
        xml.Append("<KSPBundleDefinition UrlName=\"").Append(BundleName).Append("\" Name=\"skywatch\">\n  <Assets>\n");
        xml.Append("    <Asset Name=\"skywatch_kspedia\" Path=\"").Append(database).Append("\" Type=\"TextAsset\" />\n");
        foreach (var page in pages)
            xml.Append("    <Asset Name=\"").Append(page.Name).Append("\" Path=\"").Append(page.PrefabPath)
                .Append("\" Type=\"GameObject\" />\n");
        return xml.Append("  </Assets>\n</KSPBundleDefinition>\n").ToString();
    }
}
