using UnityEngine;

/// <summary>
/// Щит, форсаж и «впритирку» на корабле (Docs/Art/RunEffects.md). Все формы повторяют силуэт
/// корабля, цвета ровные, без колец и конфетти:
/// щит — голубые пластины (слой = заряд), удар раскалывает верхний слой;
/// форсаж — золотой корпус, выхлоп и след, длина выхлопа = остаток времени; пока форсаж копится,
/// короткий выхлоп растёт вместе с зарядом;
/// впритирку — белые штрихи скорости со стороны астероида.
/// </summary>
public class ShipAura : MonoBehaviour
{
    public static ShipAura Instance { get; private set; }

    // Правая пластина от носа к корме; левая — зеркально. Между пластинами разрыв: нос и сопло открыты.
    private static readonly Vector2[] Plate =
        { new Vector2(0.10f, 0.78f), new Vector2(0.52f, -0.08f), new Vector2(0.52f, -0.30f), new Vector2(0.20f, -0.62f) };
    // Насколько каждая вершина отходит наружу у следующего слоя.
    private static readonly Vector2[] PlateGrow =
        { new Vector2(0.30f, 1f), new Vector2(1f, 0f), new Vector2(1f, -0.20f), new Vector2(0.30f, -1f) };

    // Выхлоп: зазор под кормой, остриё в y = -1 (растягивается масштабом).
    private static readonly Vector2[] FlameShape =
        { new Vector2(0f, -0.14f), new Vector2(0.21f, 0f), new Vector2(0f, -1f), new Vector2(-0.21f, 0f) };

    private const float LayerStep = 0.12f;
    private const float LineWidth = 0.05f;
    private const float FillAlpha = 0.09f;
    private const float ShardLife = 0.45f;
    private const float PulseLife = 0.35f;
    private const float FlameTop = -0.28f;
    private const float FlameLength = 0.85f;
    private const float ChargeFlame = 0.6f;  // длина выхлопа при полном заряде, доля от форсажной
    private const float SputterTime = 1f;   // последняя секунда форсажа: выхлоп захлёбывается
    private const int BehindHull = ShipController.TrailSortingOrder;
    private const int StreakCount = 3;
    private const float StreakLife = 0.32f;

    private class Layer
    {
        public Transform root;
        public LineRenderer right, left;
        public float shown; // 0 — нет, 1 — на месте
    }

    private struct Shard
    {
        public LineRenderer line;
        public Vector3 velocity;
        public float spin;
    }

    private ShipController _ship;
    private Layer[] _layers;
    private MeshRenderer _fill;
    private MeshRenderer _flame;
    private MeshRenderer _ram;
    private LineRenderer _pulse;
    private Shard[] _shards;
    private LineRenderer[] _streaks;

    private float _flash;
    private float _shardAge = ShardLife;
    private float _pulseAge = PulseLife;
    private float _streakAge = StreakLife;
    private float _overdriveFull;
    private float _overdriveLast;
    private float _overdriveBlend;

