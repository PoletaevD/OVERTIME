using System.Collections.Generic;
using UnityEngine;

namespace Overtime
{
    // Cosmetic projections of the five field prototypes. The route owns all game state.
    internal static class ArcFieldArt
    {
        private static readonly int s_energy = Shader.PropertyToID("_Energy");
        private static readonly int s_drive = Shader.PropertyToID("_Drive");

        internal static bool Supports(WeaponId id) => id is WeaponId.Micromanagement or WeaponId.Restructuring
            or WeaponId.ChainOfCommand or WeaponId.Severance or WeaponId.Overtime;

        private static (string key, float face, float centre, float scale) Layout(WeaponId id) => id switch
        {
            WeaponId.Micromanagement => ("Arc04", 0.53f, 0.18f, 1.24f),
            WeaponId.Restructuring => ("Arc06", 0.72f, 0.23f, 1.06f),
            WeaponId.ChainOfCommand => ("Arc07", 0.74f, 0.25f, 1.06f),
            WeaponId.Severance => ("Arc09", 0.67f, 0.23f, 1.15f),
            _ => ("Arc13", 0.77f, 0.26f, 1.06f)
        };

        internal static void Tint(MaterialPropertyBlock ink, WeaponId id, WeaponPayload payload)
        {
            var color = payload != WeaponPayload.None ? WeaponModCatalog.Color(payload)
                : id == WeaponId.ChainOfCommand ? new Color(0.42f, 0.82f, 1f)
                : new Color(1f, 0.56f, 0.14f);
            ink.SetColor(s_energy, QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color);
        }

        internal static Transform BuildPickup(WeaponInstance instance, Transform host)
        {
            if (instance?.Definition?.Id == WeaponId.SeveranceMkII)
                return SeveranceMkIIArt.BuildPickup(instance, host);
            if (instance?.Definition == null || !Supports(instance.Definition.Id))
            {
                return null;
            }

            var id = instance.Definition.Id;
            var (key, _, centre, scale) = Layout(id);
            var model = FieldMesh.Child(host, "World Model");
            model.localScale = Vector3.one * scale;
            model.localPosition = new Vector3(0f, 0.04f, -centre * scale);
            var ink = new MaterialPropertyBlock();
            Tint(ink, id, instance.Payload);
            foreach (var section in FieldMesh.Read(key))
            {
                FieldMesh.Draw(model, section, ink);
            }
            new WeaponModules(model, FieldMesh.Finish(false)).Equip(instance);
            return model;
        }

        // Re-use inactive models on swaps and temporal restores. All meshes and finishes are shared
        // with their pickups; only the full-scale field instrument and its transient light have state.
        internal sealed class Display
        {
            private readonly Dictionary<WeaponId, Rig> _built = new(5);
            private readonly Transform _pivot;
            private Rig _current;
            private SeveranceMkIIArt _chrono;
            private bool _showingChrono;

            internal Display(Transform pivot)
            {
                _pivot = pivot;
            }

            internal WeaponViewmodel Select(WeaponId id)
            {
                _current?.Hide();
                _current = null;
                if (_showingChrono) _chrono.Hide();
                _showingChrono = false;
                if (id == WeaponId.SeveranceMkII)
                {
                    _chrono ??= SeveranceMkIIArt.BuildView(_pivot);
                    if (_chrono == null) return null;
                    _showingChrono = true;
                    _chrono.View.gameObject.SetActive(true);
                    return _chrono.View;
                }

                if (!Supports(id))
                {
                    return null;
                }
                if (!_built.TryGetValue(id, out _current))
                {
                    _built.Add(id, _current = new Rig(_pivot, id));
                }
                _current.View.gameObject.SetActive(true);
                return _current.View;
            }

            internal Transform ChronoDrum => _showingChrono ? _chrono?.ReloadDrum : null;

            internal void Pulse()
            {
                if (_showingChrono) _chrono.Pulse();
                else _current?.Pulse();
            }

            internal void PresentChrono(CombatWeapon gun, bool reduced)
            {
                if (_showingChrono) _chrono.Present(gun, reduced);
            }

