using UnityEngine;

/// <summary>
/// Looks straight down at the target and follows its position.
/// With followRotation on, it also turns with the target's yaw, so screen-up is always where the player faces —
/// screen left / right then match the left / right ear, which makes panning changes easy to see.
/// </summary>
public class TopDownFollowCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField, Min(1f)] private float height = 25f;

    [Tooltip("On: screen-up = player's facing (screen left/right = left/right ear). Off: screen-up = world +Z.")]
    [SerializeField] private bool followRotation = true;

    private void LateUpdate()
    {
        if (target == null) return;
        transform.position = target.position + Vector3.up * height;

        var yaw = followRotation ? target.eulerAngles.y : 0f;
        transform.rotation = Quaternion.Euler(90f, yaw, 0f);
    }
}
