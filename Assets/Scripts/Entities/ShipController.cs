using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

/// <summary>
/// Управление кораблём (GDD §2): тап/удержание левой половины = против часовой,
/// правой = по часовой, обе одновременно = прямо. Угловая скорость фиксированная,
/// инерция нулевая. Rigidbody2D Kinematic, движение в FixedUpdate.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CircleCollider2D))]
public class ShipController : MonoBehaviour
{
    [SerializeField] private GameConfig config;

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private Rigidbody2D _rb;
    private CircleCollider2D _collider;
    private Renderer _renderer; // базовый тип: подходит и SpriteRenderer (v1.10), и MeshRenderer
    private float _angularSpeed;
    private float _speed;
    private float _targetSpeed;   // целевая скорость (DifficultyManager пишет сюда; факт — после разгона)
    private float _accelDur;      // длительность разгона 0 → target (0 = сразу полная скорость)
    private float _accelT;        // прошло с начала разгона
    private bool _invulnerable;
    private float _ramBlend; // 0–1: насколько набрана скорость форсажа
    private float _invulnTimer;
    private bool _dead;

    // ——— Меню-гашение корабля (экраны «НАСТРОЙКИ» / «ПРОКАЧКА») ———
    // Корабль — объект МИРА: каскад экранов (дети StartPanel) его не достаёт, поэтому
    // гасится он здесь, а экраны лишь задают цель по времени (SetMenuVisual).
    // Цвет — per-renderer через MaterialPropertyBlock (_Color), тем же приёмом, что
    // MaterialProvider.SetColor: материал НЕ клонируется и НЕ подменяется.
    // _renderer.enabled НЕ трогается: Kill() и мигание неуязвимости работают как раньше.
    private readonly List<TrailRenderer> _trails = new List<TrailRenderer>();
    private readonly List<Color> _trailStart = new List<Color>();
    private readonly List<Color> _trailEnd = new List<Color>();
    private readonly List<float> _trailWidth = new List<float>();
    public const int TrailSortingOrder = -1; // под корпусом: золотой след не должен пачкать белый силуэт
    private const float TintedTrailWidth = 1.2f; // во сколько раз след шире при полной окраске
    private Color _trailTint = Color.white;
    private float _trailTintAmount;
    private MaterialPropertyBlock _mpb;
    private Color _visualBaseColor = Color.white;
    private bool _visualCaptured;
    private Coroutine _menuFade;
    private float _menuAlpha = 1f;

    public bool IsDead => _dead;
    public bool IsInvulnerable => _invulnerable || Ramming;

    /// <summary>Форсаж: корабль неуязвим и разбивает всё, чего касается.</summary>
    public static bool Ramming => PickupManager.Instance != null && PickupManager.Instance.OverdriveTimeLeft > 0f;

    /// <summary>Текущий поворот: +1 = влево, −1 = вправо, 0 = прямо (подсказка управления).</summary>
    public int TurnInput { get; private set; }

    /// <summary>Текущая альфа меню-гашения (1 = корабль полностью виден). Диагностика/проверки.</summary>
    public float MenuAlpha => _menuAlpha;

    /// <summary>Ссылка на сущность корабля в игровом мире (синглтон-доступ для спавнеров).</summary>
    public static ShipController Instance { get; private set; }

    private void Awake()
    {
        // Проект использует Input System (new) only: legacy Input.touchCount не работает в билде.
        EnhancedTouchSupport.Enable();
        Instance = this;
        _rb = GetComponent<Rigidbody2D>();
        _collider = GetComponent<CircleCollider2D>();
        // v1.10: спрайт корабля живёт на дочернем узле Visual (корень не масштабируется —
        // иначе lossyScale увёл бы CircleCollider2D вместе с визуалом). Ищем строго Visual:
        // GetComponentInChildren вернул бы TrailRenderer (он тоже ребёнок), и мигание
        // неуязвимости/скрытие после смерти управляли бы следом, а не корпусом.
        _renderer = GetComponent<Renderer>();
        if (_renderer == null)
        {
            var visual = transform.Find("Visual");
            if (visual != null) _renderer = visual.GetComponent<Renderer>();
        }
        _rb.bodyType = RigidbodyType2D.Kinematic;
        _collider.isTrigger = true;
        _collider.radius = config != null ? config.shipRadius : 0.25f;
        _angularSpeed = config != null ? config.shipAngularSpeed : 180f;
        _speed = config != null ? config.shipSpeed : 5f;

        // ux4-4: TrailRenderer.autodestruct убивал дочерний Trail-объект после смерти
        // (трейл дорисовывался → Destroy) — после рестарта след пропадал навсегда.
        // Здесь же кэшируются трейлы и их авторские цвета: меню-гашение обязано увести след
        // вместе с корпусом, а возврат — вернуть ровно авторские значения.
        foreach (var trail in GetComponentsInChildren<TrailRenderer>(true))
        {
            trail.autodestruct = false;
            trail.emitting = false;
            trail.sortingOrder = TrailSortingOrder;
            _trails.Add(trail);
            _trailStart.Add(trail.startColor);
            _trailEnd.Add(trail.endColor);
            _trailWidth.Add(trail.widthMultiplier);
        }
        CaptureVisualBaseColor();
    }

