using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GameAction
{
    MoveLeft,
    MoveRight,
    MoveUp,
    MoveDown,
    Jump,
    Dash,
    Melee,
    Shoot,
    Reload,
    AlienAbility,
    Interact
}

public static class InputBindings
{
    public enum BindingKind
    {
        Keyboard,
        MouseLeft,
        MouseRight,
        MouseMiddle
    }

    public struct Binding
    {
        public BindingKind Kind;
        public Key Key;

        public static Binding FromKey(Key k) => new Binding { Kind = BindingKind.Keyboard, Key = k };
        public static Binding LeftMouse => new Binding { Kind = BindingKind.MouseLeft, Key = Key.None };
        public static Binding RightMouse => new Binding { Kind = BindingKind.MouseRight, Key = Key.None };
        public static Binding MiddleMouse => new Binding { Kind = BindingKind.MouseMiddle, Key = Key.None };

        public string Serialize()
        {
            return Kind == BindingKind.Keyboard ? $"K:{(int)Key}" : $"M:{(int)Kind}";
        }

        public static bool TryDeserialize(string raw, out Binding result)
        {
            result = default;
            if (string.IsNullOrEmpty(raw) || raw.Length < 3)
                return false;

            if (raw.StartsWith("K:") && int.TryParse(raw.Substring(2), out int kVal) && Enum.IsDefined(typeof(Key), kVal))
            {
                result = FromKey((Key)kVal);
                return true;
            }

            if (raw.StartsWith("M:") && int.TryParse(raw.Substring(2), out int mVal) && Enum.IsDefined(typeof(BindingKind), mVal))
            {
                result = new Binding { Kind = (BindingKind)mVal, Key = Key.None };
                return true;
            }

            return false;
        }

        public string GetDisplayLabel()
        {
            switch (Kind)
            {
                case BindingKind.MouseLeft: return "LMB";
                case BindingKind.MouseRight: return "RMB";
                case BindingKind.MouseMiddle: return "MMB";
                default:
                    if (Key == Key.Space) return "SPACE";
                    if (Key == Key.LeftShift || Key == Key.RightShift) return "SHIFT";
                    if (Key == Key.LeftCtrl) return "L-CTRL";
                    return Key.ToString().ToUpperInvariant();
            }
        }
    }

    const string PrefPrefix = "PX_Bind_";

    public static event Action OnBindingsChanged;

    static readonly Dictionary<GameAction, Binding> defaults = new Dictionary<GameAction, Binding>
    {
        { GameAction.MoveLeft, Binding.FromKey(Key.A) },
        { GameAction.MoveRight, Binding.FromKey(Key.D) },
        { GameAction.MoveUp, Binding.FromKey(Key.W) },
        { GameAction.MoveDown, Binding.FromKey(Key.S) },
        { GameAction.Jump, Binding.FromKey(Key.Space) },
        { GameAction.Dash, Binding.FromKey(Key.LeftShift) }, // the right Shift key works too, see CheckBinding
        { GameAction.Melee, Binding.FromKey(Key.F) },
        { GameAction.Shoot, Binding.LeftMouse },
        { GameAction.Reload, Binding.FromKey(Key.R) },
        { GameAction.AlienAbility, Binding.FromKey(Key.Q) },
        { GameAction.Interact, Binding.FromKey(Key.E) }
    };

    static readonly Dictionary<GameAction, Binding> current = new Dictionary<GameAction, Binding>();
    static bool loaded;

    public static readonly GameAction[] AllActions =
    {
        GameAction.MoveLeft,
        GameAction.MoveRight,
        GameAction.MoveUp,
        GameAction.MoveDown,
        GameAction.Jump,
        GameAction.Dash,
        GameAction.Melee,
        GameAction.Shoot,
        GameAction.Reload,
        GameAction.AlienAbility,
        GameAction.Interact
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;
        current.Clear();

        foreach (KeyValuePair<GameAction, Binding> kv in defaults)
        {
            string saved = PlayerPrefs.GetString(PrefPrefix + kv.Key, string.Empty);
            if (Binding.TryDeserialize(saved, out Binding parsed))
                current[kv.Key] = parsed;
            else
                current[kv.Key] = kv.Value;
        }
    }

    public static Binding GetBinding(GameAction action)
    {
        EnsureLoaded();
        return current.TryGetValue(action, out Binding b) ? b : defaults[action];
    }

