using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    // An overlay, independent of the moving visor. White ticks measure the cone.
    internal sealed class WeaponAimMark : MaskableGraphic
    {
        private WeaponId _id;
        private float _radius, _motion, _fire, _air, _reload, _swap, _phase, _charge;
        private float _alpha, _core, _outline;
        private static readonly Color32 s_paper = new(255, 255, 255, 255);
        private static readonly Color32 s_edge = new(0, 0, 0, 248);
        internal float SpreadRadius => _radius;

        internal static WeaponAimMark Create(Transform host)
        {
            var obj = new GameObject("Weapon aim", typeof(RectTransform), typeof(CanvasRenderer)) { layer = host.gameObject.layer };
            obj.transform.SetParent(host, false);
            var mark = obj.AddComponent<WeaponAimMark>();
            mark.raycastTarget = false;
            mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(.5f, .5f);
            mark.transform.SetAsFirstSibling();
            return mark;
        }

        internal void Present(CombatWeapon gun, PlaygroundPlayer player, Camera camera, Canvas hud,
            bool blocked, float shot, float jump, float landing)
        {
            float ads = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .65f, gun.AimBlend));
            var switchProgress = gun.SwitchProgress;
            // The weapon changes at mid-dip; use its sine-eased down/up phase, not a second clock.
            float switchOpacity = Mathf.Cos(switchProgress * Mathf.PI);
            _alpha = ads * switchOpacity * switchOpacity;
            enabled = !blocked && camera && _alpha > .001f && gun.ActiveDefinition != null && !gun.HasBeatGun;
            if (!enabled) return;
            _id = gun.ActiveDefinition.Id;
            var ray = player.AimRay;
            var projected = camera.WorldToScreenPoint(ray.GetPoint(1000f));
            var host = (RectTransform)transform.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host, projected,
                hud.renderMode == RenderMode.ScreenSpaceOverlay ? null : hud.worldCamera, out var local);
            rectTransform.localPosition = local;
            // Keep at least two lit pixels and a contrasting edge even on a small Game View.
            float unitsPerPixel = 1f / Mathf.Max(.001f, hud.scaleFactor);
            _core = Mathf.Max(3f, 2.2f * unitsPerPixel);
            _outline = Mathf.Max(1.45f, 1.15f * unitsPerPixel);
            _radius = camera.pixelHeight * .5f * camera.projectionMatrix.m11 * Mathf.Tan(gun.CurrentSpreadHalfAngle * Mathf.Deg2Rad)
                / Mathf.Max(.001f, hud.scaleFactor);
            var diameter = 2f * (_radius + 48f);
            rectTransform.sizeDelta = new Vector2(diameter, diameter);
            var motor = player.Motor;
            bool animate = !player.ReducedMotion && !player.CameraRig.IsRewinding;
            _phase = animate ? (float)(player.CosmeticWorldTime % 60d) : 0f;
            _motion = animate ? Mathf.Clamp01(motor.SpeedRatio) : 0f;
            _fire = animate ? Mathf.Clamp01(shot) : 0f;
            _air = animate ? Mathf.Max(motor.Grounded ? 0f : .45f, Mathf.Clamp01(jump)) - Mathf.Clamp01(landing) : 0f;
            _reload = gun.IsReloading ? gun.ReloadProgress : -1f;
            _swap = gun.IsSwitching && animate ? Mathf.Sin(switchProgress * Mathf.PI) : 0f;
            _charge = gun.ChargeProgress;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_alpha <= 0f) return;
            for (int pass = 0; pass < 2; pass++)
            {
                bool shadow = pass == 0;
                var white = shadow ? s_edge : s_paper;
                var w = shadow ? _core + 2f * _outline : _core;
                void Line(Vector2 a, Vector2 b, Color32 c)
                {
                    c.a = (byte)(c.a * _alpha);
                    // Cap the outline at the ends too; the white measuring tick starts exactly on the cone.
                    if (shadow)
                    {
                        Vector2 cap = (b-a).normalized * _outline;
                        a -= cap;
                        b += cap;
                    }
                    ArcSightMark.Stroke(mesh, a, b, w, c);
                }
                // Keep the aim point empty even for a perfectly accurate shot.
                if (_radius > _core * .5f + _outline)
                    for (int i = 0; i < 4; i++)
                    {
                        var axis = Polar(i * 90f);
                        Line(axis * _radius, axis * (_radius + 4.5f), white);
                    }

                float ring = Mathf.Max(_radius + 7f, 12f);
                // Only the trim moves: no cosmetic state changes the physical cone or its center.
                float beat = .5f + .5f * Mathf.Sin(_phase * 2.1f);
                float reach = 8f + 1.8f*beat + _motion*(2.8f + 1.4f*Mathf.Sin(_phase*8f)) + _fire*5f;
                float roll = _swap*54f + _air*10f;
                void Mark(float angle, float x1, float y1, float x2, float y2)
                {
                    var x = Polar(angle + roll);
                    var y = Vector2.Perpendicular(x);
                    Line(x*(ring+x1) + y*y1, x*(ring+x2) + y*y2, white);
                }
                void Arc(float r, float start, float sweep, Color32 ink)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(sweep)/10f));
                    Vector2 prev = Polar(start + roll) * r;
                    for (int j=1; j<=n; j++)
                    {
                        var next = Polar(start + roll + sweep*j/n)*r;
                        Line(prev,next,ink);
                        prev=next;
                    }
                }
                switch (_id)
                {
                    case WeaponId.Compliance: // Open rail with graduated sideposts
                        for (int i=0;i<2;i++) { Mark(i*180,0,0,reach+3,0); Mark(i*180,reach,-3,reach,3); }
                        Mark(270,0,0,reach,0); break;
                    case WeaponId.Termination: // Four open, rounded quadrants
                        for (int i=0;i<4;i++)
                        {
                            float a = 90f*i;
                            Arc(ring,a+18f,54f,white);
                            Mark(a+18f,0f,0f,reach*.6f,-2f);
                        }
                        break;
                    case WeaponId.Deadline: // Open precision caliper
                        for (int i=0;i<2;i++) { Mark(i*180,0,-4,0,4); Mark(i*180,0,0,reach+_charge*5,0); }
                        Mark(90,1,0,reach+2,0); Mark(270,1,0,reach+2,0); break;
                    case WeaponId.Directive: // Open pistol notch
                        Mark(270,0,-9,reach,-7); Mark(270,reach,-7,reach,7); Mark(270,reach,7,0,9);
                        Mark(90,0,0,reach,0); break;
                    case WeaponId.Micromanagement: // Interrupted oval with short outer rails
                        for (int i=0;i<2;i++)
                        {
                            float a = i*180f;
                            Arc(ring,a-42f,84f,white);
                            Mark(a,reach,-4f,reach,4f);
                        }
                        break;
                    case WeaponId.Restructuring: // Four open diamond corners
                        for (int i=0;i<4;i++)
                        {
                            float a=45f+i*90f;
                            Mark(a,0,-4f,reach,0); Mark(a,reach,0,0,4f);
                        }
                        break;
                    case WeaponId.ChainOfCommand: // Paired left/right brackets with a break at the axis
                        for (int i=0;i<2;i++)
                        {
                            float a=i*180f;
                            Arc(ring+reach,a-42,30,white); Arc(ring+reach,a+12,30,white);
                            Mark(a,0,0,reach,0);
                        }
                        break;
                    case WeaponId.Severance: // Offset arcs around an open aperture
                        for (int i=0;i<3;i++)
                        {
                            float a=30+i*120;
                            Arc(ring,a-24,48,white);
                            Arc(ring+reach,a-12,24,white);
                        }
                        break;
                    case WeaponId.Overtime: // Paired chevrons, open at both sides
                        for (int i=0;i<2;i++) { float a=90+i*180;
                            Mark(a,0,-4,3,0); Mark(a,3,0,0,4);
                            Mark(a,reach,-4,reach+3,0); Mark(a,reach+3,0,reach,4); } break;
                    case WeaponId.SeveranceMkII: // Two half-moons with indexing tabs
                        for (int i=0;i<2;i++) { float a=i*180; Arc(ring,a-36,72,white); Mark(a,0,0,reach,0); }
                        Mark(90,1,-2,1,2); Mark(270,1,-2,1,2); break;
                }
                if (_reload >= 0f) Arc(ring+reach+5f,-90f,Mathf.Max(2f,_reload*360f),white);
            }
        }

        private static Vector2 Polar(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
    }
}
