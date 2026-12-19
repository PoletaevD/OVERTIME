#if UNITY_EDITOR
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace Overtime.Tests
{
    public sealed class DeadAirR02ReflexTests
    {
        private GameObject _view;
        private Camera _camera;
        private GameObject _carbine;
        private DeadAirR02Reflex _optic;
        private Transform _grip, _face, _normal;

        [SetUp]
        public void BuildActualImportedR02()
        {
            _view = new GameObject("Test weapon camera", typeof(Camera));
            _camera = _view.GetComponent<Camera>();
            _camera.enabled = false;
            _camera.fieldOfView = 64f;
            _camera.nearClipPlane = .035f;
            _camera.aspect = 16f / 9f;
            var asset = Resources.Load<GameObject>("DeadAir/DeadAirBeatGun");
            Assert.That(asset,Is.Not.Null);
            _carbine = Object.Instantiate(asset,_view.transform,false);
            _grip = Mark("GripAnchor");
            var muzzle = Mark("Muzzle");
            if (_view.transform.InverseTransformVector(muzzle.position - _grip.position).z < 0f)
                _carbine.transform.localRotation = Quaternion.Euler(0f,180f,0f);
            DeadAirPhaseRailPose.Bind(_carbine);
            _face = Mark("ScreenFaceAnchor");
            _normal = Mark("ScreenNormalAnchor");
            PutGrip(new Vector3(.245f,-.166f,.475f));
            _optic = DeadAirR02Reflex.Bind(_carbine);
            Assert.That(_optic,Is.Not.Null,"A fallback model is not the R02 calibration target.");
        }

        [TearDown]
        public void Destroy() => Object.DestroyImmediate(_view);

        [Test]
        public void R02UsesTheActualOpenVaneBodyAndFilmAndOneOpticalPoint()
        {
            var bodies = _optic.OpticRoot.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh).ToArray();
            var stock = FieldMesh.Read("Vane").Select(x=>x.Shape).ToArray();
            Assert.That(bodies,Is.EquivalentTo(stock));
            Assert.That(stock.Length,Is.EqualTo(2),"The stock open crown and its thin film are reused, not a bespoke scope.");
            Assert.That(_carbine.GetComponentsInChildren<MeshRenderer>(true).Count(e=>e.name=="R02 Vane single dot"),Is.EqualTo(1));
            Assert.That(_optic.OpticRoot.GetComponentsInChildren<Collider>(true),Is.Empty);
            Assert.That(_optic.DotVisible,Is.False);
            var legacy = new GameObject("Legacy without R02 anchors");
            legacy.transform.SetParent(_view.transform,false);
            Assert.That(DeadAirR02Reflex.Bind(legacy),Is.Null);
        }

        [Test]
        public void StockLikeHipTuckMovesCloserButKeepsTheOriginalAmberDisplayFacingTheEye()
        {
            var depth = _camera.WorldToViewportPoint(_grip.position).z;
            _optic.Present(_camera, new Vector2(.5f,.5f),0f,false);
            Assert.That(_camera.WorldToViewportPoint(_grip.position).z,Is.LessThan(depth-.105f));
            Assert.That(_optic.DotVisible,Is.False);
            var view = _camera.WorldToViewportPoint(_face.position);
            Assert.That(view.z,Is.GreaterThanOrEqualTo(DeadAirR02Reflex.MinimumCrtDepth-.0001f));
            Assert.That(view.x,Is.InRange(.48f,.94f));
            Assert.That(view.y,Is.InRange(.11f,.58f));
            Assert.That(Vector3.Dot((_normal.position-_face.position).normalized,(_camera.transform.position-_face.position).normalized),
                Is.GreaterThan(.26f));
            var mesh = Mark("Primary_Rear_Grip_Loop").GetComponentInChildren<MeshRenderer>();
            Assert.That(mesh,Is.Not.Null);
            var corner = 1f;
            for (var x = -1; x <= 1; x += 2)
            for (var y = -1; y <= 1; y += 2)
            for (var z = -1; z <= 1; z += 2)
            {
                var point = mesh.bounds.center + Vector3.Scale(mesh.bounds.extents,new Vector3(x,y,z));
                var projected = _camera.WorldToViewportPoint(point);
                if (projected.z > _camera.nearClipPlane)
                    corner = Mathf.Min(corner,projected.y);
            }
            Assert.That(corner,Is.LessThan(.05f),"Part of the grip should leave the lower frame.");
        }

        [Test]
        public void FullAdsProjectsPhysicalFilmAndSingleDotOnTheGameplayLineAndNotViceVersa()
        {
            PutGrip(new Vector3(.160f,-.161f,.520f));
            var actualAim = new Vector2(.496f,.503f);
            var ray = _camera.ViewportPointToRay(actualAim);
            _optic.Present(_camera,actualAim,1f,false);
            Assert.That(_optic.DotVisible,Is.True);
            var film = _camera.WorldToViewportPoint(_optic.LensPosition);
            var light = _camera.WorldToViewportPoint(_optic.DotPosition);
            foreach (var point in new[]{ film,light })
            {
                Assert.That(point.x,Is.EqualTo(actualAim.x).Within(.00005f));
                Assert.That(point.y,Is.EqualTo(actualAim.y).Within(.00005f));
            }
            Assert.That(_camera.ViewportPointToRay(actualAim).direction,Is.EqualTo(ray.direction));
            Assert.That(Vector3.Dot(_optic.OpticRoot.forward,ray.direction),Is.GreaterThan(.99994f));
            Assert.That(Vector3.Dot((Mark("GunFrontAnchor").position-Mark("Muzzle").position).normalized,ray.direction),
                Is.GreaterThan(.99992f),"Straight actual forebody, not an off-axis rig with a centered HUD dot.");
            Assert.That(Vector3.Dot(_optic.OpticRoot.up,_camera.transform.up),Is.GreaterThan(.999f));
            Assert.That(film.z,Is.EqualTo(.365f).Within(.0002f));
            Assert.That(_camera.WorldToViewportPoint(_grip.position).z,Is.LessThan(.31f));
            _optic.Present(_camera,actualAim,1f,true);
            Assert.That(_optic.DotVisible,Is.False);
        }

        [Test]
        public void ActualOpaqueR02TrianglesCannotMaskTheOpticalDot()
        {
            PutGrip(new Vector3(.160f,-.161f,.520f));
            var aim = new Vector2(.5f,.5f);
            _optic.Present(_camera,aim,1f,false);
            var dot = _camera.WorldToViewportPoint(_optic.DotPosition);
            Assert.That(_optic.DotVisible, Is.True);
            AssertAperture(_camera, _carbine.transform, dot);

            // Prove the QA was not fooled by transparent dot flags or disabled
            // colliders. A real foreground opaque mesh must reject the same ray.
            var blockingMesh = FieldMesh.Child(_carbine.transform,"Opaque control mesh (no collider)");
            blockingMesh.position = _camera.ViewportToWorldPoint(new Vector3(dot.x,dot.y,.115f));
            blockingMesh.localScale = Vector3.one*.015f;
            blockingMesh.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var draw = blockingMesh.gameObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial = FieldMesh.Finish(false);
            Assert.That(blockingMesh.GetComponent<Collider>(), Is.Null);
            Assert.That(FirstOpaqueBlocker(_camera, _carbine.transform, dot), Is.EqualTo(blockingMesh.name));
            Object.DestroyImmediate(blockingMesh.gameObject);
            AssertAperture(_camera, _carbine.transform, dot);
        }

        internal static void AssertAperture(Camera camera, Transform body, Vector3 dot)
        {
            // Sample center and a minimum 8px opening, plus extra reading/aim
            // contrast space directly below the optic on the closest stock.
            foreach (var xy in new[] {
                Vector2.zero, Vector2.left*4f, Vector2.right*4f, Vector2.up*4f, Vector2.down*4f,
                new Vector2(-4f,-4f), new Vector2(4f,-4f), Vector2.down*12f})
            {
                var point = dot + new Vector3(xy.x/1280f,xy.y/720f,0f);
                Assert.That(FirstOpaqueBlocker(camera,body,point),Is.Null,$"Opaque R02 geometry at offset {xy} from centered optic.");
            }
        }

        private static string FirstOpaqueBlocker(Camera camera, Transform body, Vector3 target)
        {
            var shot = camera.ViewportPointToRay(target);
            var end = camera.ViewportToWorldPoint(target);
            var nearest = Vector3.Dot(end-shot.origin,shot.direction)-.00025f;
            string blocker = null;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>(false))
            {
                if (!filter.TryGetComponent<MeshRenderer>(out var draw) || !draw.enabled ||
                    !draw.bounds.IntersectRay(shot,out var nearBound) || nearBound >= nearest ||
                    filter.sharedMesh == null) continue;
                var materials = draw.sharedMaterials;
                if (materials.Length != 0 && materials.All(m=>m != null && m.renderQueue >= (int)RenderQueue.Transparent)) continue;

                // UnityEditor.MeshUtility reads production imported triangles even
                // with mesh.isReadable=false (without changing the FBX importer).
                // We need the renderer, not its deliberately disabled colliders.
                using var acquired = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
                var mesh = acquired[0];
                using var vertices = new NativeArray<Vector3>(mesh.vertexCount,Allocator.Temp);
                mesh.GetVertices(vertices);
                var mtx = filter.transform.worldToLocalMatrix;
                var origin = mtx.MultiplyPoint3x4(shot.origin);
                var direction = mtx.MultiplyVector(shot.direction);
                for (var n = 0; n < mesh.subMeshCount; n++)
                {
                    if (n < materials.Length && materials[n] != null &&
                        materials[n].renderQueue >= (int)RenderQueue.Transparent) continue;
                    var info = mesh.GetSubMesh(n);
                    if (info.topology != MeshTopology.Triangles) continue;
                    using var indices = new NativeArray<int>(info.indexCount,Allocator.Temp);
                    mesh.GetIndices(indices,n,true);
                    for (var i = 0; i + 2 < indices.Length; i += 3)
                    {
                        if (!IntersectTriangle(origin,direction,vertices[indices[i]],vertices[indices[i+1]],vertices[indices[i+2]],
                                out var distance) || distance >= nearest)
                            continue;
                        nearest = distance;
                        blocker = filter.name;
                    }
                }
            }

            return blocker;
        }

        private static bool IntersectTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float distance)
        {
            distance = 0f;
            var ab = b-a;
            var ac = c-a;
            var cross = Vector3.Cross(direction,ac);
            var determinant = Vector3.Dot(ab,cross);
            if (Mathf.Abs(determinant) < .000000001f) return false;
            var offset = origin-a;
            var u = Vector3.Dot(offset,cross)/determinant;
            if (u < -.0001f || u > 1.0001f) return false;
            var side = Vector3.Cross(offset,ab);
            var v = Vector3.Dot(direction,side)/determinant;
            if (v < -.0001f || u+v > 1.0001f) return false;
            distance = Vector3.Dot(ac,side)/determinant;
            return distance >= 0f;
        }

        [Test]
        public void OptionalRearGlassEdgesTrimOnlyTheNecessaryHipFraming()
        {
            var points = new[]
            {
                new Vector3(.19f,-.076f,.16f), new Vector3(.216f,-.076f,.15f),
                new Vector3(.165f,-.076f,.18f), new Vector3(.194f,-.102f,.179f), new Vector3(.184f,-.048f,.155f)
            };
            var anchors = new Transform[points.Length];
            for (var i = 0; i < anchors.Length; i++)
            {
                anchors[i] = new GameObject("Synthetic recessed CRT edge").transform;
                anchors[i].SetParent(_view.transform,false);
                anchors[i].localPosition = points[i];
            }

            var trim = DeadAirR02Reflex.HipFramingAdjustment(_camera,anchors);
            Assert.That(trim.x,Is.LessThan(0f));
            Assert.That(trim.z,Is.GreaterThan(0f));
            foreach (var mark in anchors)
            {
                mark.localPosition += trim;
                var p = _camera.WorldToViewportPoint(mark.position);
                Assert.That(p.x,Is.InRange(.1099f,.9551f));
                Assert.That(p.y,Is.InRange(.1039f,.7901f));
                Assert.That(p.z,Is.GreaterThanOrEqualTo(.1759f));
            }
            Assert.That(DeadAirR02Reflex.HipFramingAdjustment(_camera,anchors).magnitude,Is.LessThan(.0002f));
        }

        private Transform Mark(string name) => _carbine.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name);
        private void PutGrip(Vector3 point) => _carbine.transform.position += _camera.transform.TransformPoint(point) - _grip.position;
    }
}
#endif
