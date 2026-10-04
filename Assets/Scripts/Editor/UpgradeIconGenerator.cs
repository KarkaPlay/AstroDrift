#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Плейсхолдеры значков состояния для экрана «ПРОКАЧКА» — «✓» (доступно) и «замок» (закрыто).
///
/// ПОЧЕМУ СПРАЙТЫ, А НЕ ТЕКСТ: ни один шрифт проекта не содержит U+2713 / U+1F512
/// (Montserrat SDF — статические, фолбэк LiberationSans SDF тоже без этих кодпоинтов).
/// TMP в рантайме подменяет их на «□» и пишет предупреждение в консоль — это ломало
/// и картинку, и требование «0 warnings». Поэтому значки — картинки, а не глифы.
///
/// Рисуются белым с альфой: цвет задаёт вызывающий (Palette.XpBar / Palette.SecondaryText).
/// Ассеты создаются ОДИН РАЗ и дальше не перезаписываются — владелец может положить
/// свою графику поверх, билдер её не тронет (поле контейнера уже заполнено).
/// </summary>
public static class UpgradeIconGenerator
{
    public const string Folder = "Assets/New UI/Generated";
    public const string CheckPath = Folder + "/Icon_Check.png";
    public const string LockPath = Folder + "/Icon_Lock.png";

    private const int Size = 128;

    /// <summary>Создать недостающие плейсхолдеры. Существующие ассеты не трогаются.</summary>
    public static void EnsureIcons()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/New UI", "Generated");

        if (!File.Exists(CheckPath)) WriteSprite(CheckPath, DrawCheck);
        if (!File.Exists(LockPath)) WriteSprite(LockPath, DrawLock);
        AssetDatabase.Refresh();
    }

    private static void WriteSprite(string path, System.Action<Color[]> draw)
    {
        var pixels = new Color[Size * Size];
        draw(pixels);
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError("UpgradeIconGenerator: не удалось настроить импорт " + path);
            return;
        }
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
    }

    // ————————————— рисование (координаты в пикселях, y вниз) —————————————

    /// <summary>«✓»: две толстых штриха с мягким краем.</summary>
    private static void DrawCheck(Color[] px)
    {
        const float half = 11f, aa = 1.6f;
        var a = new Vector2(22f, 68f);
        var b = new Vector2(50f, 98f);
        var c = new Vector2(106f, 30f);

        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = Mathf.Min(SegDist(x + 0.5f, y + 0.5f, a, b), SegDist(x + 0.5f, y + 0.5f, c, b));
                float alpha = 1f - Mathf.SmoothStep(half - aa, half + aa, d);
                px[y * Size + x] = new Color(1f, 1f, 1f, alpha);
            }
    }

    /// <summary>Замок: скруглённое тело + дужка-полукольцо.</summary>
    private static void DrawLock(Color[] px)
    {
        var bodyMin = new Vector2(28f, 60f);
        var bodyMax = new Vector2(100f, 116f);
        const float bodyRadius = 12f, aa = 1.6f;
        var center = new Vector2(64f, 58f);
        const float ringOuter = 34f, ringThick = 12f;

        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float body = RoundedBoxDist(fx, fy, bodyMin, bodyMax, bodyRadius);
                float bodyA = 1f - Mathf.SmoothStep(-aa, aa, body);

                float d = Vector2.Distance(new Vector2(fx, fy), center);
                float ring = Mathf.Abs(d - (ringOuter - ringThick * 0.5f)) - ringThick * 0.5f;
                // дужка только сверху: обрезаем по центру и по ширине тела
                bool shackleZone = fy < center.y && fx > center.x - ringOuter && fx < center.x + ringOuter;
                float ringA = shackleZone ? 1f - Mathf.SmoothStep(-aa, aa, ring) : 0f;

                px[y * Size + x] = new Color(1f, 1f, 1f, Mathf.Max(bodyA, ringA));
            }
    }

    private static float SegDist(float x, float y, Vector2 a, Vector2 b)
    {
        var p = new Vector2(x, y);
        var ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Расстояние до скруглённого прямоугольника: <0 внутри.</summary>
    private static float RoundedBoxDist(float x, float y, Vector2 min, Vector2 max, float radius)
    {
        var c = (min + max) * 0.5f;
        var half = (max - min) * 0.5f;
        var q = new Vector2(Mathf.Abs(x - c.x), Mathf.Abs(y - c.y)) - (half - Vector2.one * radius);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }
}
#endif
