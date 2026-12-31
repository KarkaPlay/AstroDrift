using System.Collections.Generic;
using UnityEngine;

/// <summary>Поиск ближайшей цели для снарядов, которые наводятся сами: рикошет и дроны.</summary>
public static class Targeting
{
    public struct Target
    {
        public Vector2 pos;
        public Vector2 velocity;
    }

    private const float MinAsteroidAge = 0.25f; // свежие осколки не цель: иначе рикошет не уходил бы дальше своего же камня

    private const float BlastMargin = 0.8f;      // взрывной камень, чей взрыв накрыл бы корабль с этим запасом, не цель

    private static readonly List<Collider2D> Hits = new List<Collider2D>();
    private static ContactFilter2D _filter = new ContactFilter2D { useTriggers = true };

    /// <param name="ignore">Эту цель не брать (снаряд только что в неё попал).</param>
    public static bool TryNearest(Vector2 from, float range, Poolable ignore, out Target target)
    {
        target = default;
        float best = float.MaxValue;
        var ship = ShipController.Instance;
        Physics2D.OverlapCircle(from, range, _filter, Hits);
        for (int i = 0; i < Hits.Count; i++)
        {
            if (Hits[i] == null) continue;
            Vector2 velocity;
            Poolable body;
            var asteroid = Hits[i].GetComponentInParent<Asteroid>();
            if (asteroid != null)
            {
                if (asteroid.Age < MinAsteroidAge || asteroid.Ignited) continue;
                if (asteroid.BlastRadius > 0f && ship != null
                    && Vector2.Distance(asteroid.transform.position, ship.transform.position) < asteroid.BlastRadius + BlastMargin) continue;
                body = asteroid;
                velocity = asteroid.Velocity;
            }
            else
            {
                var missile = Hits[i].GetComponentInParent<Missile>();
                if (missile == null) continue;
                body = missile;
                velocity = missile.Velocity;
            }
            if (body == ignore) continue;
            float distance = ((Vector2)body.transform.position - from).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            target = new Target { pos = body.transform.position, velocity = velocity };
        }
        return best < float.MaxValue;
    }

    /// <summary>Направление с упреждением: куда цель придёт к моменту попадания.</summary>
    public static Vector2 Lead(Vector2 from, in Target target, float bulletSpeed)
    {
        float time = (target.pos - from).magnitude / Mathf.Max(1f, bulletSpeed);
        return (target.pos + target.velocity * time - from).normalized;
    }
}