    public static string GetDisplayName(GameAction action)
    {
        switch (action)
        {
            case GameAction.MoveLeft: return "Move Left";
            case GameAction.MoveRight: return "Move Right";
            case GameAction.MoveUp: return "Aim / Look Up";
            case GameAction.MoveDown: return "Aim / Down-Pogo";
            case GameAction.Jump: return "Jump";
            case GameAction.Dash: return "Dash";
            case GameAction.Melee: return "Melee / Slash";
            case GameAction.Shoot: return "Shoot";
            case GameAction.Reload: return "Reload";
            case GameAction.AlienAbility: return "Alien Summon";
            case GameAction.Interact: return "Interact / Board";
            default: return action.ToString();
        }
    }

    public static string GetBindingLabel(GameAction action)
    {
        return GetBinding(action).GetDisplayLabel();
    }

    public static void SetBinding(GameAction action, Binding binding)
    {
        EnsureLoaded();
        current[action] = binding;
        PlayerPrefs.SetString(PrefPrefix + action, binding.Serialize());
        PlayerPrefs.Save();
        OnBindingsChanged?.Invoke();
    }

    public static void ResetToDefaults()
    {
        EnsureLoaded();
        foreach (KeyValuePair<GameAction, Binding> kv in defaults)
        {
            current[kv.Key] = kv.Value;
            PlayerPrefs.DeleteKey(PrefPrefix + kv.Key);
        }
        PlayerPrefs.Save();
        OnBindingsChanged?.Invoke();
    }

    public static bool IsPressed(GameAction action)
    {
        Binding b = GetBinding(action);
        if (CheckBinding(b, wasPressedThisFrame: false))
            return true;

        // Arrow keys also work when using default WASD
        Keyboard kb = Keyboard.current;
        if (kb != null && b.Kind == BindingKind.Keyboard)
        {
            if (action == GameAction.MoveLeft && b.Key == Key.A && kb.leftArrowKey.isPressed) return true;
            if (action == GameAction.MoveRight && b.Key == Key.D && kb.rightArrowKey.isPressed) return true;
            if (action == GameAction.MoveUp && b.Key == Key.W && kb.upArrowKey.isPressed) return true;
            if (action == GameAction.MoveDown && b.Key == Key.S && kb.downArrowKey.isPressed) return true;
        }
        return false;
    }

    public static bool WasPressedThisFrame(GameAction action)
    {
        return CheckBinding(GetBinding(action), wasPressedThisFrame: true);
    }

    static bool CheckBinding(Binding b, bool wasPressedThisFrame)
    {
        if (b.Kind == BindingKind.Keyboard)
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || b.Key == Key.None)
                return false;

            // Either Shift key counts as Shift.
            if (b.Key == Key.LeftShift || b.Key == Key.RightShift)
            {
                if (wasPressedThisFrame)
                    return kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
                return kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }

            var control = kb[b.Key];
            if (control == null)
                return false;
            return wasPressedThisFrame ? control.wasPressedThisFrame : control.isPressed;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null)
            return false;

        switch (b.Kind)
        {
            case BindingKind.MouseLeft:
                return wasPressedThisFrame ? mouse.leftButton.wasPressedThisFrame : mouse.leftButton.isPressed;
            case BindingKind.MouseRight:
                return wasPressedThisFrame ? mouse.rightButton.wasPressedThisFrame : mouse.rightButton.isPressed;
            case BindingKind.MouseMiddle:
                return wasPressedThisFrame ? mouse.middleButton.wasPressedThisFrame : mouse.middleButton.isPressed;
            default:
                return false;
        }
    }

    public static bool TryCaptureAnyInput(out Binding captured, out bool cancelled)
    {
        captured = default;
        cancelled = false;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame)
            {
                cancelled = true;
                return false;
            }

            foreach (var keyControl in kb.allKeys)
            {
                if (keyControl != null && keyControl.wasPressedThisFrame && keyControl.keyCode != Key.None)
                {
                    captured = Binding.FromKey(keyControl.keyCode);
                    return true;
                }
            }
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) { captured = Binding.LeftMouse; return true; }
            if (mouse.rightButton.wasPressedThisFrame) { captured = Binding.RightMouse; return true; }
            if (mouse.middleButton.wasPressedThisFrame) { captured = Binding.MiddleMouse; return true; }
        }

        return false;
    }
}
