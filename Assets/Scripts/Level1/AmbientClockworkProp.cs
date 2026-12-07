using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Lightweight ambient motion for 1st_scene papercraft clockwork props:
/// steady gear rotation, gentle lantern sway, and warm candlelight shimmer.
/// </summary>
public class AmbientClockworkProp : MonoBehaviour
{
    [Header("Continuous Gear Rotation (deg/sec)")]
    [SerializeField] private float rotationSpeedZ = 0f;

    [Header("Pendulum Sway (Lanterns / Hanging Chains)")]
    [SerializeField] private float swayAmplitudeDegrees = 0f;
    [SerializeField] private float swayFrequency = 1.2f;
    [SerializeField] private float phaseOffset = 0f;

    [Header("Optional Warm Lantern Flicker")]
    [SerializeField] private Light2D lanternLight;
    [SerializeField] private float lightMinIntensity = 0.85f;
    [SerializeField] private float lightMaxIntensity = 1.15f;
    [SerializeField] private float flickerSpeed = 2.6f;

    private float _baseZ;

    private void Awake()
    {
        _baseZ = transform.localEulerAngles.z;
    }

    private void Update()
    {
        if (Mathf.Abs(rotationSpeedZ) > 0.001f)
        {
            transform.Rotate(0f, 0f, rotationSpeedZ * Time.deltaTime);
        }
        else if (Mathf.Abs(swayAmplitudeDegrees) > 0.001f)
        {
            float angle = Mathf.Sin(Time.time * swayFrequency + phaseOffset) * swayAmplitudeDegrees;
            transform.localRotation = Quaternion.Euler(0f, 0f, _baseZ + angle);
        }

        if (lanternLight != null)
        {
            float pulse = (Mathf.Sin(Time.time * flickerSpeed + phaseOffset) +
                           Mathf.Sin(Time.time * flickerSpeed * 2.13f + phaseOffset) * 0.35f + 1.35f) / 2.7f;
            lanternLight.intensity = Mathf.Lerp(lightMinIntensity, lightMaxIntensity, Mathf.Clamp01(pulse));
        }
    }
}
