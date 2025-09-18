Shader "Custom/RoundedRectangleVideoMask"
{
    Properties
    {
        _MainTex ("Video Texture", 2D) = "white" {}
        _RectangleCenter ("Rectangle Center", Vector) = (0.5, 0.5, 0, 0)
        _RectangleWidth ("Rectangle Width", Range(0, 1)) = 1
        _RectangleHeight ("Rectangle Height", Range(0, 1)) = 1
        _CornerRadius ("Corner Radius", Range(0, 0.5)) = 0
        _EdgeSoftness ("Edge Softness", Range(0, 0.5)) = 0
        _BackgroundColor ("Background Color", Color) = (0,0,0,0)
        _InvertMask ("Invert Mask", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _RectangleCenter;
            float _RectangleWidth;
            float _RectangleHeight;
            float _CornerRadius;
            float _EdgeSoftness;
            float4 _BackgroundColor;
            float _InvertMask;
            float _Alpha;

            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct v2f { float2 uv:TEXCOORD0; float4 vertex:SV_POSITION; };

            v2f vert(appdata v)
            {
                v2f o; o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            float roundedRectMask(float2 uv)
            {
                float2 center = _RectangleCenter.xy;
                float2 size = float2(_RectangleWidth, _RectangleHeight);
                float2 dist = abs(uv - center) - size * 0.5;
                float outsideDist = length(max(dist, 0.0));
                float mask = 1.0 - smoothstep(_CornerRadius, _CornerRadius + max(_EdgeSoftness, 1e-5), outsideDist);
                return (_InvertMask > 0.5) ? (1.0 - mask) : mask;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float m = roundedRectMask(i.uv);
                fixed4 col = tex2D(_MainTex, i.uv);
                col.a *= m * _Alpha;
                col.rgb *= m;
                return lerp(_BackgroundColor, col, m);
            }
            ENDCG
        }
    }
}
