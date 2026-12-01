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
///
/// Each page has three layers, bottom to top: the art (a picture from Art/), the diagrams (a transparent picture)
/// and the text elements.
/// </summary>
public static partial class BuildKspedia
{
    private const string BundleName = "skywatch.ksp";
    private const string Folder = "Assets/Page";
    private const string ArtFolder = "Art";
    private const string FallbackArt = "skywatch-discovery-art";
    private const int Width = 800;
    private const int Height = 600;

    private static readonly Color Back = new Color(0.07f, 0.09f, 0.12f);
    private static readonly Color Bright = new Color32(234, 240, 236, 255);
    private static readonly Color Dim = new Color32(184, 200, 202, 255);
    private static readonly Color Accent = new Color32(139, 190, 192, 255);

    private sealed class Page
    {
        public string Name;
        public string Title;
        public RectTransform Root;
        public readonly Painter Diagrams = new Painter(Width, Height);
        public readonly List<KeyValuePair<string, string>> Texts = new List<KeyValuePair<string, string>>();
        public string PrefabPath => Folder + "/" + Name + ".prefab";
    }

    public static void Build()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        var pages = Pages();
        var database = Folder + "/skywatch_kspedia.xml";
        var definition = Folder + "/skywatch_bundle.xml";
        File.WriteAllText(database, Database(pages), new UTF8Encoding(false));
        File.WriteAllText(definition, Definition(pages, database), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        // The sprites go into the bundle as dependencies of the prefabs.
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

    // ---------------- Pieces ----------------

    /// <summary>Starts a page: the root object and its art layer.</summary>
    private static Page Begin(string name, string title)
    {
        var page = new Page { Name = name, Title = title };
        var root = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        page.Root = (RectTransform)root.transform;
        page.Root.anchorMin = page.Root.anchorMax = page.Root.pivot = new Vector2(0, 1);
        page.Root.sizeDelta = new Vector2(Width, Height);
        root.GetComponent<Image>().color = Back;
        Layer(page, "Art", Art(name));
        return page;
    }

    /// <summary>Adds the diagram layer over the art, puts the texts on top and saves the prefab.</summary>
    private static Page End(Page page)
    {
        var path = Folder + "/" + page.Name + "-diagrams.png";
        File.WriteAllBytes(path, page.Diagrams.Png());
        Layer(page, "Diagrams", Import(path)).SetSiblingIndex(1);
        PrefabUtility.SaveAsPrefabAsset(page.Root.gameObject, page.PrefabPath);
        Object.DestroyImmediate(page.Root.gameObject);
        return page;
    }

    private static RectTransform Layer(Page page, string name, Sprite sprite)
    {
        var rect = Child(page.Root, name, 0, 0, Width, Height,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var image = rect.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return rect;
    }

    /// <summary>The page's own art, or the first page's until it has one. Pages sharing a picture share a sprite.</summary>
    private static Sprite Art(string page)
    {
        var name = page + "-art";
        var source = ArtFolder + "/" + name + ".png";
        if (!File.Exists(source))
        {
            name = FallbackArt;
            source = ArtFolder + "/" + name + ".png";
        }

        var path = Folder + "/" + name + ".png";
        if (File.Exists(path)) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        File.Copy(source, path);
        return Import(path);
    }

    private static Sprite Import(string path)
    {
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new System.Exception("No sprite was imported from " + path);
        return sprite;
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

    /// <summary>A text the page database also holds, under the object's name in the page.</summary>
    private static void Label(Page page, string name, string text, int size, Color color, float x, float y,
        float width, float height, TextAnchor anchor = TextAnchor.UpperLeft)
    {
        var rect = Child(page.Root, name, x, y, width, height,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        var label = rect.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = size;
        label.color = color;
        label.alignment = anchor;
        label.verticalOverflow = VerticalWrapMode.Overflow; // never drop a line silently
        label.raycastTarget = false;
        label.text = text;
        page.Texts.Add(new KeyValuePair<string, string>(name, text));
    }

    private static void Heading(Page page) => Label(page, "Heading", page.Title, 34, Accent, 40, 28, 720, 42);

    // ---------------- The two XML files ----------------

    private static string Escape(string text) => SecurityElement.Escape(text);

    private static string Database(List<Page> pages)
    {
        // No title screen: the game's Next button would not move on from a title screen that is also listed.
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<KSPedia Name=\"skywatch\">\n");
        xml.Append("  <Categories>\n    <Category Name=\"Skywatch\">\n      <Title>Skywatch</Title>\n      <Screens>\n");
        foreach (var page in pages) xml.Append("        <Screen>").Append(page.Name).Append("</Screen>\n");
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
