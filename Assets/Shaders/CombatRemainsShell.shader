Shader "EarthOL/CombatRemainsShell"
{
    Properties
    {
        _MainTex ("Frozen jelly skin", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; float2 photoUV:TEXCOORD1; };
            struct v2f { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            sampler2D _MainTex;
            fixed4 _Color;
            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.photoUV;
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                // Preserve the captured skin's original colour, rim/glints and low-opacity head interior.
                fixed4 skin = tex2D(_MainTex, i.uv) * _Color;
                clip(skin.a - .003);
                return skin;
            }
            ENDCG
        }
    }
    FallBack Off
}
