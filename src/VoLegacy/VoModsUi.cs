using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using BepInEx;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace VoLegacy
{
    /// <summary>
    /// Builds the "VoMods" main-menu button (a clone of the Shop button)
    /// and the full-screen VoMods tab.
    /// </summary>
    internal static class VoModsUi
    {
        private const string MainButtonName = "VoModsButton";
        private const float Gap = 15f;
        private const int PageSize = 7;

        private static readonly Color Frame = new Color32(15, 15, 15, 255);
        private static readonly Color Panel = new Color32(25, 25, 25, 255);
        private static readonly Color Surface = new Color32(43, 43, 43, 255);
        private static readonly Color Accent = new Color32(100, 100, 100, 255);
        private static readonly Color Ink = Color.white;
        private static readonly Color Muted = new Color32(191, 191, 191, 255);
        private static readonly Button[] Rows = new Button[PageSize];
        private static readonly GameObject[] RowNames = new GameObject[PageSize];
        private static readonly GameObject[] RowStates = new GameObject[PageSize];
        private static Button _template;
        private static Button _mainButton;
        private static GameObject _root;
        private static GameObject _listHeading;
        private static GameObject _empty;
        private static GameObject _detailsTitle;
        private static GameObject _details;
        private static GameObject _message;
        private static GameObject _page;
        private static Button _installButton;
        private static Button _toggleButton;
        private static Button _removeButton;
        private static Button _upButton;
        private static Button _downButton;
        private static Button _installedTab;
        private static Button _inboxTab;
        private static Button _folderButton;
        private static Button _previousPage;
        private static Button _nextPage;
        private static List<ModPackage> _packages = new();
        private static List<ModSetting> _order = new();
        private static bool _inbox;
        private static int _selected;
        private static string _pendingRemoval;

        public static bool IsOpen => _root != null;

        // ------------------------------------------------------------------
        // Main-menu button
        // ------------------------------------------------------------------

        /// <summary>Called once per second: makes sure the VoMods button exists under Shop.</summary>
        public static void Tick()
        {
            if (_mainButton != null) return;

            var shop = FindShopButton();
            if (shop == null) return;

            _template = shop;
            CreateMainButton(shop);
        }

        private static Button FindShopButton()
        {
            var key = Plugin.ShopButtonName.Value.Trim();
            if (key.Length == 0) key = "shop";

            foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
            {
                if (b == null || !b.gameObject.scene.IsValid()) continue;   // skip prefabs/assets
                if (!b.gameObject.activeInHierarchy) continue;
                if (b.name.StartsWith("VoMods")) continue;

                if (b.name.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                    GetText(b.gameObject).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    return b;
            }
            return null;
        }

        private static void CreateMainButton(Button shop)
        {
            var clone = Object.Instantiate(shop.gameObject, shop.transform.parent);
            clone.name = MainButtonName;
            clone.SetActive(true);
            clone.transform.SetSiblingIndex(shop.transform.GetSiblingIndex() + 1);

            StripScripts(clone);

            // Position: directly under Shop (a Layout Group does it by itself)
            if (shop.transform.parent.GetComponent<LayoutGroup>() == null)
            {
                var shopRt = shop.GetComponent<RectTransform>();
                var rt = clone.GetComponent<RectTransform>();
                rt.anchoredPosition = shopRt.anchoredPosition - new Vector2(0f, shopRt.rect.height + Gap);
            }

            SetText(clone, Plugin.ButtonLabel.Value);

            var btn = clone.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener((UnityAction)(() => Open()));

            _mainButton = btn;
            Plugin.Logger.LogInfo($"VoMods button created under '{shop.name}'");
        }

        // ------------------------------------------------------------------
        // VoMods tab
        // ------------------------------------------------------------------

        public static void Open()
        {
            if (IsOpen || _template == null) return;
            try
            {
                Build();
            }
            catch (Exception ex)
            {
                Close();
                Plugin.Logger.LogError("Could not open VoMods: " + ex);
            }
        }

        public static void Close()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _pendingRemoval = null;
        }

        private static void Build()
        {
            var canvasGo = new GameObject("VoModsCanvas");
            _root = canvasGo;
            canvasGo.AddComponent<RectTransform>();
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Full-screen dark background (also blocks clicks on the menu below)
            var bg = NewRect("Background", canvasGo.transform);
            var bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bg.AddComponent<Image>();
            bgImg.color = Color.black;

            var body = MakeSurface(canvasGo.transform, "Window", Frame, 0, 0, 1640, 920).transform;
            MakeSurface(body, "TopEdge", Accent, 0, 458, 1640, 4);
            MakeLabel(body, "VoMods", 62, -470, 386, 620, 76, Ink);
            MakeLabel(body, "Granny Legacy / Mod Manager", 28, -470, 329, 620, 42, Muted);
            MakeButton(body, "Back / Esc", 660, 381, 235, 58, Close);

            _installedTab = MakeButton(body, "Installed Mods", -633, 267, 294, 58, () => ChangeMode(false));
            _inboxTab = MakeButton(body, "Add Mods", -343, 267, 262, 58, () => ChangeMode(true));
            _folderButton = MakeButton(body, "Open Mods Folder", 356, 267, 470, 58,
                () => OpenPath(() => _inbox ? ModPackages.InboxDir : ModPackages.InstalledDir));
            MakeButton(body, "Refresh", 689, 267, 177, 58, () => RefreshList());

            var list = MakeSurface(body, "List", Panel, -339, -57, 882, 552).transform;
            _listHeading = MakeLabel(list, "", 28, 0, 239, 822, 38, Muted);
            _empty = MakeLabel(list, "", 31, 0, 30, 770, 186, Ink, TextAnchor.MiddleCenter);
            for (var row = 0; row < PageSize; row++)
            {
                var offset = row;
                var button = MakeButton(list, "", 0, 185 - row * 58, 822, 51,
                    () => Select(_selected / PageSize * PageSize + offset - _selected));
                Rows[row] = button;
                RowNames[row] = MakeLabel(button.transform, "", 28, -104, 0, 575, 48, Ink);
                RowStates[row] = MakeLabel(button.transform, "", 24, 290, 0, 185, 48, Ink, TextAnchor.MiddleRight);
            }
            _previousPage = MakeButton(list, "Previous", -327, -230, 170, 45, () => ChangePage(-1));
            _nextPage = MakeButton(list, "Next", 327, -230, 170, 45, () => ChangePage(1));
            _page = MakeLabel(list, "", 24, 0, -230, 270, 45, Muted, TextAnchor.MiddleCenter);

            var details = MakeSurface(body, "Details", Panel, 453, -57, 648, 552).transform;
            MakeLabel(details, "Mod Details", 28, 0, 239, 588, 38, Muted);
            _detailsTitle = MakeLabel(details, "", 36, 0, 177, 588, 66, Ink);
            _details = MakeLabel(details, "", 28, 0, 35, 588, 184, Muted, TextAnchor.UpperLeft);
            _installButton = MakeButton(details, "Install Mod", 0, -111, 588, 62,
                () => ChangePackage("Installed. Go to Installed Mods to enable it.", ModPackages.Install), Accent);
            _toggleButton = MakeButton(details, "Enable Mod", 0, -111, 588, 62, Toggle, Accent);
            _upButton = MakeButton(details, "Load Earlier", -150, -180, 288, 54, () => Move(-1));
            _downButton = MakeButton(details, "Load Later", 150, -180, 288, 54, () => Move(1));
            _removeButton = MakeButton(details, "Remove Mod", 0, -238, 588, 48, Remove);

            _message = MakeLabel(body, "", 26, -140, -389, 1280, 76, Ink);
            MakeButton(body, "Open Log", 689, -389, 177, 54,
                () => OpenPath(() => Path.Combine(Paths.BepInExRootPath, "LogOutput.log")));
            _inbox = false;
            _selected = 0;
            RefreshList();
        }

        private static void ChangeMode(bool inbox)
        {
            if (_inbox == inbox) return;
            _inbox = inbox;
            _selected = 0;
            RefreshList();
        }

        private static void ChangePage(int direction)
        {
            Select((_selected / PageSize + direction) * PageSize - _selected);
        }

        private static void RefreshList(string message = null)
        {
            _pendingRemoval = null;
            _packages.Clear();
            _order.Clear();
            try
            {
                var packages = ModPackages.Scan(_inbox ? ModPackages.InboxDir : ModPackages.InstalledDir);
                if (!_inbox)
                {
                    _order = ModPackages.ReadOrder(packages);
                    var byId = packages.Where(p => p.Manifest != null).ToDictionary(p => p.Manifest.Id);
                    _packages.AddRange(_order.Select(setting => byId[setting.Id]));
                    packages.RemoveAll(p => p.Manifest != null);
                }
                _packages.AddRange(packages);
            }
            catch (Exception ex)
            {
                message = ex.Message;
                Plugin.Logger.LogError(ex);
            }
            Select(0, message);
        }

        private static void Select(int delta, string message = null)
        {
            _pendingRemoval = null;
            _selected = Math.Clamp(_selected + delta, 0, Math.Max(0, _packages.Count - 1));
            var selected = _packages.Count == 0 ? null : _packages[_selected];
            var valid = selected?.Manifest != null;
            var enabled = !_inbox && valid && _order[_selected].Enabled;
            var start = _selected / PageSize * PageSize;
            for (var row = 0; row < PageSize; row++)
            {
                var index = start + row;
                Rows[row].gameObject.SetActive(index < _packages.Count);
                if (index >= _packages.Count) continue;
                var package = _packages[index];
                var state = package.Error != null ? "Invalid" : _inbox ? "Ready" :
                    _order[index].Enabled ? "Enabled" : "Disabled";
                Rows[row].targetGraphic.color = index == _selected ? Accent : Surface;
                SetText(RowNames[row], $"{index + 1}.  {Shorten(package.Name, 37)}");
                SetText(RowStates[row], state);
            }
            var pageCount = (_packages.Count + PageSize - 1) / PageSize;
            _previousPage.gameObject.SetActive(pageCount > 1);
            _nextPage.gameObject.SetActive(pageCount > 1);
            _previousPage.interactable = start > 0;
            _nextPage.interactable = start + PageSize < _packages.Count;
            SetText(_page, pageCount > 1 ? $"Page {start / PageSize + 1} of {pageCount}" : "");
            SetText(_listHeading, _inbox ? $"Packages ready to install ({_packages.Count})" : $"Load order ({_packages.Count})");
            _empty.SetActive(selected == null);
            SetText(_empty, _inbox ? "No .legm files found." : "No mods installed.");
            _installedTab.targetGraphic.color = _inbox ? Surface : Accent;
            _inboxTab.targetGraphic.color = _inbox ? Accent : Surface;
            SetText(_folderButton.gameObject, _inbox ? "Open Install Folder" : "Open Mods Folder");
            SetText(_detailsTitle, selected == null ? (_inbox ? "Add a mod" : "Get started") : Shorten(selected.Name, 34));
            SetText(_details, Describe(selected, enabled));
            SetText(_message, message ?? (_inbox
                ? "Installed packages start disabled."
                : "Mods load from top to bottom. Restart the game to apply changes."));
            SetText(_toggleButton.gameObject, enabled ? "Disable Mod" : "Enable Mod");
            SetText(_removeButton.gameObject, "Remove Mod");
            _installButton.gameObject.SetActive(_inbox && valid);
            _toggleButton.gameObject.SetActive(!_inbox && valid);
            _removeButton.gameObject.SetActive(!_inbox && selected != null);
            _upButton.gameObject.SetActive(!_inbox && valid && _order.Count > 1);
            _upButton.interactable = valid && _selected > 0;
            _downButton.gameObject.SetActive(!_inbox && valid && _order.Count > 1);
            _downButton.interactable = valid && _selected + 1 < _order.Count;
        }

        private static string Shorten(string text, int length) =>
            text.Length <= length ? text : text[..(length - 3)] + "...";

        private static string Describe(ModPackage selected, bool enabled)
        {
            if (selected == null)
                return _inbox
                    ? "1. Open the install folder.\n2. Copy your .legm file there.\n3. Click Refresh and select the file."
                    : "Choose Add Mods to install a .legm package.";
            if (selected.Error != null) return "Package cannot be loaded.\n\n" + Shorten(selected.Error, 160);

            var version = $"Version: {Shorten(selected.Manifest.Version, 34)}";
            if (_inbox) return version + "\n\nSelect Install Mod to add this package.";
            ModPackages.RuntimeStatus.TryGetValue(selected.Manifest.Id, out var status);
            return $"{version}\nNext launch: {(enabled ? "Enabled" : "Disabled")}\nThis session: {status ?? "Not loaded"}";
        }

        private static void Toggle()
        {
            ChangePackage("Saved. Restart the game to apply.", _ =>
            {
                var setting = _order[_selected];
                _order[_selected] = setting with { Enabled = !setting.Enabled };
                ModPackages.SaveOrder(_order);
            });
        }

        private static void Move(int delta)
        {
            ChangePackage("Load order saved. Restart the game to apply.", _ =>
            {
                var target = _selected + delta;
                (_order[_selected], _order[target]) = (_order[target], _order[_selected]);
                ModPackages.SaveOrder(_order);
                _selected = target;
            });
        }

        private static void Remove()
        {
            var package = _packages[_selected];
            if (_pendingRemoval != package.Path)
            {
                _pendingRemoval = package.Path;
                SetText(_removeButton.gameObject, "Confirm Removal");
                SetText(_message, $"Remove {Shorten(package.Name, 45)}? Click Confirm Removal to proceed.");
                return;
            }
            ChangePackage("Removed. Restart the game to unload it.", p =>
            {
                if (p.Manifest != null)
                {
                    _order.RemoveAt(_selected);
                    ModPackages.SaveOrder(_order);
                }
                File.Delete(p.Path);
            });
        }

        private static void ChangePackage(string message, Action<ModPackage> action)
        {
            try
            {
                action(_packages[_selected]);
            }
            catch (Exception ex)
            {
                message = "Could not apply the change: " + Shorten(ex.Message, 110);
                Plugin.Logger.LogError(ex);
            }
            RefreshList(message);
        }

        private static void OpenPath(Func<string> getPath)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = getPath(), UseShellExecute = true });
            }
            catch (Exception e)
            {
                SetText(_message, "Could not open the folder or log. " + Shorten(e.Message, 90));
                Plugin.Logger.LogError(e);
            }
        }

        // ------------------------------------------------------------------
        // UI helpers
        // ------------------------------------------------------------------

        private static GameObject NewRect(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.AddComponent<RectTransform>();
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Place(GameObject go, Vector2 pos, Vector2 size)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static Image MakeSurface(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            var go = NewRect("VoMods_" + name, parent);
            Place(go, new Vector2(x, y), new Vector2(width, height));
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button MakeButton(Transform parent, string text, float x, float y, float width, float height,
                                         Action onClick, Color? color = null)
        {
            var background = MakeSurface(parent, text.Length == 0 ? "ModRow" : text, color ?? Surface, x, y, width, height);
            background.raycastTarget = true;
            var go = background.gameObject;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = background;
            btn.onClick = new Button.ButtonClickedEvent();
            if (text.Length > 0)
                MakeLabel(go.transform, text, 28, 0, 0, width - 16, height, Ink, TextAnchor.MiddleCenter);
            btn.onClick.AddListener((UnityAction)(() => onClick()));
            return btn;
        }

        /// <summary>Clones the text object of the Shop button so the font/style match the game.</summary>
        private static GameObject MakeLabel(Transform parent, string text, int size, float x, float y,
                                            float width, float height, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            GameObject src = null;
            var tmp = _template.gameObject.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) src = tmp.gameObject;
            else
            {
                var t = _template.gameObject.GetComponentInChildren<Text>(true);
                if (t != null) src = t.gameObject;
            }
            if (src == null)
            {
                Plugin.Logger.LogWarning("No text component found on the Shop button.");
                return null;
            }

            var go = Object.Instantiate(src, parent, false);
            go.name = "VoMods_Label";
            go.SetActive(true);
            StripScripts(go);
            Place(go, new Vector2(x, y), new Vector2(width, height));
            go.transform.localScale = Vector3.one;

            var tm = go.GetComponent<TMP_Text>();
            if (tm != null)
            {
                tm.enableAutoSizing = false;
                tm.fontSize = size;
                tm.color = color;
                tm.raycastTarget = false;
                tm.richText = false;
                tm.alignment = alignment switch
                {
                    TextAnchor.MiddleCenter => TextAlignmentOptions.Center,
                    TextAnchor.MiddleRight => TextAlignmentOptions.Right,
                    TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                    _ => TextAlignmentOptions.Left
                };
                tm.text = text;
            }
            else
            {
                var lt = go.GetComponent<Text>();
                lt.fontSize = size;
                lt.color = color;
                lt.raycastTarget = false;
                lt.supportRichText = false;
                lt.alignment = alignment;
                lt.text = text;
            }
            return go;
        }

        private static void SetText(GameObject go, string text)
        {
            if (go == null) return;
            var tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) { tmp.text = text; return; }
            var t = go.GetComponentInChildren<Text>(true);
            if (t != null) t.text = text;
        }

        private static string GetText(GameObject go)
        {
            var tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) return tmp.text ?? "";
            var t = go.GetComponentInChildren<Text>(true);
            return t != null ? (t.text ?? "") : "";
        }

        /// <summary>
        /// Removes the game's own behaviours from a cloned object (so the clone cannot
        /// trigger the original Shop logic) but keeps the visuals: Button, Image, Text, effects.
        /// </summary>
        private static void StripScripts(GameObject root)
        {
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb.TryCast<Graphic>() != null) continue;
                if (mb.TryCast<Selectable>() != null) continue;
                if (mb.TryCast<BaseMeshEffect>() != null) continue;
                Object.Destroy(mb);
            }
        }
    }
}
