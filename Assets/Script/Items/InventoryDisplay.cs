using UnityEngine;

/// <summary>
/// Inventory display (place it next to <see cref="PlayerInventory"/>).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Desktop: an item bar at the bottom of the screen (while TAB is held, or right after a change)
/// plus the stamina of each hand, drawn with IMGUI (<c>OnGUI</c>).</item>
/// <item>VR: screen-space UI (OnGUI) is not visible in the headset, so a small 3D text is shown
/// above the hand whose menu is open (opened with A / X), always facing the head.</item>
/// </list>
/// </remarks>
[RequireComponent(typeof(PlayerInventory))]
public class InventoryDisplay : MonoBehaviour
{
    [Header("VR: wrist text")]
    [SerializeField] private Vector3 vrTextOffset = new Vector3(0f, 0.08f, 0f);
    [SerializeField] private float vrTextSize = 0.004f;

    private PlayerInventory inventory;
    private TextMesh vrText;
    private PlayerHealth health;

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        health = GetComponent<PlayerHealth>();
    }

    private void LateUpdate()
    {
        if (inventory.IsDesktop)
        {
            if (vrText != null) vrText.gameObject.SetActive(false);
            return;
        }
        UpdateVRText();
    }

    // ------------------------------------------------------------------
    //  VR
    // ------------------------------------------------------------------

    private void UpdateVRText()
    {
        // The menu is only shown while it is open, next to the hand it belongs to.
        ClimbHand anchor = inventory.MenuHand;
        if (anchor == null || inventory.Head == null)
        {
            if (vrText != null) vrText.gameObject.SetActive(false);
            return;
        }

        if (vrText == null) vrText = CreateText(transform);
        vrText.gameObject.SetActive(true);

        // The text follows the hand but always faces the head (otherwise it would be unreadable).
        Transform t = vrText.transform;
        t.position = anchor.transform.position + vrTextOffset;
        t.rotation = Quaternion.LookRotation(t.position - inventory.Head.position, Vector3.up);

        vrText.text = BuildVRList();
    }

    /// <summary>
    /// Builds the rich-text menu: "Rien" (nothing) followed by every item; the highlighted line is
    /// drawn in the item's color between arrows. [G]/[D] marks the hand holding it (left/right).
    /// </summary>
    private string BuildVRList()
    {
        var items = inventory.Items;
        bool left = inventory.MenuHand == inventory.LeftHand;

        var sb = new System.Text.StringBuilder();
        sb.Append($"<color=#bbbbbb>MAIN {(left ? "GAUCHE" : "DROITE")}</color>\n");
        for (int i = 0; i <= items.Count; i++)
        {
            Item it = i > 0 ? items[i - 1] : null;
            string line = it == null ? "Rien" : $"{it.DisplayName} {ChargesText(it)}".TrimEnd();
            if (it != null && !string.IsNullOrEmpty(it.Status)) line += $" ({it.Status})";
            ClimbHand holder = inventory.HandHolding(it);
            if (holder != null) line += holder == inventory.LeftHand ? " [G]" : " [D]";

            if (i == inventory.MenuIndex)
            {
                Color c = it != null ? it.Color : Color.white;
                sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(c)}>> {line} <</color>\n");
            }
            else sb.Append($"<color=#777777>{line}</color>\n");
        }
        sb.Append($"<color=#888888>Stick : choisir   {(left ? "X" : "A")} : prendre</color>");
        return sb.ToString();
    }

    /// <summary>Creates the world-space TextMesh (built-in legacy font, rich text, anchored at bottom center).</summary>
    private TextMesh CreateText(Transform parent)
    {
        var go = new GameObject("InventoryText_VR");
        go.transform.SetParent(parent, false);
        var tm = go.AddComponent<TextMesh>();
        tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        // Large font size with a tiny character size keeps the text sharp at small world scale.
        tm.fontSize = 48;
        tm.characterSize = vrTextSize;
        tm.anchor = TextAnchor.LowerCenter;
        tm.alignment = TextAlignment.Center;
        tm.richText = true;
        tm.color = Color.white;
        return tm;
    }

    // ------------------------------------------------------------------
    //  Desktop
    // ------------------------------------------------------------------

    private GUIStyle boxStyle;

    private void OnGUI()
    {
        if (!inventory.IsDesktop) return;
        if (health != null && health.IsDead) return; // black screen + respawn menu take over
        if (boxStyle == null)
        {
            boxStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 12 };
        }

        // --- Item bar (only while TAB is held, or right after a change) ---
        var items = inventory.Items;
        const float w = 110f, h = 56f, gap = 6f;
        if (inventory.ShowDesktopBar)
        {
            int slots = items.Count + 1; // slot 0 = empty hand
            float total = slots * (w + gap) - gap;
            float x0 = (Screen.width - total) / 2f, y = Screen.height - h - 12f;
            for (int i = 0; i < slots; i++)
            {
                Item it = i > 0 ? items[i - 1] : null;
                var rect = new Rect(x0 + i * (w + gap), y, w, h);
                bool sel = i - 1 == inventory.SelectedIndex;
                Color c = it != null ? it.Color : Color.white;

                // Selected slot: full item color plus an outline box; others: faded and slightly transparent.
                Color old = GUI.color;
                GUI.color = sel ? c : Color.Lerp(c, Color.white, 0.4f) * new Color(1f, 1f, 1f, 0.8f);
                if (sel) GUI.Box(new Rect(rect.x - 3, rect.y - 3, rect.width + 6, rect.height + 6), GUIContent.none);
                GUI.Box(rect, it == null ? "0. Rien" : $"{i}. {it.DisplayName} {ChargesText(it)}\n{it.Status}", boxStyle);
                GUI.color = old;
            }
            GUI.Label(new Rect(x0, y - 22f, 400f, 20f), "Molette / 1-9 : choisir    0 : rien    E : utiliser");
        }
        else
        {
            // Small, unobtrusive reminder of the held item.
            Item cur = inventory.SelectedItem;
            GUI.Label(new Rect(Screen.width - 260f, Screen.height - 28f, 250f, 20f),
                      $"En main : {(cur != null ? cur.DisplayName : "rien")}   (TAB : inventaire)");
        }

        // --- Hand stamina ---
        DrawStamina(new Rect(12f, Screen.height - 50f, 160f, 16f), "Main G", inventory.LeftHand);
        DrawStamina(new Rect(12f, Screen.height - 28f, 160f, 16f), "Main D", inventory.RightHand);
    }

    /// <summary>Draws a stamina bar (red to green, solid red when exhausted) with a label on its right.</summary>
    private static void DrawStamina(Rect r, string label, ClimbHand hand)
    {
        if (hand == null || hand.Stamina == null) return;
        float v = hand.Stamina.Value;
        GUI.Box(r, GUIContent.none);
        Color old = GUI.color;
        GUI.color = hand.Stamina.IsExhausted ? Color.red : Color.Lerp(Color.red, Color.green, v);
        GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, (r.width - 2) * v, r.height - 2), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(r.xMax + 6f, r.y - 2f, 120f, 20f), label + (hand.Stamina.IsExhausted ? " (épuisée)" : ""));
    }

    /// <summary>"xN" for limited items, empty for infinite ones.</summary>
    private static string ChargesText(Item it) => it.InfiniteCharges ? "" : $"x{it.Charges}";
}
