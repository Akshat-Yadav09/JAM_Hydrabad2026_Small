using TMPro;
using UnityEngine;

// The game font, for text that code draws or that came with the old UI
public static class CarnivalFont
{
    private static Font _zeroCool;

    public static Font ZeroCool => _zeroCool != null ? _zeroCool : _zeroCool = Resources.Load<Font>("ZeroCool");

    public static void Apply(TMP_Text label)
    {
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("ZeroCool SDF");
        if (label != null && font != null) label.font = font;
    }
}