    // ————————————— меню-гашение корабля —————————————

    /// <summary>
    /// Увести (target 0) или вернуть (target 1) корабль при открытии/закрытии экранов меню.
    /// Время unscaled, кривые — UiAnim (уход EaseInQuick, возврат EaseOutSoft) — как у слайда меню.
    /// Идемпотентно: повторный вызов перезапускает анимацию от текущей альфы.
    /// </summary>
    /// <param name="delay">Пауза перед стартом (для синхронизации с возвратом меню).</param>
    public void SetMenuVisual(float target, float dur, float delay = 0f)
    {
        target = Mathf.Clamp01(target);
        if (_menuFade != null) { StopCoroutine(_menuFade); _menuFade = null; }
        CaptureVisualBaseColor();
        dur = Mathf.Max(0f, dur);
        delay = Mathf.Max(0f, delay);
        if (dur <= 0f && delay <= 0f) { ApplyMenuAlpha(target); return; }
        _menuFade = StartCoroutine(MenuVisualRoutine(target, dur, delay));
    }

    /// <summary>
    /// ЛИК-СТРАХОВКА: безусловный мгновенный возврат к полной непрозрачности.
    /// Зовётся на ВСЕХ выходах из меню-гашения — закрытие экрана, старт забега
    /// (BeginRun), смена состояния в GameUI. Игрок не должен начать забег с прозрачным кораблём.
    /// </summary>
    public void ForceMenuVisualRestore() => SetMenuVisual(1f, 0f);

