// Shonen Clash : rayon d'énergie (Kaméhaméha, Rasengan lancé, etc.). Transparent additif.
// Le maillage attendu est un tube dont l'axe va de z = 0 (queue) à z = 1 (tête), UV.x = tour du tube (0..1),
// UV.y = position le long du rayon (0 queue, 1 tête) : voir EnergyBeamFactory.CreateMesh (Game/Art).
// La longueur réelle vient de l'échelle Z de l'objet, ce qui garde un défilement à vitesse constante en mètres.
Shader "ShonenClash/EnergyBeam"
{
    Properties
    {
        [HDR] _Color("Couleur extérieure", Color) = (0.3, 0.7, 1, 1)
        [HDR] _CoreColor("Couleur du coeur", Color) = (1, 1, 1, 1)
        _Intensity("Intensité", Range(0, 8)) = 1.8
        _Speed("Vitesse de défilement (m/s)", Float) = 6
        _Scale("Échelle du bruit (cellules par mètre)", Float) = 2.5
        _CoreSharpness("Finesse du coeur", Range(0.5, 8)) = 2.5
        _HeadSize("Taille de la tête (0..1 de la longueur)", Range(0.01, 0.5)) = 0.1
        _HeadGlow("Éclat de la tête", Range(0, 6)) = 2.5
        _TailFade("Fondu de la queue (0..1 de la longueur)", Range(0.001, 0.5)) = 0.08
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
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex BeamVert
            #pragma fragment BeamFrag

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _CoreColor;
                half _Intensity;
                float _Speed;
                float _Scale;
                half _CoreSharpness;
                half _HeadSize;
                half _HeadGlow;
                half _TailFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float  beamLength : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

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

            Varyings BeamVert(Attributes input)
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
                // Longueur monde du rayon = norme de la colonne Z de la matrice objet -> monde.
                output.beamLength = length(float3(UNITY_MATRIX_M._m02, UNITY_MATRIX_M._m12, UNITY_MATRIX_M._m22));
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return output;
            }

            half4 BeamFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t01 = saturate(input.uv.y);
                float ang = input.uv.x * 6.2831853;

                // Bruit sans couture autour du tube : le cercle est échantillonné en 3D.
                float along = t01 * input.beamLength * _Scale - _Time.y * _Speed * _Scale;
                float3 p1 = float3(cos(ang), sin(ang), 0.0) * (_Scale * 0.35) + float3(0, 0, along);
                float3 p2 = float3(cos(ang + 1.7), sin(ang + 1.7), 0.0) * (_Scale * 0.7) + float3(0, 0, along * 1.7 + 4.1);
                float n = Noise3(p1) * 0.6 + Noise3(p2) * 0.4;

                half3 N = normalize(input.normalWS);
                half3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndv = saturate(dot(N, V));
                half core = pow(ndv, _CoreSharpness);

                half3 col = lerp(_Color.rgb, _CoreColor.rgb, core * core);
                half body = (0.45 + 0.55 * n) * (0.25 + 0.75 * core);

                // Tête lumineuse et fondu de la queue.
                half head = smoothstep(1.0 - _HeadSize, 1.0, t01);
                half tail = smoothstep(0.0, _TailFade, t01);
                half strength = saturate(body + head * 0.6) * tail;
                col *= _Intensity * (1.0 + head * _HeadGlow);

                col = MixFogColor(col, half3(0, 0, 0), input.fogFactor);
                return half4(col, strength * _Color.a);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/InternalErrorShader"
}
