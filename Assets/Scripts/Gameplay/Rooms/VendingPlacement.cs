using System;
using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    internal static class VendingPlacement
    {
        // Measured Blender FBX: .921 x .691 x 1.868 m. Use slightly larger,
        // conservative fit volumes; the visible asset never owns collisions.
        internal const float Width = .94f;
        internal const float Depth = .72f;
        internal const float Height = 1.88f;
        internal const int Solid = 1;
        private const float Step = .78f;
        private const float Capsule = .34f;
        private const float WalkHeight = 1.54f;

        internal readonly struct StandingProof
        {
            internal readonly float Eye, Radius, Height;
            internal bool Valid=>Eye>.8f && Eye<2.6f && Radius>=Capsule && Height>=WalkHeight && Height>=Radius*2f;
            internal StandingProof(PlaygroundPlayer player)
            {
                Eye=Radius=Height=0f;
                if (player?.Capsule is not { direction:1 } capsule || player.Motor==null) return;
                var scale=capsule.transform.lossyScale;
                var motor=player.Motor;
                var center=capsule.transform.TransformPoint(capsule.center);
                var neutralAboveMotor=Vector3.Dot(player.AimRay.origin-motor.transform.position,player.AimUp);
                var extent=capsule.height*Mathf.Abs(scale.y);
                // Current eye up can be blending after a wall roll. Read the
                // authored eye offset along sight up, but project actual capsule
                // centre against the motor's physical up. No stance/input edit.
                Eye=extent*.5f+neutralAboveMotor-Vector3.Dot(center-motor.transform.position,motor.Up)+.02f;
                Radius=Mathf.Max(Capsule,capsule.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z)));
                Height=Mathf.Max(WalkHeight,extent);
            }
        }

        internal readonly struct Site
        {
            internal readonly Vector3 Position;
            internal readonly Vector3 Forward;
            internal readonly Vector3 ApproachFloor;
            private readonly Vector3 _a, _b, _health, _chrono;
            private readonly Vector3[] _extra;

            internal Site(Vector3 position, Vector3 forward, Vector3 approachFloor, Vector3 a, Vector3 b,
                Vector3 health, Vector3 chrono, Vector3[] extra = null)
            {
                Position = position;
                Forward = forward;
                ApproachFloor = approachFloor;
                _a = a;
                _b = b;
                _health = health;
                _chrono = chrono;
                _extra = extra;
            }

            internal int LandingCount => 4 + (_extra?.Length ?? 0);

            internal Vector3 LandingAt(int index) => index switch
            {
                0 => _a,
                1 => _b,
                2 => _health,
                3 => _chrono,
                _ => _extra[index - 4]
            };

            internal Vector3 DropFor(int shelf) => shelf switch
            {
                0 => _a,
                1 => _b,
                3 => _health,
                _ => _chrono
            };
        }

        internal static bool TryFind(RoomRuntime room, RouteNode node, System.Random rng, Vector3 dispenseOffset,
            Vector3 interactionOffset, float standingEye, bool mandatory, out Site site, bool deluxe = false,
            StandingProof proofBody=default)
        {
            site = default;
            var certified=mandatory||deluxe;
            if (certified)
            {
                if (!proofBody.Valid) return false;
                standingEye=proofBody.Eye;
            }
            if (!(standingEye > .8f && standingEye < 2.6f)) return false;
            var frame = room.transform;
            var zone = room.Encounter.CombatZone;
            if (zone == null || room.Entry == null || room.Exit == null) return false;
            Physics.SyncTransforms();
            var limit = Footprint(frame, zone);
            var arrival = frame.InverseTransformPoint(room.Entry.position);
            var exitLocal = frame.InverseTransformPoint(room.Exit.position);
            var first = Mathf.Max(limit.min.z + .8f, arrival.z + 3.9f);
            var last = Mathf.Min(limit.max.z - 1.4f, exitLocal.z - 3.4f);
            var entry = frame.TransformPoint(new Vector3(arrival.x, 0f, arrival.z + 3.75f));
            var exit = frame.TransformPoint(new Vector3(exitLocal.x, 0f, exitLocal.z - 2.4f));
            // Include the entrance shoulders in the real proof grid even if
            // the encounter starts several metres further in.
            var proof = limit;
            proof.Encapsulate(new Vector3(arrival.x - room.SocketOpening.x * .5f - 1.4f, 0f, arrival.z + 1.36f));
            proof.Encapsulate(new Vector3(arrival.x + room.SocketOpening.x * .5f + 1.4f, 0f, arrival.z + 1.36f));
            var graph = new WalkMap(frame, proof, entry, exit,body:proofBody);
            if (!graph.Ready)
            {
                if (!mandatory && !deluxe) return false;
                graph = new WalkMap(frame, proof, entry, exit, certifyEndpoints:true,body:proofBody);
                if (!graph.Ready) return false;
            }

            var sideStart = rng.Next(2);
            if (mandatory)
            {
                // Preserve the guaranteed entrance-side location, but only on a real wall.
                var start = arrival.z + 1.65f;
                var end = Mathf.Min(exitLocal.z - 3.4f, arrival.z + 6.95f);
                if (SearchWalls(room, node, graph, limit, start, end, sideStart,
                    dispenseOffset, interactionOffset, standingEye, deluxe, out site)) return true;
                // A furnished entrance can be entirely occupied. Preserve the mandatory
                // shop by proving a wall further into the same room, not by using the aisle.
                graph=new WalkMap(frame,proof,entry,exit,certifyEndpoints:true,body:proofBody);
                return graph.Ready && SearchWalls(room,node,graph,limit,start,exitLocal.z-1.85f,sideStart,
                    dispenseOffset,interactionOffset,standingEye,deluxe,out site);
            }

            var sampleStart = rng.Next(7);
            var foundOpen = false;
            var open = default(Site);
            for (var index = 0; index < 14 && last - first >= 3f; index++)
            {
                var sign = ((index + sideStart) & 1) == 0 ? -1f : 1f;
                var z = Mathf.Lerp(first, last, (((sampleStart + index / 2 * 3) % 7) + .5f) / 7f);
                if (!NearWall(room, graph, node, limit, sign, z, dispenseOffset, interactionOffset, standingEye,
                        out var result, deluxe)) continue;
                var eye = entry + frame.up * 1.55f;
                if (Physics.Linecast(eye, result.Position + frame.up * 1.25f, Solid, QueryTriggerInteraction.Ignore))
                {
                    site = result;
                    return true; // An obscured side alcove wins over an open wall.
                }
                if (!foundOpen)
                {
                    open = result;
                    foundOpen = true;
                }
            }

            if (foundOpen)
            {
                site = open;
                return true;
            }
            return SearchWalls(room,node,graph,limit,Mathf.Max(limit.min.z + .42f, arrival.z + 1.65f),
                Mathf.Min(limit.max.z - .48f, exitLocal.z - 1.85f),sideStart,
                dispenseOffset,interactionOffset,standingEye,deluxe,out site);
        }

        // Re-run the exact same support, standing, LOS, route and launch checks after
        // the real chosen room's encounter is equipped. Never consume different
        // shop RNG or move geometry to preserve a failed pre-flight.
        internal static bool Revalidate(RoomRuntime room,RouteNode node,in Site requested,Vector3 dispense,
            Vector3 interaction,StandingProof body,bool deluxe,out Site site)
        {
            site=default;
            if (!body.Valid||room.Entry==null||room.Exit==null||room.Encounter.CombatZone==null) return false;
            var f=room.transform;
            Physics.SyncTransforms();
            var bounds=Footprint(f,room.Encounter.CombatZone);
            var arrival=f.InverseTransformPoint(room.Entry.position);
            var end=f.InverseTransformPoint(room.Exit.position);
            bounds.Encapsulate(new Vector3(arrival.x-room.SocketOpening.x*.5f-1.4f,0f,arrival.z+1.36f));
            bounds.Encapsulate(new Vector3(arrival.x+room.SocketOpening.x*.5f+1.4f,0f,arrival.z+1.36f));
            var map=new WalkMap(f,bounds,f.TransformPoint(new Vector3(arrival.x,0f,arrival.z+3.75f)),
                f.TransformPoint(new Vector3(end.x,0f,end.z-2.4f)),certifyEndpoints:true,body:body);
            return map.Ready && Fit(room,node,map,requested.Position,requested.Forward,dispense,
                interaction,body.Eye,out site,deluxe,true);
        }

        private static bool SearchWalls(RoomRuntime room,RouteNode node,WalkMap graph,Bounds bounds,
            float start,float end,int sideStart,Vector3 dispense,Vector3 interaction,float eye,bool deluxe,out Site site)
        {
            site=default;
            for(var z=start;z<=end;z+=.52f)
            for(var index=0;index<2;index++)
            {
                var sign=((index+sideStart)&1)==0?-1f:1f;
                if(NearWall(room,graph,node,bounds,sign,z,dispense,interaction,eye,out site,deluxe,true))return true;
            }
            // A department footprint can recess from the rectangular combat-zone bounds.
            // Sample its actual walls, including those perpendicular to the entrance.
            var f=room.transform;
            for(var z=start;z<=end;z+=.66f)
            for(var x=bounds.min.x+.5f;x<bounds.max.x;x+=.78f)
            {
                var from=f.TransformPoint(new Vector3(x,.97f,z));
                for(var axis=0;axis<4;axis++)
                {
                    var side=axis<2 ? f.right : f.forward;
                    if(((axis+sideStart)&1)!=0)side=-side;
                    if(!Physics.Raycast(from,side,out var hit,1.8f,Solid,QueryTriggerInteraction.Ignore) ||
                        Vector3.Dot(-side,hit.normal)<.85f)continue;
                    var point=hit.point+hit.normal*(Depth*.5f+.094f);
                    var depth=f.InverseTransformPoint(point).z;
                    if(depth<start-.15f || depth>end+.15f)continue;
                    if(Fit(room,node,graph,point,Vector3.ProjectOnPlane(hit.normal,f.up).normalized,
                        dispense,interaction,eye,out site,deluxe,true))return true;
                }
            }
            return false;
        }

        private static bool NearWall(RoomRuntime room, WalkMap graph, RouteNode node, Bounds bounds,
            float sign, float depth, Vector3 dispenseOffset, Vector3 interactionOffset, float standingEye, out Site site, bool deluxe, bool flexibleBay=false)
        {
            site = default;
            var frame = room.transform;
            var side = frame.right * sign;
            var edge = sign < 0f ? bounds.min.x : bounds.max.x;
            var scan = frame.TransformPoint(new Vector3(edge - sign * 2.6f, .97f, depth));
            if (!Physics.Raycast(scan, side, out var panel, 4.1f, Solid, QueryTriggerInteraction.Ignore) ||
                Vector3.Dot(panel.normal, -side) < .84f) return false;
            var forward = Vector3.ProjectOnPlane(panel.normal, frame.up).normalized;
            var point = panel.point + forward * (Depth * .5f + .094f);
            if (Mathf.Abs(frame.InverseTransformPoint(point).x - bounds.center.x) < Mathf.Max(2.4f, bounds.extents.x * .60f))
                return false;
            return Fit(room, node, graph, point, forward, dispenseOffset, interactionOffset, standingEye, out site, deluxe, flexibleBay);
        }

        private static bool Fit(RoomRuntime room, RouteNode node, WalkMap graph, Vector3 point, Vector3 forward,
            Vector3 dispenseOffset, Vector3 interactionOffset, float standingEye, out Site site, bool deluxe, bool flexibleBay=false)
        {
            site = default;
            var frame = room.transform;
            if (!TryFloor(frame, point, out var floor)) return false;
            var shoulder=room.SocketOpening.x*.5f+Width*.5f+.23f;
            var intake=frame.InverseTransformVector(floor-room.Entry.position);
            var exit=frame.InverseTransformVector(floor-room.Exit.position);
            if ((intake.z<3.6f && Mathf.Abs(intake.x)<shoulder) ||
                (exit.z>-3.6f && Mathf.Abs(exit.x)<shoulder)) return false;
            var rotation = Quaternion.LookRotation(forward, frame.up);
            var right = rotation * Vector3.right;
            // Check both rear edges at two heights: a desk, narrow trim, unfitted
            // neighbour, moving door or the temporary arrival seal is not a wall.
            for(var corner=0;corner<4;corner++)
            {
                var origin=floor+right*((corner&1)==0?-Width*.4f:Width*.4f)+
                    frame.up*((corner&2)==0?Height*.28f:Height*.85f);
                if(!Physics.Raycast(origin,-forward,out var backing,Depth*.5f+.20f,Solid,QueryTriggerInteraction.Ignore) ||
                    Vector3.Dot(backing.normal,forward)<.85f || !IsRoomWall(backing,frame,node.Interior?.Plan))return false;
            }
            if (Physics.CheckBox(floor + frame.up * (Height * .5f + .045f),
                    new Vector3(Width * .5f + .025f, Height * .5f - .035f, Depth * .5f + .02f),
                    rotation, Solid, QueryTriggerInteraction.Ignore)) return false;
            for (var corner = 0; corner < 4; corner++)
            {
                var foot = floor + right * ((corner & 1) == 0 ? -Width * .45f : Width * .45f) +
                           forward * ((corner & 2) == 0 ? -Depth * .42f : Depth * .42f);
                if (!TryFloor(frame, foot, out var support) || Mathf.Abs(Vector3.Dot(support - floor, frame.up)) > .07f)
                    return false;
            }
            if (BlockedLandmarks(room, node, floor, frame.up)) return false;
            if (!TryFloor(frame, floor + forward * 1.24f, out var approach)) return false;
            // A connected walkable pad does not prove a usable kiosk. Use the same
            // room-solid mask as the real E input, from this player's eye height.
            var interaction = floor + rotation * interactionOffset;
            var eyeAt=approach+frame.up*standingEye;
            if ((graph.UsesStandingProof && !VendingShop.ProvesUseDistance(eyeAt,interaction)) ||
                Physics.Linecast(eyeAt, interaction, Solid, QueryTriggerInteraction.Ignore))
                return false;
            var trayCenter = floor + rotation * new Vector3(dispenseOffset.x, 0f, Mathf.Max(1.34f, dispenseOffset.z + .75f));
            var dispense = floor + rotation * dispenseOffset;
            if (TryOrdinaryPads(frame, graph, floor, rotation, approach, trayCenter, right, forward,
                    out var leftDrop, out var rightDrop, out var hpDrop, out var chronoDrop) &&
                (VendingEjection.CanLaunch(dispense, leftDrop, null) &&
                            VendingEjection.CanLaunch(dispense, rightDrop, null) &&
                            VendingEjection.CanLaunch(dispense, hpDrop, null) &&
                            VendingEjection.CanLaunch(dispense, chronoDrop, null)))
            {
                var extras = deluxe ? FindDeluxePads(frame, graph, trayCenter, right, forward, dispense,
                    new[] { leftDrop, rightDrop, hpDrop, chronoDrop }, 4) : null;
                site = new Site(floor, forward, approach, leftDrop, rightDrop, hpDrop, chronoDrop, extras);
                return true;
            }

            // A narrow room can support the machine without fitting the
            // symmetrical four-pad template. Keep the cabinet's route proof,
            // then distribute usable pads in the actual reachable local bay.
            if ((!deluxe && !flexibleBay) || !graph.ProvesAlcove(floor, rotation, approach)) return false;
            var flexible = FindDeluxePads(frame, graph, trayCenter, right, forward, dispense, Array.Empty<Vector3>(), deluxe?8:4);
            if (flexible.Length < 4) return false;
            site = new Site(floor, forward, approach, flexible[0], flexible[1], flexible[2], flexible[3], flexible[4..]);
            return true;
        }

        private static bool IsRoomWall(RaycastHit hit,Transform room,DepartmentPlan plan)
        {
            var t=hit.collider.transform;
            if(!t.IsChildOf(room))return false;
            if(t.name=="Solid department envelope" && plan!=null)
            {
                // Props share the wall collider host. Only accept a real cell boundary
                // with a closed partition or the outside of the department behind it.
                var front=room.InverseTransformPoint(hit.point+hit.normal*.30f);
                var rear=room.InverseTransformPoint(hit.point-hit.normal*.30f);
                var a=plan.At(front.x,front.z);
                var b=plan.At(rear.x,rear.z);
                return a!=b && plan.Inside(a) && !plan.IsOpen(a,b);
            }
            if(t.name=="Retained load wall")return true;
            return t.parent!=null && t.parent.parent==room && t.parent.name=="Architecture" &&
                t.name.IndexOf("wall",StringComparison.OrdinalIgnoreCase)>=0;
        }

        private static bool TryOrdinaryPads(Transform frame, WalkMap graph, Vector3 floor, Quaternion rotation,
            Vector3 approach, Vector3 tray, Vector3 right, Vector3 forward, out Vector3 leftDrop, out Vector3 rightDrop,
            out Vector3 hpDrop, out Vector3 chronoDrop)
        {
            leftDrop = rightDrop = hpDrop = chronoDrop = default;
            if (!TryFloor(frame, tray - right * .83f, out leftDrop) ||
                !TryFloor(frame, tray + right * .83f, out rightDrop) ||
                !TryFloor(frame, tray + forward * .92f - right * .63f, out hpDrop) ||
                !TryFloor(frame, tray + forward * .92f + right * .63f, out chronoDrop)) return false;
            leftDrop += frame.up * .52f;
            rightDrop += frame.up * .52f;
            hpDrop += frame.up * .52f;
            chronoDrop += frame.up * .52f;
            if (Physics.CheckSphere(leftDrop, .31f, Solid, QueryTriggerInteraction.Ignore) ||
                Physics.CheckSphere(rightDrop, .31f, Solid, QueryTriggerInteraction.Ignore) ||
                Physics.CheckSphere(hpDrop, .26f, Solid, QueryTriggerInteraction.Ignore) ||
                Physics.CheckSphere(chronoDrop, .26f, Solid, QueryTriggerInteraction.Ignore)) return false;
            return graph.ProvesRoute(floor, rotation, approach, leftDrop, rightDrop, hpDrop, chronoDrop);
        }

        private static Vector3[] FindDeluxePads(Transform frame, WalkMap graph, Vector3 tray, Vector3 right, Vector3 forward,
            Vector3 dispense, IReadOnlyList<Vector3> existing, int limit)
        {
            var pads = new List<Vector3>(limit);
            // Physically separated reachable destinations; if architecture
            // offers fewer, the machine preserves its inventory and requests
            // that a player pick up previous goods before using the tray again.
            for (var row = 0; row < 5 && pads.Count < limit; row++)
            for (var column = 0; column < 5 && pads.Count < limit; column++)
            {
                var stagger = (column & 1) == 0 ? -(column / 2) : (column + 1) / 2;
                var sample = tray + right * (.84f * stagger) + forward * (.83f * row);
                if (!TryFloor(frame, sample, out var support)) continue;
                var spot = support + frame.up * .52f;
                if (TooNear(existing, spot) || TooNear(pads, spot) ||
                    Physics.CheckSphere(spot, .31f, Solid, QueryTriggerInteraction.Ignore) ||
                    !graph.ProvesAlternateDrop(spot) || !VendingEjection.CanLaunch(dispense, spot, null)) continue;
                pads.Add(spot);
            }
            return pads.ToArray();
        }

        private static bool TooNear(IReadOnlyList<Vector3> pads, Vector3 spot)
        {
            for (var index = 0; index < pads.Count; index++)
                if ((spot - pads[index]).sqrMagnitude < .73f * .73f) return true;
            return false;
        }

        private static bool BlockedLandmarks(RoomRuntime room, RouteNode node, Vector3 position, Vector3 up)
        {
            foreach (var socket in room.AmmoSockets)
                if (socket != null && Vector3.ProjectOnPlane(socket.position - position, up).sqrMagnitude < 2.2f) return true;
            foreach (var chosen in node.Room.Variants[node.Variant].Markers)
            {
                if (chosen < 0 || chosen >= room.Markers.Length) continue;
                var marker = room.Markers[chosen];
                if (marker.Point == null) continue;
                var previous = Vector3.ProjectOnPlane(marker.Point.position - position, up);
                if (previous.sqrMagnitude < 3.24f) return true;
                if (marker.Patrol == null) continue;
                foreach (var stop in marker.Patrol)
                {
                    if (stop == null) continue;
                    var point = Vector3.ProjectOnPlane(stop.position - position, up);
                    if (point.sqrMagnitude < 1.6f || SegmentDistanceSquared(previous, point) < 1.20f) return true;
                    previous = point;
                }
            }
            return false;
        }

        private static float SegmentDistanceSquared(Vector3 a, Vector3 b)
        {
            var line = b - a;
            return (a + line * Mathf.Clamp01(-Vector3.Dot(a, line) / Mathf.Max(.0001f, line.sqrMagnitude))).sqrMagnitude;
        }

        private static Bounds Footprint(Transform room, BoxCollider zone)
        {
            var bounds = new Bounds(room.InverseTransformPoint(zone.transform.TransformPoint(zone.center)), Vector3.zero);
            for (var index = 0; index < 8; index++)
            {
                var sign = new Vector3((index & 1) == 0 ? -1 : 1, (index & 2) == 0 ? -1 : 1, (index & 4) == 0 ? -1 : 1);
                bounds.Encapsulate(room.InverseTransformPoint(zone.transform.TransformPoint(zone.center + Vector3.Scale(sign, zone.size * .5f))));
            }
            return bounds;
        }

        private static bool TryFloor(Transform frame, Vector3 sample, out Vector3 floor)
        {
            var local = frame.InverseTransformPoint(sample);
            floor = default;
            var above = frame.TransformPoint(new Vector3(local.x, 1.85f, local.z));
            if (!Physics.Raycast(above, -frame.up, out var hit, 2.18f, Solid, QueryTriggerInteraction.Ignore) ||
                Vector3.Dot(hit.normal, frame.up) < .90f) return false;
            var y = frame.InverseTransformPoint(hit.point).y;
            if (y < -.32f || y > .48f) return false;
            floor = hit.point;
            return true;
        }

        private static bool Stand(Transform frame, Vector3 p,float radius=Capsule,float height=WalkHeight)
        {
            if (!TryFloor(frame, p, out var floor)) return false;
            return !Physics.CheckCapsule(floor + frame.up * (radius + .045f), floor + frame.up * (height - radius),
                radius, Solid, QueryTriggerInteraction.Ignore);
        }

        private sealed class WalkMap
        {
            private readonly Transform _frame;
            private readonly int _cols, _rows;
            private readonly Vector3[] _floor;
            private readonly bool[] _open, _seen;
            private readonly byte[] _edges;
            private readonly Queue<int> _queue;
            private readonly int _start, _end;
            private readonly bool _certifyEndpoints;
            private readonly Vector3 _entryAnchor, _exitAnchor;
            private readonly float _radius,_height;
            internal bool UsesStandingProof {get;}
            private Vector3 _cabinet;
            private Quaternion _inverse;
            private bool _place;

            internal bool Ready { get; }

            internal WalkMap(Transform frame, Bounds bounds, Vector3 entry, Vector3 exit, bool certifyEndpoints=false,StandingProof body=default)
            {
                _frame = frame;
                UsesStandingProof=body.Valid;
                _radius=body.Valid?body.Radius:Capsule;
                _height=body.Valid?body.Height:WalkHeight;
                _certifyEndpoints=certifyEndpoints;
                _entryAnchor=entry;
                _exitAnchor=exit;
                var minX = bounds.min.x - .74f;
                var minZ = Mathf.Min(bounds.min.z, frame.InverseTransformPoint(entry).z - .5f);
                _cols = Mathf.Clamp(Mathf.CeilToInt((bounds.size.x + 1.48f) / Step) + 1, 3, 70);
                _rows = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(bounds.max.z, frame.InverseTransformPoint(exit).z + .5f) - minZ) / Step) + 1, 3, 85);
                var count = _cols * _rows;
                _floor = new Vector3[count];
                _open = new bool[count];
                _seen = new bool[count];
                _edges = new byte[count];
                _queue = new Queue<int>(count);
                for (var j = 0; j < _rows; j++)
                for (var i = 0; i < _cols; i++)
                {
                    var id = j * _cols + i;
                    var p = frame.TransformPoint(new Vector3(minX + i * Step, 0f, minZ + j * Step));
                    _open[id] = TryFloor(frame, p, out _floor[id]) && Stand(frame, p,_radius,_height);
                }

                _start = certifyEndpoints ? Attached(entry,false) : Closest(entry);
                _end = certifyEndpoints ? Attached(exit,false) : Closest(exit);
                if (_start < 0 || _end < 0) return;
                Visit();
                Ready = certifyEndpoints ? Attached(exit,true)>=0 : _seen[_end];
            }

            internal bool ProvesRoute(Vector3 cabinet, Quaternion rotation, Vector3 approach, Vector3 dropA, Vector3 dropB,
                Vector3 hpDrop, Vector3 chronoDrop)
            {
                if (!ProvesAlcove(cabinet, rotation, approach)) return false;
                var one = _certifyEndpoints ? Attached(dropA,true) : Closest(dropA);
                var two = _certifyEndpoints ? Attached(dropB,true) : Closest(dropB);
                var hp = _certifyEndpoints ? Attached(hpDrop,true) : Closest(hpDrop);
                var chrono = _certifyEndpoints ? Attached(chronoDrop,true) : Closest(chronoDrop);
                if (one < 0 || two < 0 || hp < 0 || chrono < 0 ||
                    !_seen[one] || !_seen[two] || !_seen[hp] || !_seen[chrono]) return false;
                return Clear(_floor[one], dropA) && Clear(_floor[two], dropB) &&
                       Clear(_floor[hp], hpDrop) && Clear(_floor[chrono], chronoDrop);
            }

            internal bool ProvesAlcove(Vector3 cabinet, Quaternion rotation, Vector3 approach)
            {
                if (!Stand(_frame, approach,_radius,_height)) return false;
                _cabinet = cabinet;
                _inverse = Quaternion.Inverse(rotation);
                _place = true;
                if (_certifyEndpoints)
                {
                    var connectedIntake=Attached(_entryAnchor,false);
                    if (connectedIntake<0) return false;
                    Visit(connectedIntake);
                    return Attached(_exitAnchor,true)>=0 && Attached(approach,true)>=0;
                }
                var access = Closest(approach);
                if (access < 0 || !Usable(_start) || !Usable(_end)) return false;
                Visit();
                return _seen[_end] && _seen[access] && Clear(_floor[access], approach);
            }

            internal bool ProvesAlternateDrop(Vector3 point)
            {
                if (!_place || !Stand(_frame, point,_radius,_height)) return false;
                var reach = _certifyEndpoints ? Attached(point,true) : Closest(point);
                return reach >= 0 && _seen[reach] && Clear(_floor[reach], point);
            }

            private int Attached(Vector3 end,bool connected)
            {
                if (!TryFloor(_frame,end,out var floor) || !Stand(_frame,floor,_radius,_height) || (_place&&Inside(floor))) return -1;
                // Keep the old maximum link length but never bind across a wall,
                // to a dead side of a partition, or to an unsupported pad.
                var best=Step*Step*3.50f;
                var cell=-1;
                for (var i=0;i<_floor.Length;i++)
                {
                    if (!Usable(i) || (connected&&!_seen[i])) continue;
                    var ds=Vector3.ProjectOnPlane(_floor[i]-floor,_frame.up).sqrMagnitude;
                    if (ds>=best || !Clear(_floor[i],floor)) continue;
                    best=ds;
                    cell=i;
                }
                return cell;
            }

            private int Closest(Vector3 point)
            {
                var best = Step * Step * 3.50f;
                var answer = -1;
                for (var i = 0; i < _floor.Length; i++)
                {
                    if (!Usable(i)) continue;
                    var distance = Vector3.ProjectOnPlane(_floor[i] - point, _frame.up).sqrMagnitude;
                    if (distance < best)
                    {
                        best = distance;
                        answer = i;
                    }
                }
                return answer;
            }

            private bool Usable(int node) => _open[node] && (!_place || !Inside(_floor[node]));

            private bool Inside(Vector3 point)
            {
                var p = _inverse * (point - _cabinet);
                return Mathf.Abs(p.x) < Width * .5f + _radius && Mathf.Abs(p.z) < Depth * .5f + _radius;
            }

            private bool CrossesCabinet(Vector3 a, Vector3 b)
            {
                if (!_place) return false;
                var p = _inverse * (a - _cabinet);
                var d = _inverse * (b - a);
                var first = 0f;
                var last = 1f;
                return Clip(p.x, d.x, Width * .5f + _radius, ref first, ref last) &&
                       Clip(p.z, d.z, Depth * .5f + _radius, ref first, ref last);
            }

            private static bool Clip(float p, float d, float half, ref float first, ref float last)
            {
                if (Mathf.Abs(d) < .00001f) return Mathf.Abs(p) < half;
                var a = (-half - p) / d;
                var b = (half - p) / d;
                first = Mathf.Max(first, Mathf.Min(a, b));
                last = Mathf.Min(last, Mathf.Max(a, b));
                return last > first;
            }

            private void Visit(int start=-1)
            {
                Array.Clear(_seen, 0, _seen.Length);
                if (start<0) start=_start;
                _seen[start] = true;
                _queue.Enqueue(start);
                while (_queue.Count > 0)
                {
                    var at = _queue.Dequeue();
                    var x = at % _cols;
                    var z = at / _cols;
                    if (x + 1 < _cols) Edge(at, at + 1, at, 0);
                    if (x > 0) Edge(at, at - 1, at - 1, 0);
                    if (z + 1 < _rows) Edge(at, at + _cols, at, 2);
                    if (z > 0) Edge(at, at - _cols, at - _cols, 2);
                }
            }

            private void Edge(int at, int next, int record, int shift)
            {
                if (_seen[next] || !Usable(next) || CrossesCabinet(_floor[at], _floor[next])) return;
                var status = (_edges[record] >> shift) & 3;
                if (status == 0)
                {
                    status = Clear(_floor[at], _floor[next]) ? 1 : 2;
                    _edges[record] |= (byte)(status << shift);
                }
                if (status != 1) return;
                _seen[next] = true;
                _queue.Enqueue(next);
            }

            private bool Clear(Vector3 a, Vector3 b)
            {
                if (!TryFloor(_frame, b, out var floor)) return false;
                var jump = Vector3.Dot(floor - a, _frame.up);
                if (Mathf.Abs(jump) > .25f) return false;
                if (CrossesCabinet(a, floor)) return false;
                var delta = Vector3.ProjectOnPlane(floor - a, _frame.up);
                if (delta.sqrMagnitude < .0001f) return true;
                var high = a + _frame.up * Mathf.Max(0f, jump);
                return !Physics.CapsuleCast(high + _frame.up * (_radius + .045f), high + _frame.up * (_height - _radius),
                    _radius, delta.normalized, delta.magnitude, Solid, QueryTriggerInteraction.Ignore);
            }
        }
    }
}
