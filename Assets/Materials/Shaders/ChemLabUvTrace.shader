// Traces de poudre fluorescente : invisibles, sauf dans le faisceau de la lampe UV (calcul par pixel).
// Dessine une seconde fois le maillage de l'objet touche, en additif, autour des points de contact.
Shader "ChemLab/UvTrace"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+40" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha ZWrite Off ZTest LEqual Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #define MAX_SPOTS 44
            float4x4 _ToRoot;                 // sommet -> repere de l'objet touche
            float4 _Spots[MAX_SPOTS];         // xyz position, w rayon
            float4 _Tints[MAX_SPOTS];         // rgb couleur, a quantite
            float4 _Dirs[MAX_SPOTS];          // direction vers l'exterieur (0 = halo)
            float _SpotCount;
            float4 _UvLampPos, _UvLampDir;    // w : portee, w : intensite
            float4 _UvLampCone;               // cos exterieur, cos interieur

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 local : TEXCOORD1; float3 normal : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.local = mul(_ToRoot, float4(i.positionOS.xyz, 1)).xyz;
                o.normal = mul((float3x3)_ToRoot, i.normalOS);
                return o;
            }
            float hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 l = i.world - _UvLampPos.xyz; float dist = length(l);
                float beam = smoothstep(_UvLampCone.x, _UvLampCone.y, dot(l / max(dist, 1e-4), _UvLampDir.xyz)) * saturate(1 - dist / _UvLampPos.w) * _UvLampDir.w;
                clip(beam - .002);
                float n = noise(i.local * 260) * .6 + noise(i.local * 700) * .4;
                float3 c = 0; float cover = 0; float3 nrm = normalize(i.normal);
                for (int k = 0; k < (int)_SpotCount; k++)
                {
                    // empreinte projetee sur la surface le long de la direction de contact
                    float3 r = i.local - _Spots[k].xyz; float deep = dot(r, _Dirs[k].xyz);
                    float d = length(r - _Dirs[k].xyz * deep) / _Spots[k].w;
                    float facing = dot(_Dirs[k].xyz, _Dirs[k].xyz) < .5 ? 1 : smoothstep(.05, .35, dot(nrm, _Dirs[k].xyz)) * step(abs(deep), .1);
                    float v = _Tints[k].a * smoothstep(1, .3, d + (n - .5) * .6) * (.8 + .2 * sin(d * 22)) * facing;
                    c = max(c, _Tints[k].rgb * v); cover = max(cover, v);
                }
                return half4(c * beam, saturate(cover * beam));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
