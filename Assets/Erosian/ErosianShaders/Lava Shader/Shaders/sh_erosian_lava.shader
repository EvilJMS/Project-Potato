Shader "Lava/Unlit_Erosian_Lava"
{
    Properties
    {
        _ColorLavaDark ("Dark Color", Color) = (0.3, 0.05, 0.0, 1)
        _ColorLavaMid ("Mid Color", Color) = (0.8, 0.2, 0.0, 1)
        _ColorLavaBright ("Bright Color", Color) = (1.0, 0.7, 0.05, 1)
        
        _EmissionIntensity ("Emission Intensity", Range(0, 2)) = 0.8
        
        _NoiseScale ("Noise Scale", Range(1, 20)) = 4
        _FlowSpeed ("Flow Speed", Range(0, 5)) = 0.3
        
        _BoilStrength ("Boil Strength", Range(0, 1)) = 0.5
        _BoilSpeed ("Boil Speed", Range(0, 5)) = 0.3
        
        _DetailScale ("Detail Scale", Range(0.1, 2)) = 1
        _DetailRotation ("Detail Rotation", Range(0, 359)) = 0.0
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.6
        _DetailSpeed ("Detail Speed", Range(0, 5)) = 2
        
        _DisplacementStrength ("Displacement Strength", Range(0, 2.0)) = 0.5
        _DisplacementScale ("Displacement Scale", Range(1, 5)) = 5
        _DisplacementSpeed ("Displacement Speed", Range(0, 2)) = 0.5
        
        [Toggle] _UseWorldSpace ("Use World Space", Float) = 1
    }
    
    SubShader
    {
        Tags { 
            "RenderType" = "Opaque" 
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 100

        Pass
        {
            Name "Unlit"
            
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;        // ← Necessario per il displacement
                float2 uv : TEXCOORD0;
            };
            
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;  // ← Per l'illuminazione (opzionale)
            };
            
            float4 _ColorLavaDark;
            float4 _ColorLavaMid;
            float4 _ColorLavaBright;
            float _EmissionIntensity;
            
            float _NoiseScale;
            float _FlowSpeed;
            
            float _BoilStrength;
            float _BoilSpeed;
            
            float _DetailScale;
            float _DetailRotation;
            float _DetailStrength;
            float _DetailSpeed;
            
            float _DisplacementStrength;
            float _DisplacementScale;
            float _DisplacementSpeed;
            
            float _UseWorldSpace;
            
            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123);
            }
            
            float smoothNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                
                float a = hash(i);
                float b = hash(i + float2(1.0, 0.0));
                float c = hash(i + float2(0.0, 1.0));
                float d = hash(i + float2(1.0, 1.0));
                
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            
            float fbm(float2 p, int octaves)
            {
                float value = 0.0;
                float amplitude = 0.5;
                float frequency = 1.0;
                float maxValue = 0.0;
                
                for (int i = 0; i < octaves; i++)
                {
                    value += amplitude * smoothNoise(p * frequency);
                    maxValue += amplitude;
                    amplitude *= 0.5;
                    frequency *= 2.0;
                }
                
                return value / maxValue;
            }
            
            float2 rotate2D(float2 v, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float2(
                    v.x * c - v.y * s,
                    v.x * s + v.y * c
                );
            }
            
            float2 getContinuousFlow(float2 uv, float time, float scale)
            {
                float movement = 0.0;
                movement += sin(time * 0.5) * 0.4;
                movement += sin(time * 0.8 + 1.2) * 0.15;
                movement += sin(time * 1.3 + 2.5) * 0.05;
                
                float2 flowUV = uv + float2(
                    sin(time * 0.3 + 0.7) * 0.05,
                    movement * 0.3
                );
                
                return flowUV * scale;
            }
                        
            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                
                // Scegli le coordinate base per il displacement
                float2 baseUV;
                if (_UseWorldSpace > 0.5)
                {
                    // Usa le coordinate del mondo (XZ per il piano orizzontale)
                    float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);
                    baseUV = worldPos.xz;
                }
                else
                {
                    baseUV = IN.uv;
                }
                
                // Calcola il rumore per il displacement
                float time = _Time.y * _DisplacementSpeed;
                float2 flowUV = getContinuousFlow(baseUV, time, _DisplacementScale);
                float displacementNoise = fbm(flowUV, 4);
                
                // Sposta il vertice lungo la sua normale
                float displacement = (displacementNoise - 0.5) * _DisplacementStrength;
                float3 displacedPosition = IN.positionOS.xyz + IN.normalOS * displacement;
                
                OUT.positionCS = TransformObjectToHClip(displacedPosition);
                OUT.uv = IN.uv;
                
                // Calcola worldPos e worldNormal per il fragment shader
                float3 worldPos = TransformObjectToWorld(displacedPosition);
                OUT.worldPos = worldPos;
                OUT.worldNormal = TransformObjectToWorldNormal(IN.normalOS);
                
                return OUT;
            }
            
            half4 frag(Varyings IN) : SV_Target
            {
                float time = _Time.y * _FlowSpeed;
                
                float2 baseUV;
                if (_UseWorldSpace > 0.5)
                {
                    baseUV = IN.worldPos.xz;
                }
                else
                {
                    baseUV = IN.uv;
                }
                
                //flusso
                float2 flowUV = getContinuousFlow(baseUV, time, _NoiseScale);
                
                //bollitura
                float2 boilUV = baseUV * 3.0 + float2(0.0, _Time.y * _BoilSpeed);
                float boilNoise = fbm(boilUV, 3) - 0.5;
                float2 finalUV = flowUV + (boilNoise * _BoilStrength);
                
                //noise principale
                float mainNoise = fbm(finalUV, 5);
                
                //dettaglio e rotazione
                float rotationRad = _DetailRotation * 3.14159265 / 180.0;
                float2 rotatedUV = rotate2D(finalUV, rotationRad);
                float2 detailUV = rotatedUV * _DetailScale + float2(0.0, _Time.y * _DetailSpeed);
                float detailNoise = fbm(detailUV, 3);
                
                // Combina i due strati
                float finalNoise = lerp(mainNoise, detailNoise, _DetailStrength);
                
                //colore
                float4 lavaColor;
                if (finalNoise < 0.5)
                {
                    float t = finalNoise / 0.5;
                    lavaColor = lerp(_ColorLavaDark, _ColorLavaMid, t);
                }
                else
                {
                    float t = (finalNoise - 0.5) / 0.5;
                    lavaColor = lerp(_ColorLavaMid, _ColorLavaBright, t);
                }
                
                //emissione colore
                float emissionMask = smoothstep(0.3, 0.8, finalNoise);
                float4 emission = _ColorLavaBright * emissionMask * _EmissionIntensity;
                
                //venature
                float veins = fbm(finalUV * 8.0 + _Time.y * 0.05, 3);
                veins = smoothstep(0.6, 0.8, veins);
                lavaColor *= (1.0 - veins * 0.15);
                
                //fin
                float4 finalColor = lavaColor + emission;
                return saturate(finalColor);
            }
            
            ENDHLSL
        }
    }
    
    FallBack "Universal Render Pipeline/Unlit"
}