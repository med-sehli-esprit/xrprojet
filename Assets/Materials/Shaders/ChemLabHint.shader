// Indicateur du guide (triangle au-dessus de l'objet a utiliser) :
// plein quand il est visible, et en transparence quand un meuble le cache, pour ne jamais le perdre de vue.
Shader "ChemLab/HintOverlay"
{
    Properties
    {
        _Color ("Couleur", Color) = (0.2, 0.9, 1, 1)
        _HiddenAlpha ("Opacite derriere les objets", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half _HiddenAlpha;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        struct Varyings { float4 positionCS : SV_POSITION; half shade : TEXCOORD0; };
        Varyings vert(Attributes input)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            float3 n = TransformObjectToWorldNormal(input.normalOS);
            o.shade = 0.6h + 0.4h * saturate(dot(n, normalize(float3(0.3, 1.0, -0.4))));
            return o;
        }
        ENDHLSL

        // partie cachee par un objet : transparente
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater ZWrite Off Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragHidden
            half4 fragHidden(Varyings i) : SV_Target { return half4(_Color.rgb * i.shade, _Color.a * _HiddenAlpha); }
            ENDHLSL
        }
        // partie visible : pleine et lumineuse
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual ZWrite On Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragVisible
            half4 fragVisible(Varyings i) : SV_Target { return half4(_Color.rgb * i.shade + _Color.rgb * 0.25h, _Color.a); }
            ENDHLSL
        }
    }
    FallBack Off
}
