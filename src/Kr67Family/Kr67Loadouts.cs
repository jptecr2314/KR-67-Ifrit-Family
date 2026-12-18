using System;
using System.Linq;
using NuclearOption.SavedMission;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Kr67Loadouts
    {
        // A cloned aircraft must never edit the donor's presets or cargo.
        internal static void Adapt(AircraftParameters config, Action<Loadout> normalize)
        {
            Loadout Copy(Loadout original)
            {
                var copy = original?.Clone() ?? new Loadout();
                normalize(copy);
                return copy;
            }
            config.DefaultPlayerLoadout = Copy(config.DefaultPlayerLoadout);
            config.StandardLoadouts = config.StandardLoadouts?.Select(entry =>
                entry == null ? null : new StandardLoadout {
                    Name = entry.Name, FuelRatio = entry.FuelRatio, disabled = entry.disabled,
                    loadout = Copy(entry.loadout)
                }).ToArray() ?? Array.Empty<StandardLoadout>();
        }
    }
}
