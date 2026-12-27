using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoLegacy.Mods.VoModMenu
{
    internal sealed class ItemIcons
    {
        internal static readonly string[] Categories = { "All", "Keys", "Tools", "Weapons", "Parts", "Supplies" };
        private const int Size = 32;
        private readonly Dictionary<string, Texture2D> _icons = new(StringComparer.Ordinal);

        internal static string Category(string name) => Kind(name) switch
        {
            "key" => "Keys",
            "wrench" or "hammer" or "cutter" => "Tools",
            "gun" or "crossbow" or "bolt" => "Weapons",
            "battery" or "gear" or "remote" => "Parts",
            _ => "Supplies"
        };

        internal Texture2D Get(string name)
        {
            var kind = Kind(name);
            if (_icons.TryGetValue(kind, out var icon)) return icon;
            var art = new Art();
            switch (kind)
            {
                case "key":
                    art.Ring(9, 21, 5); art.Line(13, 17, 24, 7, 2); art.Line(20, 10, 24, 13, 1); art.Line(24, 7, 27, 10, 1);
                    break;
                case "battery":
                    art.Box(7, 6, 25, 24); art.Line(12, 25, 12, 27, 1); art.Line(20, 25, 20, 27, 1);
                    art.Line(9, 16, 14, 16, 1); art.Line(12, 14, 12, 18, 1); art.Line(18, 16, 23, 16, 1);
                    break;
                case "book":
                    art.Box(7, 5, 25, 26); art.Line(11, 6, 11, 26, 1);
                    art.Line(15, 19, 21, 19, 1); art.Line(15, 14, 20, 14, 1);
                    break;
                case "gun":
                    art.Box(6, 17, 27, 22); art.Line(9, 16, 7, 8, 2); art.Line(17, 16, 15, 13, 1); art.Line(15, 13, 11, 14, 1);
                    break;
                case "crossbow":
                    art.Line(5, 7, 24, 22, 1); art.Line(8, 23, 21, 25, 1); art.Line(21, 25, 25, 22, 1);
                    art.Line(25, 22, 26, 10, 1); art.Line(8, 23, 12, 13, 0); art.Line(12, 13, 26, 10, 0);
                    break;
                case "bolt":
                    art.Line(6, 8, 24, 24, 1); art.Line(24, 24, 19, 23, 1); art.Line(24, 24, 23, 19, 1);
                    art.Line(6, 8, 7, 13, 1); art.Line(6, 8, 11, 9, 1);
                    break;
                case "hammer":
                    art.Line(9, 6, 19, 20, 2); art.Line(14, 23, 25, 17, 3);
                    break;
                case "cutter":
                    art.Ring(16, 16, 3); art.Line(15, 14, 8, 6, 1); art.Line(17, 14, 24, 6, 1);
                    art.Line(15, 18, 11, 26, 1); art.Line(17, 18, 22, 26, 1);
                    break;
                case "wrench":
                    art.Line(7, 7, 19, 19, 2); art.Line(17, 20, 17, 25, 1);
                    art.Line(17, 25, 21, 27, 1); art.Line(19, 19, 24, 19, 1); art.Line(24, 19, 27, 23, 1);
                    break;
                case "gear":
                    art.Ring(16, 16, 8); art.Ring(16, 16, 3);
                    foreach (var (x, y) in new[] { (16, 6), (16, 26), (6, 16), (26, 16), (9, 9), (23, 23), (23, 9), (9, 23) })
                        art.Line(x, y, x, y, 2);
                    break;
                case "remote":
                    art.Box(10, 5, 22, 27); art.Box(13, 19, 19, 23); art.Ring(16, 12, 2);
                    break;
                case "can":
                    art.Box(8, 6, 24, 22); art.Box(12, 22, 19, 26); art.Line(11, 9, 21, 19, 0);
                    break;
                case "toy":
                    art.Ring(16, 22, 4); art.Ring(11, 26, 2); art.Ring(21, 26, 2); art.Ring(16, 12, 5);
                    art.Line(11, 14, 7, 12, 1); art.Line(21, 14, 25, 12, 1); art.Line(13, 9, 10, 6, 1); art.Line(19, 9, 22, 6, 1);
                    break;
                case "ornament":
                    art.Ring(16, 14, 8); art.Box(13, 22, 19, 26);
                    art.Line(13, 14, 19, 14, 1); art.Line(16, 11, 16, 17, 1);
                    break;
                default:
                    art.Box(7, 8, 25, 24); art.Line(7, 18, 25, 18, 1); art.Line(15, 18, 15, 24, 1);
                    break;
            }
            icon = art.Texture();
            _icons.Add(kind, icon);
            return icon;
        }

        private static string Kind(string name)
        {
            var item = name.ToLowerInvariant();
            if (item.Contains("key") || item.Contains("code")) return "key";
            if (item.Contains("battery") || item.Contains("fuse")) return "battery";
            if (item.Contains("book") || item.Contains("note")) return "book";
            if (item.Contains("dart") || item.Contains("bolt") || item.Contains("ammo")) return "bolt";
            if (item.Contains("crossbow")) return "crossbow";
            if (item.Contains("gun") || item.Contains("baton")) return "gun";
            if (item.Contains("hammer") || item.Contains("mallet")) return "hammer";
            if (item.Contains("plier") || item.Contains("cutter")) return "cutter";
            if (item.Contains("wrench") || item.Contains("screw") || item.Contains("spanner")) return "wrench";
            if (item.Contains("wheel") || item.Contains("gear") || item.Contains("engine") || item.Contains("cog")) return "gear";
            if (item.Contains("remote") || item.Contains("activator") || item.Contains("data") || item.Contains("trap")) return "remote";
            if (item.Contains("can") || item.Contains("spray") || item.Contains("syringe") || item.Contains("gas")) return "can";
            if (item.Contains("teddy") || item.Contains("toy") || item.Contains("doll")) return "toy";
            if (item.Contains("ornament") || item.Contains("bauble")) return "ornament";
            return "crate";
        }

        private sealed class Art
        {
            private readonly Color32[] _pixels = new Color32[Size * Size];
            private static readonly Color32 Ink = new(238, 238, 238, 255);

            internal void Line(int x1, int y1, int x2, int y2, int thickness)
            {
                var steps = Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1));
                for (var i = 0; i <= steps; i++)
                {
                    var fraction = steps == 0 ? 0f : (float)i / steps;
                    var x = Mathf.RoundToInt(x1 + fraction * (x2 - x1));
                    var y = Mathf.RoundToInt(y1 + fraction * (y2 - y1));
                    for (var dx = -thickness; dx <= thickness; dx++)
                        for (var dy = -thickness; dy <= thickness; dy++)
                            Pixel(x + dx, y + dy);
                }
            }

            internal void Box(int x1, int y1, int x2, int y2)
            {
                Line(x1, y1, x2, y1, 0); Line(x1, y2, x2, y2, 0);
                Line(x1, y1, x1, y2, 0); Line(x2, y1, x2, y2, 0);
            }

            internal void Ring(int x, int y, int radius)
            {
                for (var dy = -radius - 1; dy <= radius + 1; dy++)
                    for (var dx = -radius - 1; dx <= radius + 1; dx++)
                    {
                        var distance = dx * dx + dy * dy;
                        if (distance >= (radius - 1) * (radius - 1) && distance <= (radius + 1) * (radius + 1))
                            Pixel(x + dx, y + dy);
                    }
            }

            private void Pixel(int x, int y)
            {
                if (x >= 0 && x < Size && y >= 0 && y < Size) _pixels[y * Size + x] = Ink;
            }

            internal Texture2D Texture()
            {
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                texture.filterMode = FilterMode.Point;
                texture.SetPixels32(_pixels);
                texture.Apply(false, true);
                return texture;
            }
        }
    }
}
