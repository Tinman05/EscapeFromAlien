using UnityEngine;

/// For things that are only there to be looked at in the Editor. They are off while the game runs.
public class HideInPlay : MonoBehaviour
{
    void Awake() => gameObject.SetActive(false);
}
