using UnityEngine;
using UnityEngine.UI;

namespace Overtime
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ModuleGlyph : MaskableGraphic
    {
        private ModuleInlay _die;
        private Color _grade;

        internal void SetArtwork(ModuleInlay die, Color grade)
        {
            _die = die;
            _grade = grade;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper output)
        {
            output.Clear();
            _die?.Print(output, GetPixelAdjustedRect(), _grade);
        }
    }
}
