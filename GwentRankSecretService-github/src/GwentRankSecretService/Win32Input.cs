using System;
using System.Runtime.InteropServices;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using UnityEngine;

namespace GwentRankSecretService;

/// <summary>
/// Foreground check stays Win32 (cheap and exact); pointer/keyboard state is read
/// from UnityEngine.Input, the engine's own input system rather than manually
/// polling GetAsyncKeyState. The plugin never synthesizes mouse clicks or moves
/// the system cursor.
/// </summary>
internal static class Win32Input
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    private static readonly int CurrentProcessId = Environment.ProcessId;

    public static bool IsGameForeground()
    {
        try
        {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero)
                return false;

            GetWindowThreadProcessId(foreground, out uint processId);
            return processId == CurrentProcessId;
        }
        catch
        {
            return false;
        }
    }

    public static bool PollShortcut(KeyboardShortcut shortcut, ref bool wasDown, bool focused)
    {
        if (shortcut.MainKey == KeyCode.None)
        {
            wasDown = false;
            return false;
        }

        bool modifiersDown = true;
        var modifiers = shortcut.Modifiers;
        if (modifiers != null)
        {
            foreach (KeyCode modifier in modifiers)
            {
                if (modifier != KeyCode.None && !UnityEngine.Input.GetKey(modifier))
                {
                    modifiersDown = false;
                    break;
                }
            }
        }

        bool down = focused && modifiersDown && UnityEngine.Input.GetKey(shortcut.MainKey);
        bool pressed = down && !wasDown;
        wasDown = down;
        return pressed;
    }

    public static bool PollKey(KeyCode key, ref bool wasDown, bool focused)
    {
        if (key == KeyCode.None)
        {
            wasDown = false;
            return false;
        }

        bool down = focused && UnityEngine.Input.GetKey(key);
        bool pressed = down && !wasDown;
        wasDown = down;
        return pressed;
    }

    public static bool PollLeftMouse(ref bool wasDown, bool focused)
    {
        bool down = focused && UnityEngine.Input.GetMouseButton(0);
        bool pressed = down && !wasDown;
        wasDown = down;
        return pressed;
    }

    public static bool PollRightMouse(ref bool wasDown, bool focused)
    {
        bool down = focused && UnityEngine.Input.GetMouseButton(1);
        bool pressed = down && !wasDown;
        wasDown = down;
        return pressed;
    }

    public static bool IsLeftMouseDown(bool focused)
    {
        return focused && UnityEngine.Input.GetMouseButton(0);
    }

    public static bool TryGetGameMousePosition(out Vector2 position)
    {
        position = default;
        try
        {
            if (!IsGameForeground())
                return false;
            Vector3 mouse = UnityEngine.Input.mousePosition;
            if (mouse.x < 0f || mouse.y < 0f || mouse.x > Screen.width || mouse.y > Screen.height)
                return false;
            position = new Vector2(mouse.x, mouse.y);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
