using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal sealed class Kr67RearEjection : MonoBehaviour
    {
        private static readonly WaitForFixedUpdate PhysicsStep = new WaitForFixedUpdate();
        private const float CanopyClearance = 1.05f;
        private const float ModuleClearance = 2.35f;
        private static readonly Vector3 ModuleOrigin = new Vector3(0f, .72f, 5.54f);

        internal static Kr67RearEjection For(Aircraft aircraft) =>
            aircraft.GetComponent<Kr67RearEjection>() ?? aircraft.gameObject.AddComponent<Kr67RearEjection>();

        internal Kr67WsoDisplay Display { get; set; }
        internal bool Started { get; private set; }
        internal bool ModuleReleased { get; private set; }
        internal bool SeatPathClear { get; private set; }
        internal bool CanopyCleared { get; private set; }
        internal bool ModuleCleared { get; private set; }
        internal float CanopyClearTime { get; private set; }
        internal float ModuleReleaseTime { get; private set; }
        internal float SeatPathClearTime { get; private set; }
        private bool rearRequested, frontRequested;
        private int dispatchingSeat = -1;

        internal void Begin(Canopy[] canopies)
        {
            if (Started) return;
            Started = true;
            var lids = canopies.Where(canopy => canopy && canopy.ejectionTransform)
                .Select(canopy => (canopy.ejectionTransform, transform.InverseTransformPoint(canopy.ejectionTransform.position)))
                .Distinct().ToArray();
            foreach (var canopy in canopies)
                if (canopy) canopy.Eject();
            StartCoroutine(ClearPath(lids));
        }

        private IEnumerator ClearPath((Transform lid, Vector3 origin)[] lids)
        {
            yield return PhysicsStep;
            while (!LidsAreClear())
                yield return PhysicsStep;
            CanopyCleared = true;
            CanopyClearTime = Time.fixedTime;

            var display = Display;
            bool borrowed = display == null;
            if (borrowed) display = Kr67WsoDisplay.Create(GetComponent<Aircraft>(), live: false);
            var module = display?.Release();
            if (borrowed) display?.Dispose();
            if (!module) yield break;
            ModuleReleased = true;
            ModuleReleaseTime = Time.fixedTime;
            do { yield return PhysicsStep; }
            while (module && transform.InverseTransformPoint(module.worldCenterOfMass).y - ModuleOrigin.y < ModuleClearance);
            // The debris is destroyed after its lifetime ends and cannot still obstruct the rail.
            ModuleCleared = true;
            SeatPathClearTime = Time.fixedTime;
            SeatPathClear = true;
            if (rearRequested || frontRequested) StartCoroutine(SpawnWhenClear(GetComponent<Aircraft>()));

            bool LidsAreClear() => lids.All(lid => !lid.lid || (!lid.lid.IsChildOf(transform) &&
                (transform.InverseTransformPoint(lid.lid.position) - lid.origin).magnitude >= CanopyClearance));
        }

        internal bool DeferSeat(int index)
        {
            if (dispatchingSeat == index || index == 1 && SeatPathClear ||
                index == 0 && SeatPathClear && !rearRequested && !frontRequested)
                return false;
            if (index == 0) frontRequested = true;
            else rearRequested = true;
            return true;
        }

        private IEnumerator SpawnWhenClear(Aircraft aircraft)
        {
            if (rearRequested) Spawn(1);
            rearRequested = false;
            if (frontRequested)
            {
                yield return new WaitForSeconds(.5f);
                Spawn(0);
                frontRequested = false;
            }

            void Spawn(int index)
            {
                if (aircraft && aircraft.IsServer && aircraft.pilots[index] &&
                    !aircraft.pilots[index].dead && !aircraft.pilots[index].ejected)
                {
                    dispatchingSeat = index;
                    try { aircraft.SpawnEjectingPilot(new PilotIndex(index)); }
                    finally { dispatchingSeat = -1; }
                }
            }
        }
    }

    internal sealed class Kr67RearSeatPose : MonoBehaviour
    {
        private static readonly string[] SeatedJoints =
        {
            "pelvis", "chest", "neck", "head",
            "upperarm_L", "forearm_L", "hand_L", "upperarm_R", "forearm_R", "hand_R",
            "thigh_L", "shin_L", "foot_L", "thigh_R", "shin_R", "foot_R"
        };
        private readonly List<(Transform bone, Quaternion rotation)> seated = new List<(Transform, Quaternion)>();
        private EjectionSeat seat;

        internal void Bind(EjectionSeat rail, Pilot seatedPilot, PilotDismounted escape)
        {
            seat = rail;
            var source = Skeleton(seatedPilot);
            var target = Skeleton(escape);
            foreach (string joint in SeatedJoints)
            {
                if (source.TryGetValue(joint, out var from) && target.TryGetValue(joint, out var to))
                    seated.Add((to, from.localRotation));
            }
            HoldSeatedPose();
        }

        private static Dictionary<string, Transform> Skeleton(Component actor) =>
            actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .SelectMany(mesh => mesh.bones)
                .Where(bone => bone && SeatedJoints.Contains(bone.name))
                .GroupBy(bone => bone.name)
                .ToDictionary(joint => joint.Key, joint => joint.First());

        private void LateUpdate()
        {
            if (seat && seat.IsOnEjectionRail) HoldSeatedPose();
            else Destroy(this);
        }

        private void HoldSeatedPose()
        {
            foreach (var joint in seated)
                if (joint.bone) joint.bone.localRotation = joint.rotation;
        }
    }
}
