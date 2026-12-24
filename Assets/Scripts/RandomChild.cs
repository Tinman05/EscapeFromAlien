using UnityEngine;

/// Keeps one random child when the game starts and hides the others, so every game has something else here.
public class RandomChild : MonoBehaviour
{
    void Awake()
    {
        int keep = Random.Range(0, transform.childCount);
        for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(i == keep);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.25f, Vector3.one * 0.5f);
    }
}
