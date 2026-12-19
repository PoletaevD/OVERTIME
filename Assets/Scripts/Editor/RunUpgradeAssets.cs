using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Overtime.Editor
{
    internal sealed class RunUpgradeAssets
    {
        internal const string CatalogPath = "Assets/Settings/Run Upgrades.asset";
        internal RunUpgradeCatalog LoadOrCreate()
        {
            // The authored catalog and its GUID are checked into the project. Generating
            // an old or empty substitute would silently corrupt scene bindings.
            return AssetDatabase.LoadAssetAtPath<RunUpgradeCatalog>(CatalogPath)
                ?? throw new System.InvalidOperationException("Missing authored run catalog: " + CatalogPath);
        }

        internal Sprite CreateIcon(string path, string paths)
        {
            const int size = 96;
            var pixels = new Color32[size * size];
            foreach (var stroke in paths.Split('|'))
            {
                var points = stroke.Split(' ');
                for (var index = 1; index < points.Length; index++)
                {
                    Paint(pixels, size, ReadPoint(points[index - 1]), ReadPoint(points[index]));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private Vector2 ReadPoint(string text)
        {
            var parts = text.Split(',');
            return new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture));
        }

        private void Paint(Color32[] pixels, int size, Vector2 from, Vector2 to)
        {
            var direction = to - from;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var point = new Vector2(x + 0.5f, y + 0.5f) * (32f / size);
                    var t = Mathf.Clamp01(Vector2.Dot(point - from, direction) / direction.sqrMagnitude);
                    var distance = Vector2.Distance(point, from + direction * t);
                    var alpha = (byte)(255f * Mathf.Clamp01((1.12f - distance) * 3f));
                    var index = y * size + x;
                    pixels[index] = new Color32(255, 255, 255, (byte)Mathf.Max(alpha, pixels[index].a));
                }
            }
        }
    }
}