    private void Awake()
    {
        Instance = this;
        _ship = GetComponent<ShipController>();

        _layers = new Layer[3];
        for (int i = 0; i < _layers.Length; i++)
        {
            var root = new GameObject("ShieldLayer" + i).transform;
            root.SetParent(transform, false);
            _layers[i] = new Layer
            {
                root = root,
                right = CreateLine(root, "Right", PlatePoints(i * LayerStep, 1f), false),
                left = CreateLine(root, "Left", PlatePoints(i * LayerStep, -1f), false),
            };
        }

        _fill = CreateMesh("ShieldFill", ClosedShape(0f), 1);
        _ram = CreateMesh("OverdriveHull", ClosedShape(0f), 1);
        _flame = CreateMesh("OverdriveFlame", FlameShape, BehindHull);
        _flame.transform.localPosition = new Vector3(0f, FlameTop, 0f);
        _pulse = CreateLine(transform, "OverdrivePulse", ClosedShape(0f), true);

        _shards = new Shard[(Plate.Length - 1) * 2];
        for (int i = 0; i < _shards.Length; i++)
            _shards[i].line = CreateLine(null, "ShieldShard", new Vector2[2], false);
        _streaks = new LineRenderer[StreakCount];
        for (int i = 0; i < StreakCount; i++)
        {
            _streaks[i] = CreateLine(null, "NearMissStreak", new Vector2[2], false);
            _streaks[i].useWorldSpace = true;
            _streaks[i].sortingOrder = BehindHull; // позади астероида, иначе штрихи читаются царапинами на нём
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ————————————— события —————————————

    /// <summary>Щит принял удар: слой с номером layer (0 — ближний к кораблю) раскалывается.</summary>
    public void PlayShieldBreak(int layer)
    {
        layer = Mathf.Clamp(layer, 0, _layers.Length - 1);
        _layers[layer].shown = 0f;
        _flash = 1f;
        _shardAge = 0f;

        int n = 0;
        for (int side = 1; side >= -1; side -= 2)
        {
            Vector2[] points = PlatePoints(layer * LayerStep, side);
            for (int i = 0; i < points.Length - 1; i++, n++)
            {
                Vector2 mid = (points[i] + points[i + 1]) * 0.5f;
                Vector2 half = (points[i + 1] - points[i]) * 0.42f;
                var line = _shards[n].line;
                line.SetPosition(0, -half);
                line.SetPosition(1, half);
                line.transform.SetPositionAndRotation(transform.TransformPoint(mid), transform.rotation);
                _shards[n].velocity = transform.TransformDirection(mid.normalized) * Random.Range(2.6f, 3.8f);
                _shards[n].spin = -side * Random.Range(60f, 160f);
            }
        }
    }

    /// <summary>Штрихи скорости между кораблём и астероидом, вдоль курса.</summary>
    public void PlayNearMiss(Vector3 contact)
    {
        _streakAge = 0f;
        float side = SideOf(contact);
        for (int i = 0; i < StreakCount; i++)
        {
            Vector3 start = transform.position
                + transform.right * (side * (0.36f + 0.11f * i))
                + transform.up * (0.35f - 0.32f * i);
            _streaks[i].SetPosition(0, start);
            _streaks[i].SetPosition(1, start - transform.up * (1.5f - 0.35f * i));
        }
    }

    /// <summary>С какого борта точка: +1 — справа по курсу, −1 — слева.</summary>
    public float SideOf(Vector3 point) => Vector3.Dot(point - transform.position, transform.right) >= 0f ? 1f : -1f;

    // ————————————— кадр —————————————

    private void LateUpdate()
    {
        var gm = GameManager.Instance;
        var pickups = PickupManager.Instance;
        bool alive = gm != null && gm.State == GameState.Playing && pickups != null;
        float dt = Time.deltaTime;

        UpdateShield(alive ? pickups.ShieldCharges : 0, alive, dt);
        UpdateOverdrive(alive ? pickups.OverdriveTimeLeft : 0f, alive, dt);
        UpdateStreaks(alive, dt);
    }

    private void UpdateShield(int charges, bool alive, float dt)
    {
        float breath = 0.88f + 0.12f * Mathf.Sin(Time.time * 4f);
        for (int i = 0; i < _layers.Length; i++)
        {
            var layer = _layers[i];
            layer.shown = i < charges ? Mathf.MoveTowards(layer.shown, 1f, dt * 4f) : 0f;
            bool on = layer.shown > 0f;
            layer.right.enabled = layer.left.enabled = on;
            if (!on) continue;
            float k = 1f - (1f - layer.shown) * (1f - layer.shown);
            layer.root.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k); // пластины съезжаются к корпусу
            Color c = WithAlpha(Palette.PickupShield, k * breath * (1f - 0.32f * i));
            SetLineColor(layer.right, c);
            SetLineColor(layer.left, c);
        }

        _flash = alive ? Mathf.MoveTowards(_flash, 0f, dt * 6f) : 0f;
        float fill = FillAlpha * _layers[0].shown;
        _fill.enabled = fill > 0f || _flash > 0f;
        if (_fill.enabled)
            MaterialProvider.SetColor(_fill, WithAlpha(Color.Lerp(Palette.PickupShield, Color.white, _flash),
                Mathf.Lerp(fill, 0.45f, _flash)));

        _shardAge = alive ? _shardAge + dt : ShardLife;
        float life = Mathf.Clamp01(_shardAge / ShardLife);
        for (int i = 0; i < _shards.Length; i++)
        {
            var line = _shards[i].line;
            line.enabled = life < 1f;
            if (!line.enabled) continue;
            line.transform.position += _shards[i].velocity * ((1f - life * 0.6f) * dt);
            line.transform.Rotate(0f, 0f, _shards[i].spin * dt);
            SetLineColor(line, WithAlpha(Palette.PickupShield, 1f - life * life));
        }
    }

    private void UpdateOverdrive(float left, bool alive, float dt)
    {
        bool active = left > 0f;
        if (left > _overdriveLast + 0.1f) // начался или продлён
        {
            _overdriveFull = left;
            _pulseAge = 0f;
        }
        _overdriveLast = left;

        float target = active ? 1f : 0f;
        _overdriveBlend = alive ? Mathf.MoveTowards(_overdriveBlend, target, dt * (active ? 8f : 4f)) : 0f;

        bool gap = active && left < SputterTime && Mathf.Repeat(left * 7f, 1f) < 0.4f;
        if (_ship != null) _ship.SetTrailTint(Palette.Gold, gap ? _overdriveBlend * 0.35f : _overdriveBlend);

        _ram.enabled = _overdriveBlend > 0f;
        if (_ram.enabled) MaterialProvider.SetColor(_ram, WithAlpha(Palette.Gold, _overdriveBlend * (gap ? 0.15f : 0.45f)));

        float charge = alive && !active && ScoreManager.Instance != null ? ScoreManager.Instance.OverdriveCharge01 : 0f;
        _flame.enabled = _overdriveBlend > 0f || charge > 0f;
        if (_overdriveBlend <= 0f && charge > 0f)
        {
            _flame.transform.localScale = new Vector3(0.6f, FlameLength * ChargeFlame * charge, 1f);
            MaterialProvider.SetColor(_flame, Palette.Gold);
        }
        else if (_flame.enabled)
        {
            float remain = active ? left / Mathf.Max(0.01f, _overdriveFull) : 0f;
            float flicker = 1f + 0.10f * Mathf.Sin(Time.time * 47f) + 0.06f * Mathf.Sin(Time.time * 29f);
            float length = FlameLength * Mathf.Lerp(0.45f, 1f, remain) * flicker * _overdriveBlend * (gap ? 0.4f : 1f);
            _flame.transform.localScale = new Vector3(Mathf.Lerp(0.6f, 1f, _overdriveBlend), length, 1f);
            MaterialProvider.SetColor(_flame, Palette.Gold);
        }

        _pulseAge = alive ? _pulseAge + dt : PulseLife;
        float p = Mathf.Clamp01(_pulseAge / PulseLife);
        _pulse.enabled = p < 1f;
        if (_pulse.enabled)
        {
            float k = 1f - (1f - p) * (1f - p);
            _pulse.transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 2f, k);
            // Тает толщиной, а не альфой: полупрозрачное золото на чёрном выглядит грязно-коричневым.
            _pulse.widthMultiplier = LineWidth * 1.4f * (1f - p);
            SetLineColor(_pulse, Palette.Gold);
        }
    }

