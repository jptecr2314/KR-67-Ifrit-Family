// Adapted from FS-20 Vortex Family. See LICENSE-FS20EX.txt.
using System;
using System.Linq;
using Mirage;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Japensou.NuclearOption.Kr67Family.Unmanned
{
    public sealed class Kr67UUnmanned : MonoBehaviour
    {
        internal readonly IncidenceObserver PitchIncidence = new IncidenceObserver();
        private Aircraft aircraft;
        private bool exitQueued;
        private bool released;
        private float nextStructuralCheck;

        private void Awake() => aircraft = GetComponent<Aircraft>();

        internal void QueueAiExit()
        {
            if (released || !aircraft.IsServer || aircraft.disabled || aircraft.pilots == null || aircraft.pilots.Length == 0) return;
            var pilot = aircraft.pilots[0];
            if (!IsAutonomous(pilot)) return;
            if (pilot.currentState is AIPilotCombatModes || pilot.currentState is AIPilotTaxiState ||
                pilot.currentState is AIPilotTakeoffState || pilot.currentState is AIPilotLandingState ||
                pilot.currentState is AIPilotShortLandingState)
                exitQueued = true;
        }

        private bool IsAutonomous(Pilot pilot) =>
            pilot && !aircraft.Player && !pilot.player && !pilot.playerControlled &&
            !(pilot.currentState is PilotPlayerState);

        private void FixedUpdate()
        {
            // Read the authoritative disabled bit directly. Its SyncVar hook
            // runs in the host/client path, but not on a dedicated server.
            if (released || !aircraft.IsServer || aircraft.pilots == null || aircraft.pilots.Length == 0) return;
            bool requested = exitQueued;
            exitQueued = false;
            if (!requested && !aircraft.disabled && Time.fixedTime < nextStructuralCheck) return;
            nextStructuralCheck = Time.fixedTime + .25f;
            var pilot = aircraft.pilots[0];
            if (!IsAutonomous(pilot) || (!requested && pilot.currentState == null)) return;

            // Reuse the native fighter's breakup threshold. A drone need not
            // wait for the minimum ejection altitude or a complete stop.
            bool breakup = !aircraft.disabled && aircraft.partDamageTracker != null &&
                aircraft.partDamageTracker.GetDetachedRatio() > .12f;
            if (!requested && !aircraft.disabled && !breakup) return;

            released = true;
            bool recover = !aircraft.disabled && !breakup && Kr67UFlightControl.CanRecoverOnGround(aircraft);
            pilot.SwitchState(null);
            // The native state releases the pilot job without spawning a seat.
            pilot.SetEjected();
            var inputs = aircraft.GetInputs();
            inputs.pitch = inputs.roll = inputs.yaw = inputs.customAxis1 = 0f;
            inputs.throttle = -1f;
            inputs.brake = recover ? 1f : 0f;
            aircraft.FilterInputs();

            if (aircraft.disabled) return; // Native damage already did the bookkeeping.
            if (recover)
                aircraft.ReturnToInventory();
            else
            {
                if (aircraft.unitState < Unit.UnitState.Abandoned)
                    aircraft.ChangeUnitState(Unit.UnitState.Abandoned);
                aircraft.DisableUnit();
            }
        }
    }
    internal sealed class IncidenceObserver
    {
        const float ObservationSeconds = .12f;
        bool sampled;
        float pitchRateUp;
        float pathRateUp;
        float rollTransport;

        internal void Reset()
        {
            sampled = false;
        }

        internal float ObserveIncidence(Vector3 flow, Vector3 acceleration, Vector3 rates,
            float alpha, float maxAlpha, float dt)
        {
            // Subtract the body-axis transport terms from dv/dt. During rolling
            // flight, a sideways flow component also changes the longitudinal AoA.
            float denominator = Mathf.Max(900f, flow.y * flow.y + flow.z * flow.z);
            float measuredPath = (flow.z * acceleration.y - flow.y * acceleration.z) / denominator;
            float measuredTransport = -flow.x * (flow.z * rates.z + flow.y * rates.y) / denominator;
            float weight = sampled ? 1f - Mathf.Exp(-dt / ObservationSeconds) : 1f;
            pitchRateUp = Mathf.Lerp(pitchRateUp, -rates.x, weight);
            pathRateUp = Mathf.Lerp(pathRateUp, measuredPath, weight);
            rollTransport = Mathf.Lerp(rollTransport, measuredTransport, weight);
            sampled = true;
            float incidenceRate = pitchRateUp - pathRateUp - rollTransport;
            // Dampen fast body motion separately. Keeping it out of the path
            // estimate avoids feeding that motion back into the AoA reference.
            float fastPitchRate = -rates.x - pitchRateUp;
            // A rapid body-axis projection change is useful to predict incidence.
            // Grant limited pitch feed-forward for it while the wing is rolling.
            return pathRateUp + .20f * rollTransport + .95f * (maxAlpha - alpha) * Mathf.Deg2Rad -
                .25f * incidenceRate - .30f * fastPitchRate;
        }
    }
}
