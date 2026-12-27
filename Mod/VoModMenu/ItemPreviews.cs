using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VoLegacy.Mods.VoModMenu
{
    internal sealed class ItemPreviews
    {
        private const int Size = 128;
        private const int PreviewLayer = 31;
        private static readonly Vector3 Stage = new(12000, -12000, 12000);
        private static readonly Vector3 Angle = new Vector3(0.85f, 0.55f, -1).normalized;
        private readonly Dictionary<int, Texture2D> _cache = new();
        private readonly Queue<(int Id, GameObject Source)> _pending = new();
        private readonly HashSet<int> _queued = new();
        private bool _reported;

        internal Texture2D Request(SpawnItem item)
        {
            if (item.Template == null) return null;
            var id = item.Template.GetInstanceID();
            if (_cache.TryGetValue(id, out var texture)) return texture;
            if (_queued.Add(id)) _pending.Enqueue((id, item.Template));
            return null;
        }

        internal void RenderNext()
        {
            if (_pending.Count == 0) return;
            var (id, source) = _pending.Dequeue();
            _queued.Remove(id);
            if (source == null) return;
            try
            {
                _cache[id] = Render(source);
            }
            catch (Exception error)
            {
                _cache[id] = null;
                if (_reported) return;
                _reported = true;
                Debug.LogWarning("[VoMod Menu] Item preview unavailable: " + error);
            }
        }

        internal void Clear()
        {
            _pending.Clear();
            _queued.Clear();
            foreach (var texture in _cache.Values)
                if (texture != null) Object.Destroy(texture);
            _cache.Clear();
        }

        private static Texture2D Render(GameObject source)
        {
            var root = new GameObject("VoMod Preview Stage");
            root.transform.position = Stage;
            var previousTarget = RenderTexture.active;
            RenderTexture target = null;
            Texture2D image = null;
            Material silhouette = null;
            var bakedMeshes = new List<Mesh>();
            var copies = new List<Renderer>();
            try
            {
                if (!CopyGeometry(source, root.transform, bakedMeshes, copies, true, out var bounds) &&
                    !CopyGeometry(source, root.transform, bakedMeshes, copies, false, out bounds)) return null;
                var radius = Mathf.Max(0.02f, bounds.extents.magnitude);
                var center = bounds.center;
                var eye = new GameObject("Preview Camera");
                eye.transform.SetParent(root.transform, false);
                var camera = eye.AddComponent<Camera>();
                camera.enabled = false;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.orthographic = true;
                camera.orthographicSize = radius * 1.14f;
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = radius * 10 + 0.1f;
                camera.cullingMask = 1 << PreviewLayer;
                camera.useOcclusionCulling = false;
                camera.allowHDR = false;
                camera.transform.position = center + Angle * radius * 3;
                camera.transform.rotation = Quaternion.LookRotation(center - camera.transform.position, Vector3.up);

                AddLight(root.transform, center + Angle * radius * 1.6f + Vector3.up * radius, radius, 3f);
                AddLight(root.transform, center + new Vector3(-1, 0.5f, 0.8f) * radius * 2, radius, 1.8f);

                target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                image = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                ReadCamera(camera, target, image);
                if (!HasVisiblePixels(image))
                {
                    var shader = Shader.Find("Unlit/Color");
                    if (shader == null) shader = Shader.Find("Sprites/Default");
                    if (shader == null) return null;
                    silhouette = new Material(shader) { color = Color.white };
                    foreach (var copy in copies)
                    {
                        var materials = copy.sharedMaterials;
                        for (var i = 0; i < materials.Length; i++) materials[i] = silhouette;
                        copy.sharedMaterials = materials;
                    }
                    ReadCamera(camera, target, image);
                    if (!HasVisiblePixels(image)) return null;
                }
                camera.targetTexture = null;

                var pixels = image.GetPixels32();
                for (var index = 0; index < pixels.Length; index++)
                {
                    var color = pixels[index];
                    var gray = (byte)((color.r * 54 + color.g * 183 + color.b * 19) >> 8);
                    var alpha = color.a == 0 && gray > 8 ? (byte)255 : color.a;
                    var tone = (byte)(55 + gray * 200 / 255);
                    pixels[index] = new Color32(tone, tone, tone, alpha);
                }
                image.SetPixels32(pixels);
                image.Apply(false, true);
                var completed = image;
                image = null;
                return completed;
            }
            finally
            {
                RenderTexture.active = previousTarget;
                root.SetActive(false);
                Object.Destroy(root);
                foreach (var mesh in bakedMeshes) Object.Destroy(mesh);
                if (silhouette != null) Object.Destroy(silhouette);
                if (target != null) Object.Destroy(target);
                if (image != null) Object.Destroy(image);
            }
        }

        private static void ReadCamera(Camera camera, RenderTexture target, Texture2D image)
        {
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0, false);
        }

        private static bool HasVisiblePixels(Texture2D image)
        {
            foreach (var color in image.GetPixels32())
                if (color.a > 24 || color.r > 8 || color.g > 8 || color.b > 8) return true;
            return false;
        }

        private static bool CopyGeometry(GameObject source, Transform root, List<Mesh> bakedMeshes,
                                         List<Renderer> copies, bool onlyVisible, out Bounds bounds)
        {
            var hasGeometry = false;
            bounds = default;
            var rotation = Quaternion.Inverse(source.transform.rotation);
            foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || (onlyVisible && (!renderer.enabled || !IsVisibleChild(renderer.transform, source.transform)))) continue;
                Mesh mesh = null;
                var sprite = renderer.TryCast<SpriteRenderer>();
                if (renderer.TryCast<SkinnedMeshRenderer>() is { } skinned)
                {
                    if (skinned.sharedMesh == null) continue;
                    mesh = new Mesh();
                    bakedMeshes.Add(mesh);
                    skinned.BakeMesh(mesh);
                }
                else if (sprite == null)
                {
                    var filter = renderer.gameObject.GetComponent<MeshFilter>();
                    mesh = filter == null ? null : filter.sharedMesh;
                }
                if ((sprite == null || sprite.sprite == null) && (mesh == null || mesh.vertexCount == 0)) continue;

                var part = new GameObject("Preview Mesh") { layer = PreviewLayer };
                part.transform.SetParent(root, false);
                part.transform.localPosition = rotation * (renderer.transform.position - source.transform.position);
                part.transform.localRotation = rotation * renderer.transform.rotation;
                part.transform.localScale = renderer.transform.lossyScale;
                Renderer copy;
                if (sprite != null)
                {
                    var spriteCopy = part.AddComponent<SpriteRenderer>();
                    spriteCopy.sprite = sprite.sprite;
                    spriteCopy.color = sprite.color;
                    copy = spriteCopy;
                }
                else
                {
                    part.AddComponent<MeshFilter>().sharedMesh = mesh;
                    copy = part.AddComponent<MeshRenderer>();
                }
                copy.sharedMaterials = renderer.sharedMaterials;
                copies.Add(copy);
                if (hasGeometry) bounds.Encapsulate(copy.bounds);
                else bounds = copy.bounds;
                hasGeometry = true;
            }
            return hasGeometry;
        }

        private static bool IsVisibleChild(Transform part, Transform root)
        {
            for (var current = part; current != null && current != root; current = current.parent)
                if (!current.gameObject.activeSelf) return false;
            return true;
        }

        private static void AddLight(Transform root, Vector3 position, float radius, float intensity)
        {
            var host = new GameObject("Preview Light");
            host.transform.SetParent(root, false);
            host.transform.position = position;
            var light = host.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = radius * 7;
            light.intensity = intensity;
            light.cullingMask = 1 << PreviewLayer;
            light.shadows = LightShadows.None;
        }
    }
}
