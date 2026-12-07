using UnityEngine;

/// <summary>
/// Subtle living atmospheric clockwork pulse inside the Clock Tower.
/// Plays a soft, alternating warm wood-and-brass tick-tock pendulum rhythm
/// so the tower always breathes dynamically without distracting from bell tones.
/// </summary>
public class TowerAmbientClockworkAudio : MonoBehaviour
{
    [SerializeField] private float tickIntervalSeconds = 0.92f;
    [SerializeField] [Range(0f, 0.35f)] private float tickVolume = 0.11f;

    private AudioSource _source;
    private float _nextTickTime;
    private bool _isTock;

    private void Awake()
    {
        _source = GetComponent<AudioSource>();
        if (_source == null)
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }
        _nextTickTime = Time.time + 0.6f;
    }

    private void Update()
    {
        if (Time.time < _nextTickTime) return;
        _nextTickTime = Time.time + Mathf.Max(0.35f, tickIntervalSeconds);

        AudioClip clip = HarmonicBellAudioSynth.GetTowerAmbientTickClip();
        if (clip != null && _source != null)
        {
            _source.pitch = _isTock ? 0.88f : 1.04f;
            _source.PlayOneShot(clip, tickVolume);
            _isTock = !_isTock;
        }
    }
}
