using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ведёт забег по секторам (SectorConfig): запускает события через спавнеры, в передышке
/// восстанавливает щит. Показывает всё это SectorHudView, он читает состояние отсюда.
/// Время — GameManager.RunTime, поэтому пауза, выбор модуля и «Продолжить» ритм не сбивают.
/// </summary>
public class SectorDirector : MonoBehaviour
{
    public enum Phase { Flight, Event, Breather }

    private sealed class RunningEvent
    {
        public SectorEvent kind;
        public int left;
        public float timer;
    }

    public static SectorDirector Instance { get; private set; }

    private SectorConfig _config;
    private AsteroidSpawner _asteroids;
    private MissileSpawner _missiles;
    private readonly List<RunningEvent> _events = new List<RunningEvent>();
    private int _defIndex = -1;
    private int _nextDefIndex = -1; // выбран заранее: HUD показывает, что будет дальше
    private readonly List<int> _bag = new List<int>(); // секторы, которых в этом круге ещё не было
    private float _phaseStart;
    private bool _started;

    /// <summary>Номер сектора в забеге, с 0.</summary>
    public int SectorIndex { get; private set; }
    public Phase CurrentPhase { get; private set; }
    private SectorDef Def => _defIndex >= 0 ? _config.sectors[_defIndex] : null;
    public string SectorId => Def != null ? Def.id : "";

    // ——— Для HUD ———

    /// <summary>Текущий сектор; null — забег ещё не начался или секторы выключены.</summary>
    public SectorDef Current => Def;
    public SectorDef Next => _nextDefIndex >= 0 ? _config.sectors[_nextDefIndex] : null;
    /// <summary>Доля пройденного сектора, 0…1.</summary>
    public float Progress01 { get; private set; }
    public float EventStart01 => Mathf.Clamp01(1f - (_config.eventDuration + _config.breatherDuration) / _config.sectorDuration);
    public float BreatherStart01 => Mathf.Clamp01(1f - _config.breatherDuration / _config.sectorDuration);
    /// <summary>Сколько секунд идёт текущая фаза.</summary>
    public float PhaseElapsed => GameManager.Instance != null ? GameManager.Instance.RunTime - _phaseStart : 0f;
    /// <summary>Сколько секунд осталось до конца сектора (в передышке — до её конца).</summary>
    public float PhaseLeft => GameManager.Instance != null ? (SectorIndex + 1) * _config.sectorDuration - GameManager.Instance.RunTime : 0f;
    /// <summary>Щит вернулся в начале этой передышки (а не был цел и без неё).</summary>
    public bool ShieldRestored { get; private set; }
    /// <summary>Ключ GameTexts: событие текущего сектора.</summary>
    public string EventKey => Def == null ? "" : Def.sectorEvent switch
    {
        SectorEvent.Wall => "event_wall",
        SectorEvent.Salvo => "event_salvo",
        SectorEvent.SideStream => "event_stream",
        SectorEvent.Mines => "event_mines",
        SectorEvent.Armor => "event_armor",
        _ => "event_giants",
    };

    /// <summary>Сторона, откуда идёт поток; null — потока нет.</summary>
    public Vector2? StreamFrom { get; private set; }
    public float StreamSpeed => _config.streamSpeed;
    public float StreamHalfAngle => _config.streamHalfAngle;

    /// <summary>Множитель частоты спавна астероидов.</summary>
    public float AsteroidRate => Def == null ? 1f
        : CurrentPhase == Phase.Breather ? _config.breatherAsteroidFlow
        : AsteroidCap;

    /// <summary>Множитель лимита астероидов на поле.</summary>
    public float AsteroidCap => Def == null ? 1f : StreamFrom.HasValue ? _config.streamFlow : Def.asteroidFlow;

    public float BigChanceBonus => Def != null ? Def.bigChanceBonus : 0f;

    /// <summary>Вид следующего камня обычного потока.</summary>
    public AsteroidKind RollKind(AsteroidSize size)
    {
        if (Def == null || size == AsteroidSize.Small || CurrentPhase == Phase.Breather) return AsteroidKind.Normal;
        AsteroidKind kind = AsteroidKind.Normal;
        if (Random.value < Def.specialShare) kind = Def.specialKind;
        else if (_config.mixSpecialsFrom > 0 && SectorIndex >= _config.mixSpecialsFrom)
        {
            float roll = Random.value;
            if (roll < _config.mixSpecialsShare) kind = AsteroidKind.Explosive;
            else if (roll < _config.mixSpecialsShare * 2f) kind = AsteroidKind.Armored;
        }
        return kind;
    }

    public float MissileInterval => Def != null ? Mathf.Max(0.1f, Def.missileInterval) : 1f;
    public bool MissilesPaused => Def != null && CurrentPhase == Phase.Breather;

    public void Init(SectorConfig config, AsteroidSpawner asteroids, MissileSpawner missiles)
    {
        _config = config;
        _asteroids = asteroids;
        _missiles = missiles;
        ResetRun();
    }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void ResetRun()
    {
        _events.Clear();
        _bag.Clear();
        _started = false;
        _defIndex = -1;
        _nextDefIndex = -1;
        _phaseStart = 0f;
        Progress01 = 0f;
        ShieldRestored = false;
        SectorIndex = 0;
        CurrentPhase = Phase.Flight;
        StreamFrom = null;
    }

