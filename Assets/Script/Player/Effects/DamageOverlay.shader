// Screen-space damage effect shader (dark hands, blood, red flash, fade to black).
// Drawn ON TOP of everything (ZTest Always, Overlay queue) and VR-compatible (single-pass "stereo"
// instancing macros for both eyes). Used by PlayerDamageEffects on camera-facing quads.
//
// Texture channel layout:
//   R = brightness (multiplied by _Color)
//   G = "reveal order": a pixel is only visible once _Reveal reaches G (soft edge of width _Softness)
//       -> animating _Reveal from 0 to 1 makes the hands "creep" in from the edges and the blood "run" down.
//   A = opacity
// _Alpha fades the whole overlay out.
Shader "Climbing/DamageOverlay"
{
    Properties
    {
        _MainTex ("Texture (R = lumière, G = ordre d'apparition, A = alpha)", 2D) = "white" {}
        _Color ("Couleur", Color) = (1, 1, 1, 1)
        _Reveal ("Apparition (0 à 1)", Range(0, 1)) = 1
        _Alpha ("Opacité", Range(0, 1)) = 1
        _Softness ("Douceur du bord d'apparition", Range(0.001, 0.3)) = 0.05
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Reveal, _Alpha, _Softness;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 t = tex2D(_MainTex, i.uv);
                // Visible only once the reveal order (G) is reached by _Reveal; ramps from 0 to 1 over _Softness below it.
                float shown = saturate((_Reveal - t.g) / _Softness + 1.0);
                fixed4 c;
                c.rgb = _Color.rgb * t.r;
                c.a = t.a * _Color.a * _Alpha * shown;
                return c;
            }
            ENDCG
        }
    }
}
