using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.Networking;

namespace JpT.NuclearOption.Kr67Family
{
    // Keep every definition registered for missions, inventory, network IDs and
    // aircraft already flying. The base A is the permanent entry point.
    internal static class IfritVariants
    {
        internal static readonly string[] Keys = {
            "JP_KR67_B", "JP_KR67_E", "JP_KR67_NGAD", "JP_KRB67_A", "JP_KRB67_B",
            "JP_KR67_U", "JP_KR67_X2", "JP_KR67_Z", "JP_KR67_EKT"
        };
        internal static readonly string[] Labels = {
            "KR-67B", "KR-67E Strit", "KR-67NG", "KRB-67A", "KRB-67B", "KR-67U", "KR-67-X2", "KR-67Z", "KR-67EKT"
        };
        internal static readonly ConfigEntry<bool>[] Options = new ConfigEntry<bool>[Keys.Length];
        internal static int Revision { get; private set; }

        internal static void Invalidate() => ++Revision;

        internal static void Install(Kr67NgadPlugin plugin, Harmony harmony)
        {
            for (int i = 0; i < Keys.Length; ++i)
            {
                Options[i] = plugin.Config.Bind("Variants", Labels[i], true,
                    "Show in your KR-67A selector and allow automatic AI deployment when playing solo or hosting. Existing and mission-placed aircraft stay in the game. Other players keep their own display preferences.");
                Options[i].SettingChanged += (_, __) => ++Revision;
            }
            IfritStock.Install(plugin);
            harmony.Patch(AccessTools.Method(typeof(FactionHQ), "DeployAIAircraft"),
                transpiler: new HarmonyMethod(typeof(IfritVariants), nameof(FilterDeployment)));
        }

        internal static bool Visible(AircraftDefinition model)
        {
            int i = model == null ? -1 : Array.IndexOf(Keys, model.jsonKey);
            return i < 0 || Options[i].Value;
        }

        // This method runs in the native deployer's process (the host in MP).
        // Never edit the shared encyclopedia or another family's filtered list.
        internal static List<AircraftDefinition> ForAI(List<AircraftDefinition> candidates)
        {
            if (candidates == null) return null;
            foreach (var entry in candidates)
                if (!Visible(entry)) return candidates.Where(Visible).ToList();
            return candidates;
        }

        private static IEnumerable<CodeInstruction> FilterDeployment(IEnumerable<CodeInstruction> instructions)
        {
            var source = AccessTools.Field(typeof(Encyclopedia), "aircraft");
            int count = 0;
            foreach (var op in instructions)
            {
                yield return op;
                if (op.opcode != OpCodes.Ldfld || !Equals(op.operand, source)) continue;
                ++count;
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(IfritVariants), nameof(ForAI)));
            }
            if (count != 1) throw new InvalidOperationException("Unexpected Ifrit AI candidate list contract.");
        }
    }
}
