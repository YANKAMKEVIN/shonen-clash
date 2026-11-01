// Shonen Clash : ciel en dégradé (zénith / horizon / sol) pour un dôme posé autour de l'arène.
// Aucune texture, aucune lumière. Le dôme est repoussé au plan lointain dans le vertex shader :
// il passe donc toujours derrière la scène, quelle que soit la distance de la caméra ou son far plane.
Shader "ShonenClash/Sky"
{
    Properties
    {
        _TopColor("Zénith", Color) = (0.2, 0.35, 0.8, 1)
        _HorizonColor("Horizon", Color) = (0.75, 0.85, 1, 1)
        _BottomColor("Sous l'horizon", Color) = (0.4, 0.45, 0.55, 1)
        _Exponent("Courbure du dégradé", Range(0.2, 4)) = 0.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Background"
            "IgnoreProjector" = "True"
        }
        LOD 100

        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex SkyVert
            #pragma fragment SkyFrag

            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half _Exponent;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SkyVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 positionCS = TransformWorldToHClip(positionWS);
                // Collé au plan lointain : le ciel est toujours derrière tout le reste.
                #if UNITY_REVERSED_Z
                positionCS.z = positionCS.w * 0.00001;
                #else
                positionCS.z = positionCS.w * 0.99999;
                #endif
                output.positionCS = positionCS;
                output.positionWS = positionWS;
                return output;
            }

            half4 SkyFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 dir = normalize(input.positionWS - _WorldSpaceCameraPos);
                half up = saturate(dir.y);
                half down = saturate(-dir.y * 3.0);
                half3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, pow(up, _Exponent));
                col = lerp(col, _BottomColor.rgb, down);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback "Hidden/InternalErrorShader"
}
