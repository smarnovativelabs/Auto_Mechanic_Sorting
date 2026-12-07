using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LabSorting.Player
{
    public enum LabQuality { Auto, Low, Medium, High }

    // Startup heuristic, not an FPS benchmark. Unknown hardware deliberately starts at Medium.
    // Only a runtime copy of the platform's URP asset is edited; textures and lighting stay intact.
    public sealed class LabDeviceQuality : MonoBehaviour
    {
        public const string PreferenceKey = "AutoMechanic.GraphicsQuality";
        public static LabQuality Choice { get; private set; }
        public static LabQuality Recommended { get; private set; }
        public static LabQuality Active { get; private set; }
        static LabDeviceQuality instance;
        UniversalRenderPipelineAsset source, runtime;
        RenderPipelineAsset previousOverride;
        float previousLod;
        int previousRate, previousVsync;

        public static LabQuality Detect(bool mobile, int ramMB, int gpuMB, int cores, int shaderLevel, string gpu, string cpu)
        {
            if (!mobile) return LabQuality.High;
            gpu = (gpu ?? "").ToLowerInvariant(); cpu = (cpu ?? "").ToLowerInvariant();
            if ((ramMB > 0 && ramMB < 3000) || (gpuMB > 0 && gpuMB < 700) ||
                (shaderLevel > 0 && shaderLevel < 35) || cpu.Contains("cortex-a53") ||
                gpu.Contains("adreno 506") || gpu.Contains("mali-g52") || gpu.Contains("powervr sgx")) return LabQuality.Low;
            if (ramMB >= 6000 && gpuMB >= 2000 && cores >= 6 && shaderLevel >= 45) return LabQuality.High;
            return LabQuality.Medium;
        }

        public static LabQuality ReadChoice(int saved) => saved >= 0 && saved <= 3 ? (LabQuality)saved : LabQuality.Auto;

        public static void Initialize()
        {
            if (instance) return;
            var go = new GameObject("Device Quality");
            instance = go.AddComponent<LabDeviceQuality>();
            DontDestroyOnLoad(go);
            instance.previousOverride = QualitySettings.renderPipeline;
            instance.previousLod = QualitySettings.lodBias;
            instance.previousRate = Application.targetFrameRate;
            instance.previousVsync = QualitySettings.vSyncCount;
            instance.source = (QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline) as UniversalRenderPipelineAsset;
            if (instance.source)
            {
                instance.runtime = Instantiate(instance.source);
                instance.runtime.name = "Lab Runtime Quality";
                instance.runtime.hideFlags = HideFlags.DontSave;
                QualitySettings.renderPipeline = instance.runtime;
            }
            Recommended = Detect(Application.isMobilePlatform, SystemInfo.systemMemorySize, SystemInfo.graphicsMemorySize,
                SystemInfo.processorCount, SystemInfo.graphicsShaderLevel, SystemInfo.graphicsDeviceName, SystemInfo.processorType);
            Choice = ReadChoice(PlayerPrefs.GetInt(PreferenceKey, 0));
            Apply();
            Debug.Log($"Lab graphics: {Choice} -> {Active} (recommended {Recommended})");
        }

        public static void Select(LabQuality choice)
        {
            Initialize();
            Choice = ReadChoice((int)choice);
            PlayerPrefs.SetInt(PreferenceKey, (int)Choice);
            Apply(); PlayerPrefs.Save();
        }

        static void Apply()
        {
            Active = Choice == LabQuality.Auto ? Recommended : Choice;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Active == LabQuality.Low ? 30 : 60;
            QualitySettings.lodBias = Mathf.Min(instance.previousLod, Active == LabQuality.Low ? .6f : Active == LabQuality.Medium ? .8f : instance.previousLod);
            var rp = instance.runtime; var original = instance.source;
            if (!rp) return;
            // A legacy Unity quality-level change can replace the active pipeline override.
            // Keep the profile we update attached to the renderer.
            QualitySettings.renderPipeline = rp;
            // No profile raises resolution, AA, shadow distance or light count beyond the authored platform asset.
            rp.renderScale = Mathf.Min(original.renderScale, Active == LabQuality.Low ? .7f : Active == LabQuality.Medium ? .8f : original.renderScale);
            rp.msaaSampleCount = Active == LabQuality.High ? original.msaaSampleCount : 1;
            rp.shadowDistance = Mathf.Min(original.shadowDistance, Active == LabQuality.Low ? 0 : Active == LabQuality.Medium ? 20 : 40);
            rp.shadowCascadeCount = Active == LabQuality.High ? original.shadowCascadeCount : 1;
            rp.maxAdditionalLightsCount = Mathf.Min(original.maxAdditionalLightsCount, Active == LabQuality.Low ? 1 : Active == LabQuality.Medium ? 2 : 4);
        }

        void OnDestroy()
        {
            if (instance != this) return;
            if (runtime && QualitySettings.renderPipeline == runtime) QualitySettings.renderPipeline = previousOverride;
            QualitySettings.lodBias = previousLod;
            QualitySettings.vSyncCount = previousVsync;
            Application.targetFrameRate = previousRate;
            if (runtime) Destroy(runtime);
            instance = null;
        }
    }
}
