using JpT.NuclearOption.Kr67Family.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using UnityEngine;
using Channel = Mirage.Channel;
using RadarMode = JpT.NuclearOption.Kr67Family.Kr67WsoControls.RadarMode;

namespace JpT.NuclearOption.Kr67Family
{
    internal enum Kr67CrewOp : byte
    {
        List, Listed, Available, Open, Close, Join, Leave, PilotSeat, GuestSeat, Closed, RequestAction, RunAction,
        Refused, PilotActionResult, GuestActionResult, QueueCrew, CancelQueue, QueueState,
        EjectRear, RearEjectionCanopy, CrewLoss, CrewEjected, RequestAiPilot,
        CrewList, Candidate, QuickMatch, Invite, Accept, Decline, RadarChanged, NavOrder, NavUpdate, CrewKill, FuelSample
    }
}

namespace JpT.NuclearOption.Kr67Family.Networking
{
    // The full type name determines the message ID. The payload carries the protocol version.
    internal struct KR67CrewOpsPacket
    {
        internal Kr67CrewOp Operation;
        internal uint Aircraft;
        internal uint Lease;
        internal byte Action;
        internal uint Target;
        internal uint ExpectedTarget;
    }
}

namespace JpT.NuclearOption.Kr67Family
{
    public sealed partial class Kr67Multicrew : MonoBehaviour
    {
        private sealed class Seat
        {
            internal Aircraft Aircraft;
            internal INetworkPlayer Pilot, Guest;
            internal AiSortie Ai;
            internal readonly Route Suggestions = new Route();
            internal Route Plan => Ai?.Plan ?? Suggestions;
            internal float NavWindow;
            internal int NavCount;
            internal uint Lease;
            internal RadarMode LastRadar;
            internal float NextJammer, NextFuel;
            private readonly Dictionary<Kr67WsoAction, float> repeatAfter = new Dictionary<Kr67WsoAction, float>();
            private float credits = 4f, lastRefill;

            internal bool TryCommand(Kr67WsoAction action, float now)
            {
                // Several distinct inputs can arrive in a single network update.
                // Allow a burst of four but keep the sustained rate at ten per second.
                const float interval = .10f;
                if (repeatAfter.TryGetValue(action, out float until) && now < until) return false;
                credits = Mathf.Min(4f, credits + (now - lastRefill) / interval);
                lastRefill = now;
                if (credits < 1f) return false;
                credits -= 1f;
                repeatAfter[action] = now + interval;
                return true;
            }

            internal void ResetCommands()
            {
                repeatAfter.Clear();
                credits = 4f;
                lastRefill = NextJammer = 0;
            }
        }

        private const byte Protocol = 5;
        private const string CrewReadyMessage = "KR-67 multicrew 5 ready";
        private const string ServiceKey = "jp.kr67ifritfamily.embedded-crew";
        private static readonly AccessTools.FieldRef<NetworkIdentity, HashSet<INetworkPlayer>> Observers =
            AccessTools.FieldRefAccess<NetworkIdentity, HashSet<INetworkPlayer>>("observers");
        private readonly Dictionary<uint, Seat> seats = new Dictionary<uint, Seat>();
        private readonly HashSet<uint> available = new HashSet<uint>();
        private MessageHandler serverHandler, clientHandler;
        private INetworkPlayer host, advertisedHost;
        private uint nextLease, pilotAircraft, pilotLease, guestAircraft, guestLease;
        private uint guestDesignatedTarget;
        private RadarMode guestRadar;
        private float nextPilotFuel, fuelExpires, rearKg, rearFraction;

        // Remote tank objects simulate locally and can diverge after a late join,
        // fuel transfer or damage. Only feed instruments, never change tank state.
        internal static bool RearFuel(Aircraft plane, out float kg, out float fraction)
        {
            kg = fraction = float.NaN;
            if (!plane) return false;
            // An observer can run local physics without owning the fuel simulation.
            if (GameManager.gameState != GameState.Multiplayer)
            {
                kg = plane.GetFuelQuantity();
                fraction = plane.GetFuelLevel();
                return float.IsFinite(kg) && float.IsFinite(fraction);
            }
            var crew = Instance;
            if (!crew || crew.guestLease == 0 || crew.guestAircraft != plane.NetId ||
                Time.unscaledTime >= crew.fuelExpires) return false;
            kg = crew.rearKg;
            fraction = crew.rearFraction;
            return true;
        }

        // Existing reliable crew channel, grams and millionths of usable capacity.
        private static bool Sample(Aircraft plane, uint lease, out KR67CrewOpsPacket msg)
        {
            msg = default;
            if (!plane || !plane.LocalSim || lease == 0) return false;
            float kg = plane.GetFuelQuantity(), level = plane.GetFuelLevel();
            if (!(kg >= 0 && kg <= 100000 && level >= 0 && level <= 1.001f)) return false;
            msg = Message(Kr67CrewOp.FuelSample, plane.NetId, lease, target: (uint)Mathf.RoundToInt(kg * 1000f));
            msg.ExpectedTarget = (uint)Mathf.RoundToInt(Mathf.Clamp01(level) * 1000000f);
            return true;
        }

