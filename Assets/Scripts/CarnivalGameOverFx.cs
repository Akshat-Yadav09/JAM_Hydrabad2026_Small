using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The game over effect: a flash, the screen slamming in, chunks bursting out and a glow round the edges, with
/// smoke for an empty tank or police lights for a bust. Made in code, and timed on the unscaled clock because
/// the game's own clock is stopped by then.
/// </summary>
public class CarnivalGameOverFx : MonoBehaviour
{
    private const int ChunkCount = 90;
    private const int PuffCount = 24;
    private const float SlamSeconds = 0.45f;
    private const float FlashSeconds = 0.4f;

    private static readonly Color[] ChunkColours =
    {
        new Color(0.96f, 0.42f, 0.5f), new Color(1f, 0.8f, 0.18f), new Color(0.72f, 0.69f, 0.91f),
        new Color(1f, 0.93f, 0.7f), new Color(0.95f, 0.24f, 0.36f)
    };

    private class Bit
    {
        public Image Image;
        public Vector2 Position, Velocity;
        public float Angle, Spin, Size, Age, Life;
    }

    private readonly List<Bit> _chunks = new List<Bit>();
    private readonly List<Bit> _puffs = new List<Bit>();
    private RectTransform _area;
    private RectTransform _menu;
    private Vector2 _menuPosition;
    private Vector3 _menuScale;
    private Image _flash, _glow, _redLight, _blueLight;
    private bool _busted;
    private float _age;

    public static void Play(GameObject gameOverScreen, bool busted)
    {
        var menu = gameOverScreen.transform as RectTransform;
        if (menu == null || menu.parent == null) return;

        // Behind the game over screen, so that the title and button stay clear
        RectTransform area = FullScreen("GameOverFx", menu.parent);
        area.SetSiblingIndex(menu.GetSiblingIndex());
        var fx = area.gameObject.AddComponent<CarnivalGameOverFx>();
        fx.Build(area, menu, busted);
    }

    private void Build(RectTransform area, RectTransform menu, bool busted)
    {
        _area = area;
        _menu = menu;
        _menuPosition = menu.anchoredPosition;
        _menuScale = menu.localScale;
        _busted = busted;
        float height = area.rect.height;

        Sprite edges = MakeSprite(128, (x, y) => Mathf.SmoothStep(0f, 1f, (new Vector2(x, y).magnitude - 0.45f) / 0.85f));
        _glow = Stretch("Glow", area, edges, busted ? new Color(0.25f, 0.05f, 0.35f) : new Color(0.85f, 0.12f, 0.08f));

        if (busted)
        {
            Sprite side = MakeSprite(64, (x, y) => Mathf.Pow(Mathf.Clamp01(-x), 2.2f));
            _redLight = Stretch("RedLight", area, side, new Color(1f, 0.1f, 0.15f));
            _blueLight = Stretch("BlueLight", area, side, new Color(0.15f, 0.35f, 1f));
            _blueLight.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
        }
        else
        {
            Sprite soft = MakeSprite(64, (x, y) => Mathf.SmoothStep(0f, 1f, 1f - new Vector2(x, y).magnitude));
            for (int i = 0; i < PuffCount; i++)
            {
                var puff = new Bit { Image = MakeImage("Smoke", area, soft) };
                NewPuff(puff);
                puff.Age = Random.value * puff.Life * 0.5f; // not all at the same stage
                _puffs.Add(puff);
            }
        }

        var burstFrom = new Vector2(0f, height * 0.18f);
        for (int i = 0; i < ChunkCount; i++)
        {
            Vector2 way = Random.insideUnitCircle.normalized;
            _chunks.Add(new Bit
            {
                Image = MakeImage("Chunk", area, null),
                Position = burstFrom,
                Velocity = (way * Random.Range(0.35f, 1.3f) + Vector2.up * 0.45f) * height,
                Angle = Random.Range(0f, 360f),
                Spin = Random.Range(-540f, 540f),
                Size = height * Random.Range(0.012f, 0.032f),
                Life = Random.Range(1.6f, 2.8f)
            });
            _chunks[i].Image.color = ChunkColours[i % ChunkColours.Length];
        }

        // The flash goes over everything
        _flash = MakeImage("GameOverFlash", menu.parent, null);
        Fill(_flash.rectTransform);
        _flash.rectTransform.SetAsLastSibling();
        Animate(0f);
    }