            internal void Present(WeaponInstance item, float charge, bool reduced, bool scoped) =>
                _current?.Present(item?.Payload ?? WeaponPayload.None, charge, reduced, scoped);
        }

        private sealed class Rig
        {
            private readonly WeaponId _id;
            private readonly Transform _halo;
            private readonly MeshRenderer[] _surfaces;
            private readonly MaterialPropertyBlock _ink = new();
            private float _pulse;
            private float _phase;
            private float _angle;
            private float _advance;
            private WeaponPayload _tint;
            private Vector4 _lastDrive = Vector4.one * -1f;

            internal WeaponViewmodel View { get; }

            internal Rig(Transform pivot, WeaponId id)
            {
                _id = id;
                var (key, face, _, _) = Layout(id);
                var model = FieldMesh.Child(pivot, key + " " + id + " Viewmodel");
                model.gameObject.SetActive(false);
                var parts = FieldMesh.Read(key);
                _surfaces = new MeshRenderer[parts.Length];
                Transform cell = null;
                Transform shutter = null;
                Tint(_ink, id, WeaponPayload.None);
                for (var i = 0; i < parts.Length; i++)
                {
                    var part = parts[i];
                    var piece = _surfaces[i] = FieldMesh.Draw(model, part, _ink);
                    switch (part.Kind)
                    {
                        case FieldMesh.Role.Cell:
                            cell = piece.transform;
                            break;
                        case FieldMesh.Role.Shutter:
                            shutter = piece.transform;
                            break;
                        case FieldMesh.Role.Halo:
                            _halo = FieldMesh.Child(model, "Light axis");
                            _halo.localPosition = id switch
                            {
                                WeaponId.Severance => new Vector3(0f, 0.013f, 0f),
                                WeaponId.Micromanagement => new Vector3(0f, -0.003f, 0f),
                                _ => Vector3.zero
                            };
                            piece.transform.SetParent(_halo, false);
                            piece.transform.localPosition = -_halo.localPosition;
                            break;
                    }
                }

                var flash = FieldMesh.Child(model, "Field emission");
                flash.localPosition = new Vector3(0f, id == WeaponId.Micromanagement ? 0.014f : 0f, face);
                View = model.gameObject.AddComponent<WeaponViewmodel>();
                View.BindField(cell, shutter, flash, FieldMesh.Finish(false), id);
            }

            internal void Pulse()
            {
                _pulse = 1f;
                _advance = _id switch
                {
                    WeaponId.Severance => 48f,
                    WeaponId.Restructuring => 64f,
                    WeaponId.Overtime => -58f,
                    WeaponId.ChainOfCommand => 23f,
                    _ => 0f
                };
            }

            internal void Hide()
            {
                View.SetScopeView(false);
                View.ResetSlide();
                View.PresentReload(false, 0f, 0f);
                View.gameObject.SetActive(false);
                _pulse = _advance = 0f;
            }

            internal void Present(WeaponPayload payload, float charge, bool reduced, bool scoped)
            {
                if (scoped)
                {
                    _pulse = _advance = 0f;
                    return;
                }

                var dt = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
                if (reduced)
                {
                    _pulse = _advance = 0f;
                }
                else
                {
                    _phase = Mathf.Repeat(_phase + dt, 5f * Mathf.PI);
                    var displacement = _advance * (1f - Mathf.Exp(-dt * 14f));
                    _advance -= displacement;
                    var idle = _id == WeaponId.Severance ? 31f : _id == WeaponId.Overtime ? -17f : 0f;
                    _angle = Mathf.Repeat(_angle + dt * idle + displacement, 360f);
                    _halo.localRotation = Quaternion.AngleAxis(_angle, Vector3.forward);
                }

                var drive = new Vector4(_pulse, charge, _phase, reduced ? 0f : 1f);
                _pulse = Mathf.Max(0f, _pulse - dt * 6.7f);
                if (_lastDrive == drive && payload == _tint)
                {
                    return;
                }
                if (_tint != payload)
                {
                    _tint = payload;
                    Tint(_ink, _id, payload);
                }
                _lastDrive = drive;
                _ink.SetVector(s_drive, drive);
                foreach (var part in _surfaces)
                {
                    part.SetPropertyBlock(_ink);
                }
            }
        }
    }
}
