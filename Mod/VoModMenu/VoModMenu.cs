using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VoLegacy.Mods.VoModMenu
{
    public sealed class VoModMenu : ILegacyMod
    {
        public void Load(string packageDirectory)
        {
            var menu = new MenuController();
            ModRuntime.Updating += menu.Update;
            ModRuntime.LateUpdating += menu.LateUpdate;
            ModRuntime.DrawingGui += menu.Draw;
        }
    }

    internal sealed class MenuController
    {
        private const int RowsPerPage = 6;
        private const string FavoritesKey = "VoModMenu.Favorites";
        private const float ScreenWidth = 860;
        private const float ScreenHeight = 560;
        private static readonly Color Border = Gray(0.27f);
        private static readonly Color Panel = Gray(0.055f);
        private static readonly Color Surface = Gray(0.13f);
        private static readonly Color Hover = Gray(0.22f);
        private static readonly Color Selected = Gray(0.31f);
        private static readonly Color Muted = Gray(0.72f);
        private readonly WorldTools _world = new();
        private readonly ItemIcons _icons = new();
        private readonly ItemPreviews _previews = new();
        private readonly SessionTools _session = new();
        private readonly InputCapture _capture = new();
        private readonly HashSet<string> _favorites = LoadFavorites();
        private static readonly int[] Quantities = { 1, 3, 5 };
        private static readonly int[] Ranges = { 20, 40, 60, 100 };
        private static readonly float[] Distances = { 1.25f, 2.25f, 3.5f };
        private bool _open;
        private bool _insertDown;
        private bool _escapeDown;
        private bool _mouseDown;
        private bool _clickPending;
        private Vector2 _pressPoint;
        private Vector2 _releasePoint;
        private Vector2 _pointer;
        private Vector2 _menuOrigin;
        private float _menuScale;
        private bool _esp;
        private bool _boxes = true;
        private bool _lines;
        private bool _labels = true;
        private bool _enemies = true;
        private bool _items = true;
        private bool _reportedError;
        private bool _editingSearch;
        private bool _catalogReady;
        private int _scene;
        private int _tab;
        private int _page;
        private int _category;
        private int _quantity;
        private int _range = 2;
        private int _distance = 1;
        private float _nextRefresh;
        private string _filter = "";
        private string _selectedItem;
        private string _status = "Select an item or change a setting.";
        private string _confirm;
        private Func<string> _action;
        private GUIStyle _label;
        private GUIStyle _center;
        private GUIStyle _heading;
        private GUIStyle _small;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        public void Update()
        {
            try
            {
                var scene = SceneManager.GetActiveScene().handle;
                if (scene != _scene)
                {
                    Close();
                    _session.SceneChanged();
                    _world.SceneChanged();
                    _previews.Clear();
                    _scene = scene;
                    _catalogReady = false;
                    _nextRefresh = 0;
                }
                var focused = Application.isFocused;
                var insert = focused && (GetAsyncKeyState(0x2D) & 0x8000) != 0;
                if (insert && !_insertDown)
                {
                    if (_open) Close();
                    else Open();
                }
                _insertDown = insert;
                var escape = focused && _open && (GetAsyncKeyState(0x1B) & 0x8000) != 0;
                if (_escapeDown && !escape && focused && _open) Close();
                _escapeDown = escape;
                ReadPointer(focused);
                if (_action != null)
                {
                    var action = _action;
                    _action = null;
                    _status = action();
                    _nextRefresh = 0;
                }
                if (Time.unscaledTime < _nextRefresh) return;
                _nextRefresh = Time.unscaledTime + 0.4f;
                if (_open || _esp || _session.Enabled) RefreshWorld();
                LocalRewards.Refresh();
            }
            catch (Exception ex)
            {
                Report(ex);
                Close();
            }
        }

        public void LateUpdate()
        {
            try
            {
                _capture.Maintain();
                _session.Apply(_world.Camera, _open);
                if (_open && _tab <= 1) _previews.RenderNext();
            }
            catch (Exception ex)
            {
                Report(ex);
                Close();
            }
        }

        private void Open()
        {
            RefreshWorld();
            _open = true;
            _capture.Open(_world.InGame);
        }

        private void Close()
        {
            if (!_open) return;
            _open = false;
            _confirm = null;
            _clickPending = false;
            _mouseDown = false;
            _editingSearch = false;
            _capture.Close();
        }

        private void RefreshWorld()
        {
            _world.Refresh(_esp, !_catalogReady);
            _catalogReady = _world.InGame && _world.Items.Count > 0;
        }

        private void ReadPointer(bool focused)
        {
            if (!_open || !focused || !InputCapture.TryGetPointer(out _pointer))
            {
                _mouseDown = false;
                _clickPending = false;
                return;
            }
            var down = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            if (down && !_mouseDown) _pressPoint = _pointer;
            if (!down && _mouseDown)
            {
                _releasePoint = _pointer;
                _clickPending = true;
            }
            _mouseDown = down;
        }

        public void Draw()
        {
            if (!_open && !_esp) return;
            var matrix = GUI.matrix;
            var depth = GUI.depth;
            try
            {
                InitializeStyles();
                GUI.depth = -100;
                if (!_open && _esp && _world.InGame && Event.current.type == EventType.Repaint) DrawEsp();
                if (!_open) return;

                _menuScale = Mathf.Min(Screen.width / 960f, Screen.height / 650f);
                _menuOrigin = new Vector2((Screen.width - ScreenWidth * _menuScale) / 2, (Screen.height - ScreenHeight * _menuScale) / 2);
                GUI.matrix = Matrix4x4.TRS(_menuOrigin, Quaternion.identity, new Vector3(_menuScale, _menuScale, 1));
                DrawMenu();
                if (Event.current.type == EventType.Repaint) _clickPending = false;
            }
            catch (Exception ex)
            {
                Report(ex);
                Close();
            }
            finally
            {
                GUI.matrix = matrix;
                GUI.depth = depth;
            }
        }

        private void DrawMenu()
        {
            Fill(new Rect(0, 0, ScreenWidth, ScreenHeight), Border, 18);
            Fill(new Rect(1.5f, 1.5f, ScreenWidth - 3, ScreenHeight - 3), Panel, 17);
            GUI.Label(new Rect(24, 15, 500, 42), "VoMod Menu", _heading);
            GUI.Label(new Rect(25, 56, 500, 22), "GRANNY LEGACY / LOCAL SANDBOX", _small);
            if (Button(new Rect(706, 24, 128, 37), "Close / Esc")) Close();

            Tab(0, 24, "Spawn Items");
            Tab(1, 160, "Favorites");
            Tab(2, 296, "ESP");
            Tab(3, 432, "World");
            Tab(4, 568, "Local Rewards");
            Tab(5, 704, "Help");
            Fill(new Rect(24, 134, 812, 1), Border);
            switch (_tab)
            {
                case 0: DrawSpawner(false); break;
                case 1: DrawSpawner(true); break;
                case 2: DrawEspSettings(); break;
                case 3: DrawWorldSettings(); break;
                case 4: DrawRewards(); break;
                case 5: DrawHelp(); break;
            }
            Fill(new Rect(24, 513, 812, 1), Border);
            GUI.Label(new Rect(25, 518, 810, 29), _status, _small);
        }

        private void Tab(int tab, float x, string name)
        {
            if (!Button(new Rect(x, 91, 129, 35), name, _tab == tab)) return;
            _tab = tab;
            _page = 0;
            _confirm = null;
            _editingSearch = false;
        }

        private void DrawSpawner(bool favoritesOnly)
        {
            if (!_world.InGame)
            {
                GUI.Label(new Rect(26, 160, 798, 32), "Start a run to spawn items.", _label);
                GUI.Label(new Rect(26, 200, 798, 30), "The catalog shows items available in the current scene.", _small);
                return;
            }
            DrawSearch(new Rect(24, 146, 328, 32));
            var category = ItemIcons.Categories[_category];
            if (Button(new Rect(362, 146, 150, 32), $"Type: {category}"))
            {
                _category = (_category + 1) % ItemIcons.Categories.Length;
                _page = 0;
            }
            var items = _world.Items.Where(item =>
                (!favoritesOnly || _favorites.Contains(item.Name)) &&
                (_category == 0 || ItemIcons.Category(item.Name) == category) &&
                item.Name.Contains(_filter, StringComparison.OrdinalIgnoreCase)).ToArray();
            var pages = Mathf.Max(1, (items.Length + RowsPerPage - 1) / RowsPerPage);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            if (items.Length == 0)
            {
                var empty = favoritesOnly && _favorites.Count == 0
                    ? "Save an item from Spawn Items to see it here." : "No matching items.";
                GUI.Label(new Rect(26, 199, 480, 35), empty, _label);
            }

            var selected = items.FirstOrDefault(item => item.Name == _selectedItem);
            if (selected == null && items.Length > 0) selected = items[_page * RowsPerPage];
            for (var i = 0; i < RowsPerPage && _page * RowsPerPage + i < items.Length; i++)
            {
                var item = items[_page * RowsPerPage + i];
                var y = 190 + i * 45;
                var row = new Rect(24, y, 488, 40);
                var active = selected?.Name == item.Name;
                Fill(row, active ? Selected : ContainsPointer(row) ? Hover : Surface, 7);
                DrawIcon(new Rect(34, y + 5, 30, 30), item);
                GUI.Label(new Rect(77, y, 328, 40), Shorten(item.Name, 36), _label);
                GUI.Label(new Rect(415, y, 80, 40), ItemIcons.Category(item.Name), _small);
                if (TakeClick(row))
                {
                    selected = item;
                    _selectedItem = item.Name;
                    _editingSearch = false;
                }
            }
            if (_page > 0 && Button(new Rect(24, 467, 112, 31), "Previous"))
            {
                _page--;
                _selectedItem = null;
            }
            GUI.Label(new Rect(145, 467, 246, 31), $"{_page + 1} / {pages}  ·  {items.Length} items", _center);
            if (_page + 1 < pages && Button(new Rect(400, 467, 112, 31), "Next"))
            {
                _page++;
                _selectedItem = null;
            }
            DrawItemDetails(selected);
        }

        private void DrawItemDetails(SpawnItem item)
        {
            Fill(new Rect(529, 146, 305, 352), Surface, 10);
            if (item == null)
            {
                GUI.Label(new Rect(548, 168, 265, 30), "Select an item", _label);
                return;
            }
            DrawIcon(new Rect(620, 157, 121, 108), item);
            GUI.Label(new Rect(544, 263, 275, 28), Shorten(item.Name, 30), _center);
            GUI.Label(new Rect(544, 293, 275, 27), $"{ItemIcons.Category(item.Name)}  /  {Distances[_distance]:0.##} m ahead", _center);
            if (Button(new Rect(545, 335, 127, 35), $"Quantity: {Quantities[_quantity]}"))
                _quantity = (_quantity + 1) % Quantities.Length;
            if (Button(new Rect(686, 335, 132, 35), "Change Distance"))
                _distance = (_distance + 1) % Distances.Length;
            if (Button(new Rect(545, 383, 273, 43), "Spawn Item", true))
            {
                var quantity = Quantities[_quantity];
                var distance = Distances[_distance];
                _action = () => _world.Spawn(item, quantity, distance);
            }
            var saved = _favorites.Contains(item.Name);
            if (Button(new Rect(545, 440, 273, 36), saved ? "Remove Favorite" : "Save to Favorites"))
            {
                if (saved) _favorites.Remove(item.Name);
                else _favorites.Add(item.Name);
                PlayerPrefs.SetString(FavoritesKey, JsonSerializer.Serialize(_favorites.OrderBy(value => value).ToArray()));
                PlayerPrefs.Save();
                _status = saved ? $"Removed {item.Name} from Favorites." : $"Saved {item.Name} to Favorites.";
            }
        }

        private static string Shorten(string text, int length) =>
            text.Length <= length ? text : text[..(length - 3)] + "...";

        private static HashSet<string> LoadFavorites()
        {
            try
            {
                var items = JsonSerializer.Deserialize<string[]>(PlayerPrefs.GetString(FavoritesKey, "[]"));
                return new HashSet<string>(items ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            }
            catch (JsonException)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        private void DrawSearch(Rect search)
        {
            if (TakeClick(search)) _editingSearch = true;
            var input = Event.current;
            if (_editingSearch && input.type == EventType.KeyDown)
            {
                if (input.keyCode == KeyCode.Return) _editingSearch = false;
                else if (input.keyCode == KeyCode.Backspace && _filter.Length > 0)
                {
                    _filter = _filter[..^1];
                    _page = 0;
                }
                else if (!char.IsControl(input.character) && _filter.Length < 48)
                {
                    _filter += input.character;
                    _page = 0;
                }
            }
            Fill(search, _editingSearch ? Hover : Surface, 6);
            var text = _editingSearch ? _filter + "|" : _filter.Length == 0 ? "Filter items..." : _filter;
            GUI.Label(new Rect(search.x + 10, search.y, search.width - 20, search.height), text, _label);
        }

        private void DrawEspSettings()
        {
            ToggleRow(151, "ESP", "Show the overlay while VoMod Menu is closed.", ref _esp);
            ToggleRow(201, "Names & Distances", "Label each tracked item or enemy.", ref _labels);
            ToggleRow(251, "Boxes", "Outline tracked objects.", ref _boxes);
            ToggleRow(301, "Lines", "Point from the bottom of the screen to each target.", ref _lines);
            ToggleRow(351, "Enemies", "Track Granny, Grandpa, Slendrina and Spider Mom.", ref _enemies);
            ToggleRow(401, "Items", "Track available and spawned items.", ref _items);
            SettingRow(451, "Range", "Maximum display distance.", $"{Ranges[_range]} m",
                () => _range = (_range + 1) % Ranges.Length);
        }

        private void ToggleRow(float y, string title, string description, ref bool value)
        {
            RowText(y, title, description);
            if (Button(new Rect(690, y + 7, 130, 31), value ? "ON" : "OFF", value))
            {
                value = !value;
                _nextRefresh = 0;
            }
        }

        private void RowText(float y, string title, string description)
        {
            Fill(new Rect(24, y, 812, 45), Surface, 8);
            GUI.Label(new Rect(39, y + 2, 635, 22), title, _label);
            GUI.Label(new Rect(39, y + 23, 635, 20), description, _small);
        }

        private void SettingRow(float y, string title, string description, string button, Action action)
        {
            RowText(y, title, description);
            if (Button(new Rect(690, y + 7, 130, 31), button)) action();
        }

        private void DrawWorldSettings()
        {
            SettingRow(151, "Game Speed", "Change movement and physics speed when the menu is closed.",
                $"{SessionTools.Speeds[_session.SpeedIndex]:0.##}×",
                () => _session.SpeedIndex = (_session.SpeedIndex + 1) % SessionTools.Speeds.Length);
            SettingRow(201, "Field of View", "Choose a gameplay camera angle.",
                _session.FovIndex == 0 ? "Default" : $"{SessionTools.FieldsOfView[_session.FovIndex]:0}°",
                () => _session.FovIndex = (_session.FovIndex + 1) % SessionTools.FieldsOfView.Length);
            SettingRow(251, "Fill Light", "Attach a soft light to the player's view.", _session.FillLight ? "ON" : "OFF",
                () => _session.FillLight = !_session.FillLight);
            SettingRow(301, "Remove Last Spawn", $"Only affects objects spawned by this menu. Current count: {_world.SpawnedCount}.",
                "Remove Last", () => _action = _world.RemoveLast);
            SettingRow(351, "Clear Spawned Items", "Remove every object spawned by this menu.",
                "Clear All", () => _action = _world.Clear);
            SettingRow(401, "Reset World Settings", "Restore normal speed, field of view and lighting.",
                "Reset", () => _action = () => _session.Reset(_open));
            GUI.Label(new Rect(25, 453, 805, 31), "World settings apply to this session only.", _small);
        }

        private void DrawHelp()
        {
            GUI.Label(new Rect(26, 153, 800, 40), "Controls", _heading);
            GUI.Label(new Rect(26, 206, 800, 31), "Insert opens the menu. Escape closes it and resumes gameplay.", _label);
            GUI.Label(new Rect(26, 253, 800, 31), "Spawn Items — Choose an item, set the quantity and distance, then press Spawn Item.", _label);
            GUI.Label(new Rect(26, 300, 800, 31), "Favorites — Save items for quick access. Favorites persist across launches.", _label);
            GUI.Label(new Rect(26, 347, 800, 31), "ESP — Select targets and visuals. The overlay appears after you close the menu.", _label);
            GUI.Label(new Rect(26, 394, 800, 31), "World — Adjust the session or remove objects created by the menu.", _label);
            GUI.Label(new Rect(26, 461, 800, 31), "Local Rewards requires confirmation and only affects the local profile.", _small);
        }

        private void DrawRewards()
        {
            RewardRow(153, "Unlimited Coins", "Keep the local coin balance at 999,999 or more.",
                LocalRewards.CoinsEnabled ? "Turn Off" : "Turn On", LocalRewards.ToggleCoins);
            RewardRow(222, "Rainbow Skins", "Grant the rainbow skins and apply them to supported items.",
                "Grant", LocalRewards.UnlockRainbow);
            RewardRow(291, "Trophy & Achievements", "Mark local achievements complete and show the trophy.",
                "Unlock", LocalRewards.UnlockAchievements);
            RewardRow(360, "Shop Unlocks", "Unlock all local shop options for this game version.",
                "Unlock All", LocalRewards.UnlockShop);
            GUI.Label(new Rect(25, 447, 805, 31), "Local profile only. Game Jolt and platform achievements are not modified.", _small);
        }

        private void RewardRow(float y, string title, string description, string button, Func<string> action)
        {
            Fill(new Rect(24, y, 812, 59), Surface, 8);
            GUI.Label(new Rect(39, y + 4, 660, 26), title, _label);
            GUI.Label(new Rect(39, y + 30, 660, 24), description, _small);
            var confirm = _confirm == title;
            if (!Button(new Rect(688, y + 12, 132, 35), confirm ? "Confirm" : button, confirm)) return;
            if (confirm)
            {
                _action = action;
                _confirm = null;
            }
            else
            {
                _confirm = title;
                _status = "Click Confirm to change your local game profile.";
            }
        }

        private void DrawEsp()
        {
            var camera = _world.Camera;
            foreach (var target in _world.Targets)
            {
                if (target.Object == null || !target.Object.activeInHierarchy || (target.Enemy ? !_enemies : !_items)) continue;
                var distance = Vector3.Distance(camera.transform.position, target.Object.transform.position);
                if (distance > Ranges[_range] || !TryGetScreenBounds(camera, target, out var rect)) continue;
                if (_boxes)
                {
                    var topLeft = new Vector2(rect.xMin, rect.yMin);
                    var topRight = new Vector2(rect.xMax, rect.yMin);
                    var bottomLeft = new Vector2(rect.xMin, rect.yMax);
                    var bottomRight = new Vector2(rect.xMax, rect.yMax);
                    Line(topLeft, topRight, Color.white);
                    Line(topRight, bottomRight, Color.white);
                    Line(bottomRight, bottomLeft, Color.white);
                    Line(bottomLeft, topLeft, Color.white);
                }
                if (_lines) Line(new Vector2(Screen.width * 0.5f, Screen.height - 18), new Vector2(rect.center.x, rect.yMax), Muted);
                if (_labels)
                {
                    var caption = new Rect(rect.center.x - 100, Mathf.Max(rect.yMin - 22, 0), 200, 22);
                    Fill(caption, new Color(0, 0, 0, 0.84f), 5);
                    GUI.Label(caption, $"{target.Name}  {distance:0} m", _center);
                }
            }
        }

        private static bool TryGetScreenBounds(Camera camera, EspTarget target, out Rect rect)
        {
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var renderer in target.Renderers)
            {
                if (renderer == null || !renderer.enabled) continue;
                var bounds = renderer.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    var point = camera.WorldToScreenPoint(corner);
                    if (point.z <= camera.nearClipPlane) continue;
                    var gui = new Vector2(point.x, Screen.height - point.y);
                    min = Vector2.Min(min, gui);
                    max = Vector2.Max(max, gui);
                }
            }
            rect = Rect.MinMaxRect(Mathf.Max(0, min.x), Mathf.Max(0, min.y),
                Mathf.Min(Screen.width, max.x), Mathf.Min(Screen.height, max.y));
            return rect.width > 1 && rect.height > 1;
        }

        private void DrawIcon(Rect rect, SpawnItem item)
        {
            var image = _previews.Request(item);
            Fill(rect, image == null ? Border : Gray(0.095f), 7);
            GUI.DrawTexture(rect, image == null ? _icons.Get(item.Name) : image, ScaleMode.ScaleToFit, true);
        }

        private void InitializeStyles()
        {
            if (_label != null) return;
            _label = Style(17, TextAnchor.MiddleLeft, Color.white);
            _center = Style(15, TextAnchor.MiddleCenter, Color.white);
            _heading = Style(31, TextAnchor.MiddleLeft, Color.white);
            _small = Style(14, TextAnchor.MiddleLeft, Muted);
        }

        private static GUIStyle Style(int size, TextAnchor alignment, Color color)
        {
            var style = new GUIStyle { fontSize = size, alignment = alignment };
            style.normal.textColor = color;
            return style;
        }

        private bool Button(Rect rect, string text, bool selected = false)
        {
            Fill(rect, ContainsPointer(rect) ? Hover : selected ? Selected : Surface, 8);
            GUI.Label(rect, text, _center);
            return TakeClick(rect);
        }

        private bool TakeClick(Rect rect)
        {
            if (!_clickPending || Event.current.type != EventType.Repaint ||
                !rect.Contains(MenuPoint(_pressPoint)) || !rect.Contains(MenuPoint(_releasePoint))) return false;
            _clickPending = false;
            return true;
        }

        private bool ContainsPointer(Rect rect) => rect.Contains(MenuPoint(_pointer));

        private Vector2 MenuPoint(Vector2 screenPoint) => (screenPoint - _menuOrigin) / _menuScale;

        private static void Fill(Rect rect, Color color, float radius = 0) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

        private static Color Gray(float value) => new(value, value, value, 1);

        private static void Line(Vector2 from, Vector2 to, Color color)
        {
            var matrix = GUI.matrix;
            var delta = to - from;
            var rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(from.x, from.y, 0), rotation, Vector3.one);
            Fill(new Rect(0, -0.75f, delta.magnitude, 1.5f), color);
            GUI.matrix = matrix;
        }

        private void Report(Exception ex)
        {
            if (_reportedError) return;
            _reportedError = true;
            Debug.LogError("[VoMod Menu] " + ex);
        }
    }
}
