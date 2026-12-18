using UnityEngine;

namespace erosian.LavaEffects
{
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public class erosianLavaController : MonoBehaviour
    {
        [HideInInspector] public Material currentMaterial;
        
        private Renderer _renderer;
        private MaterialPropertyBlock _propertyBlock;
        private bool _isUpdating = false;
        
        [Header("Lava Colors")]
        [Tooltip("Color of cold (dark) lava")]
        public Color lavaDark = new Color(0.3f, 0.05f, 0f, 1f);
        [Tooltip("Color of medium temperature lava")]
        public Color lavaMid = new Color(0.8f, 0.2f, 0f, 1f);
        [Tooltip("Color of hot (bright) lava")]
        public Color lavaBright = new Color(1f, 0.7f, 0.05f, 1f);
        [Tooltip("Select a predefined color preset")]
        public erosianLavaColorPreset colorPreset = erosianLavaColorPreset.Classic;
        
        [Header("Intensity")]
        [Range(0f, 2f)]
        [Tooltip("How much the lava glows (emission)")]
        public float emissionIntensity = 0.8f;
        
        [Header("Flow")]
        [Range(1f, 20f)]
        [Tooltip("Size of lava patches (higher = more detail)")]
        public float noiseScale = 4f;
        [Range(0f, 5f)]
        [Tooltip("Speed of lava movement")]
        public float flowSpeed = 0.3f;
        
        [Header("Boiling")]
        [Range(0f, 1f)]
        [Tooltip("How much the surface deforms (boils)")]
        public float boilStrength = 0.15f;
        [Range(0f, 5f)]
        [Tooltip("Speed of boiling effect")]
        public float boilSpeed = 0.3f;
        
        [Header("Detail")]
        [Range(0.1f, 2f)]
        [Tooltip("Size of fine details")]
        public float detailScale = 1f;
        [Range(0f, 359f)]
        [Tooltip("Rotation of the detail pattern")]
        public float detailRotation = 0f;
        [Range(0f, 1f)]
        [Tooltip("Intensity of fine details")]
        public float detailStrength = 0.6f;
        [Range(0f, 5f)]
        [Tooltip("Speed of detail movement")]
        public float detailSpeed = 2f;
        
        [Header("Vertex Displacement")]
        [Range(0f, 2f)]
        [Tooltip("Height of the waves (displacement strength)")]
        public float displacementStrength = 0.5f;
        [Range(1f, 5f)]
        [Tooltip("Size of the waves (higher = denser waves)")]
        public float displacementScale = 3f;
        [Range(0f, 2f)]
        [Tooltip("Speed of wave movement")]
        public float displacementSpeed = 0.5f;
        
        private const bool useWorldSpace = true;
        private const bool usePropertyBlock = true;
        
        private const string SHADER_NAME = "Lava/Unlit_Erosian_Lava";
        
        private static readonly int ColorDarkID = Shader.PropertyToID("_ColorLavaDark");
        private static readonly int ColorMidID = Shader.PropertyToID("_ColorLavaMid");
        private static readonly int ColorBrightID = Shader.PropertyToID("_ColorLavaBright");
        private static readonly int EmissionID = Shader.PropertyToID("_EmissionIntensity");
        private static readonly int NoiseScaleID = Shader.PropertyToID("_NoiseScale");
        private static readonly int FlowSpeedID = Shader.PropertyToID("_FlowSpeed");
        private static readonly int BoilStrengthID = Shader.PropertyToID("_BoilStrength");
        private static readonly int BoilSpeedID = Shader.PropertyToID("_BoilSpeed");
        private static readonly int DetailScaleID = Shader.PropertyToID("_DetailScale");
        private static readonly int DetailRotationID = Shader.PropertyToID("_DetailRotation");
        private static readonly int DetailStrengthID = Shader.PropertyToID("_DetailStrength");
        private static readonly int DetailSpeedID = Shader.PropertyToID("_DetailSpeed");
        private static readonly int DisplacementStrengthID = Shader.PropertyToID("_DisplacementStrength");
        private static readonly int DisplacementScaleID = Shader.PropertyToID("_DisplacementScale");
        private static readonly int DisplacementSpeedID = Shader.PropertyToID("_DisplacementSpeed");
        private static readonly int UseWorldSpaceID = Shader.PropertyToID("_UseWorldSpace");
        
        public enum erosianLavaColorPreset
        {
            Classic,
            Hot,
            Cool,
            Violet,
            Desert
        }
        
        void Awake()
        {
            _renderer = GetComponent<Renderer>();
            
            if (_renderer == null)
            {
                Debug.LogError("erosianLavaController: Renderer not found!");
                return;
            }
            
            _propertyBlock = new MaterialPropertyBlock();
            AssignLockedMaterial();
        }
        
        void OnEnable()
        {
            ApplyAllProperties();
        }
        
        void Update()
        {
            #if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ApplyAllProperties();
            }
            #endif
        }
        
        void OnValidate()
        {
            if (_renderer == null) return;
            if (_isUpdating) return;
            
            if (currentMaterial == null)
            {
                AssignLockedMaterial();
                if (currentMaterial == null) return;
            }
            
            _isUpdating = true;
            
            ApplyPreset();
            ClampValues();
            ApplyAllProperties();
            
            _isUpdating = false;
        }
        
        void OnDestroy()
        {
        }
        
        private void AssignLockedMaterial()
        {
            Shader lavaShader = Shader.Find(SHADER_NAME);
            if (lavaShader != null)
            {
                currentMaterial = new Material(lavaShader);
                currentMaterial.name = "Lava_Default (Auto)";
                _renderer.material = currentMaterial;
                return;
            }
            Debug.LogError($"erosianLavaController: Shader '{SHADER_NAME}' not found!");
        }
        
