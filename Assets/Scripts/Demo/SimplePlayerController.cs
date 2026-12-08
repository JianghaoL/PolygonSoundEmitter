using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Minimal demo controller (no physics).
/// W/S or ↑/↓: world +Z / −Z, A/D or ←/→: world −X / +X — independent of where the player faces,
/// so with the top-down camera "up" on the keyboard is always "up" on screen.
/// Q/E: turn (only changes which way the ears point). Hold Shift: run (useful for testing fast boundary crossings).
/// Runs before every other script, so zones never compute sources from last frame's position.
/// </summary>
[DefaultExecutionOrder(-100)]
public class SimplePlayerController : MonoBehaviour
{
    [SerializeField, Min(0f)] private float walkSpeed = 3f;
    [SerializeField, Min(0f)] private float runSpeed = 10f;

    [Tooltip("Degrees per second.")]
    [SerializeField, Min(0f)] private float turnSpeed = 120f;

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        var move = Vector2.zero;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
        if (move.sqrMagnitude > 1f) move.Normalize();   // diagonal isn't faster

        var speed = keyboard.shiftKey.isPressed ? runSpeed : walkSpeed;
        var direction = new Vector3(move.x, 0f, move.y);   // world axes, not the player's facing
        transform.position += direction * (speed * Time.deltaTime);

        var turn = 0f;
        if (keyboard.qKey.isPressed) turn -= 1f;
        if (keyboard.eKey.isPressed) turn += 1f;
        transform.Rotate(0f, turn * turnSpeed * Time.deltaTime, 0f, Space.World);
    }

    /// <summary>
    /// Yellow ray = facing direction. Stereo panning is relative to it, so it helps to see it.
    /// </summary>
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(transform.position, transform.forward * 1.5f);
    }
}
