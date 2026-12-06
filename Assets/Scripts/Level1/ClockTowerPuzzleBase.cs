using UnityEngine;
using UnityEngine.Events;

public abstract class ClockTowerPuzzleBase : MonoBehaviour
{
    [Header("Quest Link")]
    [SerializeField] private PuzzleId puzzleId;

    [Tooltip("Keep checked while testing Puzzle 1 on its own.")]
    [SerializeField] private bool allowTestingWithoutQuest = true;

    [Header("Solved Feedback")]
    [SerializeField] private UnityEvent onSolved;

    public bool IsSolved { get; private set; }

    public bool CanInteract
    {
        get
        {
            if (IsSolved) return false;
            if (allowTestingWithoutQuest) return true;

            return Level1QuestManager.Instance != null &&
                   Level1QuestManager.Instance.CurrentState == Level1QuestState.PuzzlesActive;
        }
    }

    protected void MarkSolved()
    {
        if (IsSolved) return;
        IsSolved = true;

        Debug.Log($"[Puzzle] {puzzleId} SOLVED!");
        onSolved?.Invoke();

        if (Level1QuestManager.Instance != null)
            Level1QuestManager.Instance.ReportPuzzleSolved(puzzleId);
    }
}