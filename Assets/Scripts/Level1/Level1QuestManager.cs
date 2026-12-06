using System;
using System.Collections.Generic;
using UnityEngine;

public enum Level1QuestState
{
    AwaitingIntro,
    PuzzlesActive,
    CutscenePlaying,
    ReadyForLevel2
}

public enum PuzzleId
{
    CounterweightDrive,
    StoppedClocks,
    MasterClockAudio
}

public class Level1QuestManager : MonoBehaviour
{
    public static Level1QuestManager Instance { get; private set; }

    [Header("Level Objects")]
    [SerializeField] private GameObject towerEntranceGate;

    public Level1QuestState CurrentState { get; private set; } = Level1QuestState.AwaitingIntro;

    public event Action<Level1QuestState> OnStateChanged;
    public event Action<PuzzleId, int, int> OnPuzzleSolved;

    private readonly HashSet<PuzzleId> _solvedPuzzles = new HashSet<PuzzleId>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void StartTowerRepairQuest()
    {
        if (CurrentState != Level1QuestState.AwaitingIntro) return;

        if (towerEntranceGate != null)
            towerEntranceGate.SetActive(false);

        CurrentState = Level1QuestState.PuzzlesActive;
        OnStateChanged?.Invoke(CurrentState);
    }

    public bool IsPuzzleSolved(PuzzleId id) => _solvedPuzzles.Contains(id);

    public void ReportPuzzleSolved(PuzzleId id)
    {
        if (CurrentState != Level1QuestState.PuzzlesActive) return;
        if (!_solvedPuzzles.Add(id)) return;

        OnPuzzleSolved?.Invoke(id, _solvedPuzzles.Count, 3);
        Debug.Log($"[Quest] Solved {id} ({_solvedPuzzles.Count}/3)");

        if (_solvedPuzzles.Count >= 3)
        {
            CurrentState = Level1QuestState.CutscenePlaying;
            OnStateChanged?.Invoke(CurrentState);
        }
    }

    public void CompleteCutscene()
    {
        if (CurrentState != Level1QuestState.CutscenePlaying) return;

        CurrentState = Level1QuestState.ReadyForLevel2;
        OnStateChanged?.Invoke(CurrentState);
    }
}