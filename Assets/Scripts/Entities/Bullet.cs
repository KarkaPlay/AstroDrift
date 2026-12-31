using UnityEngine;

/// <summary>
/// Снаряд корабля (GDD §4.2). Кинематический, летит по прямой, деспавн по жизни.
/// Что он умеет при попадании, задаёт Shot: модули складываются в одном снаряде сами,
/// откуда бы он ни вылетел (нос, борт, корма, веер).
/// </summary>
public class Bullet : Poolable
{
    /// <summary>Свойства залпа, общие для всех его снарядов.</summary>
    public struct Shot
    {
        public float speed, life;
        public float baseRadius; // радиус коллайдера префаба без модулей
        public float scale;      // во сколько раз снаряд крупнее, вместе с видом и следом
        public int damage;
        public int pierce;
        public float blastRadius; // 0 = не взрывается
        public int bounces;       // «Рикошет»: сколько раз отскакивает к следующей цели
        public float bounceRange;
        public int bounceAfterPierced; // сколько целей пробивает, прежде чем отскочить
    }

    private Shot _shot;
    private float _life;
    private Vector2 _dir;
    private int _bounces;
    private int _pierced; // целей пройдено насквозь после выстрела или отскока
    private int _chain;   // 1 после отскока: такие попадания дают очки, но не заряжают форсаж
    private int _pierce; // перк Piercing Shots (§15.2): сколько врагов пробивает после первого

    public void Spawn(Vector3 pos, Vector2 dir, in Shot shot)
    {
        _shot = shot;
        _pierce = shot.pierce;
        _bounces = shot.bounces;
        _pierced = 0;
        _chain = 0;
        transform.position = pos;
        transform.localScale = Vector3.one * shot.scale; // коллайдер растёт вместе с мешем
        if (TryGetComponent<CircleCollider2D>(out var collider))
            collider.radius = shot.baseRadius;
        // Пуля берётся из пула: без Clear() в трейле остаётся последняя точка
        // прошлой жизни, и при выстреле от позиции спавна тянется лишняя линия.
        // autodestruct обязан быть выключен: с ним TrailRenderer уничтожает ВСЁ
        // GameObject, как только очередь точек пустеет (а после Clear() она
        // пустеет мгновенно — пуля умирала на следующий кадр после выстрела).
        if (TryGetComponent<TrailRenderer>(out var trail))
        {
            trail.autodestruct = false;
            trail.widthMultiplier = shot.scale; // след масштаб объекта не наследует
            trail.Clear();
        }
        _dir = dir.normalized;
        _life = shot.life;
    }

    private void Update()
    {
        _life -= Time.deltaTime;
        if (_life <= 0f) { Release(); return; }
        transform.position += (Vector3)(_dir * _shot.speed * Time.deltaTime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Компонентная проверка вместо тега (надёжнее: тег может потеряться).
        // Перк Piercing Shots (§15.2): снаряд пробивает +N врагов, затем исчезает.
        // Без перка — прежнее поведение «1 снаряд = 1 попадание».
        var ast = other.GetComponentInParent<Asteroid>();
        if (ast != null)
        {
            ast.Hit(_shot.damage, transform.position, _chain);
            OnImpact(ast);
            return;
        }
        var m = other.GetComponentInParent<Missile>();
        if (m != null)
        {
            m.Hit(_shot.damage, transform.position, _chain);
            OnImpact(m);
        }
    }

    private void OnImpact(Poolable target)
    {
        if (_shot.blastRadius > 0f) BlastField.Instance?.ExplodeImpact(transform.position, _shot.blastRadius);
        // Сначала пробивает, потом отскакивает. Отскочить не к кому: пробивающий летит дальше.
        bool bounceNow = _bounces > 0 && (_pierce <= 0 || _pierced >= _shot.bounceAfterPierced);
        if (bounceNow && TryBounce(target)) return;
        _pierced++;
        if (_pierce-- <= 0) Release();
    }

    private bool TryBounce(Poolable from)
    {
        Vector2 pos = transform.position;
        if (!Targeting.TryNearest(pos, _shot.bounceRange, from, out var target)) return false;
        _bounces--;
        _pierced = 0;
        _chain = 1;
        _dir = Targeting.Lead(pos, target, _shot.speed);
        _life = _shot.bounceRange / Mathf.Max(1f, _shot.speed) + 0.1f;
        return true;
    }
}