    private IEnumerator MenuVisualRoutine(float target, float dur, float delay)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
        float from = _menuAlpha;
        // Уход быстрее возврата — та же логика, что у уходов UI (UiAnim).
        AnimationCurve curve = target < from ? UiAnim.EaseInQuick : UiAnim.EaseOutSoft;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = curve.Evaluate(Mathf.Clamp01(t / dur));
            ApplyMenuAlpha(Mathf.LerpUnclamped(from, target, k));
            yield return null;
        }
        ApplyMenuAlpha(target);
        _menuFade = null;
    }

    /// <summary>Применить альфу: _Color в MPB + альфа трейлов. _renderer.enabled не трогаем.</summary>
    private void ApplyMenuAlpha(float alpha)
    {
        _menuAlpha = Mathf.Clamp01(alpha);

        if (_renderer != null)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_mpb);
            var c = _visualBaseColor;
            c.a = _visualBaseColor.a * _menuAlpha;
            _mpb.SetColor(ColorId, c);
            _renderer.SetPropertyBlock(_mpb);
        }

        // Трейл — ДОЧЕРНИЙ объект: при alpha → 0 он обязан погаснуть, иначе за «невидимым»
        // кораблём остаётся видимый след. emitting возвращаем только ЖИВОМУ кораблю:
        // мёртвый (Kill) не должен испускать след из скрытой позиции.
        bool emitting = _menuAlpha > 0.01f && !_dead;
        for (int i = 0; i < _trails.Count; i++)
        {
            var trail = _trails[i];
            if (trail == null) continue;
            ApplyTrailLook(i);
            trail.emitting = emitting;
        }
    }

    /// <summary>Временная окраска следа (форсаж): amount 0 — авторский цвет и ширина, 1 — tint.</summary>
    public void SetTrailTint(Color tint, float amount)
    {
        amount = Mathf.Clamp01(amount);
        if (Mathf.Approximately(amount, _trailTintAmount) && tint == _trailTint) return;
        _trailTint = tint;
        _trailTintAmount = amount;
        for (int i = 0; i < _trails.Count; i++)
            if (_trails[i] != null) ApplyTrailLook(i);
    }

    private void ApplyTrailLook(int i)
    {
        _trails[i].startColor = WithAlpha(TintRgb(_trailStart[i]), _menuAlpha);
        _trails[i].endColor = WithAlpha(TintRgb(_trailEnd[i]), _menuAlpha);
        _trails[i].widthMultiplier = _trailWidth[i] * Mathf.Lerp(1f, TintedTrailWidth, _trailTintAmount);
    }

    /// <summary>Подмешать окраску, сохранив авторскую альфу (хвост следа обязан уходить в ноль).</summary>
    private Color TintRgb(Color c)
    {
        Color t = Color.Lerp(c, _trailTint, _trailTintAmount);
        t.a = c.a;
        return t;
    }

    /// <summary>Авторский цвет визуала: MPB (если он уже ставился) → материал → белый.
    /// Без этого GetColor вернул бы (0,0,0,0) на пустом MPB и корабль стал бы чёрным.</summary>
    private void CaptureVisualBaseColor()
    {
        if (_visualCaptured || _renderer == null) return;
        _visualCaptured = true;

        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _renderer.GetPropertyBlock(_mpb);
        if (!_mpb.isEmpty && _mpb.HasProperty(ColorId)) { _visualBaseColor = _mpb.GetColor(ColorId); return; }

        var mat = _renderer.sharedMaterial;
        _visualBaseColor = mat != null && mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white;
    }

    private static Color WithAlpha(Color c, float alpha) { c.a *= alpha; return c; }

    /// <summary>Корабль выключили посреди меню-гашения — корутина умрёт на текущем значении.
    /// Прозрачность не должна переживать сам объект: возвращаем полную непрозрачность.</summary>
    private void OnDisable()
    {
        if (_menuFade != null) { StopCoroutine(_menuFade); _menuFade = null; }
        ForceMenuVisualRestore();
    }

    /// <summary>Инициализация, когда конфиг назначается кодом (Bootstrap).</summary>
    public void InitFrom(GameConfig cfg)
    {
        config = cfg;
        _angularSpeed = cfg.shipAngularSpeed;
        _speed = cfg.shipSpeed;
        _collider.radius = cfg.shipRadius;
    }

    /// <summary>Angular speed с учётом перка Turn Speed+ (§15.2) — читается каждый FixedUpdate.</summary>
    private float EffectiveAngularSpeed
        => PerkManager.Instance != null ? PerkManager.Instance.ShipAngularSpeed : _angularSpeed;

    /// <param name="accelTime">Разгон 0 → speed за accelTime (ease-out). 0 = полная скорость сразу
    /// (меню/рестарт/continue). Первый старт: GameConfig.startAccelerateTime.</param>
    public void BeginRun(Vector3 startPos, float speed, float accelTime = 0f)
    {
        TurnInput = 0;
        _ramBlend = 0f;
        _targetSpeed = speed;
        _speed = accelTime > 0f ? 0f : speed;
        _accelDur = Mathf.Max(0f, accelTime);
        _accelT = 0f;
        transform.position = startPos;
        transform.rotation = Quaternion.identity; // нос вверх
        _dead = false;
        // ЛИК-СТРАХОВКА (главный вход): любой забег/рестарт/continue/вход в меню начинается
        // с НЕПРОЗРАЧНОГО кораблём. BeginRun — единственная точка всех GameState.Playing,
        // поэтому прозрачность не может переехать из открытого экрана в геймплей.
        ForceMenuVisualRestore();
        // ux4-R2 (фикс №1): страховка от остаточной инерции — кинематическое тело
        // движется по velocity; после смерти/дрейфа в меню оно обязано стоять.
        _rb.linearVelocity = Vector2.zero;
        _rb.angularVelocity = 0f;

        // Баг «след исчезает после рестарта»: Kill() отключал TrailRenderer и
        // коллайдер, BeginRun их не возвращал; autodestruct (ux4-4) к тому же
        // уничтожал сам Trail-объект. Восстанавливаем всё явно + очищаем
        // Points-очередь, чтобы не тянулись линии от старых (до-смертных) позиций.
        // Кэш собран в Awake — здесь только состояние.
        foreach (var trail in _trails)
        {
            if (trail == null) continue;
            trail.gameObject.SetActive(true);
            trail.enabled = true;
            trail.Clear();
            trail.emitting = true;
        }
        _collider.enabled = true;
        _renderer.enabled = true;
        // Цвета трейлов/корпуса — по текущей меню-альфе. ForceMenuVisualRestore выше
        // гарантирует alpha=1 перед каждым новым забегом.
        ApplyMenuAlpha(_menuAlpha);

        // Стартовая неуязвимость с миганием убрана (решение владельца: корабль не мигает
        // при старте/рестарте). Мигает ТОЛЬКО неуязвимость после continue — её ставит
        // GameManager.ContinueRun отдельным вызовом SetInvulnerable.
        _invulnerable = false;
        _invulnTimer = 0f;
    }

    public void SetSpeed(float speed) => _targetSpeed = speed;

    public void SetInvulnerable(float duration)
    {
        _invulnerable = true;
        _invulnTimer = duration;
    }

    public void Kill()
    {
        _dead = true;
        // ux4-R2 (фикс №1, КРИТИЧНО): после Kill() FixedUpdate перестаёт писать
        // velocity, а кинематическое тело продолжает лететь по последнему заданному
        // вектору — отсюда дрейф после смерти (и «вынос» корабля после Retry/Home).
        // Полная остановка в момент смерти: velocity/angularVelocity = 0.
        _rb.linearVelocity = Vector2.zero;
        _rb.angularVelocity = 0f;
        _renderer.enabled = false;
        _collider.enabled = false;
        // Trail — ДОЧЕРНИЙ объект корабля: гасим все трейлы в детях (включая неактивные)
        foreach (var trail in GetComponentsInChildren<TrailRenderer>(true))
        {
            trail.emitting = false;
            trail.enabled = false;
            trail.Clear();
        }
    }

    private void FixedUpdate()
    {
        // InputEnabled: управление с t=0 при первом старте (корабль уже в разгоне),
        // t=0.5 s при рестарте/continue — до этого камера в хореографическом полёте.
        if (_dead || GameManager.Instance == null || GameManager.Instance.State != GameState.Playing
            || !GameManager.Instance.InputEnabled)
            return;

        // Разгон старта (§5): 0 → targetSpeed за _accelDur по ease-out quad — быстрый
        // отклик с первого кадра (движение видно сразу), к цели подъезжает плавно.
        if (_accelT < _accelDur)
        {
            _accelT += Time.fixedDeltaTime;
            float k = Mathf.Clamp01(_accelT / _accelDur);
            _speed = _targetSpeed * (1f - (1f - k) * (1f - k));
        }
        else
        {
            _speed = _targetSpeed;
        }

        // Ввод: 0 = прямо, +1 = влево (против ЧС), -1 = вправо (по ЧС). Обе стороны = прямо.
        // EnhancedTouch — API нового Input System, работает на мобильных при activeInputHandler = Input System.
        int dir = 0;
        bool left = false, right = false;
        if (EnhancedTouchSupport.enabled)
        {
            var touches = UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began ||
                    touch.phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                    touch.phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    if (touch.screenPosition.x < Screen.width * 0.5f) left = true;
                    else right = true;
                }
            }
        }
        // ux4-1: в Editor мыши нет среди activeTouches — зажатая ЛКМ работает как тач
        // (левая/правая половина экрана). Тач + мышь не конфликтуют: на устройстве мыши нет.
        var mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed)
        {
            if (mouse.position.ReadValue().x < Screen.width * 0.5f) left = true;
            else right = true;
        }
        dir = left != right ? (left ? 1 : -1) : 0;
        // Fallback для клавиатуры (editor/десктоп-тесты)
        var kb = Keyboard.current;
        if (dir == 0 && kb != null)
        {
            if (kb.aKey.isPressed) dir = 1;
            else if (kb.dKey.isPressed) dir = -1;
            else if (kb.leftArrowKey.isPressed) dir = 1;
            else if (kb.rightArrowKey.isPressed) dir = -1;
        }
        // Пульт ТВ / геймпад (Android TV и консоли): dpad и левый стик —
        // как стрелки: влево = против ЧС, вправо = по ЧС.
        if (dir == 0 && Gamepad.current != null)
        {
            var gp = Gamepad.current;
            float axis = gp.dpad.x.ReadValue();
            if (Mathf.Abs(axis) < 0.5f) axis = gp.leftStick.x.ReadValue();
            if (axis < -0.3f) dir = 1;
            else if (axis > 0.3f) dir = -1;
        }

        TurnInput = dir;
        // Разгон и торможение форсажа плавные: рывок скорости сбивал бы управление.
        _ramBlend = Mathf.MoveTowards(_ramBlend, Ramming ? 1f : 0f, Time.fixedDeltaTime * 5f);
        float turnBoost = config != null ? Mathf.Lerp(1f, config.overdriveTurnMultiplier, _ramBlend) : 1f;
        float speedBoost = config != null ? Mathf.Lerp(1f, config.overdriveSpeedMultiplier, _ramBlend) : 1f;
        _rb.rotation += dir * EffectiveAngularSpeed * turnBoost * Time.fixedDeltaTime;
        Vector2 forward = transform.up;
        _rb.linearVelocity = forward * (_speed * speedBoost);
    }

    private void Update()
    {
        if (_invulnerable)
        {
            _invulnTimer -= Time.deltaTime;
            float blink = Mathf.Sin(Time.time * 30f) > 0f ? 1f : 0.15f;
            _renderer.enabled = blink > 0.5f;
            if (_invulnTimer <= 0f)
            {
                _invulnerable = false;
                _renderer.enabled = true;
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_dead || (_invulnerable && !Ramming)) return;
        // Компонентная проверка вместо тега (надёжнее: тег может потеряться — баг 3).
        var ast = other.GetComponentInParent<Asteroid>();
        var missile = other.GetComponentInParent<Missile>();
        if (Ramming)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;
            if (ast != null) ast.Shatter();
            else if (missile != null) missile.Hit(int.MaxValue, missile.transform.position);
            return;
        }
        if (ast != null || missile != null)
        {
            if (GameManager.Instance != null)
                GameManager.Instance.OnShipHit(this, other);
        }
    }
}
