// Every sprite, tile and piece of interface: a textured quad with a tint,
// and a "flash" colour to blend toward (hit flashes, glows).
Shader "Farrowgate/Sprite"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        ZTest Always
        Lighting Off
        // straight alpha for colour; keep the target's own alpha solid
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float3 uv : TEXCOORD0;       // u, v, how far to blend toward the flash colour
                float3 flash : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float3 uv : TEXCOORD0;
                float3 flash : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                o.flash = v.flash;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv.xy) * i.color;
                c.rgb = lerp(c.rgb, i.flash, i.uv.z);
                return c;
            }
            ENDCG
        }
    }
}
