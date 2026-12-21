#if CLIPON_ALL
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Bot;

namespace UstAchae.ClipOnSight;

// Keeps the risers off the bots' guns. A riser takes a riser of its own length, so the server's bot generator, which
// fills every "mod_scope" slot once a scope mount is on the gun, stacked them without end and the server died of a
// stack overflow while a raid was loading (0.3.0 to 0.3.4, PMCs of level 15 and up). No item of the game's own takes
// itself, so nothing there stops it. Players' stacking is as before; the flea market, traders and loot are not touched.
// Last of all loads: the candidates are drawn up from every mod's items.
[Injectable(InjectionType.Transient, TypePriority = OnLoadOrder.PostLoad + 60000)]
public class BotRisers(ISptLogger<BotRisers> logger, TemplateTable templateTable, BotConfig botConfig, BotEquipmentModPoolService pools) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        var risers = templateTable.Items.Values.Where(i => i.Name?.StartsWith("ustachae_riser_") == true).Select(i => i.Id).ToHashSet();
        if (risers.Count == 0) return Task.CompletedTask;

        // The candidates per item and slot (the service's own copies, not the items' filters).
        var slots = new HashSet<string> { "mod_scope" };
        int cleared = 0;
        foreach (var item in templateTable.Items.Values)
        {
            if (item.Properties?.Slots?.Any(s => s.Properties?.Filters?.Any(f => f.Filter?.Overlaps(risers) == true) == true) != true) continue;
            foreach (var pool in new[] { pools.GetModsForWeaponSlot(item.Id), pools.GetModsForGearSlot(item.Id) })
                foreach (var (slot, candidates) in pool)
                {
                    if (!candidates.Overlaps(risers)) continue;
                    candidates.ExceptWith(risers);
                    slots.Add(slot);
                    cleared++;
                }
        }

        // And the bots' own blacklist, for what the generator reads from the items' filters straight.
        foreach (var filters in botConfig.Equipment.Values)
        {
            if (filters is null) continue;
            filters.Blacklist ??= [];
            if (filters.Blacklist.Count == 0)
            {
                if (filters.Randomisation is not { Count: > 0 }) continue;   // only randomised slots are filled from there
                filters.Blacklist.Add(new EquipmentFilterDetails { LevelRange = new MinMax<int>(1, 100), Equipment = [], Cartridge = [] });
            }
            foreach (var entry in filters.Blacklist)
            {
                entry.Equipment ??= [];
                foreach (string slot in slots)
                {
                    if (!entry.Equipment.TryGetValue(slot, out var banned)) entry.Equipment[slot] = banned = [];
                    banned.UnionWith(risers);
                }
            }
        }
        logger.Success($"Risers kept off the bots' guns ({cleared} slots)");
        return Task.CompletedTask;
    }
}
#endif
