using UnityEngine;

public class UnderwaterCollector : MonoBehaviour
{
    [Header("Assign the 5 items here in Inspector")]
    public GameObject[] collectibles;

    public KeyCode collectKey = KeyCode.G;
    public float rayDistance = 4f;
    public float proximityRadius = 2f;

    private int collectedCount = 0;

    void Update()
    {
        if (Input.GetKeyDown(collectKey))
        {
            TryCollect();
        }
    }

    void TryCollect()
    {
        if (collectibles == null || collectibles.Length == 0) return;

        GameObject target = null;

        // 1. أولاً: لو الشعاع طالع من الكاميرا لمس واحد من الـ 5 عناصر
        Ray ray = new Ray(transform.position, transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, rayDistance))
        {
            target = FindMatchingCollectible(hit.collider.transform);
        }

        // 2. ثانياً: لو الشعاع ملقطش، يجمع أقرب عنصر من الـ 5 في نطاق قريب
        if (target == null)
        {
            float closestDist = float.MaxValue;
            Vector3 checkOrigin = transform.position + transform.forward * 1f;

            foreach (GameObject item in collectibles)
            {
                if (item == null || !item.activeInHierarchy) continue;

                float dist = Vector3.Distance(checkOrigin, item.transform.position);
                if (dist <= proximityRadius && dist < closestDist)
                {
                    closestDist = dist;
                    target = item;
                }
            }
        }

        if (target != null)
        {
            CollectItem(target);
        }
    }

    GameObject FindMatchingCollectible(Transform hitTransform)
    {
        foreach (GameObject item in collectibles)
        {
            if (item == null || !item.activeInHierarchy) continue;

            if (hitTransform == item.transform || hitTransform.IsChildOf(item.transform))
            {
                return item;
            }
        }
        return null;
    }

    void CollectItem(GameObject item)
    {
        collectedCount++;
        item.SetActive(false);
        Debug.Log($"Collected: {item.name} ({collectedCount}/{collectibles.Length})");

        if (collectedCount >= collectibles.Length)
        {
            Debug.Log("All items collected!");
        }
    }
}
