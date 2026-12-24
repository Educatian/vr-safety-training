using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Jobsite.Runtime
{
    // First-person walker. Drag with the mouse (left or right button) to turn the view, WASD to walk, Shift to hurry.
    // No pointer lock: the cursor stays free for the minimap and tablet. Tab = tablet, E = interact, Esc = pause.
    [RequireComponent(typeof(CharacterController))]
    public sealed class SitePlayer : MonoBehaviour
    {
        // True while a text field (crew chat) has focus: letter shortcuts must not fire while typing.
        public static bool Typing => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject != null
            && UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.GetComponent<UnityEngine.UI.InputField>() != null;

        [SerializeField] private Camera view;
        [SerializeField] private ShiftDirector director;
        private CharacterController controller;
        private float pitch;
        private float fallSpeed;
        private float stepClock;
        private int stepIndex;
        public Camera View => view;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;
        public bool HasLooked { get; private set; }       // HUD tutorial: the learner has dragged the view at least once
        private bool dragging;
        public void Configure(Camera camera, ShiftDirector shift) { view = camera; director = shift; }
        private void Awake() { controller = GetComponent<CharacterController>(); controller.minMoveDistance = 0f; if (view != null) view.nearClipPlane = .15f; }   // near plane inside the body radius, or a wall at arm's length is cut open; the default drops steps under 1 mm, which is most of them at very high frame rates

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (director == null || DemoAutoplay.Active) return;   // the trailer run drives the camera itself
            if (PauseMenu.Paused) return;
            var touch = MobileControls.Active;
            if (touch)
            {
                if (MobileControls.TakePause()) { PauseMenu.Open(); return; }
                if (MobileControls.TakeTablet()) director.ToggleTablet();
                if (MobileControls.TakeMap()) FindFirstObjectByType<Minimap>()?.Toggle();
            }
            // A hands-on task owns E / F / Q and (when it freezes them) movement or the view; the player can still look/walk.
            if (HandsOn.OwnsInput) { HandsOnControl(keys, mouse); return; }
            // Controller: Start pause, Y/View tablet, B back, LB site map (GamepadSupport).
            if (Gamepad.current != null && !Typing)
            {
                if (GamepadSupport.Pressed(g => g.startButton)) { PauseMenu.Open(); return; }
                if (GamepadSupport.Pressed(g => g.buttonNorth) || GamepadSupport.Pressed(g => g.selectButton)) { director.ToggleTablet(); return; }
                if (GamepadSupport.Pressed(g => g.leftShoulder)) FindFirstObjectByType<Minimap>()?.Toggle();
                if (GamepadSupport.Pressed(g => g.buttonEast))
                {
                    var map = FindFirstObjectByType<Minimap>();
                    if (map != null && map.Full) map.Close();
                    else if (director.TalkingTo != null) director.EndTalk();
                    else if (director.MenuOpen && !director.Finished && director.Current == ShiftDirector.Phase.Shift && !director.Blocking) director.ToggleTablet();
                    return;
                }
            }
            if (keys == null || mouse == null) { if (touch) TouchUpdate(); else PadOnly(); return; }
            // Esc / Tab close the full site plan first (it covers the view and has no other exit on keyboard).
            if (keys.escapeKey.wasPressedThisFrame && PauseMenu.EscHandledThisFrame) { Release(); return; }
            if (keys.escapeKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame)
            {
                var map = FindFirstObjectByType<Minimap>();
                if (map != null && map.Full) { map.Close(); Release(); return; }
            }
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (director.MenuOpen && !director.Finished && director.Current == ShiftDirector.Phase.Shift && !director.Blocking) director.ToggleTablet();
                else if (director.TalkingTo != null) director.EndTalk();
                else PauseMenu.Open();
                Release();
                return;
            }
            if (keys.tabKey.wasPressedThisFrame) { director.ToggleTablet(); Release(); }
            if (director.MenuOpen && !Typing && keys.fKey.wasPressedThisFrame) FirstPersonTablet.ToggleFullView();   // full view / handheld
            if (director.MenuOpen || director.Finished || Onboarding.Asking) { Release(); return; }

            // Mouse drag looks (a drag that starts on UI, e.g. the minimap, doesn't).
            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                dragging = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
            if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) dragging = false;
            var lookDelta = MobileControls.TakeLook() + GamepadSupport.Look(Time.deltaTime);
            if (GamepadSupport.Look(1f).sqrMagnitude > 1f) HasLooked = true;
            if (dragging)
            {
                var d = mouse.delta.ReadValue();
                lookDelta += d * GameSettings.MouseSensitivity;
                if (d.sqrMagnitude > 4f) HasLooked = true;
            }
            Look(lookDelta);
            // Walk 1.4 m/s, Shift to hurry 2.5 m/s (SiteLayout §2 starting values).
            var axis = new Vector2((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0),
                (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0)) + MobileControls.Move + GamepadSupport.Move;
            Walk(axis, keys.leftShiftKey.isPressed || GamepadSupport.Hurry);
            if (keys.eKey.wasPressedThisFrame || MobileControls.TakeAct() || GamepadSupport.Pressed(g => g.buttonSouth)) director.Interact();
        }

        private void HandsOnControl(Keyboard keys, Mouse mouse)
        {
            if (keys != null && keys.escapeKey.wasPressedThisFrame && !PauseMenu.EscHandledThisFrame) { PauseMenu.Open(); return; }
            if (GamepadSupport.Pressed(g => g.startButton)) { PauseMenu.Open(); return; }
            if (!HandsOn.FreezeLook)
            {
                var look = MobileControls.TakeLook() + GamepadSupport.Look(Time.deltaTime);
                if (mouse != null)
                {
                    if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                        dragging = EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
                    if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) dragging = false;
                    if (dragging) look += mouse.delta.ReadValue() * GameSettings.MouseSensitivity;
                }
                Look(look);
            }
            if (HandsOn.FreezeMove) return;
            var axis = GamepadSupport.Move + MobileControls.Move;
            if (keys != null) axis += new Vector2((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            Walk(axis, keys != null && keys.leftShiftKey.isPressed || GamepadSupport.Hurry);
        }

        // A controller with no keyboard/mouse attached.
        private void PadOnly()
        {
            if (Gamepad.current == null || director.MenuOpen || director.Finished || Onboarding.Asking) return;
            Look(GamepadSupport.Look(Time.deltaTime));
            Walk(GamepadSupport.Move, GamepadSupport.Hurry);
            if (GamepadSupport.Pressed(g => g.buttonSouth)) director.Interact();
        }

        // Phones/tablets: stick moves, right-side drag looks, ACT interacts (MobileControls).
        private void TouchUpdate()
        {
            if (director.MenuOpen || director.Finished || Onboarding.Asking) return;
            Look(MobileControls.TakeLook());
            Walk(MobileControls.Move, false);
            if (MobileControls.TakeAct()) director.Interact();
        }

        private void Look(Vector2 delta)
        {
            transform.Rotate(0, delta.x, 0);
            pitch = Mathf.Clamp(pitch + (GameSettings.InvertY ? delta.y : -delta.y), -75, 75);
            view.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        private void Walk(Vector2 axis, bool hurry)
        {
            axis = Vector2.ClampMagnitude(axis, 1);
            if (controller.isGrounded && fallSpeed < -10f) director.Say("Dolores: You just fell a full story! Watch every edge and every hole up there.");
            fallSpeed = controller.isGrounded ? -2 : fallSpeed - 18 * Time.deltaTime;
            var speed = hurry ? 2.5f : 1.4f;
            controller.Move((transform.forward * axis.y * speed + transform.right * axis.x * speed + Vector3.up * fallSpeed) * Time.deltaTime);
            if (axis.sqrMagnitude > 0.01f && controller.isGrounded && (stepClock += Time.deltaTime * speed) > 1.05f)
            { stepClock = 0; Footstep(); }
            KeepInZone();
            OutOfTheCut();
        }

        // Loose clay outside, the older hard-surface steps on slabs, decks and mats; never the same clip twice running.
        private void Footstep()
        {
            stepIndex += Random.Range(1, 3);
            var hard = Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var hit, 1.2f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.name.ToLowerInvariant().Contains("ground");
            AudioDirector.Play(hard ? "step_" + stepIndex % 3 : "gravel_" + stepIndex % 4, Random.Range(.36f, .5f));
        }

        // The trench is 6 ft deep with sheer walls: a learner who stepped in could never get out again. Nobody goes into an
        // unprotected cut, so Dolores calls them straight back up to the nearest clear spot on the edge.
        private float inCut;
        private void OutOfTheCut()
        {
            var p = transform.position;
            if (p.y > -1f) { inCut = 0f; return; }
            if ((inCut += Time.deltaTime) < .9f) return;
            inCut = 0f;
            for (var step = 0; step < 40; step++)
                foreach (var side in new[] { -1f, 1f })
                    foreach (var along in new[] { step * .75f, -step * .75f })
                    {
                        var at = new Vector3(p.x + side * 1.9f, .05f, p.z + along);
                        if (Physics.CheckCapsule(at + Vector3.up * .6f, at + Vector3.up * 1.5f, controller.radius + .05f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (!Physics.Raycast(at + Vector3.up * .5f, Vector3.down, out var floor, 1f, ~0, QueryTriggerInteraction.Ignore) || floor.point.y < -.2f) continue;
                        controller.enabled = false; transform.position = at; controller.enabled = true; fallSpeed = 0f;
                        director.Say("Dolores: Out of the cut, now! No one goes in without protection and a way out.");
                        return;
                    }
        }

        // Today's controlled work zone (per episode): walking out is stopped with a reason, not an invisible wall.
        private float zoneWarnAt;
        private void KeepInZone()
        {
            var z = director.Episode.Zone;
            if (z == null) return;
            var p = transform.position;
            var inside = new Vector3(Mathf.Clamp(p.x, z[0], z[2]), p.y, Mathf.Clamp(p.z, z[1], z[3]));
            if ((inside - p).sqrMagnitude < 1e-4f) return;
            controller.enabled = false; transform.position = inside; controller.enabled = true;
            if (Time.time > zoneWarnAt) { director.Say("Dolores: That's outside today's work zone. Stay with your crews."); zoneWarnAt = Time.time + 5; }
        }

        private static void Release() { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        private void OnDisable() => Release();
    }
}
