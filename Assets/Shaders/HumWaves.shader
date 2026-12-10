// Audio-reactive backdrop for the hum statue screen.
// Draws 4 flowing sine "threads" of light behind the statue.
//   _Amp  (0..1) mic loudness  -> threads swell and brighten
//   _Glow (0..1) on-pitch      -> threads vibrate faster + tighter (frequency up)
// Cost: a handful of sin() per fragment — safe on mobile.
Shader "Karma/UI/HumWaves"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color1 ("Bottom Color", Color) = (1.0, 0.55, 0.3, 1)
        _Color2 ("Top Color",    Color) = (0.6, 0.4, 1.0, 1)
        _Amp  ("Mic Level", Range(0,1)) = 0
        _Glow ("On Pitch",  Range(0,1)) = 0
        _Speed ("Scroll Speed", Float) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha One   // additive glow over the dark overlay

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color1, _Color2;
            float _Amp, _Glow, _Speed;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y;
                // On pitch, the threads sing: higher frequency + fine vibrato.
                float freq = 5.0 + _Glow * 11.0;
                float vibrato = sin(t * 26.0) * 0.012 * _Glow;
                float amp = 0.015 + _Amp * 0.05 + _Glow * 0.02;

                float total = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float fk = (float)k;
                    float baseY = 0.2 + fk * 0.2;
                    float y = baseY
                        + sin(i.uv.x * freq + t * _Speed * (1.0 + fk * 0.35) + fk * 1.7) * amp
                        + vibrato * sin(i.uv.x * 40.0 + fk * 3.0);
                    float d = abs(i.uv.y - y);
                    float w = 0.004 + 0.004 * _Glow;
                    total += w / (d + w);   // soft glowing line
                }

                fixed4 col = lerp(_Color1, _Color2, i.uv.y);
                float strength = total * (0.10 + _Amp * 0.20 + _Glow * 0.22);
                col.rgb *= strength;
                col.a = saturate(strength) * i.color.a;
                return col;
            }
            ENDCG
        }
    }
}
