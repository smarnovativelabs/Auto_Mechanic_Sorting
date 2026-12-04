using System.Collections.Generic;
using UnityEngine;

namespace LabSorting.UI
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ServicesModalLayout : MonoBehaviour
    {
        static readonly string[] Names = { "RemoveAds", "Restore", "Language", "Retry", "Analytics", "Diagnostics", "Attribution", "AdPrivacy", "Policy", "Close" };
        readonly List<RectTransform> visible = new List<RectTransform>();
        void LateUpdate()
        {
            var root = (RectTransform)transform;
            visible.Clear();
            foreach (var name in Names)
            {
                var child = transform.Find(name) as RectTransform;
                if (child && child.gameObject.activeSelf) visible.Add(child);
            }
            int columns = visible.Count <= 3 ? 1 : 2;
            int rows = Mathf.Max(1, Mathf.CeilToInt((float)visible.Count / columns));
            float height = Mathf.Max(300f, 210f + rows * 68f);
            root.sizeDelta = new Vector2(700, height);
            for (int i = 0; i < visible.Count; i++)
                Place(visible[i], columns == 1 ? 0 : (i % 2 == 0 ? -155 : 155), height * .5f - 108 - (i / columns) * 68, 290, 62);
            Place(transform.Find("DesignerTitle_Title") as RectTransform, 0, height * .5f - 12, 440, 94);
            Place(transform.Find("Title") as RectTransform, 0, height * .5f - 12, 370, 48);
            Place(transform.Find("Status") as RectTransform, 0, -height * .5f + 95, 610, 45);
            Place(transform.Find("Note") as RectTransform, 0, -height * .5f + 45, 610, 40);
            var parent = transform.parent as RectTransform;
            if (parent)
            {
                float fit = Mathf.Min(1f, Mathf.Min((parent.rect.width - 32) / 700f, (parent.rect.height - 50) / (height + 40)));
                root.localScale = Vector3.one * Mathf.Max(.1f, fit);
            }
        }
        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            if (!rect) return;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
