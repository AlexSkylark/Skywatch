using System.IO;
using UnityEditor;

/// <summary>Packs the mod's fonts into the AssetBundle it loads. Run by tools/build-fonts.sh.</summary>
public static class BuildFontBundle
{
    private const string BundleName = "skywatch-fonts";

    public static void Build()
    {
        var assets = Directory.GetFiles("Assets/Fonts", "*.ttf");
        var output = "Build";
        Directory.CreateDirectory(output);
        var build = new AssetBundleBuild { assetBundleName = BundleName, assetNames = assets };
        var manifest = BuildPipeline.BuildAssetBundles(output, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new System.Exception("The font bundle was not built.");

        var target = Path.Combine("..", "..", "GameData", "Skywatch", "Fonts");
        Directory.CreateDirectory(target);
        File.Copy(Path.Combine(output, BundleName), Path.Combine(target, BundleName), true);
    }
}