    private void Update()
    {
        // Capped, so that one slow frame does not skip the whole burst
        Animate(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
    }

    private void Animate(float step)
    {
        _age += step;
        float height = _area.rect.height;

        _flash.color = new Color(1f, 1f, 1f, 0.85f * Mathf.Clamp01(1f - _age / FlashSeconds));
        _flash.enabled = _age < FlashSeconds;

        // The screen lands from larger, overshooting a little, with a short shake
        float t = Mathf.Clamp01(_age / SlamSeconds) - 1f;
        float eased = 1f + t * t * (2.7f * t + 1.7f);
        _menu.localScale = _menuScale * Mathf.LerpUnclamped(1.5f, 1f, eased);
        float shake = Mathf.Clamp01(1f - _age / 0.6f);
        _menu.anchoredPosition = _menuPosition +
            new Vector2(Mathf.Sin(_age * 75f), Mathf.Cos(_age * 91f)) * (shake * shake * height * 0.02f);

        Tint(_glow, (_busted ? 0.7f : 0.5f) * Mathf.Clamp01(_age / 0.8f) * (0.85f + 0.15f * Mathf.Sin(_age * 2.5f)));

        if (_busted)
        {
            float swing = Mathf.Sin(_age * Mathf.PI * 3f); // one side, then the other
            Tint(_redLight, 0.8f * Mathf.Clamp01(swing * 1.6f));
            Tint(_blueLight, 0.8f * Mathf.Clamp01(-swing * 1.6f));
        }

        foreach (Bit chunk in _chunks)
        {
            chunk.Age += step;
            chunk.Velocity.y -= height * 1.5f * step;
            chunk.Velocity *= 1f - 0.8f * step;
            chunk.Position += chunk.Velocity * step;
            chunk.Angle += chunk.Spin * step;
            Place(chunk, chunk.Size * Mathf.Clamp01((chunk.Life - chunk.Age) * 2f));
        }

        foreach (Bit puff in _puffs)
        {
            puff.Age += step;
            if (puff.Age >= puff.Life)
                NewPuff(puff);
            puff.Position += puff.Velocity * step;
            float grown = puff.Age / puff.Life;
            Place(puff, puff.Size * Mathf.Lerp(0.6f, 1.6f, grown));
            puff.Image.color = new Color(0.62f, 0.6f, 0.66f, 0.55f * Mathf.Sin(grown * Mathf.PI));
        }
    }

    private void NewPuff(Bit puff)
    {
        float width = _area.rect.width, height = _area.rect.height;
        puff.Position = new Vector2(Random.Range(-0.5f, 0.5f) * width, height * Random.Range(-0.55f, -0.42f));
        puff.Velocity = new Vector2(Random.Range(-0.03f, 0.03f), Random.Range(0.1f, 0.22f)) * height;
        puff.Size = height * Random.Range(0.18f, 0.36f);
        puff.Life = Random.Range(2.5f, 4f);
        puff.Age = 0f;
    }

    private static void Place(Bit bit, float size)
    {
        RectTransform rect = bit.Image.rectTransform;
        rect.anchoredPosition = bit.Position;
        rect.localRotation = Quaternion.Euler(0f, 0f, bit.Angle);
        rect.sizeDelta = new Vector2(size, size);
    }

    private static void Tint(Image image, float alpha)
    {
        Color colour = image.color;
        colour.a = alpha;
        image.color = colour;
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.raycastTarget = false; // clicks pass through to the button
        return image;
    }

    private static Image Stretch(string name, Transform parent, Sprite sprite, Color colour)
    {
        Image image = MakeImage(name, parent, sprite);
        Fill(image.rectTransform);
        image.color = new Color(colour.r, colour.g, colour.b, 0f);
        return image;
    }

    private static RectTransform FullScreen(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Fill(rect);
        return rect;
    }

    private static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // A white picture whose see-through parts follow the given shape; x and y run from -1 to 1
    private static Sprite MakeSprite(int size, System.Func<float, float, float> alpha)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha(x * 2f / (size - 1) - 1f, y * 2f / (size - 1) - 1f));
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
    }
}
