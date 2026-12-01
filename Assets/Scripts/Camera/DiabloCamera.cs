using System.Collections;
using UnityEngine;

public class DiabloCamera : MonoBehaviour
{
    private static DiabloCamera instance;

    [Header("Seguimiento")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(-7.5f, 12f, -7.5f);
    [SerializeField] private float smoothSpeed = 8f;

    [Header("Game Feel")]
    [SerializeField] private float defaultHitStop = 0.025f; // Micro-pausa de impacto (0 para apagar)

    private Vector3 currentFollowPos;
    private float shakeTimer;
    private float shakeDuration;
    private float shakeIntensity;
    private bool isHitStopping;

    private void Awake()
    {
        instance = this;
    }

    private void Start()
    {
        if (target != null)
        {
            currentFollowPos = target.position + offset;
            transform.position = currentFollowPos;
        }
        transform.rotation = Quaternion.Euler(50f, 45f, 0f);
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desiredPosition = target.position + offset;
        currentFollowPos = Vector3.Lerp(currentFollowPos, desiredPosition, smoothSpeed * Time.unscaledDeltaTime);

        Vector3 shakeOffset = Vector3.zero;
        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float damper = Mathf.Clamp01(shakeTimer / Mathf.Max(0.001f, shakeDuration));
            shakeOffset = Random.insideUnitSphere * (shakeIntensity * damper);
        }

        transform.position = currentFollowPos + shakeOffset;
    }

    public static void Shake(float intensity = 0.16f, float duration = 0.14f, bool triggerHitStop = true)
    {
        if (instance == null) return;

        // Si ya está temblando, se queda con el sacudón más fuerte para no acumular de más
        if (intensity >= instance.shakeIntensity || instance.shakeTimer <= 0f)
        {
            instance.shakeIntensity = intensity;
            instance.shakeDuration = duration;
            instance.shakeTimer = duration;
        }

        if (triggerHitStop && instance.defaultHitStop > 0f && !instance.isHitStopping)
        {
            instance.StartCoroutine(instance.HitStopRoutine(instance.defaultHitStop));
        }
    }

    private IEnumerator HitStopRoutine(float duration)
    {
        isHitStopping = true;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = 1f;
        isHitStopping = false;
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
    }
}