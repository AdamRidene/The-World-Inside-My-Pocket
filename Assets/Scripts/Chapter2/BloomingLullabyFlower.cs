using System.Collections;
using UnityEngine;

/// <summary>
/// Reactive botanical flower that opens across 3 papercraft stages
/// (Bud -> Half Bloom -> Full Golden Bloom) as Sami walks nearby,
/// gently chiming a music-box note and glowing warm amber.
/// </summary>
public class BloomingLullabyFlower : MonoBehaviour
{
    [Header("3-Stage Bloom Sprites")]
    [SerializeField] private Sprite budSprite;
    [SerializeField] private Sprite halfSprite;
    [SerializeField] private Sprite fullBloomSprite;
    [SerializeField] private SpriteRenderer flowerRenderer;
    [SerializeField] private SpriteRenderer warmGlowHalo;

    [Header("Proximity & Audio")]
    [SerializeField] private float awakenRadius = 4.6f;
    [SerializeField] private int noteIndex = 0;
    [SerializeField] private bool stayOpenOnceAwakened = true;
    [SerializeField] private float swayAmplitude = 3.2f;
    [SerializeField] private float swaySpeed = 1.25f;

    private Transform _player;
    private int _stage; // 0=bud, 1=half, 2=full
    private float _baseRotZ;
    private float _phase;
    private Vector3 _baseScale;
    private bool _transitioning;

    private void Awake()
    {
        if (flowerRenderer == null)
            flowerRenderer = GetComponent<SpriteRenderer>();
        if (flowerRenderer != null && budSprite != null)
            flowerRenderer.sprite = budSprite;

        _baseRotZ = transform.localEulerAngles.z;
        _baseScale = transform.localScale;
        _phase = transform.position.x * 0.6f;

        if (warmGlowHalo != null)
        {
            Color c = warmGlowHalo.color;
            c.a = 0.04f;
            warmGlowHalo.color = c;
        }
    }

    private void Update()
    {
        // Organic twilight breeze sway
        float angle = _baseRotZ + Mathf.Sin(Time.time * swaySpeed + _phase) * swayAmplitude;
        Vector3 e = transform.localEulerAngles;
        e.z = angle;
        transform.localEulerAngles = e;

        if (_transitioning) return;
        if (stayOpenOnceAwakened && _stage == 2)
        {
            // Subtle warm breathing halo once awakened
            if (warmGlowHalo != null)
            {
                Color c = warmGlowHalo.color;
                c.a = 0.34f + Mathf.Sin(Time.time * 2.1f + _phase) * 0.08f;
                warmGlowHalo.color = c;
            }
            return;
        }

        if (_player == null)
        {
            GameObject pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) _player = pObj.transform;
            else return;
        }

        float dist = Vector2.Distance(_player.position, transform.position);
        if (_stage == 0 && dist <= awakenRadius)
        {
            StartCoroutine(BloomRoutine());
        }
    }

    private IEnumerator BloomRoutine()
    {
        _transitioning = true;
        _stage = 1;
        if (flowerRenderer != null && halfSprite != null)
            flowerRenderer.sprite = halfSprite;

        yield return StartCoroutine(PopScaleRoutine(1.12f, 0.14f));
        yield return new WaitForSeconds(0.10f);

        _stage = 2;
        if (flowerRenderer != null && fullBloomSprite != null)
            flowerRenderer.sprite = fullBloomSprite;

        AudioClip note = LullabyAudioSynth.GetLeafPluckNote(noteIndex);
        if (note != null)
            AudioSource.PlayClipAtPoint(note, transform.position, 0.28f);

        if (warmGlowHalo != null)
        {
            Color c = warmGlowHalo.color;
            c.a = 0.42f;
            warmGlowHalo.color = c;
        }

        yield return StartCoroutine(PopScaleRoutine(1.18f, 0.20f));
        _transitioning = false;
    }

    private IEnumerator PopScaleRoutine(float peakMul, float dur)
    {
        float t = 0f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            float mul = 1f + Mathf.Sin(u * Mathf.PI) * (peakMul - 1f);
            transform.localScale = new Vector3(_baseScale.x * mul, _baseScale.y * mul, _baseScale.z);
            yield return null;
        }
        transform.localScale = _baseScale;
    }
}
