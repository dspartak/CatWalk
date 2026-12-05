using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class CatDirectControl : MonoBehaviour
{
    [Header("Движение")]
    public float moveSpeed = 3.5f;
    public float rotationSpeed = 10f;
    public float gravity = -20f;
    public bool cameraRelative = true;
    public bool allowKeyboardFallback = true;

    [Header("Покачивание")]
    public Transform body;
    public float bobHeight = 0.05f;
    public float bobSpeed = 9f;

    public bool IsActive { get; private set; }

    private CharacterController cc;
    private CatWander wander;
    private Vector2 joystickInput;
    private float verticalVelocity;
    private float bobTimer;
    private Vector3 initialBodyLocalPos;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        wander = GetComponent<CatWander>();

        if (body == null)
        {
            Transform visuals = transform.Find("Visuals");
            if (visuals != null) body = visuals;
        }

        if (body != null) initialBodyLocalPos = body.localPosition;
    }

    public void SetInput(Vector2 v) => joystickInput = v;

    void Update()
    {
        if (BusTransitionController.IsTransitioning ||
            (MainMenuController.Instance != null && MainMenuController.Instance.isMenuOpen))
        {
            if (IsActive) ReleaseControl();
            return;
        }

        Vector2 effectiveInput = joystickInput;
        if (effectiveInput.sqrMagnitude < 0.01f && allowKeyboardFallback)
        {
            effectiveInput = ReadKeyboardInput();
        }

        if (cc.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += gravity * Time.deltaTime;

        if (effectiveInput.sqrMagnitude < 0.01f)
        {
            if (IsActive) ReleaseControl();
            if (!cc.isGrounded)
            {
                cc.Move(new Vector3(0f, verticalVelocity * Time.deltaTime, 0f));
            }
            return;
        }

        IsActive = true;
        if (wander != null) wander.OnDirectControlActive();

        Vector3 dir = ComputeMoveDirection(effectiveInput);
        if (dir.sqrMagnitude > 1f) dir.Normalize();

        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        Vector3 motion = dir * moveSpeed;
        motion.y = verticalVelocity;
        cc.Move(motion * Time.deltaTime);

        if (body != null)
        {
            bobTimer += Time.deltaTime * bobSpeed;
            Vector3 p = initialBodyLocalPos;
            p.y += Mathf.Abs(Mathf.Sin(bobTimer)) * bobHeight;
            body.localPosition = p;
        }
    }

    private void ReleaseControl()
    {
        IsActive = false;
        if (body != null) body.localPosition = initialBodyLocalPos;
        if (wander != null) wander.OnDirectControlReleased();
    }

    private Vector3 ComputeMoveDirection(Vector2 input)
    {
        if (cameraRelative && Camera.main != null)
        {
            Transform camT = Camera.main.transform;
            Vector3 forward = camT.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                forward.Normalize();
                Vector3 right = camT.right;
                right.y = 0f;
                right.Normalize();
                return right * input.x + forward * input.y;
            }
        }
        return new Vector3(input.x, 0f, input.y);
    }

    private Vector2 ReadKeyboardInput()
    {
        Vector2 kb = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) kb.x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) kb.x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) kb.y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) kb.y += 1f;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        kb.x = Input.GetAxisRaw("Horizontal");
        kb.y = Input.GetAxisRaw("Vertical");
#endif
        return Vector2.ClampMagnitude(kb, 1f);
    }
}
