using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Lightweight prelude controller for Chapter2_Scene.unity.
/// Ready to be expanded with Chapter 2's full environment while letting playtesters
/// return smoothly to 1st_scene via PaperFoldTransitionManager by pressing [E] or [Esc].
/// </summary>
public class Chapter2PreludeController : MonoBehaviour
{
    [SerializeField] private string returnSceneName = "1st_scene";
    private bool _returning;

    private void Update()
    {
        if (_returning) return;
        if (WasReturnPressed())
        {
            _returning = true;
            PaperFoldTransitionManager.TransitionTo(returnSceneName);
        }
    }

    private static bool WasReturnPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }
}
