using System.Collections.Generic;
using UnityEngine;

public enum PickupType
{
    Experience,
    GlobalMagnet,
    HealthOrb
}

public class XpGem : MonoBehaviour
{
    private static readonly List<XpGem> activeXpGems = new List<XpGem>();

    private PickupType pickupType = PickupType.Experience;
    private float value;
    private float magnetRadius = 4.5f;
    private float moveSpeed = 3f;
    private Transform playerTransform;
    private PlayerExperience playerXp;
    private Health playerHealth;
    private bool isMagnetized;
    private float spawnTime;
    private Vector3 startPos;

    public static void Spawn(Vector3 position, float xp, GameObject lootVfxPrefab)
    {
        // 1. Siempre spawnea la gema de XP normal
        CreatePickupObject(position, PickupType.Experience, xp, new Color(0.2f, 1f, 0.75f), 0.28f, lootVfxPrefab);

        // 2. Probabilidad de soltar un Drop Especial al lado
        float roll = Random.value;
        if (roll < 0.04f) // 4% Iman Global
        {
            Vector3 offset = new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
            // Violeta electrico bien distinto al verde de XP y al rojo de Vida (o usa new Color(1f, 0.85f, 0.1f) para Dorado)
            CreatePickupObject(position + offset, PickupType.GlobalMagnet, 0f, new Color(0.85f, 0.15f, 1f), 0.55f, null);
        }
        else if (roll < 0.09f) // 5% Orbe de Sangre (+30 de Vida)
        {
            Vector3 offset = new Vector3(Random.Range(-0.8f, 0.8f), 0f, Random.Range(-0.8f, 0.8f));
            CreatePickupObject(position + offset, PickupType.HealthOrb, 30f, new Color(1f, 0.15f, 0.25f), 0.42f, null);
        }
    }

    public static void MagnetizeAllGems()
    {
        for (int i = 0; i < activeXpGems.Count; i++)
        {
            if (activeXpGems[i] != null)
            {
                activeXpGems[i].isMagnetized = true;
                activeXpGems[i].moveSpeed = 9f; // Arrancan más rápido cuando es por Imán Global
            }
        }
    }

    private static void CreatePickupObject(Vector3 position, PickupType type, float val, Color color, float sphereScale, GameObject vfxPrefab)
    {
        GameObject obj = new GameObject("Pickup_" + type);
        obj.transform.position = position + Vector3.up * 0.28f;

        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(core.GetComponent<Collider>());
        core.transform.SetParent(obj.transform, false);
        core.transform.localScale = Vector3.one * sphereScale;

        Renderer r = core.GetComponent<Renderer>();
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
        Material mat = new Material(unlit);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color * 2.2f);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color * 2.2f);
        r.material = mat;

        TrailRenderer tr = obj.AddComponent<TrailRenderer>();
        tr.time = 0.25f;
        tr.startWidth = sphereScale * 0.8f;
        tr.endWidth = 0f;
        tr.material = new Material(Shader.Find("Sprites/Default"));
        tr.startColor = color;
        tr.endColor = new Color(color.r, color.g, color.b, 0f);

        if (vfxPrefab != null)
        {
            GameObject vfx = Instantiate(vfxPrefab, obj.transform.position, vfxPrefab.transform.rotation);
            vfx.transform.SetParent(obj.transform, true);
        }

        XpGem pickup = obj.AddComponent<XpGem>();
        pickup.pickupType = type;
        pickup.value = val;
        pickup.startPos = obj.transform.position;
        pickup.spawnTime = Time.time;

        if (type != PickupType.Experience)
            pickup.magnetRadius = 3.2f;
    }

    private void Awake()
    {
        PlayerExperience pxp = FindFirstObjectByType<PlayerExperience>();
        if (pxp != null)
        {
            playerXp = pxp;
            playerTransform = pxp.transform;
            playerHealth = pxp.GetComponent<Health>();
        }
    }

    private void OnEnable()
    {
        if (pickupType == PickupType.Experience)
            activeXpGems.Add(this);
    }

    private void OnDisable()
    {
        activeXpGems.Remove(this);
    }

    private void Update()
    {
        if (playerTransform == null) return;

        Vector3 targetPos = playerTransform.position + Vector3.up * 0.9f;
        float dist = Vector3.Distance(transform.position, targetPos);

        if (!isMagnetized)
        {
            transform.position = startPos + Vector3.up * (Mathf.Sin((Time.time - spawnTime) * 4f) * 0.14f);

            if (dist <= magnetRadius)
                isMagnetized = true;
        }
        else
        {
            moveSpeed += 30f * Time.deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, targetPos, moveSpeed * Time.deltaTime);

            if (dist <= 0.38f)
            {
                Collect();
            }
        }
    }

    private void Collect()
    {
        switch (pickupType)
        {
            case PickupType.Experience:
                if (playerXp != null) playerXp.AddXp(value);
                break;

            case PickupType.GlobalMagnet:
                MagnetizeAllGems();
                SurvivalDirector.TriggerCustomBanner("IMAN ARCANO: TODA LA XP ATRAIDA", new Color(0.3f, 0.8f, 1f));
                break;

            case PickupType.HealthOrb:
                if (playerHealth != null) playerHealth.Heal(value);
                break;
        }

        Destroy(gameObject);
    }
}