    private void UpdateStreaks(bool alive, float dt)
    {
        _streakAge = alive ? _streakAge + dt : StreakLife;
        float k = Mathf.Clamp01(_streakAge / StreakLife);
        for (int i = 0; i < _streaks.Length; i++)
        {
            var line = _streaks[i];
            line.enabled = k < 1f;
            if (!line.enabled) continue;
            line.widthMultiplier = LineWidth * (1f - k);
            line.startColor = WithAlpha(Palette.Ship, 1f - k);
            line.endColor = WithAlpha(Palette.Ship, 0f);
        }
    }

    // ————————————— построение —————————————

    private static Vector2[] PlatePoints(float grow, float side)
    {
        var points = new Vector2[Plate.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 p = Plate[i] + PlateGrow[i] * grow;
            points[i] = new Vector2(p.x * side, p.y);
        }
        return points;
    }

    /// <summary>Замкнутый силуэт щита: правая пластина сверху вниз, левая снизу вверх.</summary>
    private static Vector2[] ClosedShape(float grow)
    {
        Vector2[] right = PlatePoints(grow, 1f);
        var points = new Vector2[right.Length * 2];
        for (int i = 0; i < right.Length; i++)
        {
            points[i] = right[i];
            points[points.Length - 1 - i] = new Vector2(-right[i].x, right[i].y);
        }
        return points;
    }

    /// <param name="parent">null — линия живёт в мире рядом с кораблём (осколки, штрихи).</param>
    private LineRenderer CreateLine(Transform parent, string lineName, Vector2[] points, bool loop)
    {
        var go = new GameObject(lineName);
        go.transform.SetParent(parent != null ? parent : transform.parent, false);
        var line = GeometryFactory.CreateOutline(go, points, Color.white, 1f); // толщину задаёт widthMultiplier
        line.loop = loop;
        line.sortingOrder = 5;
        line.widthMultiplier = LineWidth;
        line.enabled = false;
        return line;
    }

    private MeshRenderer CreateMesh(string meshName, Vector2[] shape, int order)
    {
        var go = new GameObject(meshName);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = GeometryFactory.FromPoints(shape).Mesh;
        var mesh = go.AddComponent<MeshRenderer>();
        mesh.sharedMaterial = MaterialProvider.Shared;
        mesh.sortingOrder = order;
        mesh.enabled = false;
        return mesh;
    }

    private static void SetLineColor(LineRenderer line, Color color) => line.startColor = line.endColor = color;

    private static Color WithAlpha(Color c, float alpha) { c.a = alpha; return c; }
}
