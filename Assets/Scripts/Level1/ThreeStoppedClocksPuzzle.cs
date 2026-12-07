using System;
using UnityEngine;

public class ThreeStoppedClocksPuzzle : MonoBehaviour
{
    public event Action OnPuzzleSolved;

    [Header("The Three Clocks (Left Side of Gap)")]
    [SerializeField] private StoppedClockNode[] clocks;

    [Header("Gap Bridge (Spans the Gap When Solved)")]
    [Tooltip("Kinematic Rigidbody2D of the bridge that slides/extends across the gap.")]
    [SerializeField] private Rigidbody2D gapBridgeRb;
    [Tooltip("How far (X, Y) the bridge moves from its retracted position to span the gap.")]
    [SerializeField] private Vector2 bridgeExtendOffset = new Vector2(-12.7f, 0f);
    [SerializeField] private float bridgeMoveSpeed = 3.2f;

    [Header("Second Golden Gear (Right Side of Gap)")]
    [SerializeField] private CollectibleGoldenGear secondGoldenGear;
    [SerializeField] private AudioClip puzzleSolvedSfx;

    [Header("Optional Quest Link")]
    [SerializeField] private PuzzleId puzzleId = PuzzleId.StoppedClocks;
    [SerializeField] private bool reportToQuestManager = true;

    public bool IsSolved { get; private set; }

    private Vector2 _bridgeStartPos;

    private void Awake()
    {
        if (gapBridgeRb != null)
        {
            gapBridgeRb.bodyType = RigidbodyType2D.Kinematic;
            gapBridgeRb.gravityScale = 0f;
            _bridgeStartPos = gapBridgeRb.position;
        }
    }

    private void OnEnable()
    {
        if (clocks == null) return;
        foreach (var clock in clocks)
        {
            if (clock != null)
                clock.OnClockRotated += CheckAllClocks;
        }
    }

    private void OnDisable()
    {
        if (clocks == null) return;
        foreach (var clock in clocks)
        {
            if (clock != null)
                clock.OnClockRotated -= CheckAllClocks;
        }
    }

    private void Start()
    {
        CheckAllClocks();
    }

    private void FixedUpdate()
    {
        if (gapBridgeRb == null) return;

        Vector2 targetPos = IsSolved
            ? _bridgeStartPos + bridgeExtendOffset
            : _bridgeStartPos;

        if (Vector2.Distance(gapBridgeRb.position, targetPos) > 0.005f)
        {
            Vector2 nextPos = Vector2.MoveTowards(
                gapBridgeRb.position,
                targetPos,
                bridgeMoveSpeed * Time.fixedDeltaTime
            );
            gapBridgeRb.MovePosition(nextPos);
        }
    }

    private void CheckAllClocks()
    {
        if (IsSolved || clocks == null || clocks.Length == 0) return;

        foreach (var clock in clocks)
        {
            if (clock == null || !clock.IsAligned)
                return;
        }

        SolvePuzzle();
    }

    private void SolvePuzzle()
    {
        IsSolved = true;

        foreach (var clock in clocks)
        {
            if (clock != null)
                clock.LockClock();
        }

        if (puzzleSolvedSfx != null)
            AudioSource.PlayClipAtPoint(puzzleSolvedSfx, transform.position);

        Debug.Log("[Puzzle 2] Three Stopped Clocks SOLVED! Gap bridge extending.");
        OnPuzzleSolved?.Invoke();

        if (reportToQuestManager && Level1QuestManager.Instance != null)
            Level1QuestManager.Instance.ReportPuzzleSolved(puzzleId);
    }
}