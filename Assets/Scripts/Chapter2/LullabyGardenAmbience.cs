using UnityEngine;

/// <summary>
/// Manages The Lullaby Garden's twilight storybook atmosphere:
/// 1) Gentle looping twilight breeze + distant music-box harmonic bed.
/// 2) Camera-following papercraft petal drift, rising golden musical notes,
///    and warm firefly motes tinted strictly to the Chapter 2 art bible.
/// </summary>
public class LullabyGardenAmbience : MonoBehaviour
{
    [Header("Audio")]
    [SerializeField] private float ambienceVolume = 0.24f;
    [SerializeField] private bool playDistantMusicChimes = true;
    [SerializeField] private Vector2 chimeIntervalRange = new Vector2(6.5f, 12.5f);

    [Header("Sliced Papercraft VFX Sprites")]
    [SerializeField] private Sprite[] petalSprites;
    [SerializeField] private Sprite[] musicalNoteSprites;
    [SerializeField] private Sprite starMoteSprite;

    private AudioSource _bedSource;
    private AudioSource _chimeSource;
    private float _nextDistantChimeTime;
    private Transform _cam;
    private Transform _vfxFollowRig;

    private void Awake()
    {
        _bedSource = gameObject.AddComponent<AudioSource>();
        _bedSource.loop = true;
        _bedSource.playOnAwake = false;
        _bedSource.spatialBlend = 0f;
        _bedSource.volume = ambienceVolume;

        _chimeSource = gameObject.AddComponent<AudioSource>();
        _chimeSource.loop = false;
        _chimeSource.playOnAwake = false;
        _chimeSource.spatialBlend = 0f;
        _chimeSource.volume = 0.16f;
    }

    private void Start()
    {
        if (Camera.main != null)
            _cam = Camera.main.transform;

        AudioClip bed = LullabyAudioSynth.GetAmbientGardenBed();
        if (bed != null)
        {
            _bedSource.clip = bed;
            _bedSource.Play();
        }

        _nextDistantChimeTime = Time.time + Random.Range(3.5f, 6.5f);
        BuildStorybookParticleRig();
    }

    private void LateUpdate()
    {
        if (_cam == null && Camera.main != null)
            _cam = Camera.main.transform;

        if (_cam != null && _vfxFollowRig != null)
            _vfxFollowRig.position = new Vector3(_cam.position.x, _cam.position.y, 0f);

        if (playDistantMusicChimes && Time.time >= _nextDistantChimeTime)
        {
            _nextDistantChimeTime = Time.time + Random.Range(chimeIntervalRange.x, chimeIntervalRange.y);
            AudioClip chime = LullabyAudioSynth.GetLanternChime(Random.Range(0, 5));
            if (chime != null)
            {
                _chimeSource.pitch = Random.Range(0.96f, 1.04f);
                _chimeSource.PlayOneShot(chime, Random.Range(0.10f, 0.18f));
            }
        }
    }

    private void BuildStorybookParticleRig()
    {
        GameObject rig = new GameObject("LullabyAtmosphereParticles");
        rig.transform.SetParent(transform, false);
        _vfxFollowRig = rig.transform;
        if (_cam != null)
            _vfxFollowRig.position = new Vector3(_cam.position.x, _cam.position.y, 0f);

        // 1. Drifting twilight firefly motes (warm amber-gold matching art bible)
        BuildFireflyEmitter(_vfxFollowRig);

        // 2. Drifting papercraft petals (rose / cream / amber)
        if (petalSprites != null && petalSprites.Length > 0)
            BuildSpriteEmitter(_vfxFollowRig, "DriftingPapercraftPetals", petalSprites,
                rate: 2.2f, lifetime: 9.5f, sizeMin: 0.24f, sizeMax: 0.42f,
                velX: new Vector2(-1.45f, -0.55f), velY: new Vector2(-0.65f, -0.20f),
                boxSize: new Vector3(36f, 14f, 0.1f), boxOffset: new Vector3(4f, 4f, 0f),
                tintA: new Color(0.96f, 0.85f, 0.78f, 0.85f), tintB: new Color(0.95f, 0.76f, 0.68f, 0.85f),
                sortingLayer: "Foreground", sortingOrder: 6, spinSpeed: 38f);

        // 3. Soft floating golden musical notes rising gently across the garden
        if (musicalNoteSprites != null && musicalNoteSprites.Length > 0)
            BuildSpriteEmitter(_vfxFollowRig, "FloatingLullabyNotes", musicalNoteSprites,
                rate: 0.85f, lifetime: 7.5f, sizeMin: 0.22f, sizeMax: 0.36f,
                velX: new Vector2(-0.35f, 0.45f), velY: new Vector2(0.32f, 0.72f),
                boxSize: new Vector3(32f, 8f, 0.1f), boxOffset: new Vector3(0f, -2.5f, 0f),
                tintA: new Color(1.00f, 0.89f, 0.58f, 0.68f), tintB: new Color(0.96f, 0.82f, 0.52f, 0.52f),
                sortingLayer: "MidBG", sortingOrder: 14, spinSpeed: 14f);
    }

    private void BuildFireflyEmitter(Transform parent)
    {
        GameObject go = new GameObject("TwilightFireflies");
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.00f, 0.84f, 0.42f, 0.88f),
            new Color(1.00f, 0.94f, 0.68f, 0.78f));
        main.maxParticles = 70;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 7.5f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(36f, 15f, 0.1f);
        shape.position = new Vector3(0f, 0.5f, 0f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 0.35f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.88f, 0.52f), 0f), new GradientColorKey(new Color(1f, 0.78f, 0.40f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.25f), new GradientAlphaKey(0.85f, 0.72f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(grad);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sortingLayerName = "Foreground";
        psr.sortingOrder = 8;
        Material mat = new Material(Shader.Find("Sprites/Default"));
        if (starMoteSprite != null)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Sprites;
            tsa.AddSprite(starMoteSprite);
        }
        psr.sharedMaterial = mat;
    }

    private static void BuildSpriteEmitter(
        Transform parent, string name, Sprite[] sprites,
        float rate, float lifetime, float sizeMin, float sizeMax,
        Vector2 velX, Vector2 velY, Vector3 boxSize, Vector3 boxOffset,
        Color tintA, Color tintB, string sortingLayer, int sortingOrder, float spinSpeed)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.8f, lifetime * 1.15f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        main.startColor = new ParticleSystem.MinMaxGradient(tintA, tintB);
        main.maxParticles = 45;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxSize;
        shape.position = boxOffset;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(velX.x, velX.y);
        vel.y = new ParticleSystem.MinMaxCurve(velY.x, velY.y);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-spinSpeed * Mathf.Deg2Rad, spinSpeed * Mathf.Deg2Rad);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.25f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(tintA, 0f), new GradientColorKey(tintB, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.16f), new GradientAlphaKey(0.85f, 0.78f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.mode = ParticleSystemAnimationMode.Sprites;
        tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
        tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
        tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        for (int i = 0; i < sprites.Length; i++)
            if (sprites[i] != null) tsa.AddSprite(sprites[i]);

        var psr = go.GetComponent<ParticleSystemRenderer>();
        psr.sortingLayerName = sortingLayer;
        psr.sortingOrder = sortingOrder;
        psr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
    }
}
