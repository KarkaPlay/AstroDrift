using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Взрывы игрока: «Взрывной заряд» (гибель цели) и разрывной «Калибратор» (попадание).
/// Очередь с короткой задержкой: цепочка читается глазом и не уходит в рекурсию внутри физики.
/// Звено цепочки (chain) ограничено PerkConfig.modules.maxBlastChain; корабль взрывы не ранят.
/// </summary>
public class BlastField : MonoBehaviour
{
    private struct Blast
    {
        public Vector2 pos;
        public float radius;
        public int damage;
        public int chain;
        public bool hitsMissiles;
        public float delay;
    }

    private const int FlashPoolSize = 12;
    private const float FlashLife = 0.18f;

    public static BlastField Instance { get; private set; }

    private PerkConfig _config;
    private readonly List<Blast> _queue = new List<Blast>();
    private readonly List<Collider2D> _hits = new List<Collider2D>();
    private ContactFilter2D _filter;
    private MeshRenderer[] _flashes;
    private float[] _flashAge;
    private Color[] _flashColor;
    private int _nextFlash;

    public void Init(PerkConfig config)
    {
        _config = config;
        _filter = new ContactFilter2D { useTriggers = true };
        // Рваный многоугольник, а не кольцо (Docs/Art/RunEffects.md)
        var mesh = GeometryFactory.IrregularPolygon(1f, 11, 0.12f).Mesh;
        _flashes = new MeshRenderer[FlashPoolSize];
        _flashAge = new float[FlashPoolSize];
        _flashColor = new Color[FlashPoolSize];
        for (int i = 0; i < FlashPoolSize; i++)
        {
            var go = new GameObject("BlastFlash");
            go.transform.SetParent(transform);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            _flashes[i] = go.AddComponent<MeshRenderer>();
            _flashes[i].sharedMaterial = MaterialProvider.Shared;
            _flashes[i].sortingOrder = -1; // под кораблём и астероидами
            _flashes[i].enabled = false;
        }
    }

    private void Awake() => Instance = this;
    private void OnEnable() => GameEvents.AsteroidDestroyed += OnAsteroidDestroyed;
    private void OnDisable() => GameEvents.AsteroidDestroyed -= OnAsteroidDestroyed;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void ResetRun()
    {
        _queue.Clear();
        if (_flashes == null) return;
        for (int i = 0; i < _flashes.Length; i++) _flashes[i].enabled = false;
    }

    /// <summary>Разрыв снаряда в точке попадания.</summary>
    public void ExplodeImpact(Vector2 pos, float radius)
        => Enqueue(pos, radius, _config.modules.impactBlastDamage, 1, true, 0f);

    /// <summary>Конец форсажа: сразу разносит всё в радиусе. Последнее звено цепочки: новых взрывов нет,
    /// серия и следующий форсаж от него не растут.</summary>
    public void ExplodeOverdrive(Vector2 pos, float radius)
    {
        if (radius <= 0f) return;
        ShowFlash(pos, radius, Palette.Gold);
        ParticlePool.Instance?.Burst(pos, Palette.Gold, 16, 6f, 12f, 0.5f, 0.12f, 0.28f);
        int chain = Mathf.Max(1, _config.modules.maxBlastChain + _config.modules.killBlastExtraChain);
        Physics2D.OverlapCircle(pos, radius, _filter, _hits);
        for (int i = 0; i < _hits.Count; i++)
        {
            if (_hits[i] == null) continue;
            var asteroid = _hits[i].GetComponentInParent<Asteroid>();
            if (asteroid != null) { asteroid.Shatter(chain); continue; }
            var missile = _hits[i].GetComponentInParent<Missile>();
            if (missile != null) missile.Hit(int.MaxValue, missile.transform.position, chain);
        }
    }