        private void SendPilotFuel()
        {
            if (pilotLease == 0 || !pilotSeatOpen || Time.unscaledTime < nextPilotFuel) return;
            nextPilotFuel = Time.unscaledTime + .5f;
            if (GameManager.GetLocalPlayer(out Player player) && player.Aircraft && player.Aircraft.NetId == pilotAircraft &&
                Sample(player.Aircraft, pilotLease, out var msg))
                Send(msg.Operation, msg.Aircraft, msg.Lease, 0, msg.Target, msg.ExpectedTarget);
        }
        private float nextSweep, waitingUntil, nextJammer;
        private bool pilotSeatOpen, windowOpen, jammerRequested, previousCursorVisible;
        private bool guestBoarding;
        private CursorLockMode previousCursorLock;
        private Rect window = new Rect(22, 112, 445, 340);
        private Vector2 seatScroll, targetScroll, stationScroll;
        private Unit[] contacts = Array.Empty<Unit>();
        private string notice;
        private ConfigEntry<KeyCode> windowKey;

        internal IReadOnlyCollection<uint> AvailableSeats => available;
        internal bool MfdKeysAvailable => !windowOpen;
        internal static Kr67Multicrew Instance { get; private set; }
        internal Aircraft WsoAircraft => guestAircraft != 0 ? ClientAircraft(guestAircraft) : SinglePlayerWsoAircraft;

        // An observer may still have a working local component after losing the nose
        // on the server. Keep damage reports scoped to the current seat reservation.
        internal static RadarMode RearRadar(Aircraft plane)
        {
            var local = Kr67WsoControls.ReadRadar(plane);
            var crew = Instance;
            if (!crew || !plane || crew.guestLease == 0 || crew.guestAircraft != plane.NetId ||
                plane.IsServer || plane.LocalSim) return local;
            if (crew.guestRadar == RadarMode.Missing || crew.guestRadar == RadarMode.Failed)
                return crew.guestRadar;
            return local;
        }

        private void ReceiveRadar(Aircraft plane, byte value)
        {
            if (value > (byte)RadarMode.Missing) return;
            guestRadar = (RadarMode)value;
            if (!plane || plane.LocalSim || plane.IsServer || !plane.radar || !plane.radar.IsOperational()) return;
            if (guestRadar == RadarMode.On || guestRadar == RadarMode.Standby)
                plane.radar.activated = guestRadar == RadarMode.On;
        }
        private bool CrewHostReady => Connected(host) && (host.IsHost || advertisedHost == host);

        internal static void Install(BaseUnityPlugin owner, ConfigFile config, ManualLogSource logger)
        {
            // Only one service may own the Ifrit packet type.
            if (AppDomain.CurrentDomain.GetData(ServiceKey) is MonoBehaviour running && running) return;
            int id = MessagePacker.GetId<KR67CrewOpsPacket>();
            if (MessagePacker.MessageTypes.TryGetValue(id, out Type type) && type != typeof(KR67CrewOpsPacket))
            {
                logger.LogWarning(type.FullName == typeof(KR67CrewOpsPacket).FullName
                    ? "The earlier KR-67 Multicrew DLL is still loaded. Remove the duplicate copy."
                    : "KR-67 crew registration skipped because the Mirage message ID is already in use.");
                return;
            }

            var service = owner.gameObject.AddComponent<Kr67Multicrew>();
            var harmony = new Harmony(ServiceKey);
            try
            {
                service.Initialize(config, harmony);
                AppDomain.CurrentDomain.SetData(ServiceKey, service);
                logger.LogInfo("KR-67 crew service registered for native multiplayer sessions.");
            }
            catch (Exception error)
            {
                service.enabled = false;
                harmony.UnpatchSelf();
                Destroy(service);
                logger.LogError(error);
            }
        }

