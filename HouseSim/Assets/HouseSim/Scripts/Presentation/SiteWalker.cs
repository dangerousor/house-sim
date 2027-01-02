using UnityEngine;

namespace HouseSim.Presentation
{
    [RequireComponent(typeof(CharacterController), typeof(FloorPlan))]
    public sealed class SiteWalker : MonoBehaviour
    {
        private CharacterController controller;
        private FloorPlan plan;
        private SiteRuntime site;
        private Transform eye;
        private Light torch;
        private float standingHeight;
        private bool mouseReady;
        private bool retryCapture;

        public bool IsCrouching { get; private set; }
        public float Pitch { get; private set; }
        public bool TorchOn => torch.enabled;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            plan = GetComponent<FloorPlan>();
            site = GetComponent<SiteRuntime>();
            var eyeCamera = GetComponentInChildren<Camera>(true);
            eyeCamera.fieldOfView = 65f;
            eye = eyeCamera.transform;
            torch = eye.GetComponentInChildren<Light>(true);
            torch.enabled = false;
            torch.gameObject.SetActive(true);
            Pitch = Mathf.DeltaAngle(eye.localEulerAngles.x, 0f);
            standingHeight = controller.height;
            SetCrouching(false);
        }

        private bool InPanel => plan.IsOpen || site.ScheduleOpen;

        private void OnEnable() => SetCapture(!InPanel);

        private void OnDisable() => SetCapture(false);

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                SetCapture(false);
        }

        private void SetCapture(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
            mouseReady = false;
            retryCapture = false;
        }

        private void Update()
        {
            if (!Application.isFocused)
                return;

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                ToggleSchedule();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space))
                site.State.TogglePause();

            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (!InPanel && !locked)
            {
                Cursor.visible = true;
                if (Input.GetMouseButtonDown(0) || (retryCapture && !Input.GetKey(KeyCode.Escape)))
                    SetCapture(true);
            }
            if (!Input.GetKey(KeyCode.Escape))
                retryCapture = false;

            Vector2 lookDegrees = locked && mouseReady
                ? new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f
                : Vector2.zero;
            mouseReady = locked && !retryCapture;
            Vector2 move = new Vector2(
                (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            Step(move, lookDegrees, Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl),
                Input.GetKeyDown(KeyCode.F), Input.GetKeyDown(KeyCode.M), Input.GetKeyDown(KeyCode.Escape), Time.deltaTime);
        }

        public void ToggleSchedule()
        {
            bool open = !site.ScheduleOpen;
            if (plan.IsOpen)
                plan.SetOpen(false);
            site.SetScheduleOpen(open);
            SetCapture(!open);
        }

        public void Step(Vector2 move, Vector2 lookDegrees, bool crouchPressed, bool torchPressed,
            bool planPressed, bool escapePressed, float deltaSeconds)
        {
            if (planPressed || escapePressed)
            {
                bool open = !escapePressed;
                if (plan.IsOpen != open || site.ScheduleOpen)
                {
                    site.SetScheduleOpen(false);
                    plan.SetOpen(open);
                    SetCapture(!open);
                    retryCapture = escapePressed;
                }
                return;
            }
            if (InPanel)
                return;

            if (lookDegrees.x != 0f)
                transform.Rotate(0f, lookDegrees.x, 0f);
            if (lookDegrees.y != 0f)
            {
                Pitch = Mathf.Clamp(Pitch + lookDegrees.y, -85f, 85f);
                eye.localRotation = Quaternion.Euler(-Pitch, 0f, 0f);
            }
            if (crouchPressed && (!IsCrouching || CanStand()))
                SetCrouching(!IsCrouching);
            if (torchPressed)
                torch.enabled = !torch.enabled;

            if (move.sqrMagnitude > 0f && deltaSeconds > 0f)
            {
                Vector3 direction = transform.right * move.x + transform.forward * move.y;
                float speed = IsCrouching ? 1f : 1.8f;
                controller.Move(Vector3.ClampMagnitude(direction, 1f) * speed * deltaSeconds);
            }
        }

        private void SetCrouching(bool crouching)
        {
            IsCrouching = crouching;
            float height = crouching ? 1.05f : standingHeight;
            controller.height = height;
            controller.center = Vector3.up * (height * .5f + controller.skinWidth);
            eye.localPosition = Vector3.up * (crouching ? 0.88f : 1.65f);
        }

        private bool CanStand()
        {
            float radius = controller.radius + controller.skinWidth;
            Vector3 bottom = transform.position + Vector3.up * (controller.height - controller.radius + controller.skinWidth);
            Vector3 top = bottom + Vector3.up * (standingHeight - controller.height);
            foreach (Collider obstacle in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!obstacle.transform.IsChildOf(transform))
                    return false;
            }
            return true;
        }
    }
}