    private void Update()
    {
        var gm = GameManager.Instance;
        if (_config == null || _config.sectorDuration <= 0f || _config.sectors.Length == 0) return;
        if (gm == null || gm.State != GameState.Playing) return;

        int index = Mathf.FloorToInt(gm.RunTime / _config.sectorDuration);
        if (!_started || index != SectorIndex) EnterSector(index);

        float left = (index + 1) * _config.sectorDuration - gm.RunTime;
        Phase phase = left <= _config.breatherDuration ? Phase.Breather
            : left <= _config.breatherDuration + _config.eventDuration ? Phase.Event
            : Phase.Flight;
        if (phase != CurrentPhase) EnterPhase(phase);
        Progress01 = 1f - left / _config.sectorDuration;

        TickEvents();
    }

    private void EnterSector(int index)
    {
        _started = true;
        SectorIndex = index;
        CurrentPhase = Phase.Flight;
        EndEvents();
        _phaseStart = GameManager.Instance.RunTime;
        _defIndex = _nextDefIndex >= 0 ? _nextDefIndex : PickSector(index, -1);
        _nextDefIndex = PickSector(index + 1, _defIndex);
    }

    private int PickSector(int index, int previous)
    {
        int count = _config.sectors.Length;
        if (index < _config.fixedOpeningSectors) return index % count;
        if (_bag.Count == 0)
        {
            // Первый круг без вступительных секторов: их игрок только что прошёл.
            int first = index == _config.fixedOpeningSectors && index < count ? index : 0;
            for (int i = first; i < count; i++) _bag.Add(i);
        }
        int at = Random.Range(0, _bag.Count);
        if (_bag[at] == previous && _bag.Count > 1) at = (at + 1) % _bag.Count;
        int pick = _bag[at];
        _bag.RemoveAt(at);
        return pick;
    }

    private void EnterPhase(Phase phase)
    {
        CurrentPhase = phase;
        _phaseStart = GameManager.Instance.RunTime;
        if (phase == Phase.Event) StartEvents();
        else EndEvents();
        if (phase == Phase.Breather)
        {
            ShieldRestored = PickupManager.Instance != null && PickupManager.Instance.RestoreShield(_config.breatherShield);
            if (ShieldRestored) AudioManager.Instance?.PlayPickup();
        }
    }

    // ——— События ———

    private void StartEvents()
    {
        SectorEvent main = Def.sectorEvent;
        AddEvent(main);
        if (_config.doubleEventEvery > 0 && (SectorIndex + 1) % _config.doubleEventEvery == 0)
            AddEvent(main == SectorEvent.Salvo ? SectorEvent.Wall : SectorEvent.Salvo);
    }

    private void AddEvent(SectorEvent kind)
    {
        if (kind == SectorEvent.SideStream)
        {
            var ship = ShipController.Instance;
            Vector2 side = ship != null ? (Vector2)ship.transform.right : Vector2.right;
            StreamFrom = Random.value < 0.5f ? side : -side;
            return;
        }
        int growth = _config.salvoGrowthEvery > 0 ? SectorIndex / _config.salvoGrowthEvery : 0;
        _events.Add(new RunningEvent
        {
            kind = kind,
            left = kind switch
            {
                SectorEvent.Wall => _config.wallWaves,
                SectorEvent.Mines => _config.wallWaves,
                SectorEvent.Armor => _config.armorWaves,
                SectorEvent.Giants => _config.giantWaves,
                _ => Mathf.Min(_config.salvoMax, _config.salvoMissiles + growth),
            },
        });
    }

    private void EndEvents()
    {
        _events.Clear();
        StreamFrom = null;
    }

    private void TickEvents()
    {
        // После «Продолжить» событие ждёт конца безопасной зоны.
        if (_events.Count == 0 || _asteroids.InSafeZone) return;
        for (int i = _events.Count - 1; i >= 0; i--)
        {
            var e = _events[i];
            e.timer -= Time.deltaTime;
            if (e.timer > 0f) continue;
            switch (e.kind)
            {
                case SectorEvent.Wall:
                    _asteroids.SpawnWall(AsteroidSize.Medium, _config.wallHalfWidth, _config.wallSpacing, _config.wallGap, _config.wallSpeed);
                    e.timer = _config.wallInterval;
                    break;
                case SectorEvent.Mines:
                    _asteroids.SpawnWall(AsteroidSize.Medium, _config.wallHalfWidth, _config.wallSpacing, _config.wallGap, _config.wallSpeed,
                        AsteroidKind.Explosive, _config.mineEvery);
                    e.timer = _config.wallInterval;
                    break;
                case SectorEvent.Armor:
                    _asteroids.SpawnWall(AsteroidSize.Medium, _config.wallHalfWidth, _config.armorSpacing, _config.armorGap, _config.armorSpeed,
                        AsteroidKind.Armored);
                    e.timer = _config.armorInterval;
                    break;
                case SectorEvent.Giants:
                    _asteroids.SpawnWall(AsteroidSize.Large, _config.wallHalfWidth, _config.giantSpacing, _config.giantGap, _config.giantSpeed);
                    e.timer = _config.giantInterval;
                    break;
                default:
                    _missiles.SpawnSalvoMissile(_config.salvoHalfAngle);
                    e.timer = _config.salvoInterval;
                    break;
            }
            if (--e.left <= 0) _events.RemoveAt(i);
        }
    }
}
