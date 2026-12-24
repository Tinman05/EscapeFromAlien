using UnityEngine;

/// Fills the RandomPlacer on this object with one original and copies of it, just before the placer runs.
[DefaultExecutionOrder(-60)]
[RequireComponent(typeof(RandomPlacer))]
public class RandomCopies : MonoBehaviour
{
    [Tooltip("ของต้นฉบับในฉาก (ชิ้นนี้ถูกย้ายไปวางด้วย)")]
    public Transform original;
    [Tooltip("จำนวนทั้งหมด รวมต้นฉบับ")]
    [Min(1)] public int count = 8;

    void Start()
    {
        var items = new Transform[count];
        items[0] = original;
        for (int i = 1; i < count; i++)
        {
            items[i] = Instantiate(original, original.parent);
            items[i].name = $"{original.name}_{i + 1}";
        }
        GetComponent<RandomPlacer>().items = items;
    }
}
