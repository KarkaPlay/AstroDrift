using UnityEngine;

/// <summary>
/// Модуль «Дрон-ведомый»: дроны кружат у корабля и сами стреляют по ближайшей угрозе.
/// Снаряд тот же, что у корабля, поэтому калибр, взрывы, рикошет и реактор работают и у них.
/// </summary>
public class DroneWing : MonoBehaviour
{
    private const int MaxDrones = 3;
    private const float NoTargetRetry = 0.15f;

    private static readonly Vector2[] Shape =
        { new Vector2(0f, 0.24f), new Vector2(0.15f, -0.04f), new Vector2(0f, -0.15f), new Vector2(-0.15f, -0.04f) };

    private ShipController _ship;
    private ShipWeapon _weapon;
    private MeshRenderer[] _drones;
    private float[] _cooldown;
    private float _angle;

    public void Init(ShipController ship, ShipWeapon weapon)
    {
        _ship = ship;
        _weapon = weapon;
        _drones = new MeshRenderer[MaxDrones];
        _cooldown = new float[MaxDrones];
        var mesh = GeometryFactory.FromPoints(Shape).Mesh;
        for (int i = 0; i < MaxDrones; i++)
        {
            var go = new GameObject("WingDrone");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            _drones[i] = go.AddComponent<MeshRenderer>();
            _drones[i].sharedMaterial = MaterialProvider.Shared;
            _drones[i].sortingOrder = 2;
            _drones[i].enabled = false;
            MaterialProvider.SetColor(_drones[i], Palette.Ship);
        }
    }

    private void LateUpdate()
    {
        if (_drones == null) return;
        var gm = GameManager.Instance;
        var perks = PerkManager.Instance;
        bool alive = gm != null && gm.State == GameState.Playing && !_ship.IsDead && perks != null;
        int count = alive ? Mathf.Min(MaxDrones, perks.DroneCount) : 0;
        if (count > 0) _angle += perks.Tuning.droneOrbitSpeed * Time.deltaTime;

        for (int i = 0; i < MaxDrones; i++)
        {
            bool on = i < count;
            if (on && !_drones[i].enabled) _cooldown[i] = NoTargetRetry * (i + 1);
            _drones[i].enabled = on;
            if (!on) continue;

            float a = (_angle + 360f * i / count) * Mathf.Deg2Rad;
            Vector2 pos = (Vector2)_ship.transform.position
                + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * perks.Tuning.droneOrbitRadius;
            _drones[i].transform.position = pos;

            _cooldown[i] -= Time.deltaTime;
            if (_cooldown[i] > 0f || !gm.WeaponEnabled || ShipController.Ramming) continue;
            if (!Targeting.TryNearest(pos, perks.Tuning.droneRange, null, out var target))
            {
                _cooldown[i] = NoTargetRetry;
                continue;
            }
            var shot = _weapon.BuildShot();
            Vector2 dir = Targeting.Lead(pos, target, shot.speed);
            _drones[i].transform.up = dir;
            _weapon.LaunchFrom(pos, dir, shot);
            _cooldown[i] = _weapon.FireInterval * perks.Tuning.droneInterval;
        }
    }
}
