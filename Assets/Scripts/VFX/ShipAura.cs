using UnityEngine;

/// <summary>
/// Кольца вокруг корабля (v1.11): голубое — есть щит (толще при нескольких зарядах),
/// золотое — идёт форсаж (сжимается вместе с остатком времени). Раньше щит не был виден вообще.
/// </summary>
public class ShipAura : MonoBehaviour
{
    private const int Segments = 40;
    private const float ShieldRadius = 0.72f;
    private const float OverdriveMinRadius = 0.6f;
    private const float OverdriveMaxRadius = 1.15f;

    private LineRenderer _shield;
    private LineRenderer _overdrive;
    private float _overdriveFull;

    private void Awake()
    {
        _shield = CreateRing("ShieldRing", Palette.PickupShield);
        _overdrive = CreateRing("OverdriveRing", Palette.Gold);
    }

    private LineRenderer CreateRing(string ringName, Color color)
    {
        var go = new GameObject(ringName);
        go.transform.SetParent(transform, false);
        var points = new Vector2[Segments];
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            points[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
        var ring = GeometryFactory.CreateOutline(go, points, color, 1f); // толщину задаёт widthMultiplier
        ring.sortingOrder = 5;
        ring.widthMultiplier = 0.07f;
        ring.enabled = false;
        return ring;
    }

    private void LateUpdate()
    {
        var gm = GameManager.Instance;
        var pickups = PickupManager.Instance;
        bool alive = gm != null && gm.State == GameState.Playing && pickups != null;

        _shield.enabled = alive && pickups.HasShield;
        if (_shield.enabled)
        {
            float pulse = 1f + 0.04f * Mathf.Sin(Time.time * 5f);
            _shield.transform.localScale = Vector3.one * (ShieldRadius * pulse);
            _shield.widthMultiplier = 0.03f + 0.03f * pickups.ShieldCharges;
        }

        float left = alive ? pickups.OverdriveTimeLeft : 0f;
        _overdriveFull = left > 0f ? Mathf.Max(_overdriveFull, left) : 0f;
        _overdrive.enabled = left > 0f;
        if (_overdrive.enabled)
            _overdrive.transform.localScale = Vector3.one
                * Mathf.Lerp(OverdriveMinRadius, OverdriveMaxRadius, left / _overdriveFull);
    }
}
