using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using Supply = FactionHQ.RuntimeSupply;
using Ledger = Mirage.Collections.SyncIDictionary<AircraftDefinition, FactionHQ.RuntimeSupply>;

namespace JpT.NuclearOption.Kr67Family
{
    internal static class IfritStock
    {
        internal const string Base = "Multirole1";
        internal static bool Family(string key) => key == Base || Array.IndexOf(IfritVariants.Keys,key) >= 0;
        internal static bool Family(AircraftDefinition d) => d && Family(d.jsonKey);

        internal static int Count(IEnumerable<int> cells)
        {
            long total = 0;
            foreach (int n in cells) total += Math.Max(0,n);
            return (int)Math.Min(int.MaxValue,total);
        }

        // A shortfall must not consume a partial order.
        internal static int[] Plan(int[] cells,long amount)
        {
            if (amount < 0 || amount > Count(cells)) throw new InvalidOperationException("Insufficient Ifrit supply.");
            var changes = new int[cells.Length];
            for (int i=0; i<cells.Length && amount>0; i++)
            {
                changes[i]=(int)Math.Min(Math.Max(0,cells[i]),amount);
                amount-=changes[i];
            }
            return changes;
        }

        internal static int[] Owned(string[] models,bool[] reserved,string requested,long amount)
        {
            if (models.Length!=reserved.Length || amount<0) throw new ArgumentException("Invalid inventory request.");
            var remove=new List<int>();
            for(int pass=0; pass<2; pass++)
                for(int i=models.Length-1; i>=0 && remove.Count<amount; --i)
                    if(models[i]==requested && reserved[i]==(pass==1)) remove.Add(i);
            if(remove.Count!=amount) throw new InvalidOperationException("Insufficient owned Ifrit airframes.");
            return remove.OrderByDescending(i=>i).ToArray();
        }

        internal static ConfigEntry<bool> Shared;
        static bool installed, hostShared, dirty;
        static INetworkPlayer authority;
        const string PoolOn="KR67 / Faction stock shared";
        const string PoolOff="KR67 / Faction stock separate";

        static INetworkPlayer Remote
        {
            get
            {
                if (!NetworkManagerNuclearOption.IsLoaded) return null;
                var net=NetworkManagerNuclearOption.i;
                if (!net || net.Server?.Active==true || net.Client?.IsConnected!=true) return null;
                return net.Client.Player;
            }
        }

        internal static bool Locked => Remote!=null;
        internal static bool Enabled
        {
            get
            {
                if (!installed) return false;
                var peer=Remote;
                return peer==null ? Shared.Value : peer==authority && hostShared;
            }
        }

