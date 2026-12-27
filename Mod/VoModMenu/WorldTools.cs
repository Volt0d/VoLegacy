using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VoLegacy.Mods.VoModMenu
{
    internal sealed record SpawnItem(string Name, GameObject Template);
    internal sealed record EspTarget(string Name, GameObject Object, Renderer[] Renderers, bool Enemy);

    internal sealed class WorldTools
    {
        private static readonly PropertyInfo[] ItemSlots = typeof(ItemSpawn).GetProperties()
            .Where(p => p.DeclaringType == typeof(ItemSpawn) && p.PropertyType == typeof(GameObject) &&
                        p.Name != "text" && p.Name != "topp").ToArray();
        private readonly List<GameObject> _spawned = new();
        private readonly List<EspTarget> _targets = new();

        internal List<SpawnItem> Items { get; } = new();
        internal IReadOnlyList<EspTarget> Targets => _targets;
        internal Camera Camera { get; private set; }
        internal bool InGame => Camera != null;
        internal int SpawnedCount => _spawned.Count;

        internal void Refresh(bool findTargets, bool rebuildCatalog = false)
        {
            var players = SceneComponents<PlayerStatus>().ToArray();
            var player = players.FirstOrDefault(value => value.gameObject.activeInHierarchy) ?? players.FirstOrDefault();
            Camera = player == null ? null : player.PlayerCam;
            if (player != null && Camera == null && player.Camera != null)
                Camera = player.Camera.GetComponentInChildren<Camera>(true);
            _targets.Clear();
            _spawned.RemoveAll(item => item == null);

            if (rebuildCatalog) BuildCatalog();
            if (player == null && Items.Count == 0)
            {
                Camera = null;
                return;
            }
            if (Camera == null || !Camera.isActiveAndEnabled)
                Camera = SceneComponents<Camera>().Where(camera => camera.isActiveAndEnabled && camera.targetTexture == null)
                    .OrderByDescending(camera => camera.pixelWidth * (long)camera.pixelHeight)
                    .ThenBy(camera => camera.depth).FirstOrDefault();
            if (!findTargets || !InGame) return;

            var seen = new HashSet<int>();
            if (player != null) AddTarget(seen, player.MomPlayer, "Spider Mom", true);
            foreach (var granny in SceneComponents<AI_Granny>())
                AddTarget(seen, granny.gameObject, "Granny", true);
            foreach (var grandpa in SceneComponents<AI_Grandpa>())
                AddTarget(seen, grandpa.gameObject, "Grandpa", true);
            foreach (var slendrina in SceneComponents<AI_Slendrina>())
                AddTarget(seen, slendrina.gameObject, "Slendrina", true);
            foreach (var item in Items) AddTarget(seen, item.Template, item.Name);
            foreach (var item in _spawned) AddTarget(seen, item, item.name);
        }

        internal void SceneChanged()
        {
            Items.Clear();
            _targets.Clear();
            Camera = null;
        }

        private void BuildCatalog()
        {
            var slots = new Dictionary<string, SpawnItem>(StringComparer.OrdinalIgnoreCase);
            foreach (var spawner in SceneComponents<ItemSpawn>())
            {
                foreach (var property in ItemSlots)
                {
                    var item = (GameObject)property.GetValue(spawner);
                    Collect(slots, item, property.Name);
                }
            }
            foreach (var inventory in SceneComponents<Inventory>())
            {
                CollectChildren(slots, inventory.ItemsPrefab);
            }
            foreach (var manager in SceneComponents<ObjectsManager>())
                CollectChildren(slots, manager.MainItems);
            Items.Clear();
            Items.AddRange(slots.Values.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase));
        }

        internal static IEnumerable<T> SceneComponents<T>() where T : Component
        {
            foreach (var component in Resources.FindObjectsOfTypeAll<T>())
            {
                if (component == null) continue;
                var scene = component.gameObject.scene;
                if (scene.IsValid() && scene.isLoaded) yield return component;
            }
        }

        private static void CollectChildren(Dictionary<string, SpawnItem> slots, GameObject root)
        {
            if (root == null) return;
            for (var i = 0; i < root.transform.childCount; i++)
                Collect(slots, root.transform.GetChild(i).gameObject, "Item");
        }

        private static void Collect(Dictionary<string, SpawnItem> slots, GameObject item, string fallback)
        {
            if (item == null || item.GetComponentInChildren<Renderer>(true) == null) return;
            var name = item.name.Replace("(Clone)", "").Replace('_', ' ').Trim();
            if (name.Length == 0) name = fallback;
            slots.TryAdd(name, new SpawnItem(name, item));
        }

        private void AddTarget(HashSet<int> seen, GameObject target, string name, bool enemy = false)
        {
            if (target == null || !target.activeInHierarchy || !target.scene.IsValid() ||
                !seen.Add(target.GetInstanceID())) return;
            var renderers = target.GetComponentsInChildren<Renderer>(false).ToArray();
            if (renderers.Length > 0) _targets.Add(new EspTarget(name, target, renderers, enemy));
        }

        internal string Spawn(SpawnItem item, int count, float distance)
        {
            _spawned.RemoveAll(obj => obj == null);
            if (!InGame || item.Template == null) return "This item is no longer available in the current room.";
            count = Math.Min(count, 64 - _spawned.Count);
            if (count <= 0) return "Spawn limit reached. Use World to remove spawned objects.";
            var view = Camera.transform;
            for (var i = 0; i < count; i++)
            {
                var spacing = (i - (count - 1) * 0.5f) * 0.45f;
                var direction = (view.forward * distance + spacing * view.right).normalized;
                var reach = Physics.Raycast(view.position, direction, out var hit, distance, ~0, QueryTriggerInteraction.Ignore)
                    ? Mathf.Max(0.45f, hit.distance - 0.35f) : distance;
                var clone = Object.Instantiate(item.Template, view.position + direction * reach, item.Template.transform.rotation);
                clone.name = item.Name;
                clone.SetActive(true);
                _spawned.Add(clone);
            }
            return count == 1 ? $"Spawned {item.Name}." : $"Spawned {count} × {item.Name}.";
        }

        internal string RemoveLast()
        {
            _spawned.RemoveAll(item => item == null);
            if (_spawned.Count == 0) return "No spawned objects to remove.";
            var last = _spawned[^1];
            var name = last.name;
            Object.Destroy(last);
            _spawned.RemoveAt(_spawned.Count - 1);
            return $"Removed {name}.";
        }

        internal string Clear()
        {
            var count = _spawned.Count;
            foreach (var item in _spawned)
                if (item != null) Object.Destroy(item);
            _spawned.Clear();
            return $"Removed {count} spawned objects.";
        }
    }
}
