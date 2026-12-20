using UnityEngine;

namespace PulseRush
{
    public sealed class PlayerController : MonoBehaviour
    {
        public const float HalfWidth = PlayerBody.HalfLength;
        public const float HalfHeight = PlayerBody.HalfBreadth;
        [SerializeField, Min(2)] float verticalSpeed = 10.5f;
        [SerializeField, Range(.5f, 2)] float dragSensitivity = 1;
        float target, previousPointerX, velocity, keyboardDirection;
        int pointer = -1;
        public float X { get; private set; }
        public float Y { get; private set; }
        public float Velocity => velocity;
        public float Speed => Mathf.Max(2, verticalSpeed);
        public bool HasDrag => pointer != -1;
        float inputWidth;
        public void ConfigureInput(float width, float sensitivity)
        {
            inputWidth = Mathf.Max(1, width);
            dragSensitivity = Mathf.Clamp(sensitivity, .65f, 1.5f);
        }

        public void Place(float x, float y)
        {
            X = x;
            Y = target = y;
            velocity = 0;
            CancelInput();
            Apply();
        }

        public void CancelInput()
        {
            pointer = -1;
            target = Y;
            velocity = keyboardDirection = 0;
        }

        public void ReanchorInput()
        {
            // Keep the held pointer's latest anchor while discarding movement made during resume preparation.
            target = Y;
            velocity = keyboardDirection = 0;
        }

        public void SetX(float x) { X = x; Apply(); }

        public bool BeginDrag(int id, float screenX, bool overAbility)
        {
            if (pointer != -1 || overAbility) return false;
            pointer = id;
            previousPointerX = screenX;
            target = Y;
            return true;
        }

        public void DragPointer(int id, float screenX, float screenWidth, float bottom, float top)
        {
            if (id != pointer) return;
            float delta = FlightView.LateralDisplacement(screenX - previousPointerX, screenWidth);
            previousPointerX = screenX;
            // Model +Y projects left after rotation. Horizontal input remains exactly one screen pixel per pixel.
            target = Mathf.Clamp(target + delta * dragSensitivity, bottom, top);
        }

        public void EndDrag(int id)
        {
            if (id != pointer) return;
            pointer = -1;
        }

        public void ReadInput(Rect safePixels, float bottom, float top, RectTransform pauseControl)
        {
            if (Input.touchCount > 0)
            {
                keyboardDirection = 0;
                bool found = pointer == -1;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.fingerId == pointer) found = true;
                    if (touch.phase == TouchPhase.Began)
                        BeginDrag(touch.fingerId, touch.position.x, OverControl(pauseControl, touch.position));
                    if (touch.fingerId != pointer) continue;
                    found = true;
                    if (touch.phase != TouchPhase.Canceled)
                        DragPointer(touch.fingerId, touch.position.x, inputWidth > 0 ? inputWidth : Screen.width, bottom, top);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) EndDrag(touch.fingerId);
                }
                if (!found) CancelInput();
                return;
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (Input.GetMouseButtonDown(0)) BeginDrag(-2, Input.mousePosition.x, OverControl(pauseControl, Input.mousePosition));
            if (pointer == -2 && Input.GetMouseButton(0))
                DragPointer(-2, Input.mousePosition.x, inputWidth > 0 ? inputWidth : Screen.width, bottom, top);
            if (Input.GetMouseButtonUp(0))
            {
                DragPointer(-2, Input.mousePosition.x, inputWidth > 0 ? inputWidth : Screen.width, bottom, top);
                EndDrag(-2);
            }
            if (pointer >= 0) CancelInput();
            keyboardDirection = (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0) - (Input.GetKey(KeyCode.RightArrow) ? 1 : 0);
            if (keyboardDirection != 0) target = Y;
            else if (Input.GetKeyUp(KeyCode.LeftArrow) || Input.GetKeyUp(KeyCode.RightArrow)) target = Y;
#else
            if (pointer != -1) CancelInput();
#endif
        }

        static bool OverControl(RectTransform control, Vector2 position)
        {
            if (!control || !control.gameObject.activeInHierarchy) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(control, position, null);
        }

        public void Step(float dt, float bottom, float top)
        {
            if (dt <= 0) return;
            if (keyboardDirection != 0) target = Y + keyboardDirection * Speed * dt;
            float previous = Y;
            Y = Mathf.Clamp(target, bottom, top);
            velocity = (Y - previous) / dt;
            Apply();
        }

        void Apply() => transform.localPosition = new Vector3(X, Y);
    }
}
