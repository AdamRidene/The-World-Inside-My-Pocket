using System;
using System.Collections;
using TMPro;
using UnityEngine;

[Serializable]
public struct DialogueLine
{
    public string speakerName;
    [TextArea(2, 4)] public string text;
    public string tikoEmotion; // "curious", "happy", "gasp", "hint" (for Rive later)
}

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("uGUI References (For Instant Testing)")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TMP_Text speakerNameText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private GameObject continueIndicator;

    [Header("Typing & Input")]
    [SerializeField] private float charactersPerSecond = 45f;
    [SerializeField] private KeyCode advanceKeyPrimary = KeyCode.Space;
    [SerializeField] private KeyCode advanceKeySecondary = KeyCode.E;

    [Header("Player Lock")]
    [SerializeField] private MonoBehaviour playerMovementScript;
    [SerializeField] private Rigidbody2D playerRigidbody;
    [SerializeField] private Animator playerAnimator; // Optional: freezes run animation to idle

    // Hook your Rive Dialogue ViewModel to these events later
    public event Action<DialogueLine> OnLineStarted;
    public event Action OnConversationClosed;

    public bool IsOpen { get; private set; }

    private DialogueLine[] _currentLines;
    private int _lineIndex;
    private bool _isTyping;
    private Coroutine _typingCoroutine;
    private Action _onCompleteCallback;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (dialoguePanel != null)
            dialoguePanel.SetActive(false);
    }

    private void Update()
    {
        if (!IsOpen) return;

        if (Input.GetKeyDown(advanceKeyPrimary) || Input.GetKeyDown(advanceKeySecondary))
        {
            if (_isTyping)
            {
                // First press finishes the current line immediately
                if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
                if (bodyText != null)
                {
                    bodyText.text = _currentLines[_lineIndex].text;
                    bodyText.maxVisibleCharacters = int.MaxValue;
                }
                _isTyping = false;
                if (continueIndicator != null) continueIndicator.SetActive(true);
            }
            else
            {
                // Second press moves to the next line
                NextLine();
            }
        }
    }

    public void StartConversation(DialogueLine[] lines, Action onComplete = null)
    {
        if (lines == null || lines.Length == 0 || IsOpen) return;

        _currentLines = lines;
        _lineIndex = 0;
        _onCompleteCallback = onComplete;
        IsOpen = true;

        LockPlayer(true);

        if (dialoguePanel != null)
            dialoguePanel.SetActive(true);

        DisplayCurrentLine();
    }

    private void DisplayCurrentLine()
    {
        DialogueLine line = _currentLines[_lineIndex];

        if (speakerNameText != null) speakerNameText.text = line.speakerName;
        if (continueIndicator != null) continueIndicator.SetActive(false);

        OnLineStarted?.Invoke(line);

        if (_typingCoroutine != null) StopCoroutine(_typingCoroutine);
        _typingCoroutine = StartCoroutine(TypeLine(line.text));
    }

    private IEnumerator TypeLine(string fullText)
    {
        _isTyping = true;
        if (bodyText != null)
        {
            bodyText.text = fullText;
            bodyText.maxVisibleCharacters = 0;

            float delay = 1f / Mathf.Max(1f, charactersPerSecond);
            for (int i = 1; i <= fullText.Length; i++)
            {
                bodyText.maxVisibleCharacters = i;
                yield return new WaitForSeconds(delay);
            }
        }

        _isTyping = false;
        if (continueIndicator != null) continueIndicator.SetActive(true);
    }

    private void NextLine()
    {
        _lineIndex++;
        if (_lineIndex < _currentLines.Length)
        {
            DisplayCurrentLine();
        }
        else
        {
            CloseConversation();
        }
    }

    private void CloseConversation()
    {
        IsOpen = false;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        LockPlayer(false);
        OnConversationClosed?.Invoke();

        Action callback = _onCompleteCallback;
        _onCompleteCallback = null;
        callback?.Invoke();
    }

    private void LockPlayer(bool locked)
    {
        if (playerMovementScript != null)
            playerMovementScript.enabled = !locked;

        if (locked && playerRigidbody != null)
        {
            // Note: If you are on Unity 2022 or older, change 'linearVelocity' to 'velocity'
            playerRigidbody.linearVelocity = Vector2.zero;
        }

        if (locked && playerAnimator != null)
        {
            playerAnimator.SetBool("isRunning", false);
        }
    }
}