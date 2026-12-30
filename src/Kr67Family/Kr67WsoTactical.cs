using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace JpT.NuclearOption.Kr67Family
{
    internal sealed partial class Kr67WsoDisplay
    {
        private static readonly AccessTools.FieldRef<Radar, float> HalfCone =
            AccessTools.FieldRefAccess<Radar, float>("radarCone");
        private static readonly AccessTools.FieldRef<NavLights, bool> LightsOn =
            AccessTools.FieldRefAccess<NavLights, bool>("isOn");
        private const RearMfdCanvas.Align Center = RearMfdCanvas.Align.Center;
        private const RearMfdCanvas.Align Right = RearMfdCanvas.Align.Right;
        private readonly List<Plot> plots = new List<Plot>(32);
        private NavLights navLights;
        private TargetDetector sensor;
        private float lastScan = float.NegativeInfinity;
        private float sectorHalf, sectorAxis;
        private bool showingSector;
        private int scale;
        private float distanceUnit;
        private string units;
        private bool metricScope;
        private Unit designated;
        private TrackingInfo designation;
        private float heading;
        private Vector3 ownVelocity;

        private readonly struct Plot
        {
            internal readonly Unit Contact;
            internal readonly Vector2 Offset;
            internal readonly bool Selected;
            internal readonly bool Fresh;
            internal Plot(Unit contact, Vector2 offset, bool selected, bool fresh)
            {
                Contact = contact;
                Offset = offset;
                Selected = selected;
                Fresh = fresh;
            }
        }

        private void Scan() => lastScan = Time.time;
        private void BindRadar(TargetDetector next)
        {
            if (ReferenceEquals(sensor, next)) return;
            if (sensor) sensor.onScan -= Scan;
            sensor = next;
            lastScan = float.NegativeInfinity;
            if (sensor) sensor.onScan += Scan;
        }

        // One snapshot for both TAC pages. Use only HQ tracks.
        private void UpdateScope()
        {
            BindRadar(aircraft.radar);
            metricScope = PlayerSettings.unitSystem == PlayerSettings.UnitSystem.Metric;
            scale = metricScope ? RangeKm[rangeIndex] : RangeNm[rangeIndex];
            distanceUnit = metricScope ? 1000f : 1852f;
            units = metricScope ? " KM" : " NM";
            heading = aircraft.transform.eulerAngles.y;
            var scanner = sensor ? sensor.GetScanPoint() : null;
            showingSector = sensor is Radar && scanner && Kr67Multicrew.RearRadar(aircraft) == Kr67WsoControls.RadarMode.On;
            if (showingSector)
            {
                float cone = HalfCone((Radar)sensor);
                sectorHalf = cone > 0 ? Mathf.Min(cone, 180f) : 180f;
                sectorAxis = Mathf.DeltaAngle(heading, scanner.eulerAngles.y);
            }

            plots.Clear();
            var selected = aircraft.weaponManager ? aircraft.weaponManager.GetTargetList() : null;
            designated = selected != null && selected.Count > 0 ? selected[0] : null;
            designation = null;
            if (!aircraft.NetworkHQ) return;
            var body = aircraft.CockpitRB();
            ownVelocity = body ? body.linearVelocity : Vector3.zero;
            var origin = aircraft.GlobalPosition();
            var yaw = Quaternion.Euler(0f, -heading, 0f);
            float range = scale * distanceUnit;
            foreach (var track in aircraft.NetworkHQ.trackingDatabase.Values)
            {
                if (!track.TryGetUnit(out var unit) || !Kr67WsoControls.CanSelectTarget(aircraft, unit)) continue;
                if (unit == designated) designation = track;
                var delta = yaw * (track.GetPosition() - origin);
                var offset = new Vector2(delta.x, -delta.z) / range;
                if (offset.sqrMagnitude <= 1f)
                    plots.Add(new Plot(unit, offset, selected != null && selected.Contains(unit), Recent(track)));
            }
        }

        // TrackingInfo.GetPosition freezes its last known fix after four seconds.
        private static bool Recent(TrackingInfo track) => Time.timeSinceLevelLoad - track.lastSpottedTime < 4f;

        private Vector2 Radial(Vector2 center, float angle, float radius)
        {
            float a = angle * Mathf.Deg2Rad;
            return center + new Vector2(Mathf.Sin(a) * canvas.UnitX, -Mathf.Cos(a)) * radius;
        }

        private void DrawTactical(int screen)
        {
            // Front TacScreen has a sparse PPI. Use its cardinal axes and the real
            // detector beam, with the operator's range control below the mode keys.
            var center=new Vector2(240,151);
            const float r=134;
            canvas.Line(center.x-r*canvas.UnitX,151,center.x+r*canvas.UnitX,151,Grid);
            canvas.Line(240,17,240,285,Grid);
            if(showingSector){
                Color32 tint=canvas.Green;
                tint.a=86;
                canvas.Sector(center,r,sectorAxis-sectorHalf,sectorAxis+sectorHalf,tint);
                if(sectorHalf<180)
                    foreach(int sign in Sides)
                        canvas.Line(center,Radial(center,sectorAxis+sign*sectorHalf,r),canvas.Dim);
                float age=(Time.time-lastScan)/.55f;
                if(age>=0 && age<1)canvas.Arc(center.x,center.y,r*age,sectorAxis-sectorHalf,sectorAxis+sectorHalf,canvas.Dim,1.5f);
            }
            for(int n=1;n<=4;n++){
                float radius=n*r/4;
                canvas.Arc(center.x,center.y,radius,0,360,n==4?Edge:Grid,n==4?1.4f:1.15f);
                if(n<4 && ClearLabel(radius,r))
                    canvas.Text(center.x+5,center.y+radius-9,49,18,Number(scale*n/4f,"0.##"),13,Edge);
            }
            var north=Radial(center,-heading,r-10);
            canvas.Text(north.x-10,north.y-10,20,20,"N",15,KeyInk,Center);
            Ownship(center,.8f);
            foreach(var plot in plots){
                var p=center+new Vector2(plot.Offset.x*canvas.UnitX,plot.Offset.y)*r;
                ContactSymbol(plot,p);
                if(plot.Selected)canvas.Arc(p.x,p.y,11,0,360,canvas.Amber,1.8f);
            }
            DrawRangeKey(RangePlus,true,rangeIndex<RangeKm.Length-1);
            DrawRangeKey(RangeMinus,false,rangeIndex>0);
            canvas.Text(7,244,86,30,scale+units,18,KeyInk,Center);
            canvas.Text(101,294,129,25,"HDG "+Bearing(heading),18,canvas.Green);
            canvas.Text(239,294,130,25,"TRK "+plots.Count.ToString("00"),18,canvas.Green,Right);
            TargetPanel(screen);
        }

        private bool ClearLabel(float radius, float rangeRadius)
        {
            foreach (var plot in plots)
                if (Mathf.Abs(plot.Offset.x * rangeRadius) < 30f && Mathf.Abs(plot.Offset.y * rangeRadius - radius) < 17f)
                    return false;
            return true;
        }

        private static readonly int[] Sides = { -1, 1 };
        private void Ownship(Vector2 at, float size)
        {
            foreach (int side in Sides)
            {
                Vector2 P(float x, float y) => at + size * new Vector2(side * x * canvas.UnitX, y);
                canvas.Line(P(0,-10), P(1.6f,-3), canvas.Green, 2f);
                canvas.Line(P(1.6f,-3), P(8,4), canvas.Green, 2f);
                canvas.Line(P(8,4), P(2,2), canvas.Green, 2f);
                canvas.Line(P(2,2), P(3,7), canvas.Green, 2f);
                canvas.Line(P(3,7), P(0,5), canvas.Green, 2f);
            }
            canvas.Line(at.x, at.y - 6 * size, at.x, at.y + 5 * size, canvas.Green, 2f);
        }

        private void ContactSymbol(Plot plot, Vector2 p)
        {
            var unit = plot.Contact;
            var color = plot.Selected ? canvas.Amber : !plot.Fresh ? canvas.Dim : unit is Missile ? canvas.Red : canvas.Green;
            float x = p.x, y = p.y, w = 5f * canvas.UnitX;
            if (!plot.Fresh) canvas.Arc(x, y, 4, 0, 360, color, 1.5f);
            else if (unit is Missile)
            {
                float bearing = unit.transform.eulerAngles.y - heading;
                var tip = Radial(p, bearing, 6);
                canvas.Line(tip, Radial(p, bearing - 145, 6), color, 2);
                canvas.Line(tip, Radial(p, bearing + 145, 6), color, 2);
            }
            else if (unit is Aircraft)
            {
                canvas.Line(x, y-5, x+w, y, color, 2);
                canvas.Line(x+w, y, x, y+5, color, 2);
                canvas.Line(x, y+5, x-w, y, color, 2);
                canvas.Line(x-w, y, x, y-5, color, 2);
            }
            else if (unit is Ship)
            {
                canvas.Line(x-w, y-2, x+w, y-2, color, 2);
                canvas.Line(x-w, y-2, x, y+4, color, 2);
                canvas.Line(x+w, y-2, x, y+4, color, 2);
            }
            else canvas.Fill(Mathf.RoundToInt(x)-2, Mathf.RoundToInt(y)-2, 5, 5, color);
            if (plot.Selected)
                canvas.Arc(x, y, 9, 0, 360, color, 1.5f);
        }

        private void TargetPanel(int screen)
        {
            canvas.Line(379, 9, 379, 320, Edge);
            canvas.Text(390, 6, 100, 27, "TAC", 22, canvas.Green);
            bool focus = focusedScreen == screen;
            canvas.Text(476, 8, 108, 23, focus ? (pageOpen ? "ACTIVE" : "SELECT") : "LIVE", 16, canvas.Dim, Right);
            canvas.Line(390, 36, 584, 36, canvas.Dim);
            bool valid = designation != null && designated;
            canvas.Text(390, 41, 195, 27, valid ? designated.unitName.ToUpperInvariant() :
                designated ? "TRACK LOST" : "NO TARGET", 19, valid ? canvas.Amber : canvas.Dim);
            bool fresh = valid && Recent(designation);
            string kind = designated is Missile ? "MSL" : designated is Aircraft ? "AIR" : designated is Ship ? "SEA" : "GND";
            canvas.Text(390, 70, 91, 21, valid ? kind + (fresh ? " LIVE" : " LAST") : "--", 15, canvas.Green);
            canvas.Line(489, 72, 489, 89, canvas.Rule);
            canvas.Text(497, 70, 55, 21, "TRKS", 15, canvas.Dim, Right);
            canvas.Text(553, 70, 31, 21, plots.Count.ToString(CultureInfo.InvariantCulture), 16, RearMfdCanvas.White, Right);
            canvas.Line(390, 96, 584, 96, canvas.Rule);
            var pos = valid ? designation.GetPosition() : default;
            var delta = pos - aircraft.GlobalPosition();
            var body = fresh ? designated.rb : null;
            bool airborne = designated is Aircraft || designated is Missile;
            float closure = body ? Vector3.Dot(ownVelocity - body.linearVelocity, delta.normalized) : float.NaN;
            string radial = valid ? Bearing(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg) : "--";
            Data(101, "RNG", valid ? Number(delta.magnitude / distanceUnit, "0.0") + units : "--");
            Data(129, "BRG", radial);
            Data(157, "ALT", valid ? Number(pos.y * (metricScope ? 1f : FeetPerMetre)) + (metricScope ? " M" : " FT") : "--");
            Data(185, "HDG", fresh && (airborne || designated is Ship) ? Bearing(designated.transform.eulerAngles.y) : "--");
            Data(213, "CLS", body ? Number(closure * (metricScope ? 3.6f : KnotsPerMetrePerSecond), "+0;-0;0") +
                (metricScope ? " KM/H" : " KT") : "--");

            Data(248, "RDR", RadarState());
            var laser = aircraft.GetLaserDesignator();
            var cm = aircraft.countermeasureManager;
            Flag(390, "LSR", laser && laser.LasedTargetCount() > 0);
            Flag(440, "RDR", Kr67Multicrew.RearRadar(aircraft) == Kr67WsoControls.RadarMode.On);
            Flag(490, "FLA", cm != null && cm.TryGetFlareEjector(out var bank) && bank && bank.GetAmmo() > 0);
            Flag(540, "NAV", navLights && LightsOn(navLights));

            void Data(int y, string key, string value)
            {
                canvas.Text(390, y, 55, 25, key, 16, canvas.Green);
                canvas.Text(445, y, 139, 25, value, 17, RearMfdCanvas.White, Right);
                
            }
            void Flag(int x, string key, bool on)
            {
                canvas.Fill(x, 291, 45, 24, on ? canvas.Green : RearMfdCanvas.Rail);
                canvas.Text(x, 291, 45, 24, key, 15, on ? RearMfdCanvas.Black : canvas.Dim, Center);
            }
        }
    }
}
