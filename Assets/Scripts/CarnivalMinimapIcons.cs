using System;
using UnityEngine;

/// <summary>
/// The minimap's marker pictures, made in code. Shapes are signed distances on a 1x1 square centred on
/// zero (negative is inside), which gives smooth edges and an even outline at any size.
/// </summary>
public static class CarnivalMinimapIcons
{
    private const int Size = 96;
    private const float Outline = 0.07f;

    public static readonly Color Ink = new Color(0.12f, 0.05f, 0.17f);

    /// <summary>A navigation arrow pointing up, for cars.</summary>
    public static Texture2D Arrow(Color fill, Color outline)
    {
        var points = new[]
        {
            new Vector2(0f, 0.40f), new Vector2(0.32f, -0.34f), new Vector2(0f, -0.17f), new Vector2(-0.32f, -0.34f)
        };
        return Draw(p => Polygon(p, points), fill, outline);
    }

    /// <summary>A small triangle pointing up, for markers held on the rim.</summary>
    public static Texture2D Pointer(Color fill)
    {
        var points = new[] { new Vector2(0f, 0.34f), new Vector2(0.34f, -0.22f), new Vector2(-0.34f, -0.22f) };
        return Draw(p => Polygon(p, points), fill, Ink);
    }

    public static Texture2D Disc(Color fill, Color outline)
    {
        return Draw(p => p.magnitude - 0.40f, fill, outline);
    }

    /// <summary>A jerry can with a drop on it.</summary>
    public static Texture2D FuelCan(Color fill)
    {
        float Can(Vector2 p) => Mathf.Min(
            Box(p - new Vector2(0f, -0.04f), new Vector2(0.27f, 0.33f), 0.08f),
            Box(p - new Vector2(0.14f, 0.32f), new Vector2(0.10f, 0.09f), 0.03f));

        var tip = new[] { new Vector2(0f, 0.16f), new Vector2(0.11f, -0.07f), new Vector2(-0.11f, -0.07f) };
        float Drop(Vector2 p) => Mathf.Min((p - new Vector2(0f, -0.11f)).magnitude - 0.125f, Polygon(p, tip));

        return Draw(Can, fill, Ink, Drop, Color.white);
    }

    private static Texture2D Draw(Func<Vector2, float> shape, Color fill, Color outline,
        Func<Vector2, float> detail = null, Color detailColour = default)
    {
        var pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2((x + 0.5f) / Size - 0.5f, (y + 0.5f) / Size - 0.5f);
                float d = shape(p);

                Color colour = Color.Lerp(outline, fill, Mathf.Clamp01(0.5f - d * Size));
                if (detail != null)
                    colour = Color.Lerp(colour, detailColour, Mathf.Clamp01(0.5f - detail(p) * Size));
                colour.a = Mathf.Clamp01(0.5f - (d - Outline) * Size);
                pixels[y * Size + x] = colour;
            }
        }

        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
        {
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels(pixels);
        texture.Apply(true);
        return texture;
    }

    private static float Box(Vector2 p, Vector2 half, float radius)
    {
        var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + Vector2.one * radius;
        return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }

    private static float Polygon(Vector2 p, Vector2[] points)
    {
        float distance = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            Vector2 a = points[j], b = points[i];
            Vector2 edge = b - a;
            float along = Mathf.Clamp01(Vector2.Dot(p - a, edge) / edge.sqrMagnitude);
            distance = Mathf.Min(distance, (p - a - edge * along).magnitude);

            if ((a.y > p.y) != (b.y > p.y) && p.x < a.x + (p.y - a.y) / edge.y * edge.x)
                inside = !inside;
        }
        return inside ? -distance : distance;
    }
}
