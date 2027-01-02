using UnityEngine;
using UnityEngine.Rendering;

namespace HouseSim.Presentation
{
    public sealed class SmokeMeasure : MonoBehaviour
    {
        private void Start()
        {
            var sizeMm = Vector3Int.RoundToInt(GetComponent<Renderer>().bounds.size * 1000f);
            Debug.Log($"HouseSim SmokeTest size={sizeMm} mm pipeline={GraphicsSettings.currentRenderPipeline}");
        }
    }
}
