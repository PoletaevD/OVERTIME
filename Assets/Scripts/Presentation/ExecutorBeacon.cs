using UnityEngine;

namespace Overtime
{
    // A restrained camera-side key keeps the ceramic silhouette visible against the unlit half
    // of the chamber. The core itself emits light only when the actual damage node is exposed.
    internal sealed class ExecutorBeacon : MonoBehaviour
    {
        private ExecutorBossController _boss;
        private Light _key, _rim, _core;

        internal void Bind(ExecutorBossController boss)
        {
            if (_boss != null) return;
            _boss = boss;
            _key = Lamp("Inspection",new Color(1f,.91f,.8f),14f,8.5f);
            _rim = Lamp("Edge",new Color(.42f,.83f,1f),6.25f,5.15f);
            _core = Lamp("Intake",new Color(1f,.73f,.21f),1.25f,3.3f);
            _core.enabled = false;
        }

        private Light Lamp(string part, Color color, float energy, float range)
        {
            var lamp = new GameObject("EX-01 / "+part).AddComponent<Light>();
            lamp.transform.SetParent(transform,false);
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.color = color;
            lamp.range = range;
            lamp.intensity = energy;
            return lamp;
        }

        private void LateUpdate()
        {
            if (_boss == null || _boss.Arena == null) return;
            var active = _boss.Health.Alive;
            _key.enabled = _rim.enabled = active;
            _core.enabled = active && (_boss.State.OpenNodes & ExecutorNodes.Core) != 0 && _boss.Rig.Nodes[0].enabled;
            if (!active) return;
            var up = _boss.Arena.Center.up;
            var at = _boss.Rig.Center - up*.57f;
            var viewer = Vector3.ProjectOnPlane(_boss.Target-at,up).normalized;
            if (viewer.sqrMagnitude < .01f) viewer = -_boss.Arena.Center.forward;
            var right = Vector3.Cross(up,viewer);
            _key.transform.position = at+viewer*4.4f+right*2f+up*2.94f;
            _rim.transform.position = at-viewer*1.3f-right*2.9f+up*1.95f;
            if (_core.enabled) _core.transform.position = _boss.Rig.Nodes[0].bounds.center + viewer*.14f + up*.035f;
        }
    }
}
