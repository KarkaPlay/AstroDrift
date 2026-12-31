using UnityEngine;

/// <summary>
/// Событийный мост между сущностями, спавнерами и VFX/Audio/Score.
/// Простые статические события без аллокаций — не абстрактная шина (YAGNI).
/// </summary>
public static class GameEvents
{
    public static System.Action<Vector3> AsteroidHit;        // попадание по астероиду (не убийство)
    public static System.Action<Vector3, AsteroidSize, int> AsteroidDestroyed; // int — звено цепочки взрывов, 0 = убит пулей
    public static System.Action<AsteroidSize, Vector2, Vector2, float, float> SpawnAsteroid; // size, pos, dir, speed, angular
    public static System.Action<Vector3> AsteroidDespawned;  // деспавн по дистанции (не уничтожение)
    public static System.Action<Vector3, int> MissileDestroyed; // int — звено цепочки взрывов, 0 = сбита пулей
    public static System.Action<Vector3> MissileTimeout;     // самоуничтожение по тайм-ауту
    public static System.Action<Vector3> Combo;              // ракета + астероид

    public static System.Action<Vector3> NearMiss;           // корабль прошёл вплотную к астероиду (v1.11); точка — ближайший край астероида
    public static System.Action Overdrive;                   // серия зарядила форсаж (v1.11)
    public static System.Action OverdriveEnded;              // форсаж кончился: взрыв вокруг корабля

    public static void RaiseNearMiss(Vector3 p) => NearMiss?.Invoke(p);
    public static void RaiseOverdrive() => Overdrive?.Invoke();
    public static void RaiseOverdriveEnded() => OverdriveEnded?.Invoke();
    public static void RaiseAsteroidHit(Vector3 p) => AsteroidHit?.Invoke(p);
    public static void RaiseAsteroidDestroyed(Vector3 p, AsteroidSize s, int chain) => AsteroidDestroyed?.Invoke(p, s, chain);
    public static void RaiseAsteroidDespawned(Vector3 p) => AsteroidDespawned?.Invoke(p);
    public static void RaiseSpawnAsteroid(AsteroidSize s, Vector2 p, Vector2 d, float sp, float a)
        => SpawnAsteroid?.Invoke(s, p, d, sp, a);
    public static void RaiseMissileDestroyed(Vector3 p, int chain) => MissileDestroyed?.Invoke(p, chain);
    public static void RaiseMissileTimeout(Vector3 p) => MissileTimeout?.Invoke(p);
    public static void RaiseCombo(Vector3 p) => Combo?.Invoke(p);
}
