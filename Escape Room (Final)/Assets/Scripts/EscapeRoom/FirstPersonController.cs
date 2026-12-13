using UnityEngine;
using UnityEngine.InputSystem;

// First-person movement (WASD or arrow keys) and mouse look.
// A CharacterController handles collisions, the stairs ramp and the balcony.
[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraPivot;
    public float moveSpeed = 4.5f;
    public float sprintMultiplier = 1.6f;
    public float mouseSensitivity = 0.12f;
    public float gravity = -20f;
    public float stepInterval = 0.5f;
    [Tooltip("Height of the eyes above the floor (the lodge is built at a large scale).")]
    public float eyeHeight = 2.6f;

    CharacterController controller;
    float pitch;
    float verticalVelocity;
    float stepTimer;

    public bool Frozen { get; set; }

    void Start()
    {
        controller = GetComponent<CharacterController>();
        controller.height = eyeHeight + 0.25f;
        controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
        cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
    }

    void Update()
    {
        GameHUD hud = GameHUD.Instance;
        bool uiMode = hud != null && hud.CursorFree;

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        // Look
        if (!uiMode && !Frozen && mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity * GameManager.Instance.Data.mouseSensitivity;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f);
            cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        // Move
        Vector3 input = Vector3.zero;
        bool modal = hud != null && hud.ModalOpen;
        if (kb != null && !Frozen && !modal)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.z += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.z -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1;
        }
        input = Vector3.ClampMagnitude(input, 1f);

        float speed = moveSpeed * (kb != null && kb.leftShiftKey.isPressed ? sprintMultiplier : 1f);
        Vector3 move = transform.TransformDirection(input) * speed;

        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);

        // Footsteps
        if (controller.isGrounded && input.sqrMagnitude > 0.01f)
        {
            stepTimer -= Time.deltaTime * (speed / moveSpeed);
            if (stepTimer <= 0f)
            {
                stepTimer = stepInterval;
                GameManager.Instance.PlaySfx("step", 0.25f);
            }
        }
    }

    // Moves the player instantly (CharacterController must be off while teleporting).
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        verticalVelocity = 0f;
    }
}
