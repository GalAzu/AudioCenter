using UnityEngine;
#if AUDIOCENTER_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AudioCenter.Demo
{
    /// <summary>Walks with the keyboard, a gamepad, or by clicking the ground. Works in 2D and 3D.</summary>
    [AddComponentMenu("")]
    public sealed class DemoPlayer : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] Vector3 cameraOffset = new Vector3(0f, 9f, -8f);
        [SerializeField] float speed = 5f;
        [SerializeField] float acceleration = 30f;
        [SerializeField] Rigidbody body;
        [SerializeField] Rigidbody2D body2D;

        Vector2 velocity;
        Vector3? destination;
        Vector3 cameraVelocity;
        float stuck;

        bool Is2D => body2D != null;

        public void WalkTo(Vector2 screenPoint)
        {
            var ray = view.ScreenPointToRay(screenPoint);
            var ground = new Plane(Is2D ? Vector3.forward : Vector3.up, Is2D ? Vector3.zero : Vector3.up * transform.position.y);
            if (ground.Raycast(ray, out float distance)) destination = ray.GetPoint(distance);
        }

        void FixedUpdate()
        {
            var input = ReadInput();
            if (input.sqrMagnitude > 0.01f) destination = null;
            else if (destination.HasValue)
            {
                var gap = destination.Value - transform.position;
                input = Is2D ? new Vector2(gap.x, gap.y) : new Vector2(gap.x, gap.z);
                // Give up when a wall is in the way.
                stuck = Moving() ? 0f : stuck + Time.fixedDeltaTime;
                if (input.magnitude < 0.15f || stuck > 0.5f) { destination = null; stuck = 0f; input = Vector2.zero; }
            }
            velocity = Vector2.MoveTowards(velocity, Vector2.ClampMagnitude(input, 1f) * speed, acceleration * Time.fixedDeltaTime);
            if (Is2D) body2D.linearVelocity = velocity;
            else
            {
                body.linearVelocity = new Vector3(velocity.x, body.linearVelocity.y, velocity.y);
                if (velocity.sqrMagnitude > 0.1f)
                    body.MoveRotation(Quaternion.Slerp(body.rotation, Quaternion.LookRotation(new Vector3(velocity.x, 0f, velocity.y)), 12f * Time.fixedDeltaTime));
            }
        }

        bool Moving() => (Is2D ? (Vector3)body2D.linearVelocity : body.linearVelocity).sqrMagnitude > 0.2f;

        void LateUpdate() => view.transform.position =
            Vector3.SmoothDamp(view.transform.position, transform.position + cameraOffset, ref cameraVelocity, 0.18f);

        static Vector2 ReadInput()
        {
            var move = Vector2.zero;
#if AUDIOCENTER_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) move.x -= 1f;
                if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) move.x += 1f;
                if (keys.sKey.isPressed || keys.downArrowKey.isPressed) move.y -= 1f;
                if (keys.wKey.isPressed || keys.upArrowKey.isPressed) move.y += 1f;
            }
            if (Gamepad.current != null) move += Gamepad.current.leftStick.ReadValue();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
#endif
            return Vector2.ClampMagnitude(move, 1f);
        }
    }
}
