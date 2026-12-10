using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the player's inventory in the backpack panel's object holders.
///
/// Sits on an ALWAYS-ACTIVE canvas root (wired by Karma > Build Hum
/// Statue UI) so it still hears pickups while the backpack panel is
/// closed. Finds every descendant named "Obj_Holder*" (the art's item
/// frames, sorted by name — inactive ones included), then listens to
/// InventoryManager.OnInventoryAdd / OnInventoryRemove and fills holders
/// in order: the item's icon sprite when it has one, otherwise its name
/// on a small label (e.g. "Bread"), with a stack count when amount > 1.
/// </summary>
public class BackpackItemsUI : MonoBehaviour
{
    private readonly List<RectTransform> holders = new();
    private readonly List<(ItemSO item, int count)> stacks = new();
    private readonly List<GameObject> spawned = new();
    private bool subscribed;

    private void Awake()
    {
        foreach (var t in GetComponentsInChildren<RectTransform>(true))
            if (t.name.StartsWith("Obj_Holder")) holders.Add(t);
        holders.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
    }

    private void Start() => TrySubscribe();
    private void Update() { if (!subscribed) TrySubscribe(); }

    private void TrySubscribe()
    {
        var inv = InventoryManager.Instance;
        if (inv == null) return;
        inv.OnInventoryAdd.AddListener(OnAdd);
        inv.OnInventoryRemove.AddListener(OnRemove);
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (!subscribed) return;
        var inv = InventoryManager.Instance;
        if (inv == null) return;
        inv.OnInventoryAdd.RemoveListener(OnAdd);
        inv.OnInventoryRemove.RemoveListener(OnRemove);
    }

    private void OnAdd(ItemSO item, int amount)
    {
        if (item == null) return;
        int i = stacks.FindIndex(s => s.item == item);
        if (i >= 0) stacks[i] = (item, stacks[i].count + amount);
        else stacks.Add((item, amount));
        Refresh();
    }

    private void OnRemove(ItemSO item, int amount)
    {
        int i = stacks.FindIndex(s => s.item == item);
        if (i < 0) return;
        int left = stacks[i].count - amount;
        if (left > 0) stacks[i] = (item, left);
        else stacks.RemoveAt(i);
        Refresh();
    }

    private void Refresh()
    {
        foreach (var go in spawned) if (go != null) Destroy(go);
        spawned.Clear();

        int n = Mathf.Min(stacks.Count, holders.Count);
        for (int i = 0; i < n; i++)
        {
            var holder = holders[i];
            var (item, count) = stacks[i];

            var go = new GameObject("Item_" + item.itemName, typeof(RectTransform));
            go.transform.SetParent(holder, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.one * 10f;
            rt.offsetMax = Vector2.one * -10f;

            if (item.icon != null)
            {
                var img = go.AddComponent<Image>();
                img.sprite = item.icon;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else
            {
                // No icon art yet: readable name label inside the frame.
                var label = go.AddComponent<TextMeshProUGUI>();
                label.text = item.itemName;
                label.fontSize = 26;
                label.enableAutoSizing = true;
                label.fontSizeMin = 14;
                label.fontSizeMax = 28;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(0.25f, 0.18f, 0.1f);
                label.raycastTarget = false;
            }

            if (count > 1)
            {
                var cGo = new GameObject("Count", typeof(RectTransform));
                cGo.transform.SetParent(holder, false);
                var crt = (RectTransform)cGo.transform;
                crt.anchorMin = crt.anchorMax = new Vector2(1f, 0f);
                crt.anchoredPosition = new Vector2(-16f, 16f);
                crt.sizeDelta = new Vector2(50f, 36f);
                var cTxt = cGo.AddComponent<TextMeshProUGUI>();
                cTxt.text = "x" + count;
                cTxt.fontSize = 24;
                cTxt.alignment = TextAlignmentOptions.BottomRight;
                cTxt.color = new Color(0.2f, 0.15f, 0.08f);
                cTxt.raycastTarget = false;
                spawned.Add(cGo);
            }
            spawned.Add(go);
        }
    }
}
