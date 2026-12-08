using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Directs Sami's first encounter cutscene with Luma in The Lullaby Garden (matching TikoEncounterCutscene):
/// stages Sami, zooms camera into a warm two-shot, eases subtle letterbox bars,
/// triggers Luma's happy spin (luma_companion.riv), opens Luma's dialogue card,
/// and supports pressing [E] afterward for contextual musical hints!
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class LumaEncounterCutscene : MonoBehaviour
{
    [Header("Luma Dialogue Lines (Editable!)")]
    [SerializeField] private LumaDialogueLine[] introDialogueLines = new LumaDialogueLine[]
    {
        new LumaDialogueLine
        {
            speakerName = "Luma",
            dialogueText = "Oh—a traveller carrying a warm clockwork heart! Welcome to the Lullaby Garden, Sami.",
            isGuiding = false,
            lightIntensity = 0.95f,
            triggerHappySpin = true,
            triggerBlink = false
        },
        new LumaDialogueLine
        {
            speakerName = "Luma",
            dialogueText = "Since the old music box broke, the garden's song fractured into four drifting Echo Notes.",
            isGuiding = true,
            lightIntensity = 0.85f,
            triggerHappySpin = false,
            triggerBlink = true
        },
        new LumaDialogueLine
        {
            speakerName = "Luma",
            dialogueText = "Gather all four notes across the leaves and bridge, then weave a golden thread from Chime I -> II -> III -> IV inside the stone colonnade!",
            isGuiding = true,
            lightIntensity = 1.0f,
            triggerHappySpin = true,
            triggerBlink = false
        },
        new LumaDialogueLine
        {
            speakerName = "Luma",
            dialogueText = "I'll fly ahead to the Silent Comb Terrace and hum along—come find me when you're ready!",
            isGuiding = true,
            lightIntensity = 0.95f,
            triggerHappySpin = false,
            triggerBlink = true
        }
    };

    [Header("References")]
    [SerializeField] private LumaRiveDialogueController dialogueController;
    [SerializeField] private LumaCompanionWorld lumaWorld;
    [SerializeField] private LullabyMelodyPuzzleController puzzleController;
    [SerializeField] private Transform samiStandPoint;
    [SerializeField] private Transform guideWaypointBay1;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private Camera mainCamera;

    [Header("Cinematic Framing")]
    [SerializeField] private float cutsceneOrthoSize = 6.6f;
    [SerializeField] private float cutsceneVerticalOffset = 1.65f;
    [SerializeField] private float blendDuration = 0.65f;
    [SerializeField] private float walkInSpeed = 3.8f;

    [Header("Optional Letterbox Bars")]
    [SerializeField] private RectTransform topLetterboxBar;
    [SerializeField] private RectTransform bottomLetterboxBar;
    [SerializeField] private float letterboxHeight = 46f;

    [Header("Trigger Settings")]
    [SerializeField] private bool triggerAutomaticallyOnce = true;

    public bool HasPlayedOnce { get; private set; }
    public bool IsCutsceneActive => _isPlaying;

    private bool _isPlaying;
    private bool _playerInZone;
    private Transform _playerRoot;
    private running_character _playerMove;
    private Rigidbody2D _playerRb;
    private Animator _playerAnim;
    private SpriteRenderer _playerSr;
    private float _savedOrtho = 8.5f;

    private void Awake()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
        if (mainCamera == null) mainCamera = Camera.main;
        if (cameraFollow == null && mainCamera != null) cameraFollow = mainCamera.GetComponent<CameraFollow>();
        if (mainCamera != null) _savedOrtho = mainCamera.orthographicSize;
        if (lumaWorld == null) lumaWorld = GetComponentInParent<LumaCompanionWorld>();
        if (dialogueController == null) dialogueController = FindAnyObjectByType<LumaRiveDialogueController>();
        if (puzzleController == null) puzzleController = FindAnyObjectByType<LullabyMelodyPuzzleController>();
        ApplyLetterbox(0f);
    }

    private void Update()
    {
        bool showPrompt = !_isPlaying && HasPlayedOnce && _playerInZone;
        if (lumaWorld != null) lumaWorld.SetInteractPromptVisible(showPrompt);

        if (showPrompt && WasInteractPressed())
            TriggerDialogue(GetContextualLines());
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        CachePlayer(other.transform.root);
        _playerInZone = true;

        if (_isPlaying || (triggerAutomaticallyOnce && HasPlayedOnce)) return;
        TriggerDialogue(introDialogueLines);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player")) _playerInZone = false;
    }

    public void TriggerDialogue(LumaDialogueLine[] lines)
    {
        if (_isPlaying || dialogueController == null || lines == null || lines.Length == 0) return;

        if (_playerRoot == null)
        {
            var found = FindAnyObjectByType<running_character>();
            if (found != null) CachePlayer(found.transform);
        }

        StartCoroutine(CutsceneRoutine(lines));
    }

    private IEnumerator CutsceneRoutine(LumaDialogueLine[] lines)
    {
        _isPlaying = true;
        bool isFirstMeet = !HasPlayedOnce;
        HasPlayedOnce = true;

        if (lumaWorld != null) lumaWorld.SetInteractPromptVisible(false);
        LockPlayer(true);
        yield return StartCoroutine(StageSamiRoutine(isFirstMeet));

        if (lumaWorld != null && _playerRoot != null)
        {
            lumaWorld.FaceWorldX(_playerRoot.position.x);
            if (_playerSr != null) _playerSr.flipX = lumaWorld.transform.position.x < _playerRoot.position.x;
        }

        bool hadFollow = cameraFollow != null && cameraFollow.enabled;
        if (mainCamera != null) _savedOrtho = mainCamera.orthographicSize;
        if (cameraFollow != null) cameraFollow.enabled = false;

        Vector3 focus = ComputeTwoShotPos(cutsceneOrthoSize);
        yield return StartCoroutine(BlendCamera(focus, cutsceneOrthoSize, letterboxHeight, blendDuration));

        if (lumaWorld != null) lumaWorld.PlayHappySpin();
        yield return new WaitForSeconds(0.24f);

        bool done = false;
        dialogueController.OnLineStarted += HandleLine;
        dialogueController.OnTalkingStateChanged += HandleTalking;
        dialogueController.StartDialogue(lines, () => done = true);
        while (!done) yield return null;

        dialogueController.OnLineStarted -= HandleLine;
        dialogueController.OnTalkingStateChanged -= HandleTalking;
        if (lumaWorld != null) lumaWorld.SetTalking(false);

        Vector3 returnPos = ComputeReturnPos(_savedOrtho);
        yield return StartCoroutine(BlendCamera(returnPos, _savedOrtho, 0f, blendDuration * 0.85f));

        if (cameraFollow != null && hadFollow) cameraFollow.enabled = true;
        LockPlayer(false);
        _isPlaying = false;

        if (isFirstMeet && lumaWorld != null && guideWaypointBay1 != null)
        {
            lumaWorld.SetGuiding(true);
            lumaWorld.MoveGuideAnchor(guideWaypointBay1.position);
        }
    }

    private LumaDialogueLine[] GetContextualLines()
    {
        if (puzzleController != null && puzzleController.IsSolved)
        {
            return new[]
            {
                new LumaDialogueLine
                {
                    speakerName = "Luma",
                    dialogueText = "Listen! The whole Silent Comb remembers its song now—the path east toward the Conservatory Amphitheater and Tulip Archway awaits!",
                    isGuiding = true, lightIntensity = 1f, triggerHappySpin = true
                }
            };
        }

        int foundCount = puzzleController != null ? puzzleController.NotesCollectedCount : 0;
        if (foundCount < 4)
        {
            return new[]
            {
                new LumaDialogueLine
                {
                    speakerName = "Luma",
                    dialogueText = $"We've gathered {foundCount} of 4 Echo Notes so far! Check the springy leaf, stone brook bridge, and high ledges inside the colonnade.",
                    isGuiding = true, lightIntensity = 0.9f, triggerBlink = true
                }
            };
        }

        return new[]
        {
            new LumaDialogueLine
            {
                speakerName = "Luma",
                dialogueText = "All 4 Echo Notes are back on their Chimes! Start at Chime I and weave the golden thread through II, III, and IV in order—press [E] at the Comb Shrine anytime to hear the lullaby!",
                isGuiding = true, lightIntensity = 1f, triggerHappySpin = true
            }
        };
    }

    private void HandleLine(LumaDialogueLine line, int idx)
    {
        if (lumaWorld == null) return;
        lumaWorld.SetGuiding(line.isGuiding);
        if (line.triggerHappySpin) lumaWorld.PlayHappySpin();
        else if (line.triggerBlink) lumaWorld.TriggerBlink();
    }

    private void HandleTalking(bool talking)
    {
        if (lumaWorld != null) lumaWorld.SetTalking(talking);
    }

    private IEnumerator StageSamiRoutine(bool walkToStandPoint)
    {
        if (_playerRoot == null) yield break;
        float wait = 0f;
        while (_playerRb != null && Mathf.Abs(_playerRb.linearVelocity.y) > 0.15f && wait < 1f)
        {
            _playerRb.linearVelocity = new Vector2(_playerRb.linearVelocity.x * 0.85f, _playerRb.linearVelocity.y);
            wait += Time.deltaTime;
            yield return null;
        }

        if (walkToStandPoint && samiStandPoint != null)
        {
            float targetX = samiStandPoint.position.x;
            float timeout = 1.2f;
            while (Mathf.Abs(_playerRoot.position.x - targetX) > 0.14f && timeout > 0f)
            {
                float dir = Mathf.Sign(targetX - _playerRoot.position.x);
                if (_playerSr != null) _playerSr.flipX = dir < 0f;
                if (_playerAnim != null) { _playerAnim.SetBool("isRunning", true); _playerAnim.SetBool("isFalling", false); }
                if (_playerRb != null) _playerRb.linearVelocity = new Vector2(dir * walkInSpeed, _playerRb.linearVelocity.y);
                timeout -= Time.deltaTime;
                yield return null;
            }
        }

        if (_playerRb != null) _playerRb.linearVelocity = new Vector2(0f, Mathf.Min(0f, _playerRb.linearVelocity.y));
        if (_playerAnim != null) { _playerAnim.SetBool("isRunning", false); _playerAnim.SetBool("isFalling", false); _playerAnim.SetBool("isLanding", false); }
    }

    private IEnumerator BlendCamera(Vector3 targetPos, float targetOrtho, float targetBarH, float dur)
    {
        if (mainCamera == null) { ApplyLetterbox(targetBarH); yield break; }
        Vector3 sPos = mainCamera.transform.position;
        float sOrtho = mainCamera.orthographicSize;
        float sBar = topLetterboxBar != null ? topLetterboxBar.sizeDelta.y : 0f;
        float t = 0f;
        dur = Mathf.Max(0.01f, dur);
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            float o = Mathf.Lerp(sOrtho, targetOrtho, u);
            mainCamera.orthographicSize = o;
            mainCamera.transform.position = ClampCam(Vector3.Lerp(sPos, targetPos, u), o);
            ApplyLetterbox(Mathf.Lerp(sBar, targetBarH, u));
            yield return null;
        }
        mainCamera.orthographicSize = targetOrtho;
        mainCamera.transform.position = ClampCam(targetPos, targetOrtho);
        ApplyLetterbox(targetBarH);
    }

    private Vector3 ComputeTwoShotPos(float ortho)
    {
        Vector3 lPos = lumaWorld != null ? lumaWorld.transform.position : transform.position;
        Vector3 sPos = _playerRoot != null ? _playerRoot.position : (lPos + Vector3.left * 3f);
        float z = mainCamera != null ? mainCamera.transform.position.z : -10f;
        return ClampCam(new Vector3((lPos.x + sPos.x) * 0.5f, Mathf.Min(lPos.y, sPos.y) + cutsceneVerticalOffset, z), ortho);
    }

    private Vector3 ComputeReturnPos(float ortho)
    {
        if (cameraFollow != null && cameraFollow.target != null)
        {
            Vector3 raw = new Vector3(cameraFollow.target.position.x + cameraFollow.offset.x,
                cameraFollow.target.position.y + cameraFollow.offset.y, cameraFollow.offset.z);
            return ClampCam(raw, ortho);
        }
        return mainCamera != null ? mainCamera.transform.position : Vector3.back * 10f;
    }

    private Vector3 ClampCam(Vector3 pos, float ortho)
    {
        if (mainCamera == null || cameraFollow == null || cameraFollow.boundsCollider == null) return pos;
        Bounds b = cameraFollow.boundsCollider.bounds;
        float hh = ortho, hw = hh * mainCamera.aspect;
        pos.x = (b.min.x + hw > b.max.x - hw) ? b.center.x : Mathf.Clamp(pos.x, b.min.x + hw, b.max.x - hw);
        pos.y = (b.min.y + hh > b.max.y - hh) ? b.center.y : Mathf.Clamp(pos.y, b.min.y + hh, b.max.y - hh);
        return pos;
    }

    private void ApplyLetterbox(float h)
    {
        if (topLetterboxBar != null) topLetterboxBar.sizeDelta = new Vector2(topLetterboxBar.sizeDelta.x, h);
        if (bottomLetterboxBar != null) bottomLetterboxBar.sizeDelta = new Vector2(bottomLetterboxBar.sizeDelta.x, h);
    }

    private void CachePlayer(Transform root)
    {
        _playerRoot = root;
        _playerMove = root.GetComponent<running_character>();
        _playerRb = root.GetComponent<Rigidbody2D>();
        _playerAnim = root.GetComponent<Animator>();
        _playerSr = root.GetComponent<SpriteRenderer>();
    }

    private void LockPlayer(bool locked)
    {
        if (_playerMove != null) _playerMove.enabled = !locked;
        if (locked && _playerAnim != null) _playerAnim.SetBool("isRunning", false);
    }

    private static bool WasInteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }
}
