using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ValheimModCore;

namespace ValheimInventory
{
    // Presentation only. Existing native grid elements retain their original inventory
    // coordinates and callbacks. No inventory or item data is written.
    internal sealed class EquipmentPreview
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] En = { "Head", "Chest", "Legs", "Cape", "Utility", "Trinket" };
        private static readonly string[] Ru = { "Голова", "Тело", "Ноги", "Плащ", "Аксессуар", "Безделушка" };
        private static readonly string[] De = { "Kopf", "Brust", "Beine", "Umhang", "Zubehör", "Schmuck" };
        private sealed class Cell
        {
            internal RectTransform Rect;
            internal Vector2 Original, Target;
            internal TextMeshProUGUI Label;
        }
        private readonly List<Cell> cells = new List<Cell>();
        private readonly Action<string> log;
        private RectTransform first;
        private TextMeshProUGUI heading;
        private RectTransform background;
        private int width, rows;
        private Vector2 origin, pitch;
        private bool reported;
        private object activeGrid;
        internal bool Active => cells.Count == SlotLayout.EquipmentCount && first != null && first.gameObject.activeInHierarchy;

        internal EquipmentPreview(Action<string> log) { this.log = log; }

        internal static object Read(object obj, string name)
        {
            if (obj == null) return null;
            for (Type t = obj.GetType(); t != null; t = t.BaseType)
            {
                var field = t.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(obj);
            }
            return null;
        }
        private static RectTransform Rect(object element)
        {
            if (element is Component c) return c.transform as RectTransform;
            if (element is GameObject go) return go.transform as RectTransform;
            var nested = Read(element, "m_go");
            if (nested is GameObject obj) return obj.transform as RectTransform;
            if (nested is Component comp) return comp.transform as RectTransform;
            return null;
        }

        internal void Tick(Player player)
        {
            var inv = player.GetInventory();
            var gui = InventoryGui.instance;
            if (inv == null || gui == null) { Restore(); return; }
            object grid = Read(gui, "m_playerGrid");
            if (grid == null || !(Read(grid, "m_elements") is IList elements))
            {
                Restore();
                if (!reported) { reported = true; log("Native player grid not available; preview skipped."); }
                return;
            }
            int w = inv.GetWidth(), h = inv.GetHeight();
            if (w < 2 || h < 3 || elements.Count != w * h) { Restore(); return; }
            var a = Rect(elements[0]);
            var b = Rect(elements[1]);
            var c = Rect(elements[w]);
            if (a == null || b == null || c == null || !a.gameObject.activeInHierarchy)
            { Restore(); return; }
            var p = a.anchoredPosition;
            var step = new Vector2(b.anchoredPosition.x - p.x, p.y - c.anchoredPosition.y);
            if (step.x < 20 || step.y < 20 || step.x > 200 || step.y > 200)
            { Restore(); return; }

            bool same = ReferenceEquals(activeGrid, grid) && first == a && width == w && rows == h
                && origin == p && pitch == step && cells.Count == SlotLayout.EquipmentCount;
            if (same)
                for (int i = 0; i < cells.Count; i++)
                    if (cells[i].Rect != Rect(elements[w * h - cells.Count + i])) { same = false; break; }
            if (!same)
            {
                Restore();
                var layout = new SlotLayout(w, h);
                var pending = new List<Cell>();
                for (int i = 0; i < SlotLayout.EquipmentCount; i++)
                {
                    layout.EquipmentCell(i, out int x, out int y);
                    var rect = Rect(elements[y * w + x]);
                    if (rect == null || rect.parent != a.parent ||
                        rect.anchorMin != a.anchorMin || rect.anchorMax != a.anchorMax) return;
                    var expected = p + new Vector2(x * step.x, -y * step.y);
                    if (Vector2.Distance(rect.anchoredPosition, expected) > 3f) return;
                    int col = i / 3, row = i % 3;
                    var target = p + new Vector2((w + 1.65f + col * 1.5f) * step.x,
                        -(0.72f + row * 1.40f + col * 0.45f) * step.y);
                    pending.Add(new Cell { Rect = rect, Original = rect.anchoredPosition, Target = target });
                }
                activeGrid = grid; first = a; width = w; rows = h; origin = p; pitch = step;
                cells.AddRange(pending);
                var nativeText = a.GetComponentInChildren<TMP_Text>(true);
                for (int i = 0; i < cells.Count; i++)
                {
                    var cell = cells[i];
                    cell.Label = MakeText(cell.Rect, nativeText, 14f);
                    var lr = cell.Label.rectTransform;
                    lr.anchorMin = lr.anchorMax = new Vector2(.5f, 0);
                    lr.pivot = new Vector2(.5f, 1);
                    lr.sizeDelta = new Vector2(step.x * 1.4f, 19);
                    lr.anchoredPosition = new Vector2(0, -2);
                }
                heading = MakeText(a.parent, nativeText, 17f);
                var hr = heading.rectTransform;
                hr.anchorMin = a.anchorMin; hr.anchorMax = a.anchorMax;
                hr.pivot = new Vector2(.5f,.5f);
                hr.sizeDelta = new Vector2(step.x * 3f, 23f);
                hr.anchoredPosition = pending[0].Target + new Vector2(step.x * .75f, step.y * .69f);
                CreateBackground(gui, a, pending[0].Target, pending[5].Target, step);
                log($"Equipment preview: {w}x{h}; {layout.RegularCapacity} regular + 6 preview cells.");
            }
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                if (cell.Rect == null) { Restore(); return; }
                cell.Rect.anchoredPosition = cell.Target;
                cell.Label.text = ModCore.Translate(En[i], Ru[i], De[i]);
            }
            if (heading != null)
                heading.text = ModCore.Translate("Equipment", "Экипировка", "Ausrüstung");
        }

        private void CreateBackground(InventoryGui gui, RectTransform cell, Vector2 top, Vector2 bottom, Vector2 step)
        {
            var go = new GameObject("ValheimInventory.Background", typeof(RectTransform), typeof(Image));
            background = go.GetComponent<RectTransform>();
            background.SetParent(cell.parent, false);
            background.SetAsFirstSibling();
            background.anchorMin = cell.anchorMin;
            background.anchorMax = cell.anchorMax;
            background.pivot = new Vector2(.5f,.5f);
            float left = top.x + cell.rect.xMin - step.x * .22f;
            float right = bottom.x + cell.rect.xMax + step.x * .22f;
            float upper = top.y + cell.rect.yMax + step.y * .48f;
            float lower = bottom.y + cell.rect.yMin - step.y * .55f;
            background.sizeDelta = new Vector2(right-left, upper-lower);
            background.anchoredPosition = new Vector2((right+left)*.5f, (upper+lower)*.5f);
            var image = go.GetComponent<Image>();
            var playerRoot = Read(gui, "m_player") as Transform;
            var native = playerRoot != null ? playerRoot.Find("Bkg")?.GetComponent<Image>() : null;
            if (native != null && native.sprite != null)
            {
                image.sprite = native.sprite;
                image.type = native.type;
                image.color = native.color;
            }
            else image.color = new Color(.16f,.12f,.09f,.94f);
            image.raycastTarget = false;
        }

        private static TextMeshProUGUI MakeText(Transform parent, TMP_Text template, float size)
        {
            var go = new GameObject("ValheimInventory.Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (template != null && template.font != null) text.font = template.font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.93f, .82f, .62f, 1);
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        internal void Restore()
        {
            foreach (var cell in cells)
            {
                if (cell.Rect != null && Vector2.Distance(cell.Rect.anchoredPosition, cell.Target) < .1f)
                    cell.Rect.anchoredPosition = cell.Original;
                if (cell.Label != null) { cell.Label.gameObject.SetActive(false); UnityEngine.Object.Destroy(cell.Label.gameObject); }
            }
            if (heading != null) { heading.gameObject.SetActive(false); UnityEngine.Object.Destroy(heading.gameObject); }
            if (background != null) { background.gameObject.SetActive(false); UnityEngine.Object.Destroy(background.gameObject); }
            background = null;
            heading = null; cells.Clear(); first = null; activeGrid = null;
        }
    }
}
