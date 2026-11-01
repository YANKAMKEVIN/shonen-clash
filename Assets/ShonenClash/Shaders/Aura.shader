// Shonen Clash : aura d'énergie / projectile. Transparent additif, sans écriture de profondeur.
// Deux couches de bruit 3D procédural (hash dans le shader, aucune texture) qui défilent en sens inverse,
// plus un fresnel pour les bords. À poser sur une sphère / capsule légèrement plus grande que le corps.
// _Flat = 1 : mode « à plat » (traînées TrailRenderer, billboards) : pas de fresnel, couleur de sommet appliquée.
// _Radial = 1 : atténuation radiale d'après les UV (flash d'impact sur un quad).
Shader "ShonenClash/Aura"
{
    Properties
    {
        [HDR] _Color("Couleur d'énergie", Color) = (1, 0.85, 0.2, 1)
        _Intensity("Intensité", Range(0, 8)) = 1.5
        _Speed("Vitesse de défilement", Float) = 1.2
        _Scale("Échelle du bruit (cellules par mètre)", Float) = 3
        _FresnelPower("Puissance du fresnel", Range(0.2, 8)) = 2
        _Coverage("Couverture (seuil du bruit)", Range(0, 0.9)) = 0.3
        _ScrollDir("Direction de défilement (xyz monde)", Vector) = (0, 1, 0, 0)
        [Toggle] _Flat("Mode à plat (traînées, billboards)", Float) = 0
        [Toggle] _Radial("Atténuation radiale (UV)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Culling", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Pass
        {
            Name "Aura"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex AuraVert
            #pragma fragment AuraFrag

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _ScrollDir;
                half _Intensity;
                float _Speed;
                float _Scale;
                half _FresnelPower;
                half _Coverage;
                half _Flat;
                half _Radial;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half4  color      : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Bruit de valeur 3D (hash sans sinus, stable sur mobile).
            float Hash13(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.zyx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise3(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash13(i);
                float n100 = Hash13(i + float3(1, 0, 0));
                float n010 = Hash13(i + float3(0, 1, 0));
                float n110 = Hash13(i + float3(1, 1, 0));
                float n001 = Hash13(i + float3(0, 0, 1));
                float n101 = Hash13(i + float3(1, 0, 1));
                float n011 = Hash13(i + float3(0, 1, 1));
                float n111 = Hash13(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            Varyings AuraVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half4 AuraFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Coordonnées de bruit relatives à l'origine de l'objet : le motif suit l'objet.
                float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float3 p = (input.positionWS - origin) * _Scale;
                float3 dir = _ScrollDir.xyz;
                float t = _Time.y * _Speed;

                // Deux couches : l'une monte, l'autre redescend plus vite avec une fréquence différente.
                float n1 = Noise3(p - dir * t);
                float n2 = Noise3(p * 1.9 + dir * (t * 1.4) + 7.3);
                float n = n1 * 0.6 + n2 * 0.4;
                n = saturate((n - _Coverage) / max(1.0 - _Coverage, 0.001));

                half3 N = normalize(input.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fres = pow(1.0 - saturate(dot(N, V)), _FresnelPower);
                fres = lerp(fres, 1.0, _Flat);

                half strength = saturate(fres * (0.4 + n * 1.2) + n * 0.15);

                if (_Radial > 0.5)
                {
                    half r = saturate(1.0 - length(input.uv - 0.5) * 2.0);
                    strength *= r * r;
                }

                half4 vcol = lerp(half4(1, 1, 1, 1), input.color, _Flat);
                half3 rgb = _Color.rgb * vcol.rgb * _Intensity;
                half a = strength * _Color.a * vcol.a;

                // Additif : le brouillard doit fondre vers le noir, pas vers sa couleur.
                rgb = MixFogColor(rgb, half3(0, 0, 0), input.fogFactor);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/InternalErrorShader"
}
