using UnityEngine;

public interface IDamageable
{
    void TakeDamage(float damage);
}

public interface IDirectionalDamageable : IDamageable
{
    void TakeDamage(float damage, Vector2 hitPoint, Vector2 hitDirection, bool isMelee);
}

public interface IPogoable
{
    void OnPogoed(Vector2 hitPoint);
}
