using UnityEngine;

namespace OCC
{
    /// <summary>
    /// Per-map ambient light and fog. Added to map.root by MapBuilder; applies its look while enabled and restores the
    /// scene's own RenderSettings when the map is destroyed. A static owner makes back-to-back maps safe: when a new map
    /// is built before the old one's deferred Destroy runs, the old one's OnDisable does not clobber the new look, and the
    /// baseline that is finally restored is always the scene's original (menu) settings.
    /// No Update; it only touches RenderSettings on enable/disable.
    /// </summary>
    public class MapAtmosphere : MonoBehaviour
    {
        public Color ambientSky = new Color(0.75f, 0.8f, 0.9f);
        public Color ambientEquator = new Color(0.6f, 0.6f, 0.62f);
        public Color ambientGround = new Color(0.35f, 0.33f, 0.3f);
        public bool fog;
        public Color fogColor = new Color(0.78f, 0.76f, 0.7f);
        public float fogStart = 30f, fogEnd = 85f;

        bool configured;

        static MapAtmosphere owner;
        static bool hasBaseline;
        static Color bSky, bEquator, bGround, bFogColor;
        static bool bFog;
        static FogMode bFogMode;
        static float bFogStart, bFogEnd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // domain reload is off in this project's editor, so statics must be cleared per play session
            owner = null;
            hasBaseline = false;
        }

        public void Init(Color sky, Color equator, Color ground, bool useFog, Color fogCol, float start, float end)
        {
            ambientSky = sky; ambientEquator = equator; ambientGround = ground;
            fog = useFog; fogColor = fogCol; fogStart = start; fogEnd = end;
            configured = true;
            if (isActiveAndEnabled) Apply();
        }

        void OnEnable()
        {
            if (configured) Apply();
        }

        void OnDisable() => Restore();
        void OnDestroy() => Restore();

        void Apply()
        {
            if (!hasBaseline)
            {
                bSky = RenderSettings.ambientSkyColor;
                bEquator = RenderSettings.ambientEquatorColor;
                bGround = RenderSettings.ambientGroundColor;
                bFog = RenderSettings.fog;
                bFogColor = RenderSettings.fogColor;
                bFogMode = RenderSettings.fogMode;
                bFogStart = RenderSettings.fogStartDistance;
                bFogEnd = RenderSettings.fogEndDistance;
                hasBaseline = true;
            }
            owner = this;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.fog = fog;
            if (fog)
            {
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
            }
        }

        void Restore()
        {
            if (owner != this || !hasBaseline) return;
            RenderSettings.ambientSkyColor = bSky;
            RenderSettings.ambientEquatorColor = bEquator;
            RenderSettings.ambientGroundColor = bGround;
            RenderSettings.fog = bFog;
            RenderSettings.fogColor = bFogColor;
            RenderSettings.fogMode = bFogMode;
            RenderSettings.fogStartDistance = bFogStart;
            RenderSettings.fogEndDistance = bFogEnd;
            owner = null;
            hasBaseline = false;
        }
    }
}
