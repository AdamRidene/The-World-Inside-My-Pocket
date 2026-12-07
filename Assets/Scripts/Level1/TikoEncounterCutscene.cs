using System.Collections;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Directs the cinematic encounter cutscene when Sami reaches Tiko in 1st_scene:
/// stages Sami gracefully, zooms and frames the two-shot camera inside CameraBounds,
/// eases subtle papercraft letterbox bars, triggers Tiko's welcome hop, opens the
/// Rive dialogue card (tiko_dialogue_card.riv), and returns control cleanly when done.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class TikoEncounterCutscene : MonoBehaviour
{
    [Header("Dialogue Lines (Edit Your Text Here!)")]
    [Tooltip("Add or edit the dialogue lines shown inside the Rive tiko_dialogue_card.")]
    [SerializeField] private TikoDialogueLine[] dialogueLines = new TikoDialogueLine[]
    {
        new TikoDialogueLine
        {
            speakerName = "Tiko",
            dialogueText = "[Add your opening line here — Tiko greets Sami at the courtyard!]",
            tikoMood = 3f,
            corePulse = 0.85f,
            moveSpeed = 0.55f,
            isFollowing = false,
            triggerJump = true,
            triggerBlink = false
        },
        new TikoDialogueLine
        {
            speakerName = "Tiko",
            dialogueText = "[Add your second line here — e.g. explaining the stopped Clockwork Kingdom.]",
            tikoMood = 1f,
            corePulse = 0.65f,
            moveSpeed = 0.4f,
            isFollowing = false,
            triggerJump = false,
            triggerBlink = true
        },
        new TikoDialogueLine
        {
            speakerName = "Tiko",
            dialogueText = "[Add your closing line here — ready to head toward the Clock Tower together!]",
            tikoMood = 3f,
            corePulse = 0.9f,
            moveSpeed = 0.65f,
            isFollowing = true,
            triggerJump = true,
            triggerBlink = false
        }
    };

    [Header("Scene References")]
    [SerializeField] private TikoRiveDialogueController dialogueController;
    [SerializeField] private TikoWorldCharacter tikoWorld;
    [SerializeField] private Transform samiStandPoint;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private Camera mainCamera;

    [Header("Cinematic Camera Framing")]
    [Tooltip("Camera orthographic size during the Tiko cutscene two-shot.")]
    [SerializeField] private float cutsceneOrthoSize = 6.4f;
    [Tooltip("World-space vertical offset added to the Sami+Tiko midpoint during the cutscene.")]
    [SerializeField] private float cutsceneVerticalOffset = 1.65f;
    [SerializeField] private float cameraBlendInDuration = 0.75f;
    [SerializeField] private float cameraBlendOutDuration = 0.65f;
    [SerializeField] private float walkInSpeed = 3.8f;
    [SerializeField] private float greetingBeatDelay = 0.38f;

    [Header("Cinematic Letterbox Bars (Optional)")]
    [SerializeField] private RectTransform topLetterboxBar;
    [SerializeField] private RectTransform bottomLetterboxBar;
    [SerializeField] private float letterboxBarHeight = 52f;

    [Header("Behavior & Events")]
    [SerializeField] private bool triggerAutomaticallyOnce = true;
    [SerializeField] private bool allowRetalkWithInteractKey = true;
    [SerializeField] private KeyCode retalkKey = KeyCode.E;
    [SerializeField] private UnityEvent onCutsceneStarted;
    [SerializeField] private UnityEvent onCutsceneCompleted;

    public bool HasPlayedOnce => _hasPlayedOnce;
    public bool IsCutsceneActive => _isPlaying;

    private bool _hasPlayedOnce;
    private bool _isPlaying;
    private bool _playerInZone;
    private Transform _playerRoot;
    private running_character _playerMovement;
    private Rigidbody2D _playerRb;
    private Animator _playerAnimator;
    private SpriteRenderer _playerSr;

    private float _gameplayOrthoSize = 8.5f;
    private float _gameplayCameraY = 1.53f;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
            col.isTrigger = true;

        if (mainCamera == null)
            mainCamera = Camera.main;

        if (cameraFollow == null && mainCamera != null)
            cameraFollow = mainCamera.GetComponent<CameraFollow>();

        if (mainCamera != null)
        {
            _gameplayOrthoSize = mainCamera.orthographicSize;
            _gameplayCameraY = mainCamera.transform.position.y;
        }

        if (tikoWorld == null)
            tikoWorld = GetComponentInParent<TikoWorldCharacter>();

        if (dialogueController == null)
            dialogueController = FindAnyObjectByType<TikoRiveDialogueController>();

        ApplyLetterboxHeight(0f);
    }

    private void Update()
    {
        bool showRetalkPrompt = !_isPlaying && _hasPlayedOnce && allowRetalkWithInteractKey && _playerInZone;
        if (tikoWorld != null)
            tikoWorld.SetInteractPromptVisible(showRetalkPrompt);

        if (showRetalkPrompt && WasRetalkKeyPressedThisFrame())
        {
            TriggerCutscene();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        CachePlayerComponents(other.transform.root);
        _playerInZone = true;

        if (_isPlaying) return;
        if (triggerAutomaticallyOnce && _hasPlayedOnce) return;

        TriggerCutscene();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        _playerInZone = false;
    }

    public void TriggerCutscene()
    {
        if (_isPlaying || dialogueController == null || dialogueLines == null || dialogueLines.Length == 0)
            return;

        if (_playerRoot == null)
        {
            running_character found = FindAnyObjectByType<running_character>();
            if (found != null)
                CachePlayerComponents(found.transform);
        }

        StartCoroutine(CutsceneRoutine());
    }

    private IEnumerator CutsceneRoutine()
    {
        _isPlaying = true;
        _hasPlayedOnce = true;

        if (tikoWorld != null)
            tikoWorld.SetInteractPromptVisible(false);

        onCutsceneStarted?.Invoke();

        // 1. Lock player input cleanly without freezing mid-air
        LockPlayerInput(true);
        yield return StartCoroutine(SettleAndStageSamiRoutine());

        // Face both characters toward each other for classic two-shot eye-line framing
        if (tikoWorld != null && _playerRoot != null)
        {
            tikoWorld.FaceWorldX(_playerRoot.position.x);
            if (_playerSr != null)
                _playerSr.flipX = tikoWorld.transform.position.x < _playerRoot.position.x;
        }

        // 2. Smooth cinematic camera push-in + letterbox reveal
        bool hadCameraFollow = cameraFollow != null && cameraFollow.enabled;
        if (mainCamera != null)
        {
            _gameplayOrthoSize = mainCamera.orthographicSize;
            _gameplayCameraY = mainCamera.transform.position.y;
        }

        if (cameraFollow != null)
            cameraFollow.enabled = false;

        Vector3 focusPos = ComputeTwoShotCameraPosition(cutsceneOrthoSize);
        Coroutine camIn = StartCoroutine(BlendCameraAndLetterboxRoutine(
            targetPos: focusPos,
            targetOrtho: cutsceneOrthoSize,
            targetBarHeight: letterboxBarHeight,
            duration: cameraBlendInDuration
        ));

        // 3. Tiko's joyful welcome hop & glow beat just as camera settles
        yield return new WaitForSeconds(Mathf.Min(0.28f, cameraBlendInDuration * 0.45f));
        if (tikoWorld != null)
            tikoWorld.PlayGreetingHop();

        yield return camIn;
        if (greetingBeatDelay > 0f)
            yield return new WaitForSeconds(greetingBeatDelay);

        // 4. Start Rive Dialogue Card and sync in-world Tiko animations to the card
        bool dialogueFinished = false;
        dialogueController.OnLineStarted += HandleDialogueLineStarted;
        dialogueController.OnTalkingStateChanged += HandleDialogueTalkingChanged;

        dialogueController.StartDialogue(dialogueLines, () => dialogueFinished = true);

        while (!dialogueFinished)
            yield return null;

        dialogueController.OnLineStarted -= HandleDialogueLineStarted;
        dialogueController.OnTalkingStateChanged -= HandleDialogueTalkingChanged;

        if (tikoWorld != null)
            tikoWorld.SetTalking(false);

        // 5. Smoothly return camera to gameplay framing & retract letterbox bars
        Vector3 returnPos = ComputeGameplayReturnCameraPosition(_gameplayOrthoSize);
        yield return StartCoroutine(BlendCameraAndLetterboxRoutine(
            targetPos: returnPos,
            targetOrtho: _gameplayOrthoSize,
            targetBarHeight: 0f,
            duration: cameraBlendOutDuration
        ));

        if (cameraFollow != null && hadCameraFollow)
            cameraFollow.enabled = true;

        LockPlayerInput(false);
        _isPlaying = false;
        onCutsceneCompleted?.Invoke();
    }

    private IEnumerator SettleAndStageSamiRoutine()
    {
        if (_playerRoot == null) yield break;

        // Wait briefly if Sami jumped into the trigger so gravity lands Sami naturally
        float airWait = 0f;
        while (_playerRb != null && Mathf.Abs(_playerRb.linearVelocity.y) > 0.15f && airWait < 1.2f)
        {
            _playerRb.linearVelocity = new Vector2(_playerRb.linearVelocity.x * 0.85f, _playerRb.linearVelocity.y);
            airWait += Time.deltaTime;
            yield return null;
        }

        if (samiStandPoint != null)
        {
            float targetX = samiStandPoint.position.x;
            float walkTimeout = 1.6f;
            while (Mathf.Abs(_playerRoot.position.x - targetX) > 0.12f && walkTimeout > 0f)
            {
                float dir = Mathf.Sign(targetX - _playerRoot.position.x);
                if (_playerSr != null) _playerSr.flipX = dir < 0f;
                if (_playerAnimator != null)
                {
                    _playerAnimator.speed = 1f;
                    _playerAnimator.SetBool("isRunning", true);
                    _playerAnimator.SetBool("isFalling", false);
                    _playerAnimator.SetBool("isLanding", false);
                }

                if (_playerRb != null)
                    _playerRb.linearVelocity = new Vector2(dir * walkInSpeed, _playerRb.linearVelocity.y);
                else
                    _playerRoot.position += new Vector3(dir * walkInSpeed * Time.deltaTime, 0f, 0f);

                walkTimeout -= Time.deltaTime;
                yield return null;
            }
        }

        if (_playerRb != null)
            _playerRb.linearVelocity = new Vector2(0f, Mathf.Min(0f, _playerRb.linearVelocity.y));

        if (_playerAnimator != null)
        {
            _playerAnimator.speed = 1f;
            _playerAnimator.SetBool("isRunning", false);
            _playerAnimator.SetBool("isFalling", false);
            _playerAnimator.SetBool("isLanding", false);
        }
    }

    private IEnumerator BlendCameraAndLetterboxRoutine(Vector3 targetPos, float targetOrtho, float targetBarHeight, float duration)
    {
        if (mainCamera == null)
        {
            ApplyLetterboxHeight(targetBarHeight);
            yield break;
        }

        Vector3 startPos = mainCamera.transform.position;
        float startOrtho = mainCamera.orthographicSize;
        float startBar = topLetterboxBar != null ? topLetterboxBar.sizeDelta.y : 0f;

        float dur = Mathf.Max(0.01f, duration);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            // Smooth OutCubic for cinematic damping settle
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            float currentOrtho = Mathf.Lerp(startOrtho, targetOrtho, eased);
            mainCamera.orthographicSize = currentOrtho;

            Vector3 nextPos = Vector3.Lerp(startPos, targetPos, eased);
            mainCamera.transform.position = ClampCameraPosition(nextPos, currentOrtho);

            ApplyLetterboxHeight(Mathf.Lerp(startBar, targetBarHeight, eased));
            yield return null;
        }

        mainCamera.orthographicSize = targetOrtho;
        mainCamera.transform.position = ClampCameraPosition(targetPos, targetOrtho);
        ApplyLetterboxHeight(targetBarHeight);
    }

    private Vector3 ComputeTwoShotCameraPosition(float orthoSize)
    {
        Vector3 tikoPos = tikoWorld != null ? tikoWorld.transform.position : transform.position;
        Vector3 samiPos = _playerRoot != null ? _playerRoot.position : (tikoPos + Vector3.left * 3.2f);

        float midX = (samiPos.x + tikoPos.x) * 0.5f;
        float baseY = Mathf.Min(samiPos.y, tikoPos.y) + cutsceneVerticalOffset;
        float camZ = mainCamera != null ? mainCamera.transform.position.z : -10f;

        return ClampCameraPosition(new Vector3(midX, baseY, camZ), orthoSize);
    }

    private Vector3 ComputeGameplayReturnCameraPosition(float orthoSize)
    {
        if (cameraFollow != null && cameraFollow.target != null)
        {
            float y = cameraFollow.followY
                ? cameraFollow.target.position.y + cameraFollow.offset.y
                : _gameplayCameraY;

            Vector3 raw = new Vector3(
                cameraFollow.target.position.x + cameraFollow.offset.x,
                y,
                cameraFollow.offset.z
            );
            return ClampCameraPosition(raw, orthoSize);
        }

        return mainCamera != null ? mainCamera.transform.position : new Vector3(0f, 1.53f, -10f);
    }

    private Vector3 ClampCameraPosition(Vector3 pos, float orthoSize)
    {
        if (mainCamera == null || cameraFollow == null) return pos;

        Bounds b;
        if (cameraFollow.boundsCollider != null)
            b = cameraFollow.boundsCollider.bounds;
        else if (cameraFollow.backgroundBounds != null)
            b = cameraFollow.backgroundBounds.bounds;
        else
            return pos;

        float halfHeight = orthoSize;
        float halfWidth = halfHeight * mainCamera.aspect;

        float minX = b.min.x + halfWidth;
        float maxX = b.max.x - halfWidth;
        float minY = b.min.y + halfHeight;
        float maxY = b.max.y - halfHeight;

        pos.x = (minX > maxX) ? b.center.x : Mathf.Clamp(pos.x, minX, maxX);
        pos.y = (minY > maxY) ? b.center.y : Mathf.Clamp(pos.y, minY, maxY);
        return pos;
    }

    private void ApplyLetterboxHeight(float height)
    {
        if (topLetterboxBar != null)
            topLetterboxBar.sizeDelta = new Vector2(topLetterboxBar.sizeDelta.x, height);
        if (bottomLetterboxBar != null)
            bottomLetterboxBar.sizeDelta = new Vector2(bottomLetterboxBar.sizeDelta.x, height);
    }

    private void HandleDialogueLineStarted(TikoDialogueLine line, int index)
    {
        if (tikoWorld != null && line.triggerJump)
            tikoWorld.PlayGreetingHop();
    }

    private void HandleDialogueTalkingChanged(bool isTalking)
    {
        if (tikoWorld != null)
            tikoWorld.SetTalking(isTalking);
    }

    private void CachePlayerComponents(Transform playerRoot)
    {
        _playerRoot = playerRoot;
        _playerMovement = playerRoot.GetComponent<running_character>();
        _playerRb = playerRoot.GetComponent<Rigidbody2D>();
        _playerAnimator = playerRoot.GetComponent<Animator>();
        _playerSr = playerRoot.GetComponent<SpriteRenderer>();
    }

    private void LockPlayerInput(bool locked)
    {
        if (_playerMovement != null)
            _playerMovement.enabled = !locked;

        if (locked && _playerAnimator != null)
        {
            _playerAnimator.speed = 1f;
            _playerAnimator.SetBool("isRunning", false);
        }
    }

    private bool WasRetalkKeyPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (retalkKey == KeyCode.E && kb.eKey.wasPressedThisFrame)
                return true;
            if (System.Enum.TryParse(retalkKey.ToString(), true, out Key mapped) && kb[mapped] != null && kb[mapped].wasPressedThisFrame)
                return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(retalkKey);
#else
        return false;
#endif
    }
}
