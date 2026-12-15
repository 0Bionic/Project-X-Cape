using UnityEngine;

public class FollowTransform2D : MonoBehaviour
{
    Transform target;
    Vector3 offset;

    public void Attach(Transform followTarget, Vector3 followOffset = default)
    {
        target = followTarget;
        offset = followOffset;
        if (target != null)
            transform.position = target.position + offset;
    }

    void LateUpdate()
    {
        if (target != null)
            transform.position = target.position + offset;
    }
}
