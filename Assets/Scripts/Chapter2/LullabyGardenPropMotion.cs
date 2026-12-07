using UnityEngine;

/// <summary>
/// Brings Lullaby Garden props alive with organic twilight wind sway,
/// subtle breathing lantern glow halos, and proximity-reactive wind-chime
/// pendulum swing when Sami passes near hanging lanterns or bellflowers.
/// </summary>
public class LullabyGardenPropMotion : MonoBehaviour
{
    public enum MotionMode
    {
        WindSway,
        HangingPendulumChime,
        WarmGlowPulse,
        FloatingBob
    }

    [SerializeField] private MotionMode mode = MotionMode.WindSway;
    [SerializeField] private float amplitude = 3.5f;
    [SerializeField] private float speed = 1.15f;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Proximity Chime (HangingPendulumChime / Bellflower)")]
    [SerializeField] private bool chimeOnPlayerNear = false;
    [SerializeField] private float proximityRadius = 3.2f;
    [SerializeField] private int chimeNoteIndex = 0;
    [SerializeField] private float chimeCooldown = 2.6f;

    private Vector3 _basePos;
    private Vector3 _baseScale;
    private float _baseRotZ;
    private float _extraSwingVel;
    private float _extraSwingAngle;
    private float _lastChimeTime = -10f;
    private SpriteRenderer _sr;
    private Color _baseColor = Color.white;
    private Transform _player;

    private void Awake()
    {
        _basePos = transform.localPosition;
        _baseScale = transform.localScale;
        _baseRotZ = transform.localEulerAngles.z;
        _sr = GetComponent<SpriteRenderer>();
        if (_sr != null) _baseColor = _sr.color;
        if (Mathf.Approximately(phaseOffset, 0f))
            phaseOffset = transform.position.x * 0.43f + transform.position.y * 0.27f;
    }

    private void Update()
    {
        float t = Time.time * speed + phaseOffset;

        switch (mode)
        {
            case MotionMode.WindSway:
            {
                float angle = Mathf.Sin(t) * amplitude + Mathf.Sin(t * 2.13f) * (amplitude * 0.28f);
                ApplyRotationZ(_baseRotZ + angle);
                CheckProximityChime();
                break;
            }
            case MotionMode.HangingPendulumChime:
            {
                // Spring back any player-triggered swing
                float springForce = -22f * _extraSwingAngle - 2.6f * _extraSwingVel;
                _extraSwingVel += springForce * Time.deltaTime;
                _extraSwingAngle += _extraSwingVel * Time.deltaTime;

                float ambient = Mathf.Sin(t) * amplitude;
                ApplyRotationZ(_baseRotZ + ambient + _extraSwingAngle);
                CheckProximityChime();
                break;
            }
            case MotionMode.WarmGlowPulse:
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(t);
                float sc = 1f + (wave - 0.5f) * amplitude * 0.08f;
                transform.localScale = _baseScale * sc;
                if (_sr != null)
                {
                    Color c = _baseColor;
                    c.a = Mathf.Clamp01(_baseColor.a * (0.78f + 0.34f * wave));
                    _sr.color = c;
                }
                break;
            }
            case MotionMode.FloatingBob:
            {
                float dy = Mathf.Sin(t) * amplitude;
                transform.localPosition = _basePos + new Vector3(0f, dy, 0f);
                ApplyRotationZ(_baseRotZ + Mathf.Cos(t * 0.7f) * 2.2f);
                break;
            }
        }
    }

    private void CheckProximityChime()
    {
        if (!chimeOnPlayerNear) return;
        if (Time.time - _lastChimeTime < chimeCooldown) return;

        if (_player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) _player = pObj.transform;
            else return;
        }

        Vector3 probePos = transform.position;
        if (mode == MotionMode.HangingPendulumChime)
            probePos += Vector3.down * 1.8f;

        float distSq = (_player.position - probePos).sqrMagnitude;
        if (distSq <= proximityRadius * proximityRadius)
        {
            _lastChimeTime = Time.time;
            float dir = Mathf.Sign(probePos.x - _player.position.x);
            if (Mathf.Approximately(dir, 0f)) dir = 1f;
            _extraSwingVel += dir * 32f;

            AudioClip clip = LullabyAudioSynth.GetLanternChime(chimeNoteIndex);
            if (clip != null)
                AudioSource.PlayClipAtPoint(clip, probePos, 0.34f);
        }
    }

    private void ApplyRotationZ(float z)
    {
        Vector3 e = transform.localEulerAngles;
        e.z = z;
        transform.localEulerAngles = e;
    }
}
