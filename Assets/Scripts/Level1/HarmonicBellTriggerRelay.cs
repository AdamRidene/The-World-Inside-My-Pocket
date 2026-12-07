using UnityEngine;

/// <summary>
/// Collider relay for HarmonicBellStation prefab distinguishing standing on the platform
/// (shows [E] prompt) from jumping up to physically strike the hanging brass bell.
/// </summary>
public class HarmonicBellTriggerRelay : MonoBehaviour
{
    public enum ZoneKind { PlatformStandZone, BellPhysicalStrike }

    [SerializeField] private HarmonicBellNode owner;
    [SerializeField] private ZoneKind zoneKind = ZoneKind.PlatformStandZone;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (owner == null || !other.CompareTag("Player")) return;
        if (zoneKind == ZoneKind.BellPhysicalStrike)
            owner.NotifyPhysicalBellTouch(other);
        else
            owner.SetPlayerOnPlatform(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (owner == null || !other.CompareTag("Player")) return;
        if (zoneKind == ZoneKind.PlatformStandZone)
            owner.SetPlayerOnPlatform(false);
    }
}
