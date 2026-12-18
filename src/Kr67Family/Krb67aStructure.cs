using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Japensou.NuclearOption.Kr67Family
{
    internal static class Krb67aStructure
    {
        private static readonly AccessTools.FieldRef<LandingGear,float> Spring =
            AccessTools.FieldRefAccess<LandingGear,float>("springRate");
        private static readonly AccessTools.FieldRef<LandingGear,float> Damper =
            AccessTools.FieldRefAccess<LandingGear,float>("dampingRate");
        private static readonly AccessTools.FieldRef<AeroPart,PartJoint[]> Joints =
            AccessTools.FieldRefAccess<AeroPart,PartJoint[]>("joints");
        private static readonly AccessTools.FieldRef<UnitPart,float> BaseMass =
            AccessTools.FieldRefAccess<UnitPart,float>("baseMass");

        internal static void Configure(Aircraft aircraft, Hardpoint[] stockStations, float loadLimit)
        {
            var main = aircraft.GetComponentsInChildren<LandingGear>(true)
                .Where(gear=>gear.name=="gear_L_sprung" || gear.name=="gear_R_sprung").ToArray();
            if (main.Length != 2) throw new InvalidOperationException("KRB-67A: both native main struts are required.");
            foreach (var gear in main)
            {
                // Hold the full-fuel/16-bomb hangar load around 0.26 m of
                // compression while retaining the native 0.70 m limit.
                float stockRate=Spring(gear);
                float tunedRate=Mathf.Max(stockRate,610000f);
                Damper(gear) *= Mathf.Sqrt(tunedRate / stockRate);
                Spring(gear) = tunedRate;
            }

            var bomb = Encyclopedia.WeaponLookup["bomb_500_double"];
            var previous = stockStations.Select(p=>(point:p,mass:MountMass(bomb))).ToArray();
            var points = aircraft.weaponManager.hardpointSets.Where(set=>set.name.StartsWith("Wing Pylons",StringComparison.Ordinal) || set.name=="Wingtip Rails")
                .SelectMany(set=>set.hardpoints.Select(p=>(point:p,mass:set.weaponOptions.Where(mount=>mount).Select(MountMass).DefaultIfEmpty().Max()))).ToArray();
            var parts = aircraft.GetComponentsInChildren<AeroPart>(true);
            string[] names = { "wingtip_", "wing2_", "wing1_", "gearbay_" };
            var branches = names.SelectMany(name=>new[] { name+"L",name+"R" }).Select(name=>parts.Single(p=>p.name==name)).ToArray();
            // Mass of the larger delta panels and their reinforced structure, per side.
            foreach (var (name, addedMass) in new[] { ("wingRoot_",140f), ("wing1_",160f), ("wing2_",110f), ("wingtip_",40f) })
                foreach (string side in new[] { "L", "R" })
                {
                    var part = parts.Single(item=>item.name==name+side);
                    part.mass += addedMass;
                    BaseMass(part) = part.mass;
                }
            // The native game multiplies the recorded joint values by ten
            // when it creates the physical constraint. It also weakens them
            // again on damage; only the undamaged design values change here.
            float loadScale=9.81f*Mathf.Max(1f,loadLimit)*1.25f/10f;
            int revised=0;
            foreach (var owner in parts)
            {
                var native = Joints(owner);
                if (native == null || native.Length == 0) continue;
                var replacement = (PartJoint[])native.Clone();
                for (int i=0;i<native.Length;i++)
                {
                    var joint=native[i];
                    if (joint==null || !joint.connectedPart || joint.breakForce<=0 || joint.breakTorque<=0 ||
                        float.IsInfinity(joint.breakForce) || float.IsInfinity(joint.breakTorque)) continue;
                    var branch=branches.FirstOrDefault(b=>Belongs(owner,b) != Belongs(joint.connectedPart,b));
                    if (!branch) continue;
                    Vector3 anchor = joint.anchor ? joint.anchor.position : branch.transform.position;
                    var oldLoad = Supported(previous,branch,anchor);
                    var newLoad = Supported(points,branch,anchor);
                    float force = Mathf.Max(0, newLoad.mass-oldLoad.mass)*loadScale;
                    float torque = Mathf.Max(0, newLoad.moment-oldLoad.moment)*loadScale;
                    if (force<=0 && torque<=0) continue;
                    replacement[i] = new PartJoint { connectedPart=joint.connectedPart,tensor=joint.tensor,
                        solverIterations=joint.solverIterations,anchor=joint.anchor,breakSound=joint.breakSound,
                        breakForce=joint.breakForce+force,breakTorque=joint.breakTorque+torque };
                    revised++;
                }
                Joints(owner)=replacement;
            }
            if (revised==0) throw new InvalidOperationException("KRB-67A: none of the loaded wing branches matched a native joint.");
        }

        private static bool Belongs(UnitPart part,AeroPart branch) => part && (part==branch || part.transform.IsChildOf(branch.transform));
        private static float MountMass(WeaponMount mount) => Mathf.Max(mount.mass,
            mount.emptyMass+(mount.info ? mount.info.massPerRound*mount.ammo : 0));

        private static (float mass,float moment) Supported(IEnumerable<(Hardpoint point,float mass)> points,AeroPart branch,Vector3 anchor)
        {
            float mass=0,moment=0;
            foreach (var entry in points)
            {
                if (!Belongs(entry.point.part,branch)) continue;
                mass+=entry.mass;
                moment+=entry.mass*Vector3.ProjectOnPlane(entry.point.transform.position-anchor,Vector3.up).magnitude;
            }
            return (mass,moment);
        }
    }
}
