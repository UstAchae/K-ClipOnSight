using UnityEditor;

// The effects that come with the client itself, next to its dll:
// Unity.exe -batchmode -quit -projectPath pvs22/UnityProject -executeMethod BuildEffects.Build
public static class BuildEffects
{
    public static void Build()
    {
        const string Out = "../built/effects";
        System.IO.Directory.CreateDirectory(Out);
        var build = new AssetBundleBuild { assetBundleName = "clipon_effects.bundle", assetNames = new[] { "Assets/Effects/ClipOnThermal.shader", "Assets/Effects/ClipOnBody.shader" } };
        if (BuildPipeline.BuildAssetBundles(Out, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, BuildTarget.StandaloneWindows64) == null)
            throw new System.Exception("Build failed");
        System.IO.File.Copy(Out + "/clipon_effects.bundle", "../package/client/clipon_effects.bundle", true);
        UnityEngine.Debug.Log("EFFECTS_BUNDLE_SUCCESS");
    }
}