        private void ApplyPreset()
        {
            switch (colorPreset)
            {
                case erosianLavaColorPreset.Classic:
                    lavaDark = new Color(0.3f, 0.05f, 0f);
                    lavaMid = new Color(0.8f, 0.2f, 0f);
                    lavaBright = new Color(1f, 0.7f, 0.05f);
                    break;
                case erosianLavaColorPreset.Hot:
                    lavaDark = new Color(0.5f, 0.05f, 0f);
                    lavaMid = new Color(1f, 0.3f, 0f);
                    lavaBright = new Color(1f, 0.9f, 0.2f);
                    break;
                case erosianLavaColorPreset.Cool:
                    lavaDark = new Color(0.05f, 0.05f, 0.3f);
                    lavaMid = new Color(0.1f, 0.2f, 0.8f);
                    lavaBright = new Color(0.3f, 0.6f, 1f);
                    break;
                case erosianLavaColorPreset.Violet:
                    lavaDark = new Color(0.2f, 0f, 0.3f);
                    lavaMid = new Color(0.6f, 0.1f, 0.8f);
                    lavaBright = new Color(1f, 0.4f, 1f);
                    break;
                case erosianLavaColorPreset.Desert:
                    lavaDark = new Color(0.3f, 0.2f, 0f);
                    lavaMid = new Color(0.7f, 0.4f, 0f);
                    lavaBright = new Color(1f, 0.7f, 0.1f);
                    break;
            }
        }
        
        public void ApplyAllProperties()
        {
            if (_renderer == null) return;
            if (currentMaterial == null) return;
            
            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }
            
            _propertyBlock.SetColor(ColorDarkID, lavaDark);
            _propertyBlock.SetColor(ColorMidID, lavaMid);
            _propertyBlock.SetColor(ColorBrightID, lavaBright);
            _propertyBlock.SetFloat(EmissionID, emissionIntensity);
            _propertyBlock.SetFloat(NoiseScaleID, noiseScale);
            _propertyBlock.SetFloat(FlowSpeedID, flowSpeed);
            _propertyBlock.SetFloat(BoilStrengthID, boilStrength);
            _propertyBlock.SetFloat(BoilSpeedID, boilSpeed);
            _propertyBlock.SetFloat(DetailScaleID, detailScale);
            _propertyBlock.SetFloat(DetailRotationID, detailRotation);
            _propertyBlock.SetFloat(DetailStrengthID, detailStrength);
            _propertyBlock.SetFloat(DetailSpeedID, detailSpeed);
            _propertyBlock.SetFloat(DisplacementStrengthID, displacementStrength);
            _propertyBlock.SetFloat(DisplacementScaleID, displacementScale);
            _propertyBlock.SetFloat(DisplacementSpeedID, displacementSpeed);
            _propertyBlock.SetFloat(UseWorldSpaceID, useWorldSpace ? 1f : 0f);
            
            _renderer.SetPropertyBlock(_propertyBlock);
        }
        
        public void SetColorPreset(erosianLavaColorPreset preset)
        {
            colorPreset = preset;
            ApplyPreset();
            ApplyAllProperties();
        }
        
        private void ClampValues()
        {
            /*
            emissionIntensity = Mathf.Clamp(emissionIntensity, 0f, 2f);
            noiseScale = Mathf.Clamp(noiseScale, 1f, 20f);
            flowSpeed = Mathf.Clamp(flowSpeed, 0f, 5f);
            boilStrength = Mathf.Clamp(boilStrength, 0f, 1f);
            boilSpeed = Mathf.Clamp(boilSpeed, 0f, 5f);
            detailScale = Mathf.Clamp(detailScale, 0.1f, 2f);
            detailRotation = Mathf.Clamp(detailRotation, 0f, 359f);
            detailStrength = Mathf.Clamp(detailStrength, 0f, 1f);
            detailSpeed = Mathf.Clamp(detailSpeed, 0f, 5f);
            displacementStrength = Mathf.Clamp(displacementStrength, 0f, 2f);
            displacementScale = Mathf.Clamp(displacementScale, 1f, 100f);
            displacementSpeed = Mathf.Clamp(displacementSpeed, 0f, 2f);
            */
        }
        
        public void ResetToDefaults()
        {
            colorPreset = erosianLavaColorPreset.Classic;
            ApplyPreset();
            
            emissionIntensity = 0.8f;
            noiseScale = 4f;
            flowSpeed = 0.3f;
            boilStrength = 0.15f;
            boilSpeed = 0.3f;
            detailScale = 1f;
            detailRotation = 0f;
            detailStrength = 0.3f;
            detailSpeed = 0.1f;
            displacementStrength = 0.5f;
            displacementScale = 30f;
            displacementSpeed = 0.5f;
            
            ApplyAllProperties();
        }
        
        public void SetDarkColor(Color color) { lavaDark = color; ApplyAllProperties(); }
        public void SetMidColor(Color color) { lavaMid = color; ApplyAllProperties(); }
        public void SetBrightColor(Color color) { lavaBright = color; ApplyAllProperties(); }
        public void SetEmission(float intensity) { emissionIntensity = intensity; ApplyAllProperties(); }
        public void SetFlowSpeed(float speed) { flowSpeed = speed; ApplyAllProperties(); }
        public void SetDisplacement(float strength) { displacementStrength = strength; ApplyAllProperties(); }
        
        public void ReloadMaterial()
        {
            AssignLockedMaterial();
            ApplyAllProperties();
        }
    }
}