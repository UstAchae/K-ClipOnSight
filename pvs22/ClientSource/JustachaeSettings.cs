using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;

// Where this mod's settings are kept: with the trader Justachae's client plugin installed, in that one's config, so that
// everything he sells stands under one entry in the F12 window; without it, in this mod's own as before. A value saved in
// this mod's own config is taken over once, as long as the shared one has none. The same file in each of the item mods.
internal static class JustachaeSettings
{
    internal const string HostGuid = "com.ustachae.justachae.client";

    // Two of them could have a group of the same name: "<label> · <group>" in the shared config, when a label is set.
    internal static string Label = "";

    internal static ConfigEntry<T> Bind<T>(BaseUnityPlugin plugin, string section, string key, T defaultValue, string description)
        => Bind(plugin, section, key, defaultValue, new ConfigDescription(description));

    internal static ConfigEntry<T> Bind<T>(BaseUnityPlugin plugin, string section, string key, T defaultValue, ConfigDescription description)
    {
        PluginInfo host;
        ConfigFile shared = Chainloader.PluginInfos.TryGetValue(HostGuid, out host) && host.Instance != null ? host.Instance.Config : null;
        if (shared != null && Label == "夹式瞄具" && !GameInChinese)
        {
            // the group shown in English when the game is not in Chinese (the section in the file stays as it is)
            var tags = new List<object>(description.Tags ?? new object[0]) { new ConfigurationManagerAttributes { Category = "Clip-on sights · " + section } };
            description = new ConfigDescription(description.Description, description.AcceptableValues, tags.ToArray());
        }
        return shared == null ? plugin.Config.Bind(section, key, defaultValue, description)
            : BindInto(shared, plugin.Config, Label.Length > 0 ? Label + " · " + section : section, section, key, defaultValue, description);
    }

    // The game's language, from its own settings file (read once).
    private static bool? _gameInChinese;
    private static bool GameInChinese
    {
        get
        {
            if (_gameInChinese == null)
            {
                try
                {
                    // SPT keeps the game's settings in its own folder; the AppData file is the live game's
                    string path = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "SPT_Runtime", "user", "sptSettings", "Game.ini");
                    if (!System.IO.File.Exists(path)) path = System.IO.Path.Combine(BepInEx.Paths.GameRootPath, "user", "sptSettings", "Game.ini");
                    if (!System.IO.File.Exists(path)) path = System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
                        "Battlestate Games", "Escape from Tarkov", "Settings", "Game.ini");
                    var m = System.Text.RegularExpressions.Regex.Match(System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : "", "\"Language\"\\s*:\\s*\"([^\"]*)\"");
                    _gameInChinese = m.Success && (m.Groups[1].Value.StartsWith("ch", System.StringComparison.OrdinalIgnoreCase) || m.Groups[1].Value.StartsWith("zh", System.StringComparison.OrdinalIgnoreCase));
                }
                catch { _gameInChinese = false; }
            }
            return _gameInChinese.Value;
        }
    }



    internal static ConfigEntry<T> BindInto<T>(ConfigFile shared, ConfigFile own, string sharedSection, string section, string key, T defaultValue, ConfigDescription description)
    {
        string saved;
        bool has = Saved(shared, sharedSection, key, out saved);
        ConfigEntry<T> entry = shared.Bind(sharedSection, key, defaultValue, description);
        if (!has && Saved(own, section, key, out saved))
            entry.SetSerializedValue(saved);
        return entry;
    }

    // A value in the file, of a setting not bound yet.
    private static bool Saved(ConfigFile file, string section, string key, out string value)
    {
        value = null;
        PropertyInfo property = typeof(ConfigFile).GetProperty("OrphanedEntries", BindingFlags.Instance | BindingFlags.NonPublic);
        var orphans = property == null ? null : property.GetValue(file, null) as Dictionary<ConfigDefinition, string>;
        return orphans != null && orphans.TryGetValue(new ConfigDefinition(section, key), out value);
    }
}

// Read by name by BepInEx's Configuration Manager (the F12 window).
internal sealed class ConfigurationManagerAttributes
{
#pragma warning disable 0649
    public string Category;   // the group shown in place of the section
#pragma warning restore 0649
}