        private void Initialize(ConfigFile config, Harmony harmony)
        {
            windowKey = config.Bind("Crew", "Menu key", KeyCode.F8, "Open the KR-67 two-seat crew panel in multiplayer.");
            Writer<KR67CrewOpsPacket>.Write = (w, m) =>
            {
                w.WriteByte(Protocol);
                w.WriteByte((byte)m.Operation);
                w.WriteUInt32(m.Aircraft);
                w.WriteUInt32(m.Lease);
                w.WriteByte(m.Action);
                w.WriteUInt32(m.Target);
                w.WriteUInt32(m.ExpectedTarget);
            };
            Reader<KR67CrewOpsPacket>.Read = r =>
            {
                if (!r.CanReadBytes(15)) throw new FormatException("Truncated KR-67 multicrew message.");
                byte version = r.ReadByte();
                var message = new KR67CrewOpsPacket
                {
                    Operation = (Kr67CrewOp)r.ReadByte(),
                    Aircraft = r.ReadUInt32(),
                    Lease = r.ReadUInt32(),
                    Action = r.ReadByte(),
                    Target = r.ReadUInt32()
                };
                if (version != Protocol || !r.CanReadBytes(sizeof(uint))) message.Operation = (Kr67CrewOp)byte.MaxValue;
                else message.ExpectedTarget = r.ReadUInt32();
                return message;
            };
            Kr67WsoControls.Install(harmony);
            Kr67CrewSelector.Install(harmony);
            Kr67CameraLifetime.Install(harmony);
            Kr67WsoView.InstallMapHooks(harmony);
            InstallCrewEjection(harmony);
            InstallCrewDeathFeed(harmony);
            InstallSinglePlayerWso(harmony);
            InstallNavigation(harmony);
            harmony.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption), "OnServerAuthenticated"),
                postfix: new HarmonyMethod(typeof(Kr67Multicrew), nameof(AdvertiseCrew)));
            harmony.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption), "HandleWaitingSceneProgressMessage"),
                prefix: new HarmonyMethod(typeof(Kr67Multicrew), nameof(ReadCrewAdvertisement)));
            MessagePacker.RegisterMessage<KR67CrewOpsPacket>();
            Instance = this;
        }

        private static bool Connected(INetworkPlayer peer) => peer != null && peer.IsConnected && peer.IsAuthenticated;

        private static void AdvertiseCrew(INetworkPlayer __0)
        {
            // This loading-status message is understood by both stock and modded clients.
            if (Connected(__0) && !__0.IsHost)
                __0.Send(new ServerLoadingProgressMessage { LoadingMessage = CrewReadyMessage }, Channel.Reliable);
        }

        private static bool ReadCrewAdvertisement(NetworkManagerNuclearOption __instance, ServerLoadingProgressMessage __0)
        {
            if (__0.LoadingMessage != CrewReadyMessage || !Instance) return true;
            Instance.advertisedHost = __instance.Client.Player;
            return false;
        }

        private static bool PlayerFor(INetworkPlayer peer, out Player player)
        {
            player = null;
            return Connected(peer) && PlayerHelper.TryGetPlayer(peer, out player) && player && player.Owner == peer;
        }

        private static bool Tandem(Aircraft plane) => plane && plane.definition &&
            Kr67Multicrew.TandemDefinition(plane.definition);

        private static bool LiveSeat(Aircraft plane) =>
            Tandem(plane) && plane.Identity.IsSpawned && !plane.disabled && plane.cockpit && !plane.cockpit.IsDetached() && plane.pilots != null &&
            plane.pilots.Length == 2 && plane.pilots.All(pilot => pilot && !pilot.dead && !pilot.ejected);

        private static bool PilotOwns(INetworkPlayer peer, Aircraft plane) =>
            LiveSeat(plane) && PlayerFor(peer, out Player player) && player.Aircraft == plane &&
            plane.Player == player && plane.Identity.Owner == peer;

        private static bool ValidPilot(Seat seat) => seat.Ai == null ? PilotOwns(seat.Pilot, seat.Aircraft) :
            LiveSeat(seat.Aircraft) && seat.Aircraft.IsServer && seat.Aircraft.LocalSim && !seat.Aircraft.Player &&
            seat.Ai.Aircraft == seat.Aircraft;

        private static bool CanBoard(INetworkPlayer peer, Seat seat) =>
            peer != seat.Pilot && ValidPilot(seat) && PlayerFor(peer, out Player player) &&
            (seat.Ai == null || seat.Ai.Player == player) &&
            !player.Aircraft && player.HQ && player.HQ == seat.Aircraft.NetworkHQ &&
            (peer.IsHost || Observers(seat.Aircraft.Identity).Contains(peer));

        private static Aircraft FindAircraft(NetworkWorld world, uint id) =>
            id != 0 && world != null && world.TryGetIdentity(id, out NetworkIdentity identity) && identity
                ? identity.GetComponent<Aircraft>() : null;

        private static Aircraft ClientAircraft(uint id)
        {
            var manager = NetworkManagerNuclearOption.i;
            return manager ? FindAircraft(manager.Client?.World, id) : null;
        }

        private bool Send(Kr67CrewOp operation, uint aircraft = 0, uint lease = 0, byte action = 0, uint target = 0,
            uint expectedTarget = 0)
        {
            var manager = NetworkManagerNuclearOption.i;
            if (GameManager.gameState != GameState.Multiplayer || !CrewHostReady || !manager || !manager.Client.IsConnected ||
                !Connected(manager.Client.Player)) return false;
            var message = Message(operation, aircraft, lease, action, target);
            message.ExpectedTarget = expectedTarget;
            manager.Client.Send(message, Channel.Reliable);
            return true;
        }

        private static KR67CrewOpsPacket Message(Kr67CrewOp op, uint aircraft = 0, uint lease = 0, byte action = 0, uint target = 0) =>
            new KR67CrewOpsPacket { Operation = op, Aircraft = aircraft, Lease = lease, Action = action, Target = target };

        private static void Reply(INetworkPlayer peer, KR67CrewOpsPacket message)
        {
            if (Connected(peer)) peer.Send(message, Channel.Reliable);
        }

        internal void SetSeatOpen(bool open)
        {
            if (!GameManager.GetLocalPlayer(out Player player) || !Tandem(player.Aircraft)) return;
            if (Send(open ? Kr67CrewOp.Open : Kr67CrewOp.Close, player.Aircraft.NetId))
            {
                if (!open)
                {
                    pilotSeatOpen = false;
                    Kr67WsoControls.Release(player.Aircraft);
                }
                AwaitReply(open ? "Opening rear seat…" : "Closing rear seat…");
            }
        }

        internal void RequestSeats()
        {
            available.Clear();
            if (Send(Kr67CrewOp.List)) AwaitReply("Finding available rear seats…");
        }

        internal void Join(uint aircraftId)
        {
            if (guestAircraft == 0 && available.Contains(aircraftId) && Send(Kr67CrewOp.Join, aircraftId))
                AwaitReply("Requesting rear seat…");
        }

        internal void Leave()
        {
            if (guestAircraft == 0) return;
            Send(Kr67CrewOp.Leave, guestAircraft, guestLease);
            ClearGuest();
            notice = "Left rear seat.";
        }

        internal void ToggleJammer()
        {
            jammerRequested = !jammerRequested;
            if (jammerRequested) nextJammer = 0f;
            else RequestAction(Kr67WsoAction.JammerOff);
        }

        internal void RequestAction(Kr67WsoAction action, uint argument = 0)
        {
            if (TrySinglePlayerWsoAction(action, argument)) return;
            if (guestLease == 0 || !LiveSeat(WsoAircraft)) return;
            uint expected = action == Kr67WsoAction.Fire ? guestDesignatedTarget : 0;
            if (!Send(Kr67CrewOp.RequestAction, guestAircraft, guestLease, (byte)action, argument, expected)) return;
            if (action == Kr67WsoAction.SelectTarget) guestDesignatedTarget = argument;
            else if (action == Kr67WsoAction.ClearTarget) guestDesignatedTarget = 0;
        }

        private void AwaitReply(string label)
        {
            notice = label;
            waitingUntil = Time.unscaledTime + 4f;
        }

        private void ClearGuest()
        {
            rearRoute.Clear();
            rearHasAi = false;
            guestAircraft = guestLease = 0;
            guestRadar = RadarMode.Unknown;
            fuelExpires = 0;
            guestDesignatedTarget = 0;
            guestBoarding = false;
            jammerRequested = false;
            contacts = Array.Empty<Unit>();
            Kr67WsoView.Exit();
        }

        private uint operatorId;

        private void ClearPilot()
        {
            pilotRoute.Clear();
            operatorId = 0;
            var plane = ClientAircraft(pilotAircraft);
            if (plane) Kr67WsoControls.Release(plane);
            pilotSeatOpen = false;
            pilotAircraft = pilotLease = 0;
        }

        private void Close(uint aircraftId, Seat seat)
        {
            seats.Remove(aircraftId);
            seat.Ai?.EndControl();
            var closed = Message(Kr67CrewOp.Closed, aircraftId, seat.Lease);
            Reply(seat.Guest, closed);
            Reply(seat.Pilot, closed);
        }

        private void ReleaseGuest(uint aircraftId, Seat seat)
        {
            if (seat.Ai != null) { Close(aircraftId, seat); return; }
            var closed = Message(Kr67CrewOp.Closed, aircraftId, seat.Lease);
            var guest = seat.Guest;
            seat.Guest = null;
            seat.Lease = 0;
            seat.ResetCommands();
            Reply(guest, closed);
            Reply(seat.Pilot, Message(Kr67CrewOp.PilotSeat, aircraftId));
        }

        private void SweepSeats()
        {
            foreach (var entry in seats.ToArray())
            {
                Seat seat = entry.Value;
                if (!ValidPilot(seat)) Close(entry.Key, seat);
                else if (seat.Guest != null && !CanBoard(seat.Guest, seat)) ReleaseGuest(entry.Key, seat);
                else if (seat.Guest != null)
                {
                    if (seat.Ai != null && Time.unscaledTime >= seat.NextFuel &&
                        Sample(seat.Aircraft, seat.Lease, out var reading))
                    {
                        seat.NextFuel = Time.unscaledTime + .5f;
                        Reply(seat.Guest, reading);
                    }
                    AdvanceRoute(seat.Aircraft, seat.Plan, seat);
                    var mode = Kr67WsoControls.ReadRadar(seat.Aircraft);
                    if (seat.LastRadar == mode) continue;
                    seat.LastRadar = mode;
                    Reply(seat.Guest, Message(Kr67CrewOp.RadarChanged, entry.Key, seat.Lease, (byte)mode));
                }
            }
        }

        private void OnServerMessage(INetworkPlayer sender, KR67CrewOpsPacket msg)
        {
            if (GameManager.gameState != GameState.Multiplayer || !PlayerFor(sender, out Player player)) return;
            var server = NetworkManagerNuclearOption.i.Server;
            switch (msg.Operation)
            {
                case Kr67CrewOp.FuelSample:
                    if (msg.Lease != 0 && seats.TryGetValue(msg.Aircraft, out var tank) &&
                        tank.Pilot == sender && tank.Ai == null && tank.Guest != null && tank.Lease == msg.Lease &&
                        msg.Target <= 100000000 && msg.ExpectedTarget <= 1000000 &&
                        Time.unscaledTime >= tank.NextFuel && CanBoard(tank.Guest, tank))
                    {
                        tank.NextFuel = Time.unscaledTime + .2f;
                        Reply(tank.Guest, msg);
                    }
                    break;
                case Kr67CrewOp.NavOrder:
                    if (seats.TryGetValue(msg.Aircraft, out var nav) && nav.Guest == sender &&
                        nav.Lease != 0 && nav.Lease == msg.Lease && CanBoard(sender, nav))
                        AcceptOrder(nav, msg);
                    break;
                case Kr67CrewOp.Open:
                    Aircraft plane = FindAircraft(server.World, msg.Aircraft);
                    if (!PilotOwns(sender, plane))
                    {
                        Reply(sender, Message(Kr67CrewOp.Refused));
                        return;
                    }
                    SweepSeats();
                    if (!seats.TryGetValue(msg.Aircraft, out Seat opened))
                    {
                        opened = new Seat { Aircraft = plane, Pilot = sender };
                        seats.Add(msg.Aircraft, opened);
                    }
                    Reply(sender, Message(Kr67CrewOp.PilotSeat, msg.Aircraft, opened.Lease));
                    break;
                case Kr67CrewOp.Close:
                    if (seats.TryGetValue(msg.Aircraft, out Seat closing) && closing.Pilot == sender) Close(msg.Aircraft, closing);
                    break;
                case Kr67CrewOp.List:
                    SweepSeats();
                    foreach (var entry in seats)
                        if (entry.Value.Guest == null && CanBoard(sender, entry.Value))
                            Reply(sender, Message(Kr67CrewOp.Available, entry.Key));
                    Reply(sender, Message(Kr67CrewOp.Listed));
                    break;
                case Kr67CrewOp.Join:
                    SweepSeats();
                    if (!seats.TryGetValue(msg.Aircraft, out Seat boarding) || boarding.Guest != null ||
                        crewQueue.ContainsKey(sender) || seats.Values.Any(seat => seat.Guest == sender) || !CanBoard(sender, boarding))
                    {
                        Reply(sender, Message(Kr67CrewOp.Refused, msg.Aircraft));
                        return;
                    }
                    GrantSeat(msg.Aircraft, boarding, sender);
                    break;
                case Kr67CrewOp.Leave:
                    if (seats.TryGetValue(msg.Aircraft, out Seat leaving) && leaving.Guest == sender && leaving.Lease == msg.Lease)
                        ReleaseGuest(msg.Aircraft, leaving);
                    break;
                case Kr67CrewOp.EjectRear:
                    if (seats.TryGetValue(msg.Aircraft, out Seat ejecting) && ejecting.Guest == sender &&
                        ejecting.Lease == msg.Lease && CanBoard(sender, ejecting))
                        EjectRearSeat(ejecting.Aircraft, player);
                    break;
                case Kr67CrewOp.RequestAction:
                    if (!seats.TryGetValue(msg.Aircraft, out Seat usingSeat) || usingSeat.Guest != sender ||
                        msg.Lease != usingSeat.Lease || !CanBoard(sender, usingSeat) ||
                        !Enum.IsDefined(typeof(Kr67WsoAction), msg.Action)) return;
                    var action = (Kr67WsoAction)msg.Action;
                    float now = Time.unscaledTime;
                    if (action == Kr67WsoAction.JammerOn)
                    {
                        if (now < usingSeat.NextJammer) return;
                        usingSeat.NextJammer = now + .25f;
                    }
                    else if (action != Kr67WsoAction.JammerOff && !usingSeat.TryCommand(action, now)) return;
                    if (usingSeat.Ai != null)
                    {
                        var aircraft = usingSeat.Aircraft;
                        bool accepted = Kr67WsoControls.Execute(aircraft, action, msg.Target, msg.ExpectedTarget);
                        if (accepted && aircraft.weaponManager) usingSeat.Ai.WsoSelection.Capture(aircraft.weaponManager);
                        if (action != Kr67WsoAction.JammerOn || !accepted)
                            Reply(sender, Message(Kr67CrewOp.GuestActionResult, msg.Aircraft, msg.Lease, msg.Action, accepted ? 1u : 0u));
                        break;
                    }
                    msg.Operation = Kr67CrewOp.RunAction;
                    Reply(usingSeat.Pilot, msg);
                    break;
                case Kr67CrewOp.PilotActionResult:
                    if (seats.TryGetValue(msg.Aircraft, out Seat responding) && responding.Pilot == sender &&
                        responding.Guest != null && responding.Lease == msg.Lease && CanBoard(responding.Guest, responding))
                    {
                        msg.Operation = Kr67CrewOp.GuestActionResult;
                        Reply(responding.Guest, msg);
                    }
                    break;
                case Kr67CrewOp.QuickMatch:
                case Kr67CrewOp.Invite:
                case Kr67CrewOp.Accept:
                case Kr67CrewOp.Decline:
                    HandleCrewChoice(sender, player, msg);
                    break;
                case Kr67CrewOp.RequestAiPilot:
                    ReserveAiPilot(sender, player, msg);
                    break;
                case Kr67CrewOp.QueueCrew:
                    EnqueueCrew(sender, player, msg);
                    break;
                case Kr67CrewOp.CancelQueue:
                    if (crewQueue.TryGetValue(sender, out CrewQueueEntry leavingQueue) && leavingQueue.Request == msg.Lease)
                    {
                        DropQueueEntry(leavingQueue, CrewQueueReason.None);
                        SweepCrewQueue();
                    }
                    break;
            }
        }

        private void GrantSeat(uint aircraftId, Seat seat, INetworkPlayer guest, uint queueRequest = 0)
        {
            seat.Plan.Clear();
            seat.NavCount = 0;
            seat.Guest = guest;
            seat.NextFuel = 0;
            if (++nextLease == 0) ++nextLease;
            seat.Lease = nextLease;
            if (seat.Pilot != null && PlayerFor(guest, out var operatorPlayer))
                Reply(seat.Pilot, Message(Kr67CrewOp.PilotSeat, aircraftId, seat.Lease, target: operatorPlayer.NetId));
            // Cold Front only sends radar toggles to current observers. Give a
            // newly seated WSO the server state without issuing a pilot command.
            seat.LastRadar = Kr67WsoControls.ReadRadar(seat.Aircraft);
            var grant = Message(Kr67CrewOp.GuestSeat, aircraftId, seat.Lease, (byte)seat.LastRadar, queueRequest);
            grant.ExpectedTarget = seat.Ai != null ? 1u : 0u;
            Reply(guest, grant);
        }

        private void OnClientMessage(INetworkPlayer sender, KR67CrewOpsPacket msg)
        {
            if (sender != host || !Connected(sender)) return;
            switch (msg.Operation)
            {
                case Kr67CrewOp.FuelSample:
                    if (guestLease != 0 && msg.Aircraft == guestAircraft && msg.Lease == guestLease &&
                        msg.Target <= 100000000 && msg.ExpectedTarget <= 1000000)
                    {
                        rearKg = msg.Target / 1000f;
                        rearFraction = msg.ExpectedTarget / 1000000f;
                        fuelExpires = Time.unscaledTime + 3f;
                    }
                    break;
                case Kr67CrewOp.NavUpdate:
                    if (msg.Lease != 0 && msg.Lease == guestLease && msg.Aircraft == guestAircraft)
                        ReceiveNav(rearRoute, msg);
                    else if (msg.Lease != 0 && msg.Lease == pilotLease && msg.Aircraft == pilotAircraft)
                        ReceiveNav(pilotRoute, msg);
                    break;
                case Kr67CrewOp.Available:
                    if (msg.Aircraft != 0) available.Add(msg.Aircraft);
                    break;
                case Kr67CrewOp.Listed:
                    waitingUntil = 0;
                    notice = available.Count == 0 ? "No rear seats open for your team." : null;
                    break;
                case Kr67CrewOp.PilotSeat:
                    if (pilotAircraft != msg.Aircraft || pilotLease != msg.Lease)
                    {
                        pilotRoute.Clear();
                        var previous = ClientAircraft(pilotAircraft);
                        if (previous) Kr67WsoControls.Release(previous);
                    }
                    pilotAircraft = msg.Aircraft;
                    pilotLease = msg.Lease;
                    nextPilotFuel = 0;
                    operatorId = msg.Target;
                    pilotSeatOpen = true;
                    waitingUntil = 0;
                    notice = msg.Lease == 0 ? "Rear seat open to your team." : "WSO aboard.";
                    break;
                case Kr67CrewOp.RadarChanged:
                    if (guestLease != 0 && msg.Aircraft == guestAircraft && msg.Lease == guestLease)
                        ReceiveRadar(ClientAircraft(guestAircraft), msg.Action);
                    break;
                case Kr67CrewOp.GuestSeat:
                    if (msg.Target != 0 && pendingQueuedBoard != msg.Target)
                    {
                        Send(Kr67CrewOp.Leave, msg.Aircraft, msg.Lease);
                        return;
                    }
                    pendingQueuedBoard = 0;
                    queueReplyDeadline = 0;
                    if (msg.Aircraft != 0 && msg.Lease != 0 && guestAircraft == 0)
                    {
                        guestAircraft = msg.Aircraft;
                        guestLease = msg.Lease;
                        fuelExpires = 0;
                        rearRoute.Clear();
                        rearHasAi = msg.ExpectedTarget == 1;
                        guestBoarding = true;
                        available.Clear();
                        waitingUntil = 0;
                        guestRadar = (RadarMode)msg.Action;
                        StartCoroutine(BoardRearSeat(msg.Aircraft, msg.Lease));
                    }
                    break;
                case Kr67CrewOp.CrewList:
                case Kr67CrewOp.Candidate:
                    ReceiveRoster(msg);
                    break;
                case Kr67CrewOp.QueueState:
                    ApplyQueueState(msg);
                    break;
                case Kr67CrewOp.RearEjectionCanopy:
                    Aircraft plane = ClientAircraft(msg.Aircraft);
                    if (Tandem(plane) && !plane.IsServer) OpenRearEjectionCanopy(plane, msg.Action == 1);
                    break;
                case Kr67CrewOp.CrewLoss:
                    ReceiveCrewLoss(msg);
                    break;
                case Kr67CrewOp.CrewKill:
                    pendingCrewKill = msg;
                    break;
                case Kr67CrewOp.CrewEjected:
                    ReceiveCrewEjection(msg);
                    break;
                case Kr67CrewOp.Closed:
                    if (msg.Aircraft == guestAircraft && msg.Lease == guestLease) ClearGuest();
                    if (msg.Aircraft == pilotAircraft && msg.Lease == pilotLease)
                        ClearPilot();
                    available.Remove(msg.Aircraft);
                    waitingUntil = 0;
                    notice = "Rear seat closed.";
                    break;
                case Kr67CrewOp.Refused:
                    available.Remove(msg.Aircraft);
                    waitingUntil = 0;
                    notice = "Rear seat unavailable or permission denied.";
                    break;
                case Kr67CrewOp.RunAction:
                    if (!pilotSeatOpen || msg.Lease == 0 || msg.Lease != pilotLease || msg.Aircraft != pilotAircraft ||
                        !GameManager.GetLocalPlayer(out Player pilot) || !pilot.Aircraft ||
                        pilot.Aircraft.NetId != msg.Aircraft || !LiveSeat(pilot.Aircraft) || !pilot.Aircraft.LocalSim) return;
                    var action = (Kr67WsoAction)msg.Action;
                    bool accepted = Kr67WsoControls.Execute(pilot.Aircraft, action, msg.Target, msg.ExpectedTarget);
                    if (action != Kr67WsoAction.JammerOn || !accepted)
                        Send(Kr67CrewOp.PilotActionResult, msg.Aircraft, msg.Lease, msg.Action, accepted ? 1u : 0u);
                    break;
                case Kr67CrewOp.GuestActionResult:
                    if (msg.Aircraft != guestAircraft || msg.Lease != guestLease) return;
                    if ((Kr67WsoAction)msg.Action == Kr67WsoAction.JammerOn && msg.Target == 0)
                        jammerRequested = false;
                    notice = msg.Target != 0 ? "Command sent to aircraft." : "Command blocked by aircraft systems.";
                    break;
            }
        }

        private IEnumerator BoardRearSeat(uint aircraftId, uint lease)
        {
            float deadline = Time.unscaledTime + 3f;
            while (guestAircraft == aircraftId && guestLease == lease && !ClientAircraft(aircraftId) &&
                Time.unscaledTime < deadline) yield return null;
            if (guestAircraft != aircraftId || guestLease != lease) yield break;
            var replica = ClientAircraft(aircraftId);
            if (!LiveSeat(replica))
            {
                Leave();
                notice = "The aircraft is no longer available.";
                yield break;
            }
            ReceiveRadar(replica, (byte)guestRadar);
            // The stock selector destroys its preview and restores camera settings at frame end.
            Airbase returnBase = Kr67CrewSelector.HideForBoarding();
            if (returnBase) yield return null;
            deadline = Time.unscaledTime + 3f;
            while (guestAircraft == aircraftId && guestLease == lease)
            {
                var aircraft = ClientAircraft(aircraftId);
                if (!GameManager.GetLocalPlayer(out Player wso) || wso.Aircraft || !LiveSeat(aircraft)) break;
                if (Kr67WsoView.Enter(aircraft))
                {
                    guestBoarding = false;
                    notice = "WSO aboard.";
                    SetWindow(false);
                    yield break;
                }
                if (Time.unscaledTime >= deadline) break;
                yield return null;
            }
            if (guestAircraft != aircraftId || guestLease != lease) yield break;
            Leave();
            notice = "Could not enter the rear view.";
            queueStatus = notice;
            if (returnBase && !returnBase.UnitDestroyed() && GameplayUI.i &&
                GameManager.GetLocalPlayer(out Player local) && !local.Aircraft && local.HQ == returnBase.CurrentHQ)
            {
                GameplayUI.i.SelectAirbase(returnBase);
                GameplayUI.i.SelectAircraft();
            }
            else SetWindow(true);
        }

        private void Update()
        {
            if (!NetworkManagerNuclearOption.IsLoaded) return;
            var manager = NetworkManagerNuclearOption.i;
            var server = manager ? manager.Server : null;
            var client = manager ? manager.Client : null;
            if (server != null && server.Active && server.MessageHandler != null && server.MessageHandler != serverHandler)
            {
                foreach (var existing in seats.Values) existing.Ai?.EndControl();
                if (GameManager.gameState == GameState.Multiplayer) aiSorties.Clear();
                seats.Clear();
                crewQueue.Clear();
                rosterDirty = false;
                serverHandler = server.MessageHandler;
                serverHandler.RegisterHandler<KR67CrewOpsPacket>(OnServerMessage, allowUnauthenticated: false);
            }
            if (client != null && client.IsConnected && client.MessageHandler != null && client.MessageHandler != clientHandler)
            {
                crewLosses.Clear();
                pendingCrewKill = default;
                clientHandler = client.MessageHandler;
                clientHandler.RegisterHandler<KR67CrewOpsPacket>(OnClientMessage, allowUnauthenticated: false);
            }
            INetworkPlayer currentHost = client != null && client.IsConnected ? client.Player : null;
            if (host != currentHost)
            {
                ClearGuest();
                ClearPilot();
                crewLosses.Clear();
                pendingCrewKill = default;
                available.Clear();
                ClearLocalQueue();
                waitingUntil = 0;
                notice = null;
                host = currentHost;
                if (currentHost == null) advertisedHost = null;
                SetWindow(false);
            }
            if (server == null || !server.Active)
            {
                foreach (var existing in seats.Values) existing.Ai?.EndControl();
                if (GameManager.gameState == GameState.Multiplayer) aiSorties.Clear();
                seats.Clear();
                crewQueue.Clear();
                rosterDirty = false;
            }
            else if (Time.unscaledTime >= nextSweep && (seats.Count > 0 || crewQueue.Count > 0 || aiSorties.Count > 0))
            {
                nextSweep = Time.unscaledTime + .2f;
                foreach (var lost in aiSorties.Keys.Where(a => !a).ToArray()) aiSorties.Remove(lost);
                SweepSeats();
                SweepCrewQueue();
            }
            if (guestAircraft != 0 && !guestBoarding && (!LiveSeat(WsoAircraft) ||
                GameManager.GetLocalPlayer(out Player local) && local.Aircraft ||
                !Kr67WsoView.KeepSeat(WsoAircraft))) Leave();
            if (jammerRequested && Time.unscaledTime >= nextJammer)
            {
                nextJammer = Time.unscaledTime + .45f;
                RequestAction(Kr67WsoAction.JammerOn);
            }
            if (waitingUntil != 0f && Time.unscaledTime >= waitingUntil)
            {
                waitingUntil = 0f;
                notice = "No reply. Check that the lobby host also has KR-67 Multicrew.";
            }
            SendPilotFuel();
            UpdateLocalQueue();
            UpdateSinglePlayerWso();
            UpdateNavigation();
            ReadRearEjectionInput();
            bool windowAvailable = SinglePlayerWsoAircraft || GameManager.gameState == GameState.Multiplayer && CrewHostReady;
            if (windowAvailable && Application.isFocused && !global::NuclearOption.MissionEditorScripts.InputFieldChecker.InsideInputField && !GameplayUI.GameIsPaused && Input.GetKeyDown(windowKey.Value))
                SetWindow(!windowOpen);
            else if (windowOpen && !windowAvailable) SetWindow(false);
        }

        private void SetWindow(bool open)
        {
            if (windowOpen == open) return;
            windowOpen = open;
            if (open)
            {
                Kr67WsoView.ReleasePointer();
                previousCursorLock = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisible;
            }
        }

        private void OnDestroy()
        {
            navigation.Dispose();
            SetWindow(false);
            if (SinglePlayerWsoAircraft) LeaveSinglePlayerWso();
            ClearGuest();
            ClearPilot();
            ClearLocalQueue();
            if (Instance == this) Instance = null;
            if (ReferenceEquals(AppDomain.CurrentDomain.GetData(ServiceKey), this))
                AppDomain.CurrentDomain.SetData(ServiceKey, null);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Instance == this) Kr67WsoView.ReleasePointer();
        }

        private void OnGUI()
        {
            if (Instance == this) Kr67WsoView.DrawPointer();
            if (!windowOpen || (!SinglePlayerWsoAircraft && (GameManager.gameState != GameState.Multiplayer || !CrewHostReady))) return;
            window = GUILayout.Window(0x6767C, window, DrawWindow, "KR-67 / MULTICREW");
        }

        private void DrawWindow(int id)
        {
            if (GameManager.GetLocalPlayer(out Player player) && Tandem(player.Aircraft))
            {
                GUILayout.Label(pilotLease != 0 ? "Pilot · WSO " + CrewName(operatorId) : "Pilot");
                GUILayout.Label("Opening the rear seat delegates weapon systems to a teammate.");
                if (GUILayout.Button(pilotSeatOpen ? "Close rear seat" : "Open rear seat")) SetSeatOpen(!pilotSeatOpen);
            }
            else if (WsoAircraft)
            {
                GUILayout.Label("WSO · Pilot " + (WsoAircraft.Player ? CrewName(WsoAircraft.Player.NetId) : "AI"));
                DrawControls(WsoAircraft);
                if (GUILayout.Button("Focus MFDs")) SetWindow(false);
                if (GUILayout.Button("Eject")) RequestRearEjection();
                if (GUILayout.Button("Leave aircraft"))
                {
                    if (SinglePlayerWsoAircraft) LeaveSinglePlayerWso();
                    else Leave();
                }
            }
            else if (!player || !player.Aircraft)
            {
                if (GUILayout.Button("Find a rear seat")) RequestSeats();
                seatScroll = GUILayout.BeginScrollView(seatScroll, GUILayout.MaxHeight(170f));
                foreach (uint aircraftId in available.OrderBy(value => value))
                {
                    Aircraft plane = ClientAircraft(aircraftId);
                    if (plane && plane.Player && GUILayout.Button("Join " + CrewName(plane.Player.NetId) + " · " + plane.definition.code))
                        Join(aircraftId);
                }
                GUILayout.EndScrollView();
            }
            else GUILayout.Label("Leave your current aircraft to use a rear seat.");
            if (notice != null) GUILayout.Label(notice);
            if (GUILayout.Button("Close menu · " + windowKey.Value)) SetWindow(false);
            GUI.DragWindow(new Rect(0, 0, window.width, 24f));
        }

        private void DrawControls(Aircraft plane)
        {
            if (!plane.weaponManager || plane.weaponStations == null)
            {
                GUILayout.Label("Aircraft systems are loading.");
                return;
            }
            GUILayout.BeginHorizontal();
            ActionButton("Flares", Kr67WsoAction.Flare, Kr67WsoControls.CanUseCountermeasure(plane, Kr67WsoAction.Flare));
            ActionButton("Chaff", Kr67WsoAction.Chaff, Kr67WsoControls.CanUseCountermeasure(plane, Kr67WsoAction.Chaff));
            var mode = RearRadar(plane);
            ActionButton("Radar · " + Kr67WsoControls.RadarLabel(plane), Kr67WsoAction.ToggleRadar,
                mode == RadarMode.On || mode == RadarMode.Standby);
            bool buttons = GUI.enabled;
            GUI.enabled = buttons && (jammerRequested || Kr67WsoControls.CanUseCountermeasure(plane, Kr67WsoAction.JammerOn));
            if (GUILayout.Button(jammerRequested ? "Stop jamming" : "Start jamming"))
                ToggleJammer();
            GUI.enabled = buttons;
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            var current = plane.weaponManager.currentWeaponStation;
            GUILayout.Label("Stores");
            stationScroll = GUILayout.BeginScrollView(stationScroll, GUILayout.Height(88f));
            foreach (var station in plane.weaponStations.Where(Kr67WsoControls.CanSelectStation))
            {
                string label = $"{(station == current ? "▶ " : "")}{station.WeaponInfo.shortName}  ×{station.GetAmmoLoaded()}";
                if (GUILayout.Button(label)) RequestAction(Kr67WsoAction.SelectStation, (uint)station.Number);
            }
            GUILayout.EndScrollView();
            bool canRelease = Kr67WsoControls.CanSelectStation(current);
            ActionButton("Release selected store", Kr67WsoAction.Fire, canRelease, canRelease ? (uint)current.Number : 0);

            GUILayout.Space(6f);
            GUILayout.Label("Native sensor tracks");
            targetScroll = GUILayout.BeginScrollView(targetScroll, GUILayout.Height(98f));
            if (Event.current.type == EventType.Layout)
                contacts = Kr67WsoControls.Targets(plane).Distinct()
                    .OrderBy(target => (target.transform.position - plane.transform.position).sqrMagnitude)
                    .ThenBy(target => target.NetId).ToArray();
            if (contacts.Length == 0) GUILayout.Label("No selectable tracks.");
            var selectedTargets = plane.weaponManager.GetTargetList();
            bool sharedCrew = !SinglePlayerWsoAircraft;
            foreach (Unit target in contacts)
            {
                string name = target && target.definition ? target.definition.unitName : "Track lost";
                if (target && (sharedCrew ? target.NetId == guestDesignatedTarget : selectedTargets.Contains(target))) name = "▶ " + name;
                if (GUILayout.Button(name) && target) RequestAction(Kr67WsoAction.SelectTarget, target.NetId);
            }
            GUILayout.EndScrollView();
            ActionButton("Clear target", Kr67WsoAction.ClearTarget, sharedCrew ? guestDesignatedTarget != 0 : selectedTargets.Count > 0);
        }

        private void ActionButton(string label, Kr67WsoAction action, bool available, uint argument = 0)
        {
            bool previous = GUI.enabled;
            GUI.enabled = previous && available;
            if (GUILayout.Button(label)) RequestAction(action, argument);
            GUI.enabled = previous;
        }
    }
}