        internal static void Install(Kr67NgadPlugin plugin)
        {
            Shared=plugin.Config.Bind("Inventory","Shared airframe stock",true,
                "Pool faction aircraft across the Ifrit family. Purchases and reservations stay with the selected model. The host decides in multiplayer.");
            var h=new Harmony("jp.kr67.ifrit.stock");
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(IfritStock),name);
            try
            {
                foreach(var name in new[]{"GetUnitSupply","RequestReservedAirframe","DeployAIAircraft"})
                {
                    var reader=Hook(nameof(Reads));
                    reader.before=new[]{"fs20vortexfamily.stock"};
                    h.Patch(AccessTools.Method(typeof(FactionHQ),name),transpiler:reader);
                }
                h.Patch(AccessTools.Method(typeof(FactionHQ),"ModifyUnitSupply"),prefix:Hook(nameof(Debit)));
                h.Patch(AccessTools.Method(typeof(Player),"CreditAirframe"),prefix:Hook(nameof(DebitOwned)));
                h.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption),"OnServerAuthenticated"),postfix:Hook(nameof(Advertise)));
                h.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption),"HandleWaitingSceneProgressMessage"),prefix:Hook(nameof(Receive)));
                installed=true;
                Shared.SettingChanged+=(_,__)=>dirty=true;
            }
            catch
            {
                h.UnpatchSelf();
                throw;
            }
        }

        // Use the same reliable loading-status channel as the WSO handshake.
        static void Advertise(INetworkPlayer __0)
        {
            if(__0!=null && __0.IsConnected && __0.IsAuthenticated && !__0.IsHost)
                __0.Send(new ServerLoadingProgressMessage { LoadingMessage=Shared.Value?PoolOn:PoolOff },Mirage.Channel.Reliable);
        }

        static bool Receive(NetworkManagerNuclearOption __instance,ServerLoadingProgressMessage __0)
        {
            if(__0.LoadingMessage!=PoolOn && __0.LoadingMessage!=PoolOff) return true;
            authority=__instance.Client.Player;
            hostShared=__0.LoadingMessage==PoolOn;
            dirty=true;
            return false;
        }

        internal static void Tick()
        {
            if(authority!=null && authority!=Remote) { authority=null; dirty=true; }
            if(!dirty) return;
            dirty=false;
            if(NetworkManagerNuclearOption.IsLoaded && NetworkManagerNuclearOption.i &&
                NetworkManagerNuclearOption.i.Server?.Active==true)
                foreach(var peer in NetworkManagerNuclearOption.i.Server.AuthenticatedPlayers) Advertise(peer);
            IfritVariants.Invalidate();
            foreach(var menu in Resources.FindObjectsOfTypeAll<AircraftInventoryMenu>())
                if(menu && menu.isActiveAndEnabled && menu.GetComponent<Kr67VariantMenu>()) menu.Refresh();
        }

        static bool Use(AircraftDefinition d) => Family(d) && Enabled;

        static bool TryRead(Ledger supply,AircraftDefinition key,out Supply value)
        {
            long count=0;
            bool found=false;
            foreach(var pair in supply)
                if(Family(pair.Key)) { found=true; count+=Math.Max(0,pair.Value.Count); }
            value=new Supply((int)Math.Min(count,int.MaxValue));
            return found;
        }
        static bool Contains(Ledger supply,AircraftDefinition key)=>TryRead(supply,key,out _);
        static Supply Read(Ledger supply,AircraftDefinition key)
        {
            TryRead(supply,key,out var value);
            return value;
        }

        // Keep the original dictionary calls in the fallback branch. The FS-20
        // transpiler can still decorate them, regardless of plugin startup order.
        static IEnumerable<CodeInstruction> Reads(IEnumerable<CodeInstruction> instructions,ILGenerator generator,MethodBase original)
        {
            var src=instructions.ToList();
            int hits=0;
            for(int i=0; i<src.Count; i++)
            {
                var op=src[i];
                bool address=op.opcode==OpCodes.Ldloca || op.opcode==OpCodes.Ldloca_S;
                var call=address && i+1<src.Count ? src[i+1] : op;
                if(!(call.operand is MethodInfo method) || method.DeclaringType!=typeof(Ledger))
                { yield return op; continue; }
                string name=method.Name=="TryGetValue" && address ? nameof(TryRead) :
                    method.Name=="ContainsKey" ? nameof(Contains) : method.Name=="get_Item" ? nameof(Read) : null;
                if(name==null) { yield return op; continue; }
                var fallback=generator.DefineLabel();
                var end=generator.DefineLabel();
                var dup=new CodeInstruction(OpCodes.Dup);
                dup.labels.AddRange(op.labels);
                op.labels.Clear();
                yield return dup;
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(IfritStock),nameof(Use)));
                yield return new CodeInstruction(OpCodes.Brfalse,fallback);
                if(address) yield return new CodeInstruction(op.opcode,op.operand);
                yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(IfritStock),name));
                yield return new CodeInstruction(OpCodes.Br,end);
                op.labels.Add(fallback);
                yield return op;
                if(address) yield return src[++i];
                var join=new CodeInstruction(OpCodes.Nop);
                join.labels.Add(end);
                yield return join;
                hits++;
            }
            if(hits!=(original.Name=="RequestReservedAirframe"?2:1))
                throw new InvalidOperationException("Unexpected supply reads in "+original.Name);
        }

        static bool Debit(FactionHQ __instance, UnitDefinition __0, int __1)
        {
            if(__1>=0 || !(__0 is AircraftDefinition d) || !Use(d) || !__instance.IsServer) return true;
            var cells=__instance.AircraftSupply.Where(x=>Family(x.Key))
                .OrderBy(x=>x.Key.jsonKey==Base?0:1).ThenBy(x=>x.Key.jsonKey,StringComparer.Ordinal).ToArray();
            var debit=Plan(cells.Select(x=>x.Value.Count).ToArray(),-(long)__1);
            for(int i=0;i<cells.Length;i++)
                if(debit[i]>0) __instance.AircraftSupply[cells[i].Key]=new Supply(cells[i].Value.Count-debit[i]);
            return false;
        }

        static bool DebitOwned(Player __instance, AircraftDefinition __0, int __1)
        {
            if(__1>=0 || !Family(__0) || !__instance.IsServer) return true;
            var cells=__instance.OwnedAirframes.ToArray();
            var indices=Owned(cells.Select(c=>c.Definition?c.Definition.jsonKey:null).ToArray(),
                cells.Select(c=>c.Reserved).ToArray(),__0.jsonKey,-(long)__1);
            foreach(int i in indices) __instance.OwnedAirframes.RemoveAt(i);
            return false;
        }
    }
}