    /// <summary>Взрывной камень: опасен всем, и кораблю тоже. Убитое им даёт очки, но не заряжает форсаж.</summary>
    public void ExplodeHazard(Vector2 pos, float radius, int damage)
    {
        ShowFlash(pos, radius, Palette.Missile);
        ParticlePool.Instance?.Burst(pos, Palette.Missile, 10, 3f, 6f, 0.4f, 0.1f, 0.22f);
        AudioManager.Instance?.PlayBigExplosion();
        Physics2D.OverlapCircle(pos, radius, _filter, _hits);
        for (int i = 0; i < _hits.Count; i++)
        {
            if (_hits[i] == null) continue;
            var asteroid = _hits[i].GetComponentInParent<Asteroid>();
            if (asteroid != null)
            {
                if (asteroid.Age >= _config.modules.blastMinTargetAge)
                    asteroid.Hit(damage, asteroid.transform.position, 1);
                continue;
            }
            var missile = _hits[i].GetComponentInParent<Missile>();
            if (missile != null) { missile.Hit(damage, missile.transform.position, 1); continue; }
            var ship = _hits[i].GetComponentInParent<ShipController>();
            if (ship != null && !ship.IsDead && !ship.IsInvulnerable && GameManager.Instance != null)
                GameManager.Instance.OnShipHit(ship, null, "explosive_rock");
        }
    }

    private void OnAsteroidDestroyed(Vector3 pos, AsteroidSize size, int chain)
    {
        var perks = PerkManager.Instance;
        int level = perks != null ? perks.KillBlastLevel : 0;
        if (level <= 0 || chain >= _config.modules.maxBlastChain + (level > 2 ? _config.modules.killBlastExtraChain : 0)) return;
        float radius = level > 1 ? _config.modules.killBlastRadiusLevel2 : _config.modules.killBlastRadius;
        Enqueue(pos, radius, _config.modules.killBlastDamage, chain + 1, level > 1, _config.modules.killBlastDelay);
    }

    private void Enqueue(Vector2 pos, float radius, int damage, int chain, bool hitsMissiles, float delay)
    {
        if (radius <= 0f || _queue.Count >= _config.modules.maxQueuedBlasts) return;
        _queue.Add(new Blast { pos = pos, radius = radius, damage = damage, chain = chain, hitsMissiles = hitsMissiles, delay = delay });
    }

    private void Update()
    {
        TickFlashes();
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;
        // Взрывы, рождённые в этом кадре, встают в конец и ждут следующего.
        int count = _queue.Count;
        for (int i = 0; i < count; i++)
        {
            var b = _queue[i];
            b.delay -= Time.deltaTime;
            _queue[i] = b;
            if (b.delay <= 0f) Detonate(b);
        }
        for (int i = count - 1; i >= 0; i--)
            if (_queue[i].delay <= 0f) _queue.RemoveAt(i);
    }

    private void Detonate(Blast b)
    {
        ShowFlash(b.pos, b.radius, Palette.Bullet);
        ParticlePool.Instance?.Burst(b.pos, Palette.Bullet, 4, 2f, 4f, 0.3f, 0.08f, 0.16f);

        Physics2D.OverlapCircle(b.pos, b.radius, _filter, _hits);
        for (int i = 0; i < _hits.Count; i++)
        {
            if (_hits[i] == null) continue;
            var asteroid = _hits[i].GetComponentInParent<Asteroid>();
            if (asteroid != null)
            {
                // Свежие осколки своего же камня взрыв не задевает: иначе раскалывание пропадало бы.
                if (asteroid.Age >= _config.modules.blastMinTargetAge)
                    asteroid.Hit(b.damage, asteroid.transform.position, b.chain);
                continue;
            }
            if (!b.hitsMissiles) continue;
            var missile = _hits[i].GetComponentInParent<Missile>();
            if (missile != null) missile.Hit(b.damage, missile.transform.position, b.chain);
        }
    }

    private void ShowFlash(Vector2 pos, float radius, Color color)
    {
        var flash = _flashes[_nextFlash];
        _flashAge[_nextFlash] = 0f;
        _flashColor[_nextFlash] = color;
        _nextFlash = (_nextFlash + 1) % _flashes.Length;
        flash.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        flash.transform.localScale = Vector3.one * radius;
        flash.enabled = true;
        SetFlashAlpha(flash, color, 1f);
    }

    private void TickFlashes()
    {
        if (_flashes == null) return;
        for (int i = 0; i < _flashes.Length; i++)
        {
            if (!_flashes[i].enabled) continue;
            _flashAge[i] += Time.deltaTime;
            float k = 1f - _flashAge[i] / FlashLife;
            if (k <= 0f) _flashes[i].enabled = false;
            else SetFlashAlpha(_flashes[i], _flashColor[i], k);
        }
    }

    private static void SetFlashAlpha(MeshRenderer flash, Color c, float k)
    {
        c.a = 0.4f * k;
        MaterialProvider.SetColor(flash, c);
    }
}
