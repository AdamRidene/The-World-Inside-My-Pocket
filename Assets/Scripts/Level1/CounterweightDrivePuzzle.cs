using UnityEngine;

public class CounterweightDrivePuzzle : ClockTowerPuzzleBase
{
    [Header("Counterweight Trays")]
    [SerializeField] private CounterweightTray[] trays;

    [Header("Optional Extra Unlock")]
    [SerializeField] private GameObject extraObjectToEnableOnSolve;

    private int _lockedCount;

    private void Awake()
    {
        if (extraObjectToEnableOnSolve != null)
            extraObjectToEnableOnSolve.SetActive(false);

        foreach (CounterweightTray tray in trays)
        {
            if (tray == null) continue;
            tray.Initialize(this);
            tray.OnTrayLocked += HandleTrayLocked;
        }
    }

    private void OnDestroy()
    {
        foreach (CounterweightTray tray in trays)
        {
            if (tray != null)
                tray.OnTrayLocked -= HandleTrayLocked;
        }
    }

    private void HandleTrayLocked(CounterweightTray tray)
    {
        _lockedCount++;

        if (_lockedCount >= trays.Length)
        {
            if (extraObjectToEnableOnSolve != null)
                extraObjectToEnableOnSolve.SetActive(true);

            MarkSolved();
        }
    }
}