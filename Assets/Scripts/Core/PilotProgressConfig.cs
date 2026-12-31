using System;
using UnityEngine;

/// <summary>
/// Мета-прогрессия: XP → уровень пилота → дерево разблокировок (GDD §5bis).
/// Ассет: Assets/Resources/PilotProgressConfig.asset
/// Ключ сохранения: AstroDrift.PilotXp (int, суммарный). Уровень всегда вычисляется из XP.
/// </summary>
[CreateAssetMenu(fileName = "PilotProgressConfig", menuName = "AstroDrift/PilotProgressConfig")]
public class PilotProgressConfig : ScriptableObject
{
    [Tooltip("XP за забег = floor(число × √очков). Корень: счёт растёт лавиной, и при прямой пропорции один удачный забег закрывал всё дерево")]
    public float xpPerSqrtScore = 10f;

    public int RunXp(int score) => score <= 0 ? 0 : (int)Math.Floor(xpPerSqrtScore * Math.Sqrt(score) + 1e-6);

    // Порог-переход на уровень N стоит 500*N XP (формула в коде PilotProgressManager, не в данных)
    public UnlockEntry[] unlocks = Array.Empty<UnlockEntry>();
}

[Serializable]
public class UnlockEntry
{
    public int pilotLevel;          // 0 = стартовый пул
    [Tooltip("Уровень этой награды до v1.12; 0 = не переносилась. Кто открыл её раньше, тот её сохраняет")]
    public int pilotLevelBefore112;
    public UnlockType type;         // Perk, Pickup, Enemy, Cosmetic, Mechanic
    public string id;               // PerkId / PickupType / EnemyType / skin id
    public bool implementedInWave1; // гейт для баннера «Разблокировано» (GDD §5bis.2)
}

public enum UnlockType { Perk, Pickup, Enemy, Cosmetic, Mechanic }
