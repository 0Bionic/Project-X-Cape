using UnityEngine;

public interface IDamageable
{
    void TakeDamage(float damage);
}

/// <summary>
/// Optional extended interface so impacts can pass hit point, hit direction, and melee flag
/// for directional blood/spark particles and hitstop.
/// </summary>
public interface IDirectionalDamageable : IDamageable
{
    void TakeDamage(float damage, Vector2 hitPoint, Vector2 hitDirection, bool isMelee);
}

/// <summary>
/// Marker interface for non-damageable hazards (such as Elon's thrown rocks) that Glorb can nail-pogo off.
/// </summary>
public interface IPogoable
{
    void OnPogoed(Vector2 hitPoint);
}
