using System.Collections;
using UnityEngine;

/// <summary>
/// Interactive springy papercraft leaf balcony for The Lullaby Garden.
/// Uses a one-way PlatformEffector2D so Sami can leap up through it from below,
/// dips with damped spring physics on touchdown, plays a soft music-box celesta note,
/// and releases drifting papercraft petals & golden musical notes.
/// </summary>
public class SpringyLeafPlatform : MonoBehaviour
{
    [Header("Spring Dip Feel")]
    [SerializeField] private float dipDistance = 0.26f;
    [SerializeField] private float tiltDegrees = 5.5f;
    [SerializeField] private float springStiffness = 110f;
    [SerializeField] private float springDamping = 11f;

    [Header("Musical Feedback")]
    [SerializeField] private int lullabyNoteIndex = 0;
    [SerializeField] private float chimeVolume = 0.48f;
    [SerializeField] private Sprite[] burstSprites;
    [SerializeField] private int burstCount = 3;

    private Vector3 _restLocalPos;
    private float _restRotZ;
    private float _offsetY;
    private float _velY;
    private float _rotOffset;
    private float _rotVel;
    private float _lastPluckTime = -10f;
    private Transform _visualChild;

    private void Awake()
    {
        // Animate the sprite renderer (prefer child if present so collider stays stable, else self)
        _visualChild = transform.childCount > 0 ? transform.GetChild(0) : transform;
        _restLocalPos = _visualChild.localPosition;
        _restRotZ = _visualChild.localEulerAngles.z;
    }

    private void Update()
    {
        // Damped harmonic spring back to rest
        float forceY = -springStiffness * _offsetY - springDamping * _velY;
        _velY += forceY * Time.deltaTime;
        _offsetY += _velY * Time.deltaTime;

        float forceR = -springStiffness * _rotOffset - springDamping * _rotVel;
        _rotVel += forceR * Time.deltaTime;
        _rotOffset += _rotVel * Time.deltaTime;

        if (_visualChild != null)
        {
            _visualChild.localPosition = _restLocalPos + new Vector3(0f, _offsetY, 0f);
            Vector3 e = _visualChild.localEulerAngles;
            e.z = _restRotZ + _rotOffset;
            _visualChild.localEulerAngles = e;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!collision.collider.CompareTag("Player")) return;

        // Only trigger when landing from above
        if (collision.contactCount > 0 && collision.GetContact(0).normal.y > -0.35f)
            return;

        if (Time.time - _lastPluckTime < 0.25f) return;
        _lastPluckTime = Time.time;

        // Apply downward spring impulse + directional leaf tilt
        _velY = -dipDistance * 14f;
        float hitOffsetX = collision.collider.transform.position.x - transform.position.x;
        _rotVel = -Mathf.Sign(hitOffsetX) * tiltDegrees * 12f;

        AudioClip note = LullabyAudioSynth.GetLeafPluckNote(lullabyNoteIndex);
        if (note != null)
            AudioSource.PlayClipAtPoint(note, transform.position, chimeVolume);

        SpawnNotePetalBurst(collision.collider.transform.position + Vector3.down * 1.4f);
    }

    private void SpawnNotePetalBurst(Vector3 origin)
    {
        if (burstSprites == null || burstSprites.Length == 0) return;

        for (int i = 0; i < burstCount; i++)
        {
            Sprite spr = burstSprites[Random.Range(0, burstSprites.Length)];
            if (spr == null) continue;

            GameObject mote = new GameObject("LeafNoteMote");
            mote.transform.position = origin + new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0.05f, 0.35f), 0f);
            float sc = Random.Range(0.24f, 0.38f);
            mote.transform.localScale = Vector3.one * sc;

            SpriteRenderer sr = mote.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingLayerName = "Foreground";
            sr.sortingOrder = 15;
            sr.color = new Color(1f, 0.94f, 0.80f, 0.95f);

            StartCoroutine(FloatAndFadeMote(mote, sr, Random.Range(-0.9f, 0.9f), Random.Range(1.2f, 2.1f), Random.Range(0.85f, 1.35f)));
        }
    }

    private static IEnumerator FloatAndFadeMote(GameObject go, SpriteRenderer sr, float vx, float vy, float life)
    {
        float t = 0f;
        float spin = Random.Range(-45f, 45f);
        float swayPhase = Random.Range(0f, Mathf.PI * 2f);
        Color startCol = sr.color;

        while (t < life && go != null)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / life);
            float dx = (vx + Mathf.Sin(t * 4.5f + swayPhase) * 0.45f) * Time.deltaTime;
            float dy = vy * (1f - u * 0.55f) * Time.deltaTime;
            go.transform.position += new Vector3(dx, dy, 0f);
            go.transform.Rotate(0f, 0f, spin * Time.deltaTime);

            Color c = startCol;
            c.a = startCol.a * (1f - u * u);
            sr.color = c;
            yield return null;
        }

        if (go != null) Destroy(go);
    }
}
