// The finished world picture: the drawn world multiplied by its light.
Shader "Farrowgate/Composite"
{
    Properties
    {
        _MainTex ("World", 2D) = "black" {}
        _LightTex ("Light", 2D) = "gray" {}
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Lighting Off
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _LightTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float3 l = tex2D(_LightTex, i.uv).rgb * 2.0;
                return float4(saturate(c * l), 1);
            }
            ENDCG
        }
    }
}
