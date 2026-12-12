// The minimap disc: the city render cut to a circle, with a rim and a soft shadow. Drawn by CarnivalMinimap.
Shader "Hidden/Carnival/Minimap"
{
    Properties
    {
        _MainTex ("Map", 2D) = "black" {}
        _RimColor ("Rim", Color) = (1, 0.8, 0.22, 1)
        _InkColor ("Ink", Color) = (0.12, 0.05, 0.17, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _RimColor;
            fixed4 _InkColor;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }

            // The quad is this much wider than the disc, to leave room for the shadow. Matches CarnivalMinimap.
            static const float Margin = 1.14;

            float past(float edge, float r, float aa)
            {
                return smoothstep(edge - aa, edge + aa, r);
            }

            // The HUD is drawn without sRGB conversion, so a linear project has to convert here
            float3 display(float3 colour)
            {
            #ifdef UNITY_COLORSPACE_GAMMA
                return colour;
            #else
                return LinearToGammaSpace(colour);
            #endif
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0 * Margin;
                float r = length(p);
                float aa = fwidth(r);

                float3 map = display(tex2D(_MainTex, p * 0.5 + 0.5).rgb);
                float3 ink = display(_InkColor.rgb);
                // Slightly calmer colours, so that the markers stand out from the city
                float grey = dot(map, float3(0.299, 0.587, 0.114));
                map = lerp(grey.xxx, map, 0.85) * 0.95;

                // Range ring and darkened edge
                float ring = 1.0 - smoothstep(0.0, aa * 2.0, abs(r - 0.5));
                map = lerp(map, float3(1, 1, 1), ring * 0.16);
                map = lerp(map, ink, smoothstep(0.66, 0.92, r) * 0.4);

                float3 col = map;
                col = lerp(col, ink, past(0.905, r, aa));
                col = lerp(col, display(_RimColor.rgb), past(0.928, r, aa));
                col = lerp(col, ink, past(0.995, r, aa));

                float disc = 1.0 - past(1.022, r, aa);
                float shadow = 0.4 * (1.0 - smoothstep(1.0, Margin, r));
                float alpha = disc + shadow * (1.0 - disc);
                return fixed4(col * disc / max(alpha, 0.001), alpha);
            }
            ENDCG
        }
    }
}
