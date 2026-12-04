using UnityEngine;

namespace LabSorting.Sorting
{
    // This mesh plate also displays the rack's existing placement feedback materials.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RackLabelBackdrop : MonoBehaviour
    {
        public MeshRenderer plate;
        public SpriteRenderer itemIcon;
        public MeshRenderer iconPlacement;
        TextMesh text;
        MeshRenderer textRenderer;

        void LateUpdate()
        {
            if (!text) text = GetComponent<TextMesh>();
            if (!textRenderer) textRenderer = GetComponent<MeshRenderer>();
            if (!plate || !textRenderer || !text) return;
            plate.enabled = textRenderer.enabled && !string.IsNullOrWhiteSpace(text.text);
            if (iconPlacement) iconPlacement.enabled = plate.enabled && itemIcon && itemIcon.enabled && itemIcon.sprite;
            if (!plate.enabled) return;
            var bounds = textRenderer.localBounds;
            const float padding = .06f;
            bool showIcon = itemIcon && itemIcon.enabled && itemIcon.sprite;
            float iconSize = Mathf.Max(.32f, bounds.size.y);
            float extra = showIcon ? iconSize + padding : 0f;
            // Center the complete text-and-icon plate, rather than just the text.
            var rack = GetComponentInParent<SortRack>();
            if (rack && transform.parent == rack.transform)
            {
                var collider = rack.GetComponent<BoxCollider>();
                float center = collider ? collider.center.x : 0f;
                var offset = transform.parent.InverseTransformVector(
                    transform.TransformVector(new Vector3(bounds.center.x - extra * .5f, 0, 0)));
                var position = transform.localPosition;
                position.x = center - offset.x;
                transform.localPosition = position;
            }
            if (showIcon)
            {
                itemIcon.transform.localPosition = new Vector3(bounds.min.x - padding - iconSize * .5f, bounds.center.y, 0);
                float scale = iconSize / Mathf.Max(itemIcon.sprite.bounds.size.x, itemIcon.sprite.bounds.size.y);
                itemIcon.transform.localScale = Vector3.one * scale;
                if (iconPlacement)
                {
                    iconPlacement.transform.localPosition = itemIcon.transform.localPosition + new Vector3(0, 0, .0125f);
                    iconPlacement.transform.localRotation = Quaternion.identity;
                    iconPlacement.transform.localScale = new Vector3(iconSize + .02f, iconSize + .02f, .01f);
                }
            }
            plate.transform.localPosition = new Vector3(bounds.center.x - extra * .5f, bounds.center.y, bounds.max.z + .025f);
            plate.transform.localScale = new Vector3(bounds.size.x + extra + padding * 2f,
                Mathf.Max(bounds.size.y, showIcon ? iconSize : 0f) + padding * 2f, .02f);
        }
    }
}
