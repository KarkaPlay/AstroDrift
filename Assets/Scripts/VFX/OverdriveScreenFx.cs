using UnityEngine;

/// <summary>
/// Полноэкранный форсаж в мире (Docs/Art/OverdriveHud.md): фон становится тёмно-золотым,
/// мимо корабля летят линии скорости. Лежит под камнями и ракетами, поэтому угрозы видно.
/// Рамку и вспышку поверх экрана рисует OverdriveHudView.
/// </summary>
public class OverdriveScreenFx : MonoBehaviour
{
    private const int LineCount = 28;
    private const int UnderWorld = -3;      // ниже следа корабля и камней
    private const float ClearLane = 0.9f;   // коридор корабля без линий
    private static readonly Color Tint = Palette.Hex("#332700");

    private struct Streak
    {
        public LineRenderer line;
        public float side, along, length, speed;
    }

    private Camera _cam;
    private Color _baseColor;
    private readonly Streak[] _streaks = new Streak[LineCount];
    private float _blend;
    private bool _shown;

    private void Start()
    {
        _cam = CameraFollow.Instance != null ? CameraFollow.Instance.GetComponent<Camera>() : Camera.main;
        if (_cam == null) { enabled = false; return; }
        _baseColor = _cam.backgroundColor;
        for (int i = 0; i < LineCount; i++)
        {
            var go = new GameObject("OverdriveStreak");
            go.transform.SetParent(transform, false);
            var line = GeometryFactory.CreateOutline(go, new Vector2[2], Color.white, 1f);
            line.loop = false;
            line.useWorldSpace = true;
            line.sortingOrder = UnderWorld;
            line.enabled = false;
            _streaks[i].line = line;
        }
    }

    private void LateUpdate()
    {
        var gm = GameManager.Instance;
        bool playing = gm != null && gm.State == GameState.Playing;
        bool active = playing && ShipController.Ramming;
        _blend = playing ? Mathf.MoveTowards(_blend, active ? 1f : 0f, Time.deltaTime * (active ? 8f : 3f)) : 0f;
        if (_blend <= 0f)
        {
            if (_shown) Hide();
            return;
        }

        float reach = _cam.orthographicSize * Mathf.Sqrt(1f + _cam.aspect * _cam.aspect) * 1.3f;
        if (!_shown)
        {
            _shown = true;
            for (int i = 0; i < LineCount; i++)
            {
                Restart(ref _streaks[i], reach);
                _streaks[i].along = Random.Range(-reach, reach);
                _streaks[i].line.enabled = true;
            }
        }

        _cam.backgroundColor = Color.Lerp(_baseColor, Tint, _blend);
        var ship = ShipController.Instance;
        if (ship == null) return;
        Vector3 origin = ship.transform.position, up = ship.transform.up, right = ship.transform.right;
        Color color = Palette.Gold;
        color.a = 0.45f * _blend;
        for (int i = 0; i < LineCount; i++)
        {
            ref Streak s = ref _streaks[i];
            s.along -= s.speed * Time.deltaTime;
            if (s.along < -reach) Restart(ref s, reach);
            Vector3 head = origin + right * s.side + up * s.along;
            s.line.SetPosition(0, head);
            s.line.SetPosition(1, head + up * s.length);
            s.line.startColor = s.line.endColor = color;
        }
    }

    private static void Restart(ref Streak s, float reach)
    {
        s.side = Random.Range(ClearLane, reach) * (Random.value < 0.5f ? -1f : 1f);
        s.along = reach;
        s.length = Random.Range(2.5f, 6f);
        s.speed = Random.Range(26f, 42f);
        s.line.widthMultiplier = Random.Range(0.05f, 0.12f);
    }

    private void Hide()
    {
        _shown = false;
        _cam.backgroundColor = _baseColor;
        for (int i = 0; i < LineCount; i++) _streaks[i].line.enabled = false;
    }
}
