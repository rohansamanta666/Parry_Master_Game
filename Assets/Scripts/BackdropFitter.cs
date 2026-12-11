using UnityEngine;

// Background-only picture behind the arena. Scales the sprite uniformly (so it keeps its original aspect
// ratio) until it covers the whole camera view, and centres it on the camera. If the Game view's aspect
// differs from the picture's, the overflow on one axis is cropped instead of leaving empty bars.
// It has no collider: the Floor and wall objects are still the arena's real geometry.
[RequireComponent(typeof(SpriteRenderer))]
public class BackdropFitter : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    private float fittedAspect, fittedSize;

    private void LateUpdate()
    {
        // Refit only when the view changes (window resized, aspect changed).
        if (targetCamera.aspect != fittedAspect || targetCamera.orthographicSize != fittedSize)
            Fit(targetCamera.aspect);
    }

    // Public so the scene can be saved already fitted to a 16:9 view.
    public void Fit(float aspect)
    {
        Vector2 spriteSize = GetComponent<SpriteRenderer>().sprite.bounds.size; // at scale 1
        float viewHeight = 2f * targetCamera.orthographicSize;
        float viewWidth = viewHeight * aspect;
        float scale = Mathf.Max(viewWidth / spriteSize.x, viewHeight / spriteSize.y); // cover, never letterbox

        transform.localScale = new Vector3(scale, scale, 1f);
        Vector3 cameraPosition = targetCamera.transform.position;
        transform.position = new Vector3(cameraPosition.x, cameraPosition.y, transform.position.z);
        fittedAspect = aspect;
        fittedSize = targetCamera.orthographicSize;
    }
}
