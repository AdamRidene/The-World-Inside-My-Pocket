using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Placed at the Clock Tower archway in 1st_scene (or any future doorway) to trigger
/// the PaperFold Iris Transition into the destination scene cleanly.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class SceneTransitionPortal : MonoBehaviour
{
    [Header("Destination")]
    [SerializeField] private string targetSceneName = "insideTower";

    [Header("Trigger Behavior")]
    [Tooltip("Automatically start the scene transition when Sami steps into the archway.")]
    [SerializeField] private bool triggerOnEnter = true;
    [Tooltip("Key used if triggerOnEnter is unchecked.")]
    [SerializeField] private KeyCode interactKey = KeyCode.E;
    [Tooltip("Optional cutscene reference: prevents triggering while Tiko's cutscene is active (or before it plays).")]
    [SerializeField] private TikoEncounterCutscene requiredCutscene;
    [SerializeField] private bool requireCutsceneCompletedFirst = false;

    [Header("Cinematic Walk-In")]
    [Tooltip("Gently walks Sami into the doorway as the paper-fold iris begins closing.")]
    [SerializeField] private float walkInSpeed = 2.6f;
    [SerializeField] private float walkInDirection = 1f;

    private bool _triggered;
    private bool _playerInPortal;
    private Transform _playerRoot;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;
    }

    private void Update()
    {
        if (_triggered || triggerOnEnter || !_playerInPortal) return;
        if (!CanTriggerNow()) return;

        if (WasInteractKeyPressedThisFrame())
            BeginPortalTransition();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (_triggered || !other.CompareTag("Player")) return;

        _playerRoot = other.transform.root;
        _playerInPortal = true;

        if (triggerOnEnter && CanTriggerNow())
            BeginPortalTransition();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (_triggered || !triggerOnEnter || !other.CompareTag("Player")) return;

        _playerRoot = other.transform.root;
        _playerInPortal = true;

        if (CanTriggerNow())
            BeginPortalTransition();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInPortal = false;
    }

    public void BeginPortalTransition()
    {
        if (_triggered || string.IsNullOrWhiteSpace(targetSceneName)) return;
        _triggered = true;

        StartCoroutine(LockAndWalkPlayerIntoDoorway());
        PaperFoldTransitionManager.TransitionTo(targetSceneName);
    }

    private bool CanTriggerNow()
    {
        if (PaperFoldTransitionManager.Instance != null && PaperFoldTransitionManager.Instance.IsTransitioning)
            return false;

        if (requiredCutscene != null)
        {
            if (requiredCutscene.IsCutsceneActive)
                return false;
            if (requireCutsceneCompletedFirst && !requiredCutscene.HasPlayedOnce)
                return false;
        }

        return true;
    }

    private IEnumerator LockAndWalkPlayerIntoDoorway()
    {
        if (_playerRoot == null) yield break;

        running_character movement = _playerRoot.GetComponent<running_character>();
        Rigidbody2D rb = _playerRoot.GetComponent<Rigidbody2D>();
        Animator anim = _playerRoot.GetComponent<Animator>();
        SpriteRenderer sr = _playerRoot.GetComponent<SpriteRenderer>();

        if (movement != null)
            movement.enabled = false;

        float dir = walkInDirection >= 0f ? 1f : -1f;
        if (sr != null)
            sr.flipX = dir < 0f;

        if (anim != null)
        {
            anim.speed = 1f;
            anim.SetBool("isRunning", true);
            anim.SetBool("isFalling", false);
            anim.SetBool("isLanding", false);
        }

        float elapsed = 0f;
        while (elapsed < 0.75f && _playerRoot != null)
        {
            if (rb != null)
                rb.linearVelocity = new Vector2(dir * walkInSpeed, rb.linearVelocity.y);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (anim != null)
            anim.SetBool("isRunning", false);
    }

    private bool WasInteractKeyPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (interactKey == KeyCode.E && kb.eKey.wasPressedThisFrame)
                return true;
            if (System.Enum.TryParse(interactKey.ToString(), true, out Key mapped) && kb[mapped] != null && kb[mapped].wasPressedThisFrame)
                return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(interactKey);
#else
        return false;
#endif
    }
}
