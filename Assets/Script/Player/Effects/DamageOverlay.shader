// Shader des effets d'écran (mains noires, sang, flash, fondu au noir).
// Il s'affiche PAR-DESSUS tout (ZTest Always) et marche en VR (macros "stereo" pour les deux yeux).
//
// La texture est lue ainsi :
//   R = luminosité (multipliée par _Color)
//   G = "ordre d'apparition" : un pixel n'est visible que si G <= _Reveal
//       -> en animant _Reveal de 0 à 1, les mains "rampent" depuis les bords, le sang "coule" vers le bas.
//   A = transparence
// _Alpha fait disparaître l'ensemble.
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
                // Visible seulement si l'ordre d'apparition (G) est atteint par _Reveal.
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
