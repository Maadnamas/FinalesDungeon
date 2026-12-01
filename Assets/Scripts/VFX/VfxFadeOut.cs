using System.Collections;
using UnityEngine;

public class VfxFadeOut : MonoBehaviour
{
    [SerializeField] private float activeTime = 0.7f;   // Tiempo brillando al 100%
    [SerializeField] private float fadeDuration = 0.6f; // Tiempo haciendo fade out

    private ParticleSystem[] particleSystems;
    private Light[] lights;
    private float[] initialLightIntensities;
    private readonly ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[512];

    private void Awake()
    {
        particleSystems = GetComponentsInChildren<ParticleSystem>();
        lights = GetComponentsInChildren<Light>();
        initialLightIntensities = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
            initialLightIntensities[i] = lights[i].intensity;
    }

    private void OnEnable()
    {
        StartCoroutine(FadeRoutine());
    }

    private IEnumerator FadeRoutine()
    {
        yield return new WaitForSeconds(activeTime);

        foreach (ParticleSystem ps in particleSystems)
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);

        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            float fadeStep = Mathf.Clamp01(1f - (Time.deltaTime / Mathf.Max(0.01f, fadeDuration - elapsed + Time.deltaTime)));
            float remaining = 1f - (elapsed / fadeDuration);

            // Desvanece tanto shaders Alpha como Additive (Emission)
            foreach (ParticleSystem ps in particleSystems)
            {
                int count = ps.GetParticles(buffer);
                for (int i = 0; i < count; i++)
                {
                    Color32 c = buffer[i].startColor;
                    c.r = (byte)(c.r * fadeStep);
                    c.g = (byte)(c.g * fadeStep);
                    c.b = (byte)(c.b * fadeStep);
                    c.a = (byte)(c.a * fadeStep);
                    buffer[i].startColor = c;
                }
                ps.SetParticles(buffer, count);
            }

            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                    lights[i].intensity = initialLightIntensities[i] * remaining;
            }

            yield return null;
        }

        Destroy(gameObject);
    }
}