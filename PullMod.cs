using BepInEx;
using BepInEx.Configuration;
using GorillaLocomotion;
using UnityEngine;

namespace PullMod
{
    public enum PullButton
    {
        AlwaysOn,
        LeftGrip, RightGrip,
        LeftTrigger, RightTrigger,
        A, B, X, Y
    }

    [BepInPlugin("com.demis.gorillatag.pull", "demis pull", "2.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        new ConfigEntry<bool> enabled;
        ConfigEntry<PullButton> pullButton;
        ConfigEntry<float> pullPower;
        ConfigEntry<float> releaseWindow;
        ConfigEntry<float> maxHorizontalSpeed;
        ConfigEntry<bool> useLeftHand;
        ConfigEntry<bool> useRightHand;
        ConfigEntry<KeyCode> menuKey;

        bool wasLeft, wasRight;
        float lastReleaseTime = -10f;

        bool menuOpen;
        Rect windowRect = new Rect(40, 40, 340, 400);
        GUIStyle windowStyle, titleStyle, labelStyle, buttonStyle, selectedStyle, toggleStyle;
        bool stylesReady;

        static readonly PullButton[] ButtonOrder =
        {
            PullButton.AlwaysOn,
            PullButton.LeftGrip, PullButton.RightGrip,
            PullButton.LeftTrigger, PullButton.RightTrigger,
            PullButton.X, PullButton.Y,
            PullButton.A, PullButton.B
        };

        static readonly string[] ButtonLabels =
        {
            "Always on",
            "Left Grip", "Right Grip",
            "Left Trigger", "Right Trigger",
            "X", "Y",
            "A", "B"
        };

        void Awake()
        {
            enabled            = Config.Bind("General", "Enabled", true, "Turns the pull on or off.");
            pullButton         = Config.Bind("General", "PullButton", PullButton.RightGrip, "Controller button you hold for the pull to work.");
            menuKey            = Config.Bind("General", "MenuKey", KeyCode.P, "Keyboard key that opens and closes the menu.");
            pullPower          = Config.Bind("Pull", "PullPower", 15f, "Pull strength (0 to 50).");
            releaseWindow      = Config.Bind("Pull", "ReleaseWindow", 0.2f, "Seconds after a hand leaves a surface that the boost is applied.");
            maxHorizontalSpeed = Config.Bind("Pull", "MaxHorizontalSpeed", 10f, "The boost stops adding speed above this horizontal speed (m/s).");
            useLeftHand        = Config.Bind("Hands", "LeftHand", true, "Boost when the left hand releases.");
            useRightHand       = Config.Bind("Hands", "RightHand", true, "Boost when the right hand releases.");
            Logger.LogInfo("demis pull loaded. Press " + menuKey.Value + " to open the menu.");
        }

        void Update()
        {
            GTPlayer player = GTPlayer.Instance;
            if (player == null) return;

            bool l = player.IsHandTouching(true);  
            bool r = player.IsHandTouching(false);

            if ((useLeftHand.Value && wasLeft && !l) || (useRightHand.Value && wasRight && !r))
                lastReleaseTime = Time.time;

            wasLeft = l;
            wasRight = r;
        }

        void FixedUpdate()
        {
            if (!enabled.Value) return;
            if (Time.time - lastReleaseTime > releaseWindow.Value) return;
            if (!IsPullButtonHeld()) return;

            GTPlayer player = GTPlayer.Instance;
            Rigidbody rb = player != null ? player.playerRigidBody : null;
            if (rb == null) return;

            Vector3 v = rb.linearVelocity;
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            float speed = flat.magnitude;
            if (speed < 0.1f || speed >= maxHorizontalSpeed.Value) return;

            float add = Mathf.Min(pullPower.Value * Time.fixedDeltaTime, maxHorizontalSpeed.Value - speed);
            rb.linearVelocity = v + flat.normalized * add;
        }

        bool IsPullButtonHeld()
        {
            if (pullButton.Value == PullButton.AlwaysOn) return true;
            ControllerInputPoller input = ControllerInputPoller.instance;
            if (input == null) return false;

            switch (pullButton.Value)
            {
                case PullButton.LeftGrip:     return input.leftControllerGripFloat > 0.5f;
                case PullButton.RightGrip:    return input.rightControllerGripFloat > 0.5f;
                case PullButton.LeftTrigger:  return input.leftControllerTriggerButton;
                case PullButton.RightTrigger: return input.rightControllerTriggerButton;
                case PullButton.A:            return input.rightControllerPrimaryButton;
                case PullButton.B:            return input.rightControllerSecondaryButton;
                case PullButton.X:            return input.leftControllerPrimaryButton;
                case PullButton.Y:            return input.leftControllerSecondaryButton;
                default:                      return false;
            }
        }

        

        void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == menuKey.Value)
            {
                menuOpen = !menuOpen;
                e.Use();
            }
            if (!menuOpen) return;

            if (!stylesReady) BuildStyles();
            windowRect = GUI.Window(0xDE315, windowRect, DrawWindow, GUIContent.none, windowStyle);
        }

        void DrawWindow(int id)
        {
            GUILayout.Space(6);
            GUILayout.Label("demis pull", titleStyle);
            GUILayout.Space(8);

            enabled.Value = GUILayout.Toggle(enabled.Value, "  enabled", toggleStyle);

            GUILayout.Space(10);
            GUILayout.Label("pull button", labelStyle);
            for (int i = 0; i < ButtonOrder.Length; i++)
            {
                if (i == 0)
                {
                    DrawChoice(i, GUILayout.ExpandWidth(true));
                    continue;
                }
                if (i % 2 == 1) GUILayout.BeginHorizontal();
                DrawChoice(i, GUILayout.Width(150));
                if (i % 2 == 0 || i == ButtonOrder.Length - 1) GUILayout.EndHorizontal();
            }

            GUILayout.Space(10);
            GUILayout.Label("pull strength: " + pullPower.Value.ToString("0"), labelStyle);
            float p = GUILayout.HorizontalSlider(pullPower.Value, 0f, 50f);
            pullPower.Value = Mathf.Round(p);

            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            useLeftHand.Value = GUILayout.Toggle(useLeftHand.Value, "  Left hand", toggleStyle);
            useRightHand.Value = GUILayout.Toggle(useRightHand.Value, "  Right hand", toggleStyle);
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.Label("Status: active here", labelStyle);
            GUILayout.Label("Press " + menuKey.Value + " to close", labelStyle);

            GUI.DragWindow();
        }

        void DrawChoice(int i, GUILayoutOption width)
        {
            bool selected = pullButton.Value == ButtonOrder[i];
            if (GUILayout.Button(ButtonLabels[i], selected ? selectedStyle : buttonStyle, width))
                pullButton.Value = ButtonOrder[i];
        }

        void BuildStyles()
        {
            Color panel    = new Color(0.05f, 0.35f, 1f, 0.55f); 
            Color button   = new Color(0.1f, 0.25f, 0.7f, 0.6f);
            Color hover    = new Color(0.2f, 0.45f, 1f, 0.7f);
            Color selected = new Color(0.35f, 0.75f, 1f, 0.9f);

            windowStyle = new GUIStyle(GUI.skin.window) { padding = new RectOffset(14, 14, 10, 12) };
            windowStyle.normal.background = windowStyle.onNormal.background = MakeTex(panel);

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = Color.white;

            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            labelStyle.normal.textColor = new Color(0.9f, 0.95f, 1f);

            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 13 };
            buttonStyle.normal.background = MakeTex(button);
            buttonStyle.hover.background = MakeTex(hover);
            buttonStyle.active.background = MakeTex(selected);
            buttonStyle.normal.textColor = buttonStyle.hover.textColor = Color.white;

            selectedStyle = new GUIStyle(buttonStyle) { fontStyle = FontStyle.Bold };
            selectedStyle.normal.background = selectedStyle.hover.background = MakeTex(selected);
            selectedStyle.normal.textColor = selectedStyle.hover.textColor = new Color(0.02f, 0.1f, 0.3f);

            toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 13 };
            toggleStyle.normal.textColor = toggleStyle.onNormal.textColor = Color.white;

            stylesReady = true;
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }
    }
}