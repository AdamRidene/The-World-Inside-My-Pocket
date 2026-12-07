using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Chapter 2 helper controller allowing playtesters to return cleanly to 1st_scene
/// via PaperFoldTransitionManager by pressing [Esc] (leaving [E] dedicated to world interactions).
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
        if (kb != null && kb.escapeKey.wasPressedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }
}